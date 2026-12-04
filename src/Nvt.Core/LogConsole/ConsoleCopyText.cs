// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;

namespace Nvt.Core.LogConsole;

// One bounded builder for all clipboard paths; it never materializes a complete large message.
internal static class ConsoleCopyText
{
    internal const int MaximumCharacters = 65_536;
    internal static string Source(ConsoleRow row) => Complete(row.SourceId[..Math.Min(row.SourceId.Length, MaximumCharacters)]);
    internal static string Message(ConsoleRow row)
    {
        var text = new StringBuilder();
        AppendContent(text, row.TextContent);
        return Complete(text.ToString());
    }
    internal static string Rows(IEnumerable<ConsoleRow> rows, ConsoleExportOptions options)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            if (text.Length == MaximumCharacters) break;
            if (text.Length != 0) Append(text, "\n");
            foreach (var part in ConsoleExportFormatter.Prefix(row, options)) Append(text, part);
            AppendContent(text, row.TextContent);
            Append(text, ConsoleExportFormatter.Suffix(row));
        }
        return Complete(text.ToString());
    }
    private static string Complete(string text)
        => text.Length == MaximumCharacters && char.IsHighSurrogate(text[^1]) ? text[..^1] : text;
    private static void Append(StringBuilder text, string value)
        => text.Append(value.AsSpan(0, Math.Min(value.Length, MaximumCharacters - text.Length)));
    private static void AppendContent(StringBuilder text, ILogTextContent content)
    {
        Span<char> chunk = stackalloc char[1024];
        for (var offset = 0; offset < content.Length && text.Length < MaximumCharacters;)
        {
            var length = Math.Min(chunk.Length, Math.Min(content.Length - offset, MaximumCharacters - text.Length));
            content.Read(offset, chunk[..length]);
            text.Append(chunk[..length]);
            offset += length;
        }
    }
}
