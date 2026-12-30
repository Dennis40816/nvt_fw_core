// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Nvt.Core.LogConsole;

public static partial class ConsoleLinkScanner
{
    // UTF-16 target characters, including a location suffix but excluding surrounding quotes.
    private const int MaxTargetLength = 4096;
    // The cursor and result list belong only to this invocation. No app reads run under a lock.
    // Candidate ranges survive read boundaries. Only confirmed targets become strings.
    internal static ImmutableArray<ConsoleLinkSpan> Scan(ILogTextContent content)
    {
        var text = new SegmentedCursor(content);
        var spans = new List<ConsoleLinkSpan>();
        var excluded = new List<(int Start, int Length)>();
        var context = new ScanContext(text, spans, excluded);

        // URLs reserve their ranges before any path candidates are considered.
        ScanUrls(ref context);

        // Oversized quoted targets also exclude their ranges from later passes.
        ScanQuotedPaths(ref context);

        ScanAbsolutePaths(ref context);

        // Relative paths and filename locations fill the remaining eligible ranges.
        ScanRelativePaths(ref context);

        return spans.OrderBy(span => span.Start).ToImmutableArray();
    }

    private static void ScanUrls(ref ScanContext context)
    {
        var text = context.Text;
        for (var start = 0; start < text.Length; start++)
        {
            if (start != 0 && IsUrlWord(text.Before(start))) continue;
            var prefix = text.Matches(start, "https://") ? 8 : text.Matches(start, "http://") ? 7
                : text.Matches(start, "ftp://") ? 6 : 0;
            if (prefix == 0) continue;
            var end = context.TargetEnd(start + prefix);
            if (end == start + prefix) continue;
            if (context.WithinCap(start, end - start))
                context.Add(start, end - start, new LinkTarget(LinkKind.Url, TrimTarget(text.Read(start, end - start))));
            start = end - 1;
        }
    }

    private static void ScanQuotedPaths(ref ScanContext context)
    {
        var text = context.Text;
        for (var start = 0; start < text.Length; start++)
        {
            if (QuoteBoundaryAt(text, start) != QuoteBoundary.Open) continue;
            if (!TryQuotedRange(text, start, out var end, out var hasSeparator)) continue;
            var suffixEnd = context.LocationEnd(end + 1);
            if (end > start + 1 && (hasSeparator || suffixEnd != end + 1 && context.LooksLikeFileName(start + 1, end)))
            {
                // Cap first, then overlap: oversized quotes exclude the whole range even around a URL.
                if (context.WithinCap(start, suffixEnd - start, quoteCharacters: 2) && !context.Overlaps(start, suffixEnd - start))
                {
                    var path = text.Read(start + 1, end - start - 1);
                    var suffix = text.Read(end + 1, suffixEnd - end - 1);
                    context.Add(start, suffixEnd - start, ParsePath(path + suffix, path.Length));
                }
                start = suffixEnd - 1;
            }
        }
    }

    private static void ScanAbsolutePaths(ref ScanContext context)
    {
        var text = context.Text;
        for (var start = 0; start < text.Length; start++)
        {
            var prefix = IsDriveLetter(text.At(start)) && text.At(start + 1) == ':' && IsSeparator(text.At(start + 2)) ? 3
                : text.At(start) == '\\' && text.At(start + 1) == '\\' ? 2 : 0;
            if (prefix == 0 || !IsPathStart(text.ScalarAt(start), text.Before(start), absolutePrefix: true)) continue;
            var end = context.PathEnd(start + prefix);
            if (!context.Overlaps(start, end - start) && context.WithinCap(start, end - start))
            {
                var value = TrimTarget(text.Read(start, end - start));
                context.Add(start, value.Length, ParsePath(value));
            }
            start = end - 1;
        }
    }

    private static void ScanRelativePaths(ref ScanContext context)
    {
        var text = context.Text;
        for (var start = 0; start < text.Length; start++)
        {
            if (!IsPathStart(text.ScalarAt(start), text.Before(start))) continue;
            var nameEnd = start;
            while (nameEnd < text.Length && IsPathName(text.ScalarAt(nameEnd)))
                nameEnd += text.ScalarAt(nameEnd).Utf16SequenceLength;
            var hasSeparator = IsSeparator(text.At(nameEnd));
            var end = hasSeparator ? context.PathEnd(nameEnd) : context.LocationEnd(nameEnd);
            if (!hasSeparator && (end == nameEnd || IsPathName(text.ScalarAt(end)) || !context.LooksLikeFileName(start, nameEnd)))
            {
                start = nameEnd - 1;
                continue;
            }
            if (!context.Overlaps(start, end - start) && context.WithinCap(start, end - start))
            {
                var value = TrimTarget(text.Read(start, end - start));
                context.Add(start, value.Length, ParsePath(value));
            }
            start = end - 1;
        }
    }

