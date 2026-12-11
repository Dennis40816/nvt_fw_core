// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.RuntimeQuery;

/// <summary>Decides generic page and exit replies without UI dependencies.</summary>
public static class RuntimeQueryCommandDecisions
{
    /// <summary>Lists pages or requests a switch using an untrimmed, ordinal page name.</summary>
    /// <param name="getPages">Reads tool-owned names in their original order when needed.</param>
    /// <param name="getCurrentPage">Reads the current page after listing or an accepted switch.</param>
    /// <param name="switchPage">Requests one switch to a known name.</param>
    /// <param name="args">Original arguments; a missing name lists pages.</param>
    /// <remarks>Provider exceptions escape unchanged. Unknown decisions throw InvalidOperationException.</remarks>
    public static RuntimeQueryResponseEnvelope Page(
        Func<IReadOnlyList<string>> getPages, Func<string> getCurrentPage,
        Func<string, RuntimeQueryCommandDecision> switchPage, IReadOnlyDictionary<string, string>? args)
    {
        ArgumentNullException.ThrowIfNull(getPages);
        ArgumentNullException.ThrowIfNull(getCurrentPage);
        ArgumentNullException.ThrowIfNull(switchPage);
        if (args is null || !args.TryGetValue("name", out var name))
        {
            return RuntimeQueryResponseEnvelope.Success(new { pages = getPages().ToArray(), currentPage = getCurrentPage() });
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return RuntimeQueryResponseEnvelope.Failure(RuntimeQueryFailureCodes.InvalidArguments,
                "Argument '--name' requires a page name.");
        }

        if (!getPages().Contains(name, StringComparer.Ordinal))
        {
            return RuntimeQueryResponseEnvelope.Failure(RuntimeQueryFailureCodes.UnknownPage,
                $"Unknown page '{name}'. Valid pages: {string.Join(", ", getPages())}.");
        }

        return switchPage(name) switch
        {
            RuntimeQueryCommandDecision.Accepted => RuntimeQueryResponseEnvelope.Success(new { currentPage = getCurrentPage() }),
            RuntimeQueryCommandDecision.NeedsConfirmation => RuntimeQueryResponseEnvelope.Failure(
                RuntimeQueryFailureCodes.UserConfirmationRequired, "Page switching requires confirmation."),
            RuntimeQueryCommandDecision.Rejected => RuntimeQueryResponseEnvelope.Failure(
                RuntimeQueryFailureCodes.PageRejected, "The page switch was rejected."),
            _ => throw new InvalidOperationException("The tool returned an unknown page result.")
        };
    }

    /// <summary>Selects the exit delegate and returns its reply and whether the adapter should schedule closing.</summary>
    /// <param name="decideExit">Legacy decision; ignores all arguments when the request delegate is absent.</param>
    /// <param name="decideExitRequest">Optional replacement receiving parsed confirmation.</param>
    /// <param name="args">Original arguments; only the request path parses confirm.</param>
    /// <remarks>Delegate exceptions escape unchanged. Unknown decisions throw InvalidOperationException.</remarks>
    public static (RuntimeQueryResponseEnvelope Response, bool ShouldClose) Exit(
        Func<RuntimeQueryCommandDecision> decideExit, Func<bool, RuntimeQueryCommandDecision>? decideExitRequest,
        IReadOnlyDictionary<string, string>? args)
    {
        ArgumentNullException.ThrowIfNull(decideExit);
        RuntimeQueryCommandDecision result;
        if (decideExitRequest is not null)
        {
            _ = RuntimeQueryArgumentParser.TryGetBoolArg(args, "confirm", out var confirmed, out var error);
            if (error is not null)
            {
                return (error, false);
            }

            result = decideExitRequest(confirmed);
        }
        else
        {
            result = decideExit();
        }

        return result switch
        {
            RuntimeQueryCommandDecision.Accepted => (RuntimeQueryResponseEnvelope.Success(new { closing = true }), true),
            RuntimeQueryCommandDecision.NeedsConfirmation => (RuntimeQueryResponseEnvelope.Failure(
                RuntimeQueryFailureCodes.UserConfirmationRequired, "Exit requires confirmation."), false),
            RuntimeQueryCommandDecision.Rejected => (RuntimeQueryResponseEnvelope.Failure(
                RuntimeQueryFailureCodes.ExitRejected, "Exit was rejected."), false),
            _ => throw new InvalidOperationException("The tool returned an unknown exit result.")
        };
    }
}
