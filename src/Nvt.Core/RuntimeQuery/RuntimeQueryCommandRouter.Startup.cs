// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.RuntimeQuery;

public sealed partial class RuntimeQueryCommandRouter
{
    /// <summary>Takes only registered startup options and the enabled guard's confirmation flag. Runs no handlers.</summary>
    public RuntimeQueryStartupParseResult ParseStartupArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (_commands is null || !_commands.Values.Any(command => command.StartupPhase != RuntimeQueryStartupPhase.None))
        {
            return new(Array.Empty<RuntimeQueryStartupCall>(), Array.AsReadOnly(arguments.ToArray()),
                Array.Empty<RuntimeQueryStartupIssue>());
        }
        var pending = new List<(RuntimeQueryStartupCall Call, bool GrammarValid)>();
        var remaining = new List<string>();
        var issues = new List<RuntimeQueryStartupIssue>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var confirmed = false;
        for (var index = 0; index < arguments.Count; index++)
        {
            var token = arguments[index];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                remaining.Add(token);
                continue;
            }

            var separator = token.IndexOf('=', StringComparison.Ordinal);
            var name = separator < 0 ? token[2..] : token[2..separator];
            var option = $"--{name}";
            var isConfirmation = _requireConfirmation && string.Equals(name, "confirm", StringComparison.Ordinal);
            RuntimeQueryCommand? command = null;
            if (!isConfirmation && (_commands is null || !_commands.TryGetValue(name, out command) ||
                command.StartupPhase == RuntimeQueryStartupPhase.None))
            {
                remaining.Add(token);
                continue;
            }

            var grammarValid = seen.Add(name);
            if (!grammarValid)
            {
                issues.Add(new(option, $"{option} is given more than once."));
            }

            var parsed = ParseStartupValue((token, separator, option, isConfirmation, command),
                arguments, ref index, grammarValid, issues);
            confirmed |= parsed.Confirmed;

            if (!isConfirmation)
            {
                pending.Add((new(command!, parsed.Args), parsed.GrammarValid));
            }
        }

        var calls = ValidateStartupCalls(pending, confirmed, issues);

        return new(calls.AsReadOnly(), remaining.AsReadOnly(), issues.AsReadOnly());
    }

    private static (IReadOnlyDictionary<string, string>? Args, bool GrammarValid, bool Confirmed) ParseStartupValue(
        (string Token, int Separator, string Option, bool IsConfirmation, RuntimeQueryCommand? Command) description,
        IReadOnlyList<string> arguments, ref int index, bool grammarValid, List<RuntimeQueryStartupIssue> issues)
    {
        var confirmed = false;
        IReadOnlyDictionary<string, string>? args = null;
        if (description.IsConfirmation || description.Command!.StartupValueKey is null)
        {
            if (description.Separator >= 0)
            {
                grammarValid = false;
                issues.Add(new(description.Option, $"{description.Option} does not take a value."));
            }
            else if (description.IsConfirmation)
            {
                confirmed = true;
            }
        }
        else
        {
            string? value = null;
            if (description.Separator >= 0)
            {
                value = description.Token[(description.Separator + 1)..];
            }
            else if (index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                value = arguments[++index];
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                grammarValid = false;
                issues.Add(new(description.Option, $"{description.Option} requires a value."));
            }
            else
            {
                args = new Dictionary<string, string>(StringComparer.Ordinal) { [description.Command.StartupValueKey] = value };
            }
        }

        return (args, grammarValid, confirmed);
    }

    private List<RuntimeQueryStartupCall> ValidateStartupCalls(
        List<(RuntimeQueryStartupCall Call, bool GrammarValid)> pending, bool confirmed, List<RuntimeQueryStartupIssue> issues)
    {
        var calls = new List<RuntimeQueryStartupCall>();
        foreach (var (call, grammarValid) in pending)
        {
            calls.Add(call with { Confirmed = confirmed });
            var option = $"--{call.Command.Name}";
            if (_requireConfirmation && call.Command.Risk == RuntimeQueryCommandRisk.WritesData && !confirmed)
            {
                issues.Add(new(option, $"{option} writes files or changes data. Add --confirm to use it."));
            }

            if (grammarValid && call.Command.StartupValidator?.Invoke(call.Args) is { Ok: false } failure)
            {
                issues.Add(new(option, failure.Error!.Message));
            }
        }

        return calls;
    }

    /// <summary>Runs one startup phase in command-line order and stops after the first failed response.</summary>
    /// <remarks>
    /// The tool checks parse issues and cross-option rules before calling this method.
    /// BeforeFirstFrame also runs BeforeFirstFrameAndRuntime commands. Both phase values select the same pass.
    /// </remarks>
    public async Task<IReadOnlyList<RuntimeQueryStartupCallResult>> ExecuteStartupPhaseAsync(
        IReadOnlyList<RuntimeQueryStartupCall> calls, RuntimeQueryStartupPhase phase, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(calls);
        cancellationToken.ThrowIfCancellationRequested();
        var results = new List<RuntimeQueryStartupCallResult>();
        foreach (var call in calls)
        {
            if (GetStartupPass(call.Phase) != GetStartupPass(phase) || phase == RuntimeQueryStartupPhase.None)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var response = await RouteCoreAsync(call.Command.Name, call.Args, isStartup: true,
                startupConfirmed: call.Confirmed, cancellationToken);
            results.Add(new(call, response));
            if (!response.Ok)
            {
                break;
            }
        }

        return results.AsReadOnly();
    }

    private static RuntimeQueryStartupPhase GetStartupPass(RuntimeQueryStartupPhase phase) =>
        phase == RuntimeQueryStartupPhase.BeforeFirstFrameAndRuntime ? RuntimeQueryStartupPhase.BeforeFirstFrame : phase;
}
