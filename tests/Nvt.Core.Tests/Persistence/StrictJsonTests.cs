// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using System.Text.Json;
using Nvt.Core.Persistence;
using Xunit;

namespace Nvt.Core.Tests.Persistence;

public sealed class StrictJsonTests
{
    [Fact]
    public void ReadsOneCompleteDocumentWithTrailingWhitespace()
    {
        Document? document = LocalJsonDocument.DeserializeStrict<Document>("""{"Item":{"Version":3}} """u8);

        Assert.Equal(new Document(new Item(3)), document);
    }

    [Theory]
    [InlineData("""{"Item":{"Version":3},"Unknown":0}""")]
    [InlineData("""{"Item":{"Version":3,"Unknown":0}}""")]
    [InlineData("""{"Item":{"Version":3},"Item":{"Version":4}}""")]
    [InlineData("""{"Item":{"Version":3,"Version":4}}""")]
    [InlineData("""{"Item":{"Version":3}} {}""")]
    [InlineData("""{"Item":{"Version":3}} extra""")]
    public void RejectsUnknownOrRepeatedMembersAndTrailingData(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[] bytes = Encoding.UTF8.GetBytes(json);

        Assert.ThrowsAny<JsonException>(() => LocalJsonDocument.DeserializeStrict<Document>(bytes));
    }

    [Fact]
    public void DocumentSnapshotsCallerMemoryAtTheInclusiveLimits()
    {
        byte[] bytes = """[{"id":1},{"id":2}]"""u8.ToArray();

        using JsonDocument document = LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 2);
        bytes[^3] = (byte)'3';

        Assert.Equal(1, document.RootElement[0].GetProperty("id").GetInt32());
        Assert.Equal(2, document.RootElement[1].GetProperty("id").GetInt32());
    }

    [Fact]
    public void PrivateSnapshotDoesNotAllocateASecondPayload()
    {
        byte[] bytes = Encoding.UTF8.GetBytes($"{{\"data\":\"{new string('x', 1024 * 1024)}\"}}");
        long owned = long.MaxValue;
        long copied = long.MaxValue;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            owned = Math.Min(owned, MeasureParse(bytes, useOwnedSnapshot: true));
            copied = Math.Min(copied, MeasureParse(bytes, useOwnedSnapshot: false));
        }

        Assert.True(owned < bytes.Length / 4);
        Assert.True(copied >= bytes.Length);
    }

    private static long MeasureParse(byte[] bytes, bool useOwnedSnapshot)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        using JsonDocument document = LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 1, useOwnedSnapshot);
        Assert.Equal(JsonValueKind.String, document.RootElement.GetProperty("data").ValueKind);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Theory]
    [InlineData("""{"id":1,"id":2}""")]
    [InlineData("""[{"id":1,"\u0069d":2}]""")]
    [InlineData("""{"item":{"id":1,"id":2}}""")]
    [InlineData("\uFEFF{}")]
    [InlineData("{/* comment */}")]
    [InlineData("""{"id":1,}""")]
    [InlineData("{} {}")]
    [InlineData("")]
    public void DocumentRejectsDuplicateKeysAndInvalidFraming(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[] bytes = Encoding.UTF8.GetBytes(json);

        Assert.ThrowsAny<JsonException>(() => LocalJsonDocument.DeserializeStrict(bytes, 1024, 8));
        Assert.ThrowsAny<JsonException>(() => LocalJsonDocument.DeserializeStrict(bytes, 1024, 8, useOwnedSnapshot: true));
    }

    [Fact]
    public void DocumentHonorsBothBoundsAndRequiresPositiveLimits()
    {
        byte[] bytes = """{"item":{}}"""u8.ToArray();

        Assert.Throws<JsonException>(() => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length - 1, 2));
        Assert.ThrowsAny<JsonException>(() => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalJsonDocument.DeserializeStrict(bytes, 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 0));
    }

    private sealed record Document(Item Item);
    private sealed record Item(int Version);
}
