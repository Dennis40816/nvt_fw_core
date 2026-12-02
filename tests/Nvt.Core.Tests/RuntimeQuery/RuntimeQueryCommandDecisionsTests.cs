// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Nvt.Core.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Tests.RuntimeQuery;

/// <summary>Characterizes generic command decisions independently of the UI adapter.</summary>
public sealed partial class RuntimeQueryCommandDecisionsTests
{
    /// <summary>A missing name lists a snapshot before reading the current page.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PageListsSnapshotInProviderOrder(bool hasOtherArgument)
    {
        var events = new List<string>();
        var pages = new List<string> { "zeta", "alpha" };
        var response = RuntimeQueryCommandDecisions.Page(
            () =>
            {
                events.Add("pages");
                return pages;
            },
            () =>
            {
                events.Add("current");
                return "zeta";
            },
            _ => throw new InvalidOperationException("Listing must not switch."),
            hasOtherArgument ? Args("ignored", "unchanged") : null);
        pages.Add("later");

        AssertSuccess(response, """{"pages":["zeta","alpha"],"currentPage":"zeta"}""");
        Assert.Equal(new[] { "pages", "current" }, events);
    }

    /// <summary>Accepted switches read the tool's resulting page, including a current-page request.</summary>
    [Theory]
    [InlineData("alpha")]
    [InlineData("zeta")]
    [InlineData("true")]
    public void PageAcceptedReadsCurrentPageAfterOneSwitch(string name)
    {
        var events = new List<string>();
        var response = RuntimeQueryCommandDecisions.Page(
            () =>
            {
                events.Add("pages");
                return new[] { "zeta", "alpha", "true" };
            },
            () =>
            {
                events.Add("current");
                return "tool-current";
            },
            requested =>
            {
                events.Add(requested);
                return RuntimeQueryCommandDecision.Accepted;
            }, Args("name", name));

        AssertSuccess(response, """{"currentPage":"tool-current"}""");
        Assert.Equal(new[] { "pages", name, "current" }, events);
    }

    /// <summary>Rejected decisions do not read the current page.</summary>
    [Theory]
    [InlineData(RuntimeQueryCommandDecision.NeedsConfirmation, "USER_CONFIRMATION_REQUIRED", "Page switching requires confirmation.")]
    [InlineData(RuntimeQueryCommandDecision.Rejected, "PAGE_REJECTED", "The page switch was rejected.")]
    public void PageReturnsToolFailure(RuntimeQueryCommandDecision decision, string code, string message)
    {
        var events = new List<string>();
        var response = RuntimeQueryCommandDecisions.Page(
            () =>
            {
                events.Add("pages");
                return new[] { "zeta", "alpha" };
            },
            () => throw new InvalidOperationException("A failed switch must not read the current page."),
            name =>
            {
                events.Add(name);
                return decision;
            }, Args("name", "alpha"));

        AssertFailure(response, code, message);
        Assert.Equal(new[] { "pages", "alpha" }, events);
    }

    /// <summary>Null and blank names fail before any navigation provider runs.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void PageRejectsBlankNameBeforeProviders(string? name)
    {
        var response = RuntimeQueryCommandDecisions.Page(
            () => throw new InvalidOperationException("Blank names must not read pages."),
            () => throw new InvalidOperationException("Blank names must not read the current page."),
            _ => throw new InvalidOperationException("Blank names must not switch."), Args("name", name!));

        AssertFailure(response, "INVALID_ARGUMENTS", "Argument '--name' requires a page name.");
    }

    /// <summary>Unknown names keep ordinal comparison, whitespace, and both page-provider reads.</summary>
    [Theory]
    [InlineData("Alpha")]
    [InlineData("settings")]
    [InlineData(" alpha ")]
    [InlineData("true")]
    public void PageRejectsUnknownNameWithFreshPageList(string name)
    {
        var reads = 0;
        var response = RuntimeQueryCommandDecisions.Page(
            () => ++reads == 1 ? new[] { "zeta", "alpha" } : new[] { "second", "list" },
            () => throw new InvalidOperationException("Unknown names must not read the current page."),
            _ => throw new InvalidOperationException("Unknown names must not switch."), Args("name", name));

        AssertFailure(response, "UNKNOWN_PAGE", $"Unknown page '{name}'. Valid pages: second, list.");
        Assert.Equal(2, reads);
    }

    /// <summary>Argument keys retain the supplied dictionary's comparer.</summary>
    [Theory]
    [InlineData(false, """{"pages":["alpha"],"currentPage":"alpha"}""")]
    [InlineData(true, """{"currentPage":"alpha"}""")]
    public void PageUsesArgumentDictionaryComparer(bool ignoreCase, string expectedData)
    {
        var args = new Dictionary<string, string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
        {
            ["NAME"] = "alpha"
        };
        var switches = 0;
        var response = RuntimeQueryCommandDecisions.Page(() => new[] { "alpha" }, () => "alpha",
            _ =>
            {
                switches++;
                return RuntimeQueryCommandDecision.Accepted;
            }, args);

        AssertSuccess(response, expectedData);
        Assert.Equal(ignoreCase ? 1 : 0, switches);
    }

    private static Dictionary<string, string> Args(string key, string value) => new(StringComparer.Ordinal) { [key] = value };

    private static void AssertSuccess(RuntimeQueryResponseEnvelope response, string data)
    {
        Assert.Equal($"{{\"ok\":true,\"data\":{data},\"error\":null}}",
            JsonSerializer.Serialize(response, RuntimeQueryProtocol.CompactJsonOptions));
    }

    private static void AssertFailure(RuntimeQueryResponseEnvelope response, string code, string message) =>
        Assert.Equal(RuntimeQueryResponseEnvelope.Failure(code, message), response);
}
