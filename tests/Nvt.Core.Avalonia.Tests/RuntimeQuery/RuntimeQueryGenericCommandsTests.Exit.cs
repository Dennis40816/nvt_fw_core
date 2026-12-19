// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.RuntimeQuery;
using Nvt.Core.RuntimeQuery;
using Nvt.Core.Avalonia.Threading;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.RuntimeQuery;

public sealed partial class RuntimeQueryGenericCommandsTests
{
    private static readonly string _emptyCommandLineReply =
        "{\n  \"ok\": true,\n  \"data\": null,\n  \"error\": null\n}\n".Replace("\n", Environment.NewLine, StringComparison.Ordinal);

    /// <summary>Exit passes the same confirmation and returns the same response with either router setting.</summary>
    [AvaloniaTheory]
    [InlineData(null, false, true)]
    [InlineData(null, false, false)]
    [InlineData("--confirm", true, true)]
    [InlineData("--confirm", true, false)]
    [InlineData("true", true, true)]
    [InlineData("true", true, false)]
    [InlineData("false", false, true)]
    [InlineData("false", false, false)]
    [InlineData("1", true, true)]
    [InlineData("1", true, false)]
    [InlineData("0", false, true)]
    [InlineData("0", false, false)]
    [InlineData("on", true, true)]
    [InlineData("on", true, false)]
    [InlineData("off", false, true)]
    [InlineData("off", false, false)]
    [InlineData("yes", true, true)]
    [InlineData("yes", true, false)]
    [InlineData("no", false, true)]
    [InlineData("no", false, false)]
    [InlineData(" TrUe ", true, true)]
    [InlineData(" TrUe ", true, false)]
    [InlineData("", false, true)]
    [InlineData("", false, false)]
    [InlineData(" \t ", false, true)]
    [InlineData(" \t ", false, false)]
    public async Task ExitRequestPreservesConfirmationAcrossRouterSettings(string? confirm, bool confirmed, bool requireConfirmation)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var requests = new List<RuntimeQueryExitRequest>();
        var closes = 0;
        var options = Options() with
        {
            DecideExit = () => throw new InvalidOperationException("The request delegate replaces the legacy delegate."),
            DecideExitRequest = request =>
            {
                Assert.True(dispatcher.CheckAccess());
                requests.Add(request);
                return request.Confirmed ? RuntimeQueryExitResult.Closing : RuntimeQueryExitResult.NeedsConfirmation;
            },
            Close = () => closes++
        };
        var router = new RuntimeQueryCommandRouter(RuntimeQueryGenericCommands.Create(options), requireConfirmation);
        var args = confirm switch
        {
            null => null,
            "--confirm" => await ParseExitConfirmationFlagAsync(router),
            _ => Arg("confirm", confirm)
        };
        args?.Add("ignored", "unchanged");
        var response = await router.RouteAsync("exit", args, TestContext.Current.CancellationToken);

