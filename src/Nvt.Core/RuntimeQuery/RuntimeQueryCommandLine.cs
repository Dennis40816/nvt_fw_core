// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text.Json;

namespace Nvt.Core.RuntimeQuery;

/// <summary>Parses a query command, sends one request and writes its JSON response.</summary>
public static class RuntimeQueryCommandLine
{
    /// <summary>Handles arguments whose first token is query, ignoring case.</summary>
    /// <param name="args">The raw command-line arguments.</param>
    /// <param name="pipeName">The tool's pipe name.</param>
    /// <param name="protocolVersion">The tool's protocol version.</param>
    /// <param name="supportedCommands">The supported command names in the tool's order.</param>
    /// <param name="error">Maps client failures to the tool's error codes and messages.</param>
    /// <param name="output">The output writer; tools pass Console.Out.</param>
    /// <param name="exitCode">Zero for success or unhandled arguments, one for failure, or two for invalid arguments.</param>
    /// <returns>Whether the first argument was query.</returns>
    public static bool TryHandleQueryCommand(
        string[] args,
        string pipeName,
        string protocolVersion,
        IReadOnlyList<string> supportedCommands,
        Func<RuntimeQueryFailure, string?, RuntimeQueryError> error,
        TextWriter output,
        out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0 || !string.Equals(args[0], "query", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!TryParseCommandLine(args, supportedCommands, out var command, out var commandArgs,
            out var timeoutMs, out var prettyJson, out var parseError))
        {
            return WriteReply(RuntimeQueryResponseEnvelope.Failure(
                    RuntimeQueryFailureCodes.InvalidArguments, parseError ?? "Invalid arguments."),
                output, out exitCode, prettyJson: true, failureExitCode: 2);
        }

        var request = new RuntimeQueryRequest(
            Version: protocolVersion,
            Command: command,
            Args: commandArgs.Count == 0 ? null : commandArgs);
        var reply = RuntimeQueryIpcClient.SendRequest(pipeName, request, timeoutMs, error);
        return WriteReply(reply, output, out exitCode, prettyJson);
    }

    /// <summary>Handles query arguments using the latest running window, or the client-only --pid option.</summary>
    /// <param name="args">The raw command-line arguments.</param>
    /// <param name="baseName">The tool's pipe base name.</param>
    /// <param name="protocolVersion">The tool's protocol version.</param>
    /// <param name="supportedCommands">The supported command names in the tool's order.</param>
    /// <param name="error">Maps client failures to the tool's error codes and messages.</param>
    /// <param name="output">The output writer; tools pass Console.Out.</param>
    /// <param name="exitCode">Zero for success or unhandled arguments, one for failure, or two for invalid arguments.</param>
    /// <returns>Whether the first argument was query.</returns>
    public static bool TryHandlePerWindowQueryCommand(
        string[] args,
        string baseName,
        string protocolVersion,
        IReadOnlyList<string> supportedCommands,
        Func<RuntimeQueryFailure, string?, RuntimeQueryError> error,
        TextWriter output,
        out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0 || !string.Equals(args[0], "query", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!TryParseCommandLineCore(args, supportedCommands, perWindow: true, out var command, out var commandArgs,
            out var timeoutMs, out var prettyJson, out var processId, out var parseError))
        {
            return WriteReply(RuntimeQueryResponseEnvelope.Failure(
                    RuntimeQueryFailureCodes.InvalidArguments, parseError ?? "Invalid arguments."),
                output, out exitCode, prettyJson: true, failureExitCode: 2);
        }

        var candidates = RuntimeQueryWindowPipes.DiscoverCandidates(baseName);
        var selected = RuntimeQueryWindowPipes.SelectProcessId(candidates.Select(candidate => (candidate.ProcessId, candidate.StartTime)), processId);
        var request = new RuntimeQueryRequest(
            Version: protocolVersion,
            Command: command,
            Args: commandArgs.Count == 0 ? null : commandArgs);
        var reply = selected is null
            ? new RuntimeQueryResponseEnvelope(Ok: false, Data: null, Error: error(RuntimeQueryFailure.ServerNotFound, null))
            : RuntimeQueryIpcClient.SendRequest(candidates.First(candidate => candidate.ProcessId == selected.Value).PipeName, request, timeoutMs, error);
        return WriteReply(reply, output, out exitCode, prettyJson);
    }

