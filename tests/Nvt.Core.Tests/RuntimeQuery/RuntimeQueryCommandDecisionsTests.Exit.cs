// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Tests.RuntimeQuery;

public sealed partial class RuntimeQueryCommandDecisionsTests
{
    /// <summary>Request confirmation uses the existing parser and replaces the legacy delegate.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" \t ", false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("on", true)]
    [InlineData("off", false)]
    [InlineData("yes", true)]
    [InlineData("no", false)]
    [InlineData(" TrUe ", true)]
    public void ExitRequestParsesConfirmationOnce(string? confirm, bool expected)
    {
        var requests = new List<bool>();
        var args = Args("confirm", confirm!);
        args.Add("ignored", "unchanged");
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () => throw new InvalidOperationException("The request replaces the legacy delegate."),
            confirmed =>
            {
                requests.Add(confirmed);
                return RuntimeQueryCommandDecision.Accepted;
            }, args);

        AssertSuccess(response, """{"closing":true}""");
        Assert.True(shouldClose);
        Assert.Equal(expected, Assert.Single(requests));
        Assert.Equal(confirm, args["confirm"]);
        Assert.Equal("unchanged", args["ignored"]);
    }

    /// <summary>Missing confirmation still calls the request delegate with false.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExitRequestWithoutConfirmationReceivesFalse(bool hasOtherArgument)
    {
        var requests = new List<bool>();
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () => throw new InvalidOperationException("The request replaces the legacy delegate."),
            confirmed =>
            {
                requests.Add(confirmed);
                return RuntimeQueryCommandDecision.NeedsConfirmation;
            }, hasOtherArgument ? Args("ignored", "unchanged") : null);

        AssertFailure(response, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.");
        Assert.False(shouldClose);
        Assert.False(Assert.Single(requests));
    }

    /// <summary>Invalid confirmation fails without calling either delegate.</summary>
    [Theory]
    [InlineData("invalid")]
    [InlineData("--confirm")]
    public void ExitRequestRejectsInvalidConfirmation(string confirm)
    {
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () => throw new InvalidOperationException("Invalid confirmation must not call legacy exit."),
            _ => throw new InvalidOperationException("Invalid confirmation must not call request exit."), Args("confirm", confirm));

        AssertFailure(response, "INVALID_ARGUMENTS", "Argument '--confirm' must be true/false (or 1/0, on/off).");
        Assert.False(shouldClose);
    }

    /// <summary>Both delegate paths map all known decisions to the same envelopes.</summary>
    [Theory]
    [InlineData(false, RuntimeQueryCommandDecision.Accepted, true, null, null)]
    [InlineData(true, RuntimeQueryCommandDecision.Accepted, true, null, null)]
    [InlineData(false, RuntimeQueryCommandDecision.NeedsConfirmation, false, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.")]
    [InlineData(true, RuntimeQueryCommandDecision.NeedsConfirmation, false, "USER_CONFIRMATION_REQUIRED", "Exit requires confirmation.")]
    [InlineData(false, RuntimeQueryCommandDecision.Rejected, false, "EXIT_REJECTED", "Exit was rejected.")]
    [InlineData(true, RuntimeQueryCommandDecision.Rejected, false, "EXIT_REJECTED", "Exit was rejected.")]
    public void ExitMapsToolDecision(bool useRequest, RuntimeQueryCommandDecision decision, bool expectedClose, string? code, string? message)
    {
        var calls = new List<string>();
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () =>
            {
                calls.Add("legacy");
                return decision;
            },
            useRequest ? confirmed =>
            {
                calls.Add("request");
                Assert.True(confirmed);
                return decision;
            }
        : null,
            Args("confirm", "true"));

        Assert.Equal(expectedClose, shouldClose);
        Assert.Equal(useRequest ? "request" : "legacy", Assert.Single(calls));
        Assert.Equal(code, response.Error?.Code);
        Assert.Equal(message, response.Error?.Message);
        Assert.Equal(expectedClose, response.Ok);
        Assert.Equal(expectedClose ? "{\"closing\":true}" : "null",
            System.Text.Json.JsonSerializer.Serialize(response.Data, RuntimeQueryProtocol.CompactJsonOptions));
    }

    /// <summary>Legacy exit never validates confirmation, including invalid supplied values.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("invalid")]
    public void ExitLegacyIgnoresConfirmation(string? confirm)
    {
        var calls = 0;
        var (response, shouldClose) = RuntimeQueryCommandDecisions.Exit(
            () =>
            {
                calls++;
                return RuntimeQueryCommandDecision.Accepted;
            }, null,
            confirm is null ? null : Args("confirm", confirm));

        AssertSuccess(response, """{"closing":true}""");
        Assert.True(shouldClose);
        Assert.Equal(1, calls);
    }
}
