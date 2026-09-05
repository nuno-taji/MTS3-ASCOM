using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class LoggingWireCodecContractTests
{
    private static readonly Assembly CoreAssembly =
        typeof(LoggingWireProtocol).Assembly;

    [Fact]
    public void CodecExposesExactV1Surface()
    {
        Type type =
            GetCodecType();

        Assert.True(type.IsPublic);
        Assert.True(
            type.IsAbstract && type.IsSealed,
            "LoggingWireCodec must be a public static class.");

        string[] expected =
        {
            "DeserializeGetRequest",
            "DeserializeSetRequest",
            "DeserializeStateResponse",
            "FramePayload",
            "ReadMessageKind",
            "ReadPayloadFrameAsync",
            "SerializeGetRequest",
            "SerializeSetRequest",
            "SerializeStateResponse"
        };

        string[] actual =
            type.GetMethods(
                    BindingFlags.Public |
                    BindingFlags.Static |
                    BindingFlags.DeclaredOnly)
                .Select(method => method.Name)
                .OrderBy(
                    name => name,
                    StringComparer.Ordinal)
                .ToArray();

        Assert.Equal(
            expected,
            actual);

        AssertMethod(
            type,
            "ReadMessageKind",
            typeof(string),
            typeof(byte[]));

        AssertMethod(
            type,
            "FramePayload",
            typeof(byte[]),
            typeof(byte[]));

        AssertMethod(
            type,
            "ReadPayloadFrameAsync",
            typeof(Task<byte[]>),
            typeof(Stream),
            typeof(CancellationToken));

        AssertMethod(
            type,
            "SerializeGetRequest",
            typeof(byte[]),
            typeof(LoggingGetRequestWireMessage));

        AssertMethod(
            type,
            "DeserializeGetRequest",
            typeof(LoggingGetRequestWireMessage),
            typeof(byte[]));

        AssertMethod(
            type,
            "SerializeSetRequest",
            typeof(byte[]),
            typeof(LoggingSetRequestWireMessage));

        AssertMethod(
            type,
            "DeserializeSetRequest",
            typeof(LoggingSetRequestWireMessage),
            typeof(byte[]));

        AssertMethod(
            type,
            "SerializeStateResponse",
            typeof(byte[]),
            typeof(LoggingStateResponseWireMessage));

        AssertMethod(
            type,
            "DeserializeStateResponse",
            typeof(LoggingStateResponseWireMessage),
            typeof(byte[]));
    }

    [Fact]
    public void GetRequestCodecIsCanonicalAndStrict()
    {
        var message =
            new LoggingGetRequestWireMessage(
                LoggingWireProtocol.ProtocolVersion,
                LoggingWireProtocol.GetRequestKind);

        byte[] payload =
            Invoke<byte[]>(
                "SerializeGetRequest",
                new[]
                {
                    typeof(LoggingGetRequestWireMessage)
                },
                message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"loggingGet\"}",
            Encoding.UTF8.GetString(payload));

        LoggingGetRequestWireMessage decoded =
            Invoke<LoggingGetRequestWireMessage>(
                "DeserializeGetRequest",
                new[]
                {
                    typeof(byte[])
                },
                payload);

        Assert.Equal(1, decoded.Version);
        Assert.Equal(
            "loggingGet",
            decoded.Kind);

        foreach (string json in new[]
        {
            "{\"version\":2,\"kind\":\"loggingGet\"}",
            "{\"version\":1,\"kind\":\"wrong\"}",
            "{\"version\":1}",
            "{\"kind\":\"loggingGet\"}",
            "{\"version\":1,\"kind\":\"loggingGet\",\"level\":\"Off\"}",
            "{\"version\":\"1\",\"kind\":\"loggingGet\"}",
            "{\"version\":1,\"kind\":1}",
            "{\"version\":1,\"kind\":\"loggingGet\",\"kind\":\"loggingGet\"}",
            "{}",
            "[]"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<LoggingGetRequestWireMessage>(
                        "DeserializeGetRequest",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }

        AssertInvocationThrows<InvalidDataException>(
            () =>
                Invoke<byte[]>(
                    "SerializeGetRequest",
                    new[]
                    {
                        typeof(LoggingGetRequestWireMessage)
                    },
                    new LoggingGetRequestWireMessage(
                        2,
                        LoggingWireProtocol.GetRequestKind)));

        AssertInvocationThrows<InvalidDataException>(
            () =>
                Invoke<byte[]>(
                    "SerializeGetRequest",
                    new[]
                    {
                        typeof(LoggingGetRequestWireMessage)
                    },
                    new LoggingGetRequestWireMessage(
                        LoggingWireProtocol.ProtocolVersion,
                        "wrong")));
    }

    [Fact]
    public void SetRequestCodecAcceptsOnlyCanonicalLevels()
    {
        foreach (string level in new[]
        {
            "Off",
            "Troubleshooting",
            "Detailed"
        })
        {
            var message =
                new LoggingSetRequestWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.SetRequestKind,
                    level);

            byte[] payload =
                Invoke<byte[]>(
                    "SerializeSetRequest",
                    new[]
                    {
                        typeof(LoggingSetRequestWireMessage)
                    },
                    message);

            Assert.Equal(
                "{\"version\":1,\"kind\":\"loggingSet\",\"level\":\"" +
                level +
                "\"}",
                Encoding.UTF8.GetString(payload));

            LoggingSetRequestWireMessage decoded =
                Invoke<LoggingSetRequestWireMessage>(
                    "DeserializeSetRequest",
                    new[]
                    {
                        typeof(byte[])
                    },
                    payload);

            Assert.Equal(1, decoded.Version);
            Assert.Equal(
                "loggingSet",
                decoded.Kind);
            Assert.Equal(
                level,
                decoded.Level);
        }

        foreach (string level in new[]
        {
            "",
            "off",
            "troubleshooting",
            "detailed",
            "Detailed ",
            " Troubleshooting",
            "Verbose",
            "true",
            "0"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<byte[]>(
                        "SerializeSetRequest",
                        new[]
                        {
                            typeof(LoggingSetRequestWireMessage)
                        },
                        new LoggingSetRequestWireMessage(
                            LoggingWireProtocol.ProtocolVersion,
                            LoggingWireProtocol.SetRequestKind,
                            level)));

            string json =
                "{\"version\":1,\"kind\":\"loggingSet\",\"level\":\"" +
                level +
                "\"}";

            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<LoggingSetRequestWireMessage>(
                        "DeserializeSetRequest",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }

        foreach (string json in new[]
        {
            "{\"version\":2,\"kind\":\"loggingSet\",\"level\":\"Off\"}",
            "{\"version\":1,\"kind\":\"wrong\",\"level\":\"Off\"}",
            "{\"version\":1,\"kind\":\"loggingSet\"}",
            "{\"version\":1,\"kind\":\"loggingSet\",\"level\":1}",
            "{\"version\":1,\"kind\":\"loggingSet\",\"level\":\"Off\",\"extra\":true}",
            "{\"version\":1,\"kind\":\"loggingSet\",\"level\":\"Off\",\"level\":\"Off\"}"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<LoggingSetRequestWireMessage>(
                        "DeserializeSetRequest",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }
    }

    [Fact]
    public void StateResponseCodecAcceptsOnlyCanonicalLevels()
    {
        foreach (string level in new[]
        {
            "Off",
            "Troubleshooting",
            "Detailed"
        })
        {
            var message =
                new LoggingStateResponseWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.StateResponseKind,
                    level);

            byte[] payload =
                Invoke<byte[]>(
                    "SerializeStateResponse",
                    new[]
                    {
                        typeof(LoggingStateResponseWireMessage)
                    },
                    message);

            Assert.Equal(
                "{\"version\":1,\"kind\":\"loggingState\",\"level\":\"" +
                level +
                "\"}",
                Encoding.UTF8.GetString(payload));

            LoggingStateResponseWireMessage decoded =
                Invoke<LoggingStateResponseWireMessage>(
                    "DeserializeStateResponse",
                    new[]
                    {
                        typeof(byte[])
                    },
                    payload);

            Assert.Equal(1, decoded.Version);
            Assert.Equal(
                "loggingState",
                decoded.Kind);
            Assert.Equal(
                level,
                decoded.Level);
        }

        foreach (string level in new[]
        {
            "",
            "off",
            "Detailed ",
            "Verbose",
            "true"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<byte[]>(
                        "SerializeStateResponse",
                        new[]
                        {
                            typeof(LoggingStateResponseWireMessage)
                        },
                        new LoggingStateResponseWireMessage(
                            LoggingWireProtocol.ProtocolVersion,
                            LoggingWireProtocol.StateResponseKind,
                            level)));

            string json =
                "{\"version\":1,\"kind\":\"loggingState\",\"level\":\"" +
                level +
                "\"}";

            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<LoggingStateResponseWireMessage>(
                        "DeserializeStateResponse",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }

        foreach (string json in new[]
        {
            "{\"version\":2,\"kind\":\"loggingState\",\"level\":\"Off\"}",
            "{\"version\":1,\"kind\":\"wrong\",\"level\":\"Off\"}",
            "{\"version\":1,\"kind\":\"loggingState\"}",
            "{\"version\":1,\"kind\":\"loggingState\",\"level\":false}",
            "{\"version\":1,\"kind\":\"loggingState\",\"level\":\"Off\",\"extra\":0}",
            "{\"version\":1,\"kind\":\"loggingState\",\"level\":\"Off\",\"level\":\"Off\"}"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<LoggingStateResponseWireMessage>(
                        "DeserializeStateResponse",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }
    }

    [Fact]
    public void ReadMessageKindReadsOnlyValidStringKind()
    {
        Assert.Equal(
            "loggingGet",
            Invoke<string>(
                "ReadMessageKind",
                new[]
                {
                    typeof(byte[])
                },
                Utf8(
                    "{\"version\":1,\"kind\":\"loggingGet\"}")));

        Assert.Equal(
            "loggingSet",
            Invoke<string>(
                "ReadMessageKind",
                new[]
                {
                    typeof(byte[])
                },
                Utf8(
                    "{\"version\":1,\"kind\":\"loggingSet\",\"level\":\"Off\"}")));

        Assert.Equal(
            "loggingState",
            Invoke<string>(
                "ReadMessageKind",
                new[]
                {
                    typeof(byte[])
                },
                Utf8(
                    "{\"version\":1,\"kind\":\"loggingState\",\"level\":\"Detailed\"}")));

        foreach (string json in new[]
        {
            "{}",
            "{\"version\":1}",
            "{\"version\":1,\"kind\":1}",
            "[]",
            "{"
        })
        {
            AssertInvocationThrows<InvalidDataException>(
                () =>
                    Invoke<string>(
                        "ReadMessageKind",
                        new[]
                        {
                            typeof(byte[])
                        },
                        Utf8(json)));
        }
    }

    [Fact]
    public void FramePayloadUsesFourByteBigEndianLengthAndLimits()
    {
        byte[] payload =
        {
            0x11,
            0x22,
            0x33
        };

        byte[] frame =
            Invoke<byte[]>(
                "FramePayload",
                new[]
                {
                    typeof(byte[])
                },
                payload);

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

        byte[] maximum =
            new byte[
                LoggingWireProtocol.MaximumPayloadLength];

        byte[] maximumFrame =
            Invoke<byte[]>(
                "FramePayload",
                new[]
                {
                    typeof(byte[])
                },
                maximum);

        Assert.Equal(
            LoggingWireProtocol.MaximumPayloadLength + 4,
            maximumFrame.Length);

        Assert.Equal(0x00, maximumFrame[0]);
        Assert.Equal(0x01, maximumFrame[1]);
        Assert.Equal(0x00, maximumFrame[2]);
        Assert.Equal(0x00, maximumFrame[3]);

        AssertInvocationThrows<InvalidDataException>(
            () =>
                Invoke<byte[]>(
                    "FramePayload",
                    new[]
                    {
                        typeof(byte[])
                    },
                    Array.Empty<byte>()));

        AssertInvocationThrows<InvalidDataException>(
            () =>
                Invoke<byte[]>(
                    "FramePayload",
                    new[]
                    {
                        typeof(byte[])
                    },
                    new byte[
                        LoggingWireProtocol.MaximumPayloadLength +
                        1]));

        AssertInvocationThrows<ArgumentNullException>(
            () =>
                Invoke<byte[]>(
                    "FramePayload",
                    new[]
                    {
                        typeof(byte[])
                    },
                    new object[]
                    {
                        null
                    }));
    }

    [Fact]
    public async Task ReadPayloadFrameAsyncRoundTripsAndRejectsBrokenFrames()
    {
        byte[] payload =
            Utf8(
                "{\"version\":1,\"kind\":\"loggingGet\"}");

        byte[] frame =
            Invoke<byte[]>(
                "FramePayload",
                new[]
                {
                    typeof(byte[])
                },
                payload);

        using (var stream =
            new MemoryStream(
                frame,
                false))
        {
            byte[] decoded =
                await InvokeReadPayloadFrameAsync(
                    stream);

            Assert.Equal(
                payload,
                decoded);
        }

        await Assert.ThrowsAnyAsync<IOException>(
            async () =>
            {
                using var stream =
                    new MemoryStream(
                        new byte[]
                        {
                            0x00,
                            0x00,
                            0x00
                        },
                        false);

                await InvokeReadPayloadFrameAsync(
                    stream);
            });

        await Assert.ThrowsAnyAsync<IOException>(
            async () =>
            {
                using var stream =
                    new MemoryStream(
                        new byte[]
                        {
                            0x00,
                            0x00,
                            0x00,
                            0x03,
                            0x11,
                            0x22
                        },
                        false);

                await InvokeReadPayloadFrameAsync(
                    stream);
            });

        await Assert.ThrowsAsync<InvalidDataException>(
            async () =>
            {
                using var stream =
                    new MemoryStream(
                        new byte[]
                        {
                            0x00,
                            0x00,
                            0x00,
                            0x00
                        },
                        false);

                await InvokeReadPayloadFrameAsync(
                    stream);
            });

        await Assert.ThrowsAsync<InvalidDataException>(
            async () =>
            {
                using var stream =
                    new MemoryStream(
                        new byte[]
                        {
                            0x00,
                            0x01,
                            0x00,
                            0x01
                        },
                        false);

                await InvokeReadPayloadFrameAsync(
                    stream);
            });
    }

    private static Type GetCodecType()
    {
        Type type =
            CoreAssembly.GetType(
                "MTS3.Core.LoggingProtocol.LoggingWireCodec",
                false);

        Assert.NotNull(type);

        return type;
    }

    private static MethodInfo GetCodecMethod(
        string name,
        params Type[] parameterTypes)
    {
        Type type =
            GetCodecType();

        MethodInfo method =
            type.GetMethod(
                name,
                BindingFlags.Public |
                BindingFlags.Static,
                null,
                parameterTypes,
                null);

        Assert.NotNull(method);

        return method;
    }

    private static void AssertMethod(
        Type type,
        string name,
        Type returnType,
        params Type[] parameterTypes)
    {
        MethodInfo method =
            type.GetMethod(
                name,
                BindingFlags.Public |
                BindingFlags.Static,
                null,
                parameterTypes,
                null);

        Assert.NotNull(method);

        Assert.Equal(
            returnType,
            method.ReturnType);
    }

    private static T Invoke<T>(
        string name,
        Type[] parameterTypes,
        params object[] arguments)
    {
        MethodInfo method =
            GetCodecMethod(
                name,
                parameterTypes);

        object result =
            method.Invoke(
                null,
                arguments);

        return
            Assert.IsType<T>(
                result);
    }

    private static TException
        AssertInvocationThrows<TException>(
            Action action)
        where TException : Exception
    {
        TargetInvocationException wrapper =
            Assert.Throws<TargetInvocationException>(
                action);

        Assert.NotNull(
            wrapper.InnerException);

        return
            Assert.IsType<TException>(
                wrapper.InnerException);
    }

    private static async Task<byte[]>
        InvokeReadPayloadFrameAsync(
            Stream stream)
    {
        MethodInfo method =
            GetCodecMethod(
                "ReadPayloadFrameAsync",
                typeof(Stream),
                typeof(CancellationToken));

        object result =
            method.Invoke(
                null,
                new object[]
                {
                    stream,
                    CancellationToken.None
                });

        Task<byte[]> task =
            Assert.IsType<Task<byte[]>>(
                result);

        return
            await task.ConfigureAwait(false);
    }

    private static byte[] Utf8(
        string value)
    {
        return
            Encoding.UTF8.GetBytes(
                value);
    }
}