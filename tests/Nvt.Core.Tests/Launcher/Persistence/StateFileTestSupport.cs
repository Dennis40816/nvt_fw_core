// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Text;

namespace Nvt.Core.Tests.Launcher.Persistence;

internal sealed class StateFileWorkspace : IDisposable
{
    private readonly Nvt.Core.TestSupport.TestWorkspace _workspace = Nvt.Core.TestSupport.TestWorkspace.Create();

    internal string Root => _workspace.RootPath;
    internal string PathFor(string name = "state.bin") => Path.Combine(Root, name);

    public void Dispose() => _workspace.Dispose();
}

// A closed synthetic binary grammar demonstrates that authority decoding stays in the adapter.
internal static class SyntheticStateCodec
{
    internal static byte[] Encode(string source, bool reviewDue)
    {
        byte[] content = Encoding.UTF8.GetBytes(source);
        byte[] result = new byte[content.Length + 6];
        result[0] = 0xA7;
        result[1] = reviewDue ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(2), content.Length);
        content.CopyTo(result, 6);
        return result;
    }

    internal static (string Source, bool ReviewDue)? Decode(byte[]? bytes)
    {
        if (bytes is not { Length: >= 6 } || bytes[0] != 0xA7 || bytes[1] > 1 ||
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(2)) != bytes.Length - 6)
        {
            return null;
        }
        try
        {
            return (new UTF8Encoding(false, true).GetString(bytes.AsSpan(6)), bytes[1] == 1);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
