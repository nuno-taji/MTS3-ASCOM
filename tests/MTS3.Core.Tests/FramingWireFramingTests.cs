using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireFramingTests
{
    [Fact]
    public void MaximumPayloadLength_Is65536Bytes()
    {
        Assert.Equal(
            65536,
            FramingWireProtocol.MaximumPayloadLength);
    }

    [Fact]
    public void FramePayload_UsesFourByteBigEndianLength()
    {
        byte[] payload =
        {
            0x11,
            0x22,
            0x33
        };

        byte[] frame =
            FramingWireCodec.FramePayload(payload);

        Assert.Equal(
            new byte[]
            {
                0x00,
                0x00,
                0x00,
                0x03,
                0x11,
                0x22,
                0x33
            },
            frame);
    }

    [Fact]
    public void FramePayload_AcceptsMaximumPayloadLength()
    {
        var payload =
            new byte[
                FramingWireProtocol.MaximumPayloadLength];

        byte[] frame =
            FramingWireCodec.FramePayload(payload);

        Assert.Equal(
            payload.Length + 4,
            frame.Length);

        Assert.Equal(0x00, frame[0]);
        Assert.Equal(0x01, frame[1]);
        Assert.Equal(0x00, frame[2]);
        Assert.Equal(0x00, frame[3]);
    }

    [Fact]
    public void FramePayload_RejectsInvalidPayload()
    {
        Assert.Throws<ArgumentNullException>(
            () => FramingWireCodec.FramePayload(null!));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.FramePayload(
                Array.Empty<byte>()));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.FramePayload(
                new byte[
                    FramingWireProtocol.MaximumPayloadLength + 1]));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_HandlesFragmentedPrefixAndPayload()
    {
        byte[] expected =
        {
            0x11,
            0x22,
            0x33,
            0x44,
            0x55
        };

        byte[] frame =
            FramingWireCodec.FramePayload(expected);

        using var stream =
            new FragmentedReadStream(
                frame,
                maxBytesPerRead: 1);

        byte[] actual =
            await FramingWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsZeroLength()
    {
        using var stream =
            new MemoryStream(
                new byte[]
                {
                    0x00,
                    0x00,
                    0x00,
                    0x00
                });

        await Assert.ThrowsAsync<InvalidDataException>(
            () => FramingWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsOversizedLengthBeforePayloadRead()
    {
        int length =
            FramingWireProtocol.MaximumPayloadLength + 1;

        byte[] prefix =
        {
            (byte)(length >> 24),
            (byte)(length >> 16),
            (byte)(length >> 8),
            (byte)length
        };

        using var stream =
            new MemoryStream(prefix);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => FramingWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsTruncatedPrefix()
    {
        using var stream =
            new MemoryStream(
                new byte[]
                {
                    0x00,
                    0x00,
                    0x00
                });

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => FramingWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsTruncatedPayload()
    {
        using var stream =
            new MemoryStream(
                new byte[]
                {
                    0x00,
                    0x00,
                    0x00,
                    0x05,
                    0x11,
                    0x22,
                    0x33
                });

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => FramingWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsNullStream()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => FramingWireCodec.ReadPayloadFrameAsync(
                null!,
                CancellationToken.None));
    }

    private sealed class FragmentedReadStream : Stream
    {
        private readonly MemoryStream inner;
        private readonly int maxBytesPerRead;

        public FragmentedReadStream(
            byte[] bytes,
            int maxBytesPerRead)
        {
            inner =
                new MemoryStream(
                    bytes,
                    writable: false);

            this.maxBytesPerRead =
                maxBytesPerRead;
        }

        public override bool CanRead =>
            inner.CanRead;

        public override bool CanSeek =>
            false;

        public override bool CanWrite =>
            false;

        public override long Length =>
            inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            return inner.Read(
                buffer,
                offset,
                Math.Min(
                    count,
                    maxBytesPerRead));
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                Read(
                    buffer,
                    offset,
                    count));
        }

        public override long Seek(
            long offset,
            SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(
            long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(
            byte[] buffer,
            int offset,
            int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(
            bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
