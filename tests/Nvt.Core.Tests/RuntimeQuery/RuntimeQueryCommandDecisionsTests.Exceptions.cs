// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Tests.RuntimeQuery;

public sealed partial class RuntimeQueryCommandDecisionsTests
{
    /// <summary>Unknown page decisions throw the frozen message after exactly one switch.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void PageUnknownDecisionThrows(int value)
    {
        var calls = 0;
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Page(
            () => new[] { "alpha" },
            () => throw new InvalidOperationException("Unknown decisions must not read the current page."),
            _ =>
            {
                calls++;
                return (RuntimeQueryCommandDecision)value;
            }, Args("name", "alpha")));

        Assert.Equal("The tool returned an unknown page result.", exception.Message);
        Assert.Equal(1, calls);
    }

    /// <summary>Unknown exit decisions throw after calling only the chosen delegate once.</summary>
    [Theory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, int.MaxValue)]
    public void ExitUnknownDecisionThrows(bool useRequest, int value)
    {
        var calls = new List<string>();
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Exit(
            () =>
            {
                calls.Add("legacy");
                return (RuntimeQueryCommandDecision)value;
            },
            useRequest ? _ =>
            {
                calls.Add("request");
                return (RuntimeQueryCommandDecision)value;
            } : null, null));

        Assert.Equal("The tool returned an unknown exit result.", exception.Message);
        Assert.Equal(useRequest ? "request" : "legacy", Assert.Single(calls));
    }

    /// <summary>Page provider exceptions escape as the same instance, stopping later calls.</summary>
    [Fact]
    public void PageListProviderExceptionEscapes()
    {
        var expected = new InvalidOperationException("page provider failed");
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Page(
            () => throw expected,
            () => throw new InvalidOperationException("A failed provider must stop current-page lookup."),
            _ => throw new InvalidOperationException("A failed provider must stop switching."), null));

        Assert.Same(expected, exception);
    }

    /// <summary>The second unknown-page read can throw instead of returning a failure envelope.</summary>
    [Fact]
    public void PageUnknownNameSecondProviderExceptionEscapes()
    {
        var expected = new InvalidOperationException("second page read failed");
        var reads = 0;
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Page(
            () => ++reads == 1 ? new[] { "alpha" } : throw expected,
            () => throw new InvalidOperationException("An unknown name must not read the current page."),
            _ => throw new InvalidOperationException("An unknown name must not switch."), Args("name", "missing")));

        Assert.Same(expected, exception);
        Assert.Equal(2, reads);
    }

    /// <summary>A switch exception escapes before the current-page provider runs.</summary>
    [Fact]
    public void PageSwitchExceptionEscapes()
    {
        var expected = new InvalidOperationException("switch failed");
        var calls = 0;
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Page(
            () => new[] { "alpha" },
            () => throw new InvalidOperationException("A failed switch must stop current-page lookup."),
            _ =>
            {
                calls++;
                throw expected;
            }, Args("name", "alpha")));

        Assert.Same(expected, exception);
        Assert.Equal(1, calls);
    }

    /// <summary>The current-page exception escapes after listing or an accepted switch.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PageCurrentProviderExceptionEscapes(bool switchPage)
    {
        var expected = new InvalidOperationException("current page failed");
        var events = new List<string>();
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Page(
            () =>
            {
                events.Add("pages");
                return new[] { "alpha" };
            },
            () =>
            {
                events.Add("current");
                throw expected;
            },
            _ =>
            {
                events.Add("switch");
                return RuntimeQueryCommandDecision.Accepted;
            },
            switchPage ? Args("name", "alpha") : null));

        Assert.Same(expected, exception);
        Assert.Equal(switchPage ? new[] { "pages", "switch", "current" } : new[] { "pages", "current" }, events);
    }

    /// <summary>Exit delegate exceptions escape unchanged after one call.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExitDelegateExceptionEscapes(bool useRequest)
    {
        var expected = new InvalidOperationException("exit failed");
        var calls = new List<string>();
        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeQueryCommandDecisions.Exit(
            () =>
            {
                calls.Add("legacy");
                throw expected;
            },
            useRequest ? _ =>
            {
                calls.Add("request");
                throw expected;
            } : null, null));

        Assert.Same(expected, exception);
        Assert.Equal(useRequest ? "request" : "legacy", Assert.Single(calls));
    }
}
