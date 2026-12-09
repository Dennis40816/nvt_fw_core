// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Tests.RuntimeQuery;

/// <summary>Checks startup validators that return a successful response.</summary>
public sealed class RuntimeQueryStartupValidationTests
{
    /// <summary>A successful validator response adds no issue and does not invoke the handler.</summary>
    [Fact]
    public void SuccessfulValidatorResponseAddsNoIssue()
    {
        var validations = 0;
        var command = new RuntimeQueryCommand("probe", RuntimeQueryCommandRisk.ReadOnly,
            (_, _, _) => throw new InvalidOperationException("The handler must not run."),
            RuntimeQueryStartupPhase.AfterStartup, StartupValidator: args =>
            {
                validations++;
                Assert.Null(args);
                return RuntimeQueryResponseEnvelope.Success(null);
            });
        var router = new RuntimeQueryCommandRouter([command], requireConfirmation: false);

        var parsed = router.ParseStartupArguments(["--probe"]);

        Assert.Same(command, Assert.Single(parsed.Calls).Command);
        Assert.Empty(parsed.RemainingArguments);
        Assert.Empty(parsed.Issues);
        Assert.Equal(1, validations);
    }
}
