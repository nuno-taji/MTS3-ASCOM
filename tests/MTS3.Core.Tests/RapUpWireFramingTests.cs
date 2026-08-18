using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireFramingTests
{
    [Fact]
    public void FramePayload_UsesFourByteBigEndianLength()
    {
        byte[] payload =
        {
            (byte)'{',
            (byte)'}'
        };

        byte[] frame =
            RapUpWireCodec.FramePayload(payload);

        Assert.Equal(6, frame.Length);
        Assert.Equal((byte)0x00, frame[0]);
        Assert.Equal((byte)0x00, frame[1]);
        Assert.Equal((byte)0x00, frame[2]);
        Assert.Equal((byte)0x02, frame[3]);
        Assert.Equal(payload, frame.Skip(4).ToArray());
    }

    [Fact]
    public void FramePayload_AcceptsMaximumPayloadLength()
    {
        byte[] payload =
            new byte[RapUpWireProtocol.MaximumPayloadLength];

        byte[] frame =
            RapUpWireCodec.FramePayload(payload);

        Assert.Equal(
            RapUpWireProtocol.MaximumPayloadLength + 4,
            frame.Length);

        Assert.Equal((byte)0x00, frame[0]);
        Assert.Equal((byte)0x10, frame[1]);
        Assert.Equal((byte)0x00, frame[2]);
        Assert.Equal((byte)0x00, frame[3]);
    }

    [Fact]
    public void FramePayload_RejectsZeroLengthPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.FramePayload(
                Array.Empty<byte>()));
    }

    [Fact]
    public void FramePayload_RejectsOversizedPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.FramePayload(
                new byte[
                    RapUpWireProtocol.MaximumPayloadLength + 1]));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_HandlesFragmentedPrefixAndPayload()
    {
        byte[] payload =
        {
            (byte)'{',
            (byte)'"',
            (byte)'x',
            (byte)'"',
            (byte)':',
            (byte)'1',
            (byte)'}'
        };

        byte[] frame =
        {
            0,
            0,
            0,
            7,
            (byte)'{',
            (byte)'"',
            (byte)'x',
            (byte)'"',
            (byte)':',
            (byte)'1',
            (byte)'}'
        };

        using var stream =
            new FragmentedReadStream(frame, 1);

        byte[] decoded =
            await RapUpWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None);

        Assert.Equal(payload, decoded);
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsZeroLength()
    {
        using var stream =
            new MemoryStream(
                new byte[]
                {
                    0,
                    0,
                    0,
                    0
                },
                false);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => RapUpWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsOversizedLengthBeforePayloadRead()
    {
        using var stream =
            new MemoryStream(
                new byte[]
                {
                    0x00,
                    0x10,
                    0x00,
                    0x01
                },
                false);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => RapUpWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsTruncatedPrefix()
    {
        for (int length = 0; length < 4; length++)
        {
            using var stream =
                new MemoryStream(
                    new byte[length],
                    false);

            await Assert.ThrowsAsync<EndOfStreamException>(
                () => RapUpWireCodec.ReadPayloadFrameAsync(
                    stream,
                    CancellationToken.None));
        }
    }

    [Fact]
    public async Task ReadPayloadFrameAsync_RejectsTruncatedPayload()
    {
        byte[] truncatedFrame =
        {
            0,
            0,
            0,
            5,
            (byte)'{',
            (byte)'}'
        };

        using var stream =
            new MemoryStream(
                truncatedFrame,
                false);

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => RapUpWireCodec.ReadPayloadFrameAsync(
                stream,
                CancellationToken.None));
    }

    private sealed class FragmentedReadStream : Stream
    {
        private readonly byte[] bytes;
        private readonly int maximumChunkSize;
        private int position;

        internal FragmentedReadStream(
            byte[] bytes,
            int maximumChunkSize)
        {
            this.bytes = bytes;
            this.maximumChunkSize = maximumChunkSize;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => bytes.Length;

        public override long Position
        {
            get => position;
            set => throw new NotSupportedException();
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count)
        {
            if (position >= bytes.Length)
            {
                return 0;
            }

            int available =
                bytes.Length - position;

            int copyCount =
                Math.Min(
                    Math.Min(
                        count,
                        maximumChunkSize),
                    available);

            Buffer.BlockCopy(
                bytes,
                position,
                buffer,
                offset,
                copyCount);

            position += copyCount;
            return copyCount;
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<int>(
                    cancellationToken);
            }

            return Task.FromResult(
                Read(
                    buffer,
                    offset,
                    count));
        }

        public override void Flush()
        {
        }

        public override long Seek(
            long offset,
            SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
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
    }
}