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
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenNoRemainderArrives_ReturnsFirstCharacterAndBlocksFurtherCommands()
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

        // This response must remain unused because the following
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadToResponse(
            "12:00:00");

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
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2,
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
    [Fact]
    public void Reconnect_AfterResponseStreamBecomesUnsynchronized_AllowsResponseCommandsAgain()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToException(
            new TimeoutException());

        serialPort.QueueReadToResponse(
            "12:34:56");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GD#"));

        transport.Disconnect();

        Assert.False(
            serialPort.IsOpen);

        transport.Connect();

        string response =
            transport.SendAndReadTerminated(
                ":GR#");

        Assert.Equal(
            "12:34:56",
            response);

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            new[]
            {
                ":GR#",
                ":GR#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            3,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacter_WhenRecoveryAlsoTimesOut_BlocksFurtherCommandsButAllowsStopCommand()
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
                transport.SendAndReadSingleCharacter(
                    ":Sr12:00:00#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadSingleCharacter(
                    ":Sd+10*00:00#"));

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
                ":Sr12:00:00#",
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
    [Fact]
    public void Connect_WhenPortIsOpened_DiscardsBufferedInput()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        transport.Disconnect();

        Assert.False(
            serialPort.IsOpen);

        transport.Connect();

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            2,
            serialPort.DiscardInBufferCallCount);
    }
    [Fact]
    public void Connect_WhenPortIsAlreadyOpen_DoesNotDiscardBufferedInputAgain()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        transport.Connect();

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);
    }
    [Fact]
    public void Connect_WhenPortIsAlreadyOpenAndUnsynchronized_DoesNotRestoreSynchronization()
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
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        transport.Connect();

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GD#"));

        Assert.Equal(
            new[]
            {
                ":GR#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.ReadToCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Theory]
    [InlineData(":Q#")]
    [InlineData(":Qn#")]
    [InlineData(":Qs#")]
    [InlineData(":Qe#")]
    [InlineData(":Qw#")]
    public void Send_WhenResponseStreamIsUnsynchronized_AllowsEveryStopMotionCommand(
        string stopCommand)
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
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        transport.Send(
            stopCommand);

        Assert.True(
            serialPort.IsOpen);

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GD#"));

        Assert.Equal(
            new[]
            {
                ":GR#",
                stopCommand
            },
            serialPort.WrittenTexts);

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
    public void SendAndReadTerminated_WhenReadFailsWithIOException_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadToException(
            new System.IO.IOException(
                "Simulated serial read failure."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadToResponse(
            "12:34:56");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<System.IO.IOException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GD#"));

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
                ":GR#",
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            1,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacter_WhenReadFailsWithIOException_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharException(
            new System.IO.IOException(
                "Simulated serial read failure."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadCharResponse(
            '1');

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<System.IO.IOException>(
            () =>
                transport.SendAndReadSingleCharacter(
                    ":Sr12:00:00#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadSingleCharacter(
                    ":Sd+10*00:00#"));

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
                ":Sr12:00:00#",
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenFirstCharacterReadFailsWithIOException_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharException(
            new System.IO.IOException(
                "Simulated serial read failure."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadToResponse(
            "12:34:56");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<System.IO.IOException>(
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
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenRemainderReadFailsWithIOException_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueReadCharResponse(
            '1');

        serialPort.QueueReadToException(
            new System.IO.IOException(
                "Simulated serial remainder read failure."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadToResponse(
            "12:34:56");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<System.IO.IOException>(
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
            1,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            1,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadTerminated_WhenWriteTimesOut_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueWriteException(
            new TimeoutException(
                "Simulated serial write timeout."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadToResponse(
            "12:34:56");

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GD#"));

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
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.WriteCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacter_WhenWriteTimesOut_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueWriteException(
            new TimeoutException(
                "Simulated serial write timeout."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadCharResponse(
            '1');

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () =>
                transport.SendAndReadSingleCharacter(
                    ":Sr12:00:00#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadSingleCharacter(
                    ":Sd+10*00:00#"));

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
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.WriteCallCount);

        Assert.Equal(
            0,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void SendAndReadSingleCharacterOrTerminated_WhenWriteTimesOut_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueWriteException(
            new TimeoutException(
                "Simulated serial write timeout."));

        // This response must remain unused because the next
        // response-bearing command must be blocked before transmission.
        serialPort.QueueReadCharResponse(
            '0');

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
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.WriteCallCount);

        Assert.Equal(
            0,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
    [Fact]
    public void Send_WhenWriteTimesOut_BlocksFurtherCommandsButAllowsStopCommand()
    {
        var serialPort = new FakeSerialPortAdapter
        {
            ReadTimeout = 2000
        };

        serialPort.QueueWriteException(
            new TimeoutException(
                "Simulated serial write timeout."));

        using var transport =
            new SerialTransport(serialPort);

        transport.Connect();

        Assert.Throws<TimeoutException>(
            () =>
                transport.Send(
                    ":Mn#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.Send(
                    ":Me#"));

        Assert.Throws<InvalidOperationException>(
            () =>
                transport.SendAndReadTerminated(
                    ":GR#"));

        transport.Send(
            ":Q#");

        Assert.True(
            serialPort.IsOpen);

        Assert.Equal(
            new[]
            {
                ":Q#"
            },
            serialPort.WrittenTexts);

        Assert.Equal(
            2,
            serialPort.WriteCallCount);

        Assert.Equal(
            0,
            serialPort.ReadToCallCount);

        Assert.Equal(
            0,
            serialPort.ReadCharCallCount);

        Assert.Equal(
            1,
            serialPort.DiscardInBufferCallCount);

        Assert.Equal(
            2000,
            serialPort.ReadTimeout);
    }
}
