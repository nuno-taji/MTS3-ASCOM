using MTS3.Core.Communication;

namespace MTS3.Core.Tests;

public sealed class SerialTransportTests
{
    [Fact]
    public void SendAndReadTerminated_WhenInitialReadTimesOut_UsesLateResponse()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToResponse(
            "21:11:46");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        string response =
            transport.SendAndReadTerminated(
                ":GR#");

        Assert.Equal(
            "21:11:46",
            response);

        Assert.Equal(
            new[] { ":GR#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadTerminated_WhenRecoveryAlsoTimesOut_BlocksFurtherReadsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToException(
            new TimeoutException());

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () => transport.SendAndReadTerminated(
                ":GR#"));

        Assert.Throws<InvalidOperationException>(
            () => transport.SendAndReadTerminated(
                ":GD#"));

        Assert.Throws<InvalidOperationException>(
            () => transport.Send(
                ":Mn#"));

        transport.Send(":Q#");

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            new[] { ":GR#", ":Q#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacter_WhenInitialReadTimesOut_UsesLateResponse()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharException(
            new TimeoutException());

        serialPort.QueueReadCharResponse(
            '1');

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        char response =
            transport.SendAndReadSingleCharacter(
                ":Sr21:11:46#");

        Assert.Equal(
            '1',
            response);

        Assert.Equal(
            new[] { ":Sr21:11:46#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenInitialReadTimesOut_UsesLateSingleCharacterResponse()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharException(
            new TimeoutException());

        serialPort.QueueReadCharResponse(
            '0');

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        string response =
            transport.SendAndReadSingleCharacterOrTerminated(
                ":MS#",
                '0');

        Assert.Equal(
            "0",
            response);

        Assert.Equal(
            new[] { ":MS#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenRemainderArrivesLate_ConsumesLateRemainder()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharResponse(
            '1');

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToResponse(
            "Object below horizon");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        string response =
            transport.SendAndReadSingleCharacterOrTerminated(
                ":MS#",
                '0');

        Assert.Equal(
            "1Object below horizon",
            response);

        Assert.Equal(
            new[] { ":MS#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            0,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenNoRemainderArrives_ReturnsFirstCharacterAfterRecoveryWindow()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharResponse(
            '1');

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToException(
            new TimeoutException());

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        string response =
            transport.SendAndReadSingleCharacterOrTerminated(
                ":MS#",
                '0');

        Assert.Equal(
            "1",
            response);

        Assert.Equal(
            new[] { ":MS#" },
            serialPort.WrittenTexts);

        Assert.Equal(
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenRecoveryAlsoTimesOut_BlocksFurtherReadsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharException(
            new TimeoutException());

        serialPort.QueueReadCharException(
            new TimeoutException());

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () =>
                transport.SendAndReadSingleCharacterOrTerminated(
                    ":MS#",
                    '0'));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.Send(
                    ":Mn#"));

        transport.Send(
            ":Q#");

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            new[]
            {
                ":MS#",
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
}