        Assert.Equal(new RuntimeQueryExitRequest(confirmed), Assert.Single(requests));
        AssertExitDecision(response, confirmed ? null : "USER_CONFIRMATION_REQUIRED",
            confirmed ? null : "Exit requires confirmation.");
        Assert.Equal(0, closes);
        dispatcher.RunJobs();
        Assert.Equal(confirmed ? 1 : 0, closes);
    }

    /// <summary>Invalid confirmation returns the router's parser error without deciding or scheduling a close.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExitRequestRejectsInvalidConfirmationBeforeCallingDelegate(bool requireConfirmation)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var closes = 0;
        var options = Options() with
        {
            DecideExit = () => throw new InvalidOperationException("An invalid request must not call the legacy delegate."),
            DecideExitRequest = _ => throw new InvalidOperationException("An invalid request must not call the request delegate."),
            Close = () => closes++
        };
        var args = Arg("confirm", "invalid");
        var router = new RuntimeQueryCommandRouter(RuntimeQueryGenericCommands.Create(options), requireConfirmation);
        var guardedWriter = new RuntimeQueryCommandRouter(
            [new("probe", RuntimeQueryCommandRisk.WritesData, (_, _, _) => throw new InvalidOperationException("The guard must reject invalid confirmation."))],
            requireConfirmation: true);
        var response = await router.RouteAsync("exit", args, TestContext.Current.CancellationToken);

        AssertFailure(response, "INVALID_ARGUMENTS", "Argument '--confirm' must be true/false (or 1/0, on/off).");
        Assert.Equal(await guardedWriter.RouteAsync("probe", args, TestContext.Current.CancellationToken), response);
        dispatcher.RunJobs();
        Assert.Equal(0, closes);
    }

    /// <summary>Every request delegate result keeps the existing response and close behavior.</summary>
    [AvaloniaTheory]
    [InlineData(RuntimeQueryExitResult.Closing, null, null)]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.")]
    public async Task ExitRequestReturnsToolDecision(RuntimeQueryExitResult result, string? code, string? message)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        foreach (var requireConfirmation in new[] { true, false })
        {
            var decisions = 0;
            var closes = 0;
            var options = Options() with
            {
                DecideExitRequest = request =>
                {
                    Assert.True(request.Confirmed);
                    decisions++;
                    return result;
                },
                Close = () => closes++
            };
            var router = new RuntimeQueryCommandRouter(RuntimeQueryGenericCommands.Create(options), requireConfirmation);
            var response = await router.RouteAsync("exit", Arg("confirm", "true"), TestContext.Current.CancellationToken);

            AssertExitDecision(response, code, message);
            Assert.Equal(1, decisions);
            Assert.Equal(0, closes);
            dispatcher.RunJobs();
            Assert.Equal(result == RuntimeQueryExitResult.Closing ? 1 : 0, closes);
        }
    }

    /// <summary>The legacy delegate ignores missing, valid, false and invalid confirmation with either router setting.</summary>
    [AvaloniaTheory]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, true, null)]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, true, "--confirm")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, true, "true")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, true, "false")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, true, "invalid")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, false, null)]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, false, "--confirm")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, false, "true")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, false, "false")]
    [InlineData(RuntimeQueryExitResult.Closing, null, null, false, "invalid")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", true, null)]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", true, "--confirm")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", true, "true")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", true, "false")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", true, "invalid")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", false, null)]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", false, "--confirm")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", false, "true")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", false, "false")]
    [InlineData(RuntimeQueryExitResult.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.", false, "invalid")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", true, null)]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", true, "--confirm")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", true, "true")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", true, "false")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", true, "invalid")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", false, null)]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", false, "--confirm")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", false, "true")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", false, "false")]
    [InlineData(RuntimeQueryExitResult.Rejected, "EXIT_REJECTED", "Exit was rejected.", false, "invalid")]
    public async Task ExitLegacyDecisionIgnoresConfirmationArguments(RuntimeQueryExitResult result, string? code, string? message, bool requireConfirmation, string? confirm)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var decisions = 0;
        var closes = 0;
        var options = Options() with
        {
            DecideExit = () => { decisions++; return result; },
            Close = () => closes++
        };
        Assert.Null(options.DecideExitRequest);
        var router = new RuntimeQueryCommandRouter(RuntimeQueryGenericCommands.Create(options), requireConfirmation);
        var args = confirm switch
        {
            null => null,
            "--confirm" => await ParseExitConfirmationFlagAsync(router),
            _ => Arg("confirm", confirm)
        };
        var response = await router.RouteAsync("exit", args, TestContext.Current.CancellationToken);

        AssertExitDecision(response, code, message);
        Assert.Equal(1, decisions);
        Assert.Equal(0, closes);
        dispatcher.RunJobs();
        Assert.Equal(result == RuntimeQueryExitResult.Closing ? 1 : 0, closes);
    }

    /// <summary>An approved request returns its response before Close runs on the UI thread.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExitRequestReturnsResponseBeforeCloseRuns(bool requireConfirmation)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var events = new List<string>();
        string[] beforeClose = ["decision", "response"];
        var options = Options() with
        {
            DecideExitRequest = request =>
            {
                Assert.True(request.Confirmed);
                events.Add("decision");
                return RuntimeQueryExitResult.Closing;
            },
            Close = () =>
            {
                Assert.True(dispatcher.CheckAccess());
                Assert.Equal(beforeClose, events);
                events.Add("close");
            }
        };
        var router = new RuntimeQueryCommandRouter(RuntimeQueryGenericCommands.Create(options), requireConfirmation);
        var response = await router.RouteAsync("exit", Arg("confirm", "true"), TestContext.Current.CancellationToken);

        AssertSuccess(response, """{"closing":true}""");
        events.Add("response");
        Assert.Equal(beforeClose, events);
        dispatcher.RunJobs();
        string[] afterClose = [.. beforeClose, "close"];
        Assert.Equal(afterClose, events);
    }

    /// <summary>Both exit adapters preserve unknown enum values and schedule no close.</summary>
    [AvaloniaTheory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    public async Task ExitUnknownToolDecisionThrows(bool useRequest, int value)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var calls = new List<string>();
        var closes = 0;
        var options = Options() with
        {
            DecideExit = () =>
            {
                calls.Add("legacy");
                return (RuntimeQueryExitResult)value;
            },
            DecideExitRequest = useRequest ? _ =>
            {
                calls.Add("request");
                return (RuntimeQueryExitResult)value;
            }
            : null,
            Close = () => closes++
        };
        var router = Router(options);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => router.RouteAsync("exit", null, TestContext.Current.CancellationToken));

        Assert.Equal("The tool returned an unknown exit result.", exception.Message);
        Assert.Equal(useRequest ? "request" : "legacy", Assert.Single(calls));
        dispatcher.RunJobs();
        Assert.Equal(0, closes);
    }

    private static void AssertExitDecision(RuntimeQueryResponseEnvelope response, string? code, string? message)
    {
        if (code is null)
        {
            AssertSuccess(response, """{"closing":true}""");
        }
        else
        {
            AssertFailure(response, code, message!);
        }
    }

    private static async Task<Dictionary<string, string>> ParseExitConfirmationFlagAsync(RuntimeQueryCommandRouter router)
    {
        string[] commandLine = ["query", "exit", "--confirm"];
        var (request, handled, exitCode, output) = await RuntimeQueryTestValues.ReadCommandLineRequestAsync(commandLine, router.RegisteredCommands);

        Assert.True(handled);
        Assert.Equal(0, exitCode);
        Assert.Equal(_emptyCommandLineReply, output);
        Assert.Equal(RuntimeQueryTestValues.Version, request.Version);
        Assert.Equal("exit", request.Command);
        Assert.NotNull(request.Args);
        var args = request.Args;
        Assert.Equal(new KeyValuePair<string, string>("confirm", "true"), Assert.Single(args));
        return new Dictionary<string, string>(args);
    }
}
