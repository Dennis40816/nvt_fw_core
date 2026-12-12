// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics.CodeAnalysis;

namespace Nvt.Core.Launcher.Contracts;

/// <summary>Checks the structure of launcher contract values independently of product policy.</summary>
public static class ContractValidation
{
    // The frozen NFC relative-path grammar admits at most 512 characters.
    internal const int MaximumRelativePathCharacters = 512;

    internal static void Reject([DoesNotReturnIf(true)] bool condition, string message, string? parameterName = null)
    {
        if (condition)
        {
            throw new ArgumentException(message, parameterName);
        }
    }

    // The value is last and no parameter is optional, so a call that leaves out the value does not compile.
    // Before the message, a missing string value would compile and bind the message as the value.
    internal static T RejectOrReturn<T>(
        [DoesNotReturnIf(true)] bool condition, string message, string? parameterName, T value)
    {
        Reject(condition, message, parameterName);
        return value;
    }

    internal static bool IsLowerHex(string? value, int length) =>
        value is not null && value.Length == length &&
        value.All(static character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    internal static bool IsLowerSha256(string? value) => IsLowerHex(value, 64);

    internal static bool IsLowerSourceCommit(string? value) => IsLowerHex(value, 40);

    /// <summary>Checks a slash-separated relative path of up to 512 characters for safe, non-device segments.</summary>
    public static bool IsSafeRelativePath([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > MaximumRelativePathCharacters ||
            value.Any(static character => character is < ' ' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*'))
        {
            return false;
        }

        return value.Split('/').All(IsSafeSegment);
    }

    internal static bool IsSafeFileName(string? value) =>
        IsSafeRelativePath(value) && !value!.Contains('/', StringComparison.Ordinal);

    private static bool IsSafeSegment(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment) || segment is "." or ".." ||
            segment.EndsWith('.') || segment.EndsWith(' '))
        {
            return false;
        }

        ReadOnlySpan<char> stem = segment.AsSpan();
        int dot = stem.IndexOf('.');
        if (dot >= 0)
        {
            stem = stem[..dot];
        }

        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("CONIN$", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("CONOUT$", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("CLOCK$", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return stem.Length != 4 || stem[3] is < '1' or > '9' ||
            (!stem[..3].Equals("COM", StringComparison.OrdinalIgnoreCase) &&
             !stem[..3].Equals("LPT", StringComparison.OrdinalIgnoreCase));
    }
}