    private static bool WriteReply(RuntimeQueryResponseEnvelope reply, TextWriter output, out int exitCode,
        bool prettyJson, int failureExitCode = 1)
    {
        var options = prettyJson ? RuntimeQueryProtocol.PrettyJsonOptions : RuntimeQueryProtocol.CompactJsonOptions;
        output.WriteLine(JsonSerializer.Serialize(reply, options));
        exitCode = reply.Ok ? 0 : failureExitCode;
        return true;
    }

    private static bool TryParseCommandLine(
        string[] args,
        IReadOnlyList<string> supportedCommands,
        out string command,
        out Dictionary<string, string> commandArgs,
        out int timeoutMs,
        out bool prettyJson,
        out string? error)
    {
        return TryParseCommandLineCore(args, supportedCommands, perWindow: false, out command, out commandArgs,
            out timeoutMs, out prettyJson, out _, out error);
    }

    private static bool TryParseCommandLineCore(
        string[] args,
        IReadOnlyList<string> supportedCommands,
        bool perWindow,
        out string command,
        out Dictionary<string, string> commandArgs,
        out int timeoutMs,
        out bool prettyJson,
        out int? processId,
        out string? error)
    {
        command = string.Empty;
        commandArgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        timeoutMs = 1500;
        prettyJson = true;
        processId = null;
        error = null;

        if (args.Length < 2)
        {
            error = $"Usage: query <{string.Join("|", supportedCommands)}> [--key value]";
            return false;
        }

        command = args[1].Trim().ToLowerInvariant();
        if (!supportedCommands.Contains(command, StringComparer.Ordinal))
        {
            error = $"Unsupported query command '{command}'. Supported: {string.Join(", ", supportedCommands)}.";
            return false;
        }

        for (var i = 2; i < args.Length; i++)
        {
            var token = args[i];
            if (ParseJsonPresentation(token) is { } presentation)
            {
                prettyJson = presentation;
                continue;
            }

            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Unexpected token '{token}'. Options must start with '--'.";
                return false;
            }

            var option = ReadOptionValue(args, ref i);
            error = ApplyOption(option, perWindow, commandArgs, ref timeoutMs, ref processId);
            if (error is not null)
            {
                return false;
            }
        }

        return true;
    }

    private static bool? ParseJsonPresentation(string token)
    {
        if (string.Equals(token, "--json-compact", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(token, "--json-pretty", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return null;
    }

    private static (string Key, string Value) ReadOptionValue(string[] args, ref int index)
    {
        var token = args[index];
        var equalIndex = token.IndexOf('=', StringComparison.Ordinal);
        if (equalIndex > 2)
        {
            return (token.Substring(2, equalIndex - 2), token[(equalIndex + 1)..]);
        }

        var key = token[2..];
        var value = index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal)
            ? args[++index]
            : "true";
        return (key, value);
    }

    private static string? ApplyOption(
        (string Key, string Value) option,
        bool perWindow,
        Dictionary<string, string> commandArgs,
        ref int timeoutMs,
        ref int? processId)
    {
        var (key, value) = option;
        if (perWindow && string.Equals(key, "pid", StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedProcessId) || parsedProcessId <= 0)
            {
                return "--pid must be a positive process ID.";
            }

            processId = parsedProcessId;
            return null;
        }

        if (string.Equals(key, "timeout-ms", StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTimeout) ||
                parsedTimeout <= 0 || parsedTimeout > 120000)
            {
                return "--timeout-ms must be in [1, 120000].";
            }

            timeoutMs = parsedTimeout;
            return null;
        }

        commandArgs[key] = value;
        return null;
    }
}
