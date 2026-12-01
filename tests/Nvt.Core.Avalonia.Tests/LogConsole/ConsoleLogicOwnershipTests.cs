// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.RegularExpressions;
using Nvt.Core.LogConsole;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleLogicOwnershipTests
{
    [Fact]
    public void ConsoleMechanismsStayInternalAndOwnedByCore()
    {
        Type[] mechanisms = [typeof(ConsoleRowSelection), typeof(ConsoleCopyText), typeof(ConsoleLevelSummary), typeof(ConsoleSelectionAction)];
        Assert.All(mechanisms, type =>
        {
            Assert.Same(typeof(ConsoleRow).Assembly, type.Assembly);
            Assert.True(type.IsNotPublic, type.FullName);
        });
    }

    [Fact]
    public async Task FilesWithoutAvaloniaReferencesMayOnlyDecrease()
    {
        DirectoryInfo root = RepositoryFiles.FindRootContaining("Nvt.Core.sln");
        var source = Path.Combine(root.FullName, "src", "Nvt.Core.Avalonia");
        var withoutReferences = new List<string>();
        foreach (var path in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, path);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")) continue;
            var lines = await TestFiles.ReadLinesAsync(path, TestContext.Current.CancellationToken);
            var code = string.Join("\n", lines.Where(line => !line.StartsWith("namespace ", StringComparison.Ordinal)));
            // Ignore this package's own namespace; count external Avalonia names, including qualified references.
            if (!Regex.IsMatch(code, @"(?<!Nvt\.Core\.)\bAvalonia\b", RegexOptions.CultureInvariant))
                withoutReferences.Add(relative);
        }
        Assert.True(withoutReferences.Count <= 26,
            $"Expected at most 26 files without Avalonia references; found {withoutReferences.Count}: {string.Join(", ", withoutReferences)}");
    }
}
