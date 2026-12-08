// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Threading;
using Nvt.Core.RuntimeQuery;

namespace Nvt.Core.Avalonia.RuntimeQuery;

/// <summary>Creates optional generic commands for tools to register beside their product commands.</summary>
public static partial class RuntimeQueryGenericCommands
{
    /// <summary>Returns help, ping, focus, page, screenshot and exit, in that order, with no startup options.</summary>
    /// <remarks>Run handlers on the UI thread through RuntimeQueryUiThread.Wrap.</remarks>
    public static IReadOnlyList<RuntimeQueryCommand> Create(RuntimeQueryGenericCommandOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Array.AsReadOnly<RuntimeQueryCommand>(
        [
            new("help", RuntimeQueryCommandRisk.ReadOnly, (_, _, cancellationToken) => Run(() => Help(options), cancellationToken)),
            new("ping", RuntimeQueryCommandRisk.ReadOnly, (_, _, cancellationToken) => Run(() => RuntimeQueryResponseEnvelope.Success(new
            {
                toolName = options.ToolName, version = options.ToolVersion, processId = Environment.ProcessId
            }), cancellationToken)),
            new("focus", RuntimeQueryCommandRisk.ChangesState, (_, _, cancellationToken) => Run(() => Focus(options), cancellationToken)),
            new("page", RuntimeQueryCommandRisk.ChangesState, (_, args, cancellationToken) => Run(() => Page(options.Navigation, args), cancellationToken)),
            new("screenshot", RuntimeQueryCommandRisk.ChangesState, (_, args, cancellationToken) => ScreenshotAsync(options, args, cancellationToken)),
            new("exit", RuntimeQueryCommandRisk.ChangesState, (_, args, cancellationToken) => Run(() => Exit(options, args), cancellationToken))
            {
                ReceivesConfirmation = true
            }
        ]);
    }

    private static Task<RuntimeQueryResponseEnvelope> Run(
        Func<RuntimeQueryResponseEnvelope> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(action());
    }

    private static RuntimeQueryResponseEnvelope Help(RuntimeQueryGenericCommandOptions options) =>
        RuntimeQueryResponseEnvelope.Success(options.HelpText is { } text ? text : new
        {
            commands = options.GetCommands().Select(command => new { name = command.Name, risk = command.Risk.ToString() }).ToArray()
        });

    private static RuntimeQueryResponseEnvelope Focus(RuntimeQueryGenericCommandOptions options)
    {
        var window = options.GetMainWindow();
        if (window is null)
        {
            return NoMainWindow();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
        return RuntimeQueryResponseEnvelope.Success(new { focused = true });
    }

    private static RuntimeQueryResponseEnvelope Page(
        IRuntimeQueryNavigation navigation, IReadOnlyDictionary<string, string>? args) =>
        RuntimeQueryCommandDecisions.Page(() => navigation.Pages, () => navigation.CurrentPage,
            name => (RuntimeQueryCommandDecision)navigation.SwitchPage(name), args);

    private static RuntimeQueryResponseEnvelope Exit(
        RuntimeQueryGenericCommandOptions options, IReadOnlyDictionary<string, string>? args)
    {
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () => (RuntimeQueryCommandDecision)options.DecideExit(),
            options.DecideExitRequest is { } decideExitRequest
                ? confirmed => (RuntimeQueryCommandDecision)decideExitRequest(new RuntimeQueryExitRequest(confirmed))
                : null,
            args);
        if (shouldClose)
        {
            Dispatcher.UIThread.Post(options.Close, DispatcherPriority.Background);
        }

        return response;
    }

    private static RuntimeQueryResponseEnvelope NoMainWindow() => RuntimeQueryResponseEnvelope.Failure(
        RuntimeQueryGenericFailureCodes.NoMainWindow, "The main window is not available.");
}
