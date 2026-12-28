// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using System.Text.Json;
using Nvt.Core.Persistence;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Persistence;

public sealed class JsonStreamLifetimeContractTests
{
    [Theory]
    [InlineData("utf8")]
    [InlineData("utf16le")]
    [InlineData("utf16be")]
    [InlineData("utf32le")]
    [InlineData("utf32be")]
    public async Task CancellationDuringReadPreservesTokenAndCallerStream(string encodingName)
    {
        Encoding encoding = LocalJsonDocumentTests.GetBomEncoding(encodingName);
        using var stream = new GatedReadStream([.. encoding.GetPreamble(), .. encoding.GetBytes("\"payload\"")]);
        using var cancellation = new CancellationTokenSource();
        Task<OperationCanceledException> read = Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await LocalJsonDocument.DeserializeAsync<string>(stream, cancellation.Token));
        try
        {
            await stream.ReadStarted.WaitAsync(TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            stream.ReleaseRead.Set();

            await SignalWait.WaitAsync(read, "cancelled read", cancellationToken: TestContext.Current.CancellationToken);
            OperationCanceledException failure = await read;

            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(4, stream.FirstReadRequestLength);
            Assert.Equal(cancellation.Token, stream.PrefixReadToken);
            Assert.Equal(cancellation.Token, stream.ReadToken);
            Assert.True(stream.CanRead);
            stream.Position = 0;
            Assert.NotEqual(-1, stream.ReadByte());
        }
        finally
        {
            stream.ReleaseRead.Set();
        }
    }

    [Theory]
    [InlineData("utf16le")]
    [InlineData("utf16be")]
    [InlineData("utf32le")]
    [InlineData("utf32be")]
    public async Task MalformedLegacyJsonLeavesCallerStreamReusable(string encodingName)
    {
        Encoding encoding = LocalJsonDocumentTests.GetBomEncoding(encodingName);
        using var stream = new MemoryStream([.. encoding.GetPreamble(), .. encoding.GetBytes("{")]);

        await Assert.ThrowsAsync<JsonException>(async () =>
            await LocalJsonDocument.DeserializeAsync<JsonElement>(stream, TestContext.Current.CancellationToken));

        Assert.True(stream.CanRead);
        stream.Position = 0;
        stream.SetLength(0);
        stream.Write([.. encoding.GetPreamble(), .. encoding.GetBytes("1")]);
        stream.Position = 0;
        Assert.Equal(1, await LocalJsonDocument.DeserializeAsync<int>(stream, TestContext.Current.CancellationToken));
    }

    private sealed class GatedReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        // The deserializer reads this stream sequentially. MemoryStream fills the entire prefix on the first read.
        private int _reads;

        internal SignalWait ReadStarted { get; } = new("document read entered");

        internal SignalWait ReleaseRead { get; } = new("release async read");

        internal int FirstReadRequestLength { get; private set; }

        internal CancellationToken PrefixReadToken { get; private set; }

        internal CancellationToken ReadToken { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (++_reads == 1)
            {
                FirstReadRequestLength = buffer.Length;
                PrefixReadToken = cancellationToken;
            }
            else if (_reads == 2)
            {
                ReadToken = cancellationToken;
                ReadStarted.Set();
                await ReleaseRead.WaitAsync(TestContext.Current.CancellationToken);
            }

            return await base.ReadAsync(buffer, cancellationToken);
        }
    }
}