    private readonly struct ScanContext(SegmentedCursor text, List<ConsoleLinkSpan> spans,
        List<(int Start, int Length)> excluded)
    {
        internal SegmentedCursor Text => text;

        internal int TargetEnd(int offset)
        {
            while (offset < text.Length && !IsTargetBoundary(text.At(offset))) offset++;
            return offset;
        }
        internal int PathEnd(int offset)
        {
            while (offset < text.Length)
            {
                var value = text.ScalarAt(offset);
                if (!IsPathName(value) && !IsSeparator(text.At(offset))) break;
                offset += value.Utf16SequenceLength;
            }
            return LocationEnd(offset);
        }
        internal int LocationEnd(int offset)
        {
            var first = text.At(offset);
            if (first is not ('(' or ':')) return offset;
            var end = PositiveNumberEnd(offset + 1);
            if (end == offset + 1) return offset;
            if (text.At(end) == (first == '(' ? ',' : ':'))
            {
                var columnEnd = PositiveNumberEnd(end + 1);
                if (columnEnd == end + 1) return first == '(' ? offset : end;
                end = columnEnd;
            }
            if (first == '(') return text.At(end) == ')' ? end + 1 : offset;
            return end;
        }
        internal int PositiveNumberEnd(int offset)
        {
            if (text.At(offset) is < '1' or > '9') return offset;
            var end = offset + 1;
            while (text.At(end) is >= '0' and <= '9') end++;
            return end;
        }
        internal bool LooksLikeFileName(int start, int end)
        {
            for (var offset = start + 1; offset < end - 1; offset++)
                if (text.At(offset) == '.' && Rune.IsLetter(text.ScalarAt(offset + 1))) return true;
            return false;
        }
        internal bool WithinCap(int start, int length, int quoteCharacters = 0)
        {
            if (length - quoteCharacters <= MaxTargetLength) return true;
            excluded.Add((start, length));
            return false;
        }
        internal void Add(int start, int length, LinkTarget target)
        {
            if (target.Kind == LinkKind.Url) length = target.Path.Length;
            if (length == 0 || Overlaps(start, length)) return;
            spans.Add(new ConsoleLinkSpan(start, length, target));
        }
        internal bool Overlaps(int start, int length) => spans.Any(s => start < s.Start + s.Length && s.Start < start + length)
            || excluded.Any(s => start < s.Start + s.Length && s.Start < start + length);
    }

    private static bool IsDriveLetter(char value) => value is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
    private static bool IsUrlWord(Rune value) => !IsCjk(value)
        && (IsPathName(value) && value.Value is not ('-' or '.')
            || Rune.GetUnicodeCategory(value) == UnicodeCategory.ConnectorPunctuation);
    private static bool IsCjk(Rune value) => value.Value is >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF
        or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x2FA1F or >= 0x30000 and <= 0x3347F;
    private static bool IsSeparator(char value) => value is '/' or '\\';
    private static bool IsTargetBoundary(char value) => char.IsWhiteSpace(value) || value is
        '<' or '>' or '"' or '\'' or '，' or '。' or '！' or '？' or '；' or '：' or '、' or '「' or '」'
        or '『' or '』' or '（' or '）' or '【' or '】' or '〈' or '〉' or '《' or '》';

    private sealed class SegmentedCursor(ILogTextContent content)
    {
        // Access is confined to one scan. This fixed buffer never retains a whole candidate.
        private readonly char[] _chunk = new char[1024];
        private int _start = -1;
        internal int Length { get; } = content.Length;

        internal char At(int offset)
        {
            if (offset < 0 || offset >= Length) return '\0';
            var start = offset / _chunk.Length * _chunk.Length;
            if (_start != start)
            {
                content.Read(start, _chunk.AsSpan(0, Math.Min(_chunk.Length, Length - start)));
                _start = start;
            }
            return _chunk[offset - start];
        }

        internal Rune ScalarAt(int offset)
        {
            var first = At(offset);
            if (char.IsHighSurrogate(first) && Rune.TryCreate(first, At(offset + 1), out var pair)) return pair;
            return Rune.TryCreate(first, out var scalar) ? scalar : Rune.ReplacementChar;
        }

        internal Rune Before(int offset) => ScalarAt(char.IsLowSurrogate(At(offset - 1))
            && char.IsHighSurrogate(At(offset - 2)) ? offset - 2 : offset - 1);

        internal bool Matches(int offset, string value)
        {
            if (offset > Length - value.Length) return false;
            for (var i = 0; i < value.Length; i++)
                if (char.ToLowerInvariant(At(offset + i)) != value[i]) return false;
            return true;
        }

        internal string Read(int offset, int length) => string.Create(length, (content, offset),
            static (destination, state) =>
            {
                for (var copied = 0; copied < destination.Length;)
                {
                    var count = Math.Min(1024, destination.Length - copied);
                    state.content.Read(state.offset + copied, destination.Slice(copied, count));
                    copied += count;
                }
            });
    }
}
