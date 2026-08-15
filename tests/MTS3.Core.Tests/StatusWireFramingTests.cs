using System.Text;
using MTS3.Core.StatusProtocol;

namespace MTS3.Core.Tests;

public sealed class StatusWireFramingTests
{
    private const string GoldenJson =
        "{\"version\":1,\"kind\":\"status\",\"capturedUtc\":\"2026-08-12T01:02:03.4567890Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"moving\",\"moveAxisState\":\"primaryPositive\",\"isCachedMotionActive\":true}";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void FramePayload_FixedProtocolPayload_ProducesExactGoldenFrame()
    {
        byte[] payload =
            Utf8WithoutBom.GetBytes(GoldenJson);
        byte[] expected =
            new byte[] { 0x00, 0x00, 0x00, 0xF6 }
                .Concat(payload)
                .ToArray();

        byte[] frame =
            StatusWireCodec.FramePayload(payload);

        Assert.Equal(246, payload.Length);
        Assert.Equal(expected, frame);
    }

    [Fact]
    public void FramePayload_UsesFourByteBigEndianLength()
    {
        byte[] payload =
            Utf8WithoutBom.GetBytes("{\"known\":true}");

        byte[] frame =
            StatusWireCodec.FramePayload(payload);

        int length = payload.Length;
        Assert.Equal((byte)(length >> 24), frame[0]);
        Assert.Equal((byte)(length >> 16), frame[1]);
        Assert.Equal((byte)(length >> 8), frame[2]);
        Assert.Equal((byte)length, frame[3]);
        Assert.Equal(payload, frame.Skip(4).ToArray());
    }

    [Fact]
    public void ReadFrame_HandlesFragmentedPrefixAndPayload()
    {
        byte[] frame =
            CreateValidFrame();

        using var stream =
            new FragmentedReadStream(frame, 1);

        StatusWireMessage decoded =
            StatusWireCodec.ReadFrame(stream);

        Assert.Equal(
            StatusWireProtocol.GotoStarting,
            decoded.GotoState);
        Assert.Equal(
            "COM_FRAGMENTED",
            decoded.ConfiguredComPort);
    }

    [Fact]
    public async Task ReadFrameAsync_HandlesFragmentedPrefixAndPayload()
    {
        byte[] frame =
            CreateValidFrame();

        using var stream =
            new FragmentedReadStream(frame, 2);

        StatusWireMessage decoded =
            await StatusWireCodec.ReadFrameAsync(
                stream,
                CancellationToken.None);

        Assert.Equal(
            StatusWireProtocol.GotoStarting,
            decoded.GotoState);
        Assert.Equal(
            "COM_FRAGMENTED",
            decoded.ConfiguredComPort);
    }

    [Fact]
    public void FramePayload_RejectsZeroLengthPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.FramePayload(
                Array.Empty<byte>()));
    }

    [Fact]
    public void FramePayload_RejectsOversizedPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.FramePayload(
                new byte[
                    StatusWireProtocol.MaximumPayloadLength + 1]));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(255, 255, 255, 255)]
    [InlineData(0, 1, 0, 1)]
    public void ReadFrame_RejectsInvalidLengths(
        byte first,
        byte second,
        byte third,
        byte fourth)
    {
        using var stream =
            new MemoryStream(
                new[]
                {
                    first,
                    second,
                    third,
                    fourth
                },
                false);

        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.ReadFrame(stream));
    }

    [Fact]
    public void ReadFrame_RejectsTruncatedPrefix()
    {
        for (int length = 0; length < 4; length++)
        {
            using var stream =
                new MemoryStream(
                    new byte[length],
                    false);

            Assert.Throws<EndOfStreamException>(
                () => StatusWireCodec.ReadFrame(stream));
        }
    }

    [Fact]
    public void ReadFrame_RejectsTruncatedPayload()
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

        Assert.Throws<EndOfStreamException>(
            () => StatusWireCodec.ReadFrame(stream));
    }

    private static byte[] CreateValidFrame()
    {
        var message =
            new StatusWireMessage(
                StatusWireProtocol.ProtocolVersion,
                StatusWireProtocol.StatusKind,
                "2026-08-12T12:34:56.0000000Z",
                1,
                "COM_FRAGMENTED",
                false,
                StatusWireProtocol.GotoStarting,
                StatusWireProtocol.MoveAxisIdle,
                true);

        return StatusWireCodec.FramePayload(
            StatusWireCodec.SerializeStatus(message));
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
