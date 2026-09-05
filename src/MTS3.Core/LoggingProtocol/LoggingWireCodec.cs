using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace MTS3.Core.LoggingProtocol;

public static class LoggingWireCodec
{
    public static string ReadMessageKind(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(
                nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ParsedJsonShape shape =
            ReadJsonShape(
                payload,
                allowLevel: true,
                requireLevel: false,
                "Logging message");

        return shape.Kind;
    }

    public static byte[] FramePayload(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(
                nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        byte[] frame =
            new byte[
                payload.Length + 4];

        int length =
            payload.Length;

        frame[0] =
            (byte)(
                (length >> 24) &
                0xFF);

        frame[1] =
            (byte)(
                (length >> 16) &
                0xFF);

        frame[2] =
            (byte)(
                (length >> 8) &
                0xFF);

        frame[3] =
            (byte)(
                length &
                0xFF);

        Buffer.BlockCopy(
            payload,
            0,
            frame,
            4,
            payload.Length);

        return frame;
    }

    public static async Task<byte[]>
        ReadPayloadFrameAsync(
            Stream stream,
            CancellationToken cancellationToken)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(
                nameof(stream));
        }

        var prefix =
            new byte[4];

        await ReadExactlyAsync(
                stream,
                prefix,
                0,
                prefix.Length,
                "4-byte frame prefix",
                cancellationToken)
            .ConfigureAwait(false);

        int payloadLength =
            ReadBigEndianInt32(
                prefix);

        ValidatePayloadLength(
            payloadLength);

        var payload =
            new byte[payloadLength];

        await ReadExactlyAsync(
                stream,
                payload,
                0,
                payload.Length,
                "frame payload",
                cancellationToken)
            .ConfigureAwait(false);

        return payload;
    }

    public static byte[] SerializeGetRequest(
        LoggingGetRequestWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(
                nameof(message));
        }

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.GetRequestKind,
            "Logging GET request");

        return SerializeMessage(
            message);
    }

    public static LoggingGetRequestWireMessage
        DeserializeGetRequest(
            byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(
                nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ReadJsonShape(
            payload,
            allowLevel: false,
            requireLevel: false,
            "Logging GET request");

        LoggingGetRequestWireMessage message =
            DeserializeMessage<
                LoggingGetRequestWireMessage>(
                    payload,
                    "Logging GET request");

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.GetRequestKind,
            "Logging GET request");

        return message;
    }

    public static byte[] SerializeSetRequest(
        LoggingSetRequestWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(
                nameof(message));
        }

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.SetRequestKind,
            "Logging SET request");

        ValidateLevel(
            message.Level,
            "Logging SET request");

        return SerializeMessage(
            message);
    }

    public static LoggingSetRequestWireMessage
        DeserializeSetRequest(
            byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(
                nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ReadJsonShape(
            payload,
            allowLevel: true,
            requireLevel: true,
            "Logging SET request");

        LoggingSetRequestWireMessage message =
            DeserializeMessage<
                LoggingSetRequestWireMessage>(
                    payload,
                    "Logging SET request");

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.SetRequestKind,
            "Logging SET request");

        ValidateLevel(
            message.Level,
            "Logging SET request");

        return message;
    }

    public static byte[] SerializeStateResponse(
        LoggingStateResponseWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(
                nameof(message));
        }

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.StateResponseKind,
            "Logging STATE response");

        ValidateLevel(
            message.Level,
            "Logging STATE response");

        return SerializeMessage(
            message);
    }

    public static LoggingStateResponseWireMessage
        DeserializeStateResponse(
            byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(
                nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ReadJsonShape(
            payload,
            allowLevel: true,
            requireLevel: true,
            "Logging STATE response");

        LoggingStateResponseWireMessage message =
            DeserializeMessage<
                LoggingStateResponseWireMessage>(
                    payload,
                    "Logging STATE response");

        ValidateIdentity(
            message.Version,
            message.Kind,
            LoggingWireProtocol.StateResponseKind,
            "Logging STATE response");

        ValidateLevel(
            message.Level,
            "Logging STATE response");

        return message;
    }

    private static byte[] SerializeMessage<T>(
        T message)
    {
        using var payload =
            new MemoryStream();

        CreateSerializer(
                typeof(T))
            .WriteObject(
                payload,
                message);

        byte[] bytes =
            payload.ToArray();

        ValidatePayloadLength(
            bytes.Length);

        return bytes;
    }

    private static T DeserializeMessage<T>(
        byte[] payload,
        string context)
        where T : class
    {
        try
        {
            using var stream =
                new MemoryStream(
                    payload,
                    false);

            T message =
                CreateSerializer(
                        typeof(T))
                    .ReadObject(
                        stream)
                    as T
                ?? throw new SerializationException(
                    $"The payload does not contain exactly one {context} message.");

            if (stream.Position !=
                stream.Length)
            {
                throw new SerializationException(
                    $"The payload does not contain exactly one {context} message.");
            }

            return message;
        }
        catch (SerializationException ex)
        {
            throw new InvalidDataException(
                $"The {context} payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }
    }

    private static DataContractJsonSerializer
        CreateSerializer(
            Type type)
    {
        return
            new DataContractJsonSerializer(
                type);
    }

    private static ParsedJsonShape ReadJsonShape(
        byte[] payload,
        bool allowLevel,
        bool requireLevel,
        string context)
    {
        const int VersionBit = 1;
        const int KindBit = 2;
        const int LevelBit = 4;

        int seenFields = 0;
        int version = 0;
        string kind = null;
        string level = null;

        try
        {
            using XmlDictionaryReader reader =
                JsonReaderWriterFactory
                    .CreateJsonReader(
                        payload,
                        XmlDictionaryReaderQuotas.Max);

            reader.MoveToContent();

            if (
                reader.NodeType !=
                    XmlNodeType.Element ||
                !string.Equals(
                    reader.GetAttribute("type"),
                    "object",
                    StringComparison.Ordinal)
            )
            {
                throw new InvalidDataException(
                    $"The {context} payload must contain one JSON object.");
            }

            int rootDepth =
                reader.Depth;

            if (reader.IsEmptyElement)
            {
                throw new InvalidDataException(
                    $"The {context} payload is missing required fields.");
            }

            reader.ReadStartElement();

            while (true)
            {
                XmlNodeType nodeType =
                    reader.MoveToContent();

                if (
                    nodeType ==
                        XmlNodeType.EndElement &&
                    reader.Depth ==
                        rootDepth
                )
                {
                    reader.ReadEndElement();
                    break;
                }

                if (
                    nodeType !=
                        XmlNodeType.Element ||
                    reader.Depth !=
                        rootDepth + 1
                )
                {
                    throw new InvalidDataException(
                        $"The {context} payload contains an invalid JSON shape.");
                }

                string fieldName =
                    reader.LocalName;

                switch (fieldName)
                {
                    case "version":
                        RequireNotSeen(
                            seenFields,
                            VersionBit,
                            context,
                            fieldName);

                        seenFields |=
                            VersionBit;

                        version =
                            ReadIntegerElement(
                                reader,
                                context,
                                fieldName);
                        break;

                    case "kind":
                        RequireNotSeen(
                            seenFields,
                            KindBit,
                            context,
                            fieldName);

                        seenFields |=
                            KindBit;

                        kind =
                            ReadStringElement(
                                reader,
                                context,
                                fieldName);
                        break;

                    case "level":
                        if (!allowLevel)
                        {
                            throw new InvalidDataException(
                                $"The {context} payload contains unexpected field 'level'.");
                        }

                        RequireNotSeen(
                            seenFields,
                            LevelBit,
                            context,
                            fieldName);

                        seenFields |=
                            LevelBit;

                        level =
                            ReadStringElement(
                                reader,
                                context,
                                fieldName);
                        break;

                    default:
                        throw new InvalidDataException(
                            $"The {context} payload contains unexpected field '{fieldName}'.");
                }
            }

            reader.MoveToContent();

            if (!reader.EOF)
            {
                throw new InvalidDataException(
                    $"The {context} payload must contain exactly one JSON value.");
            }
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (SerializationException ex)
        {
            throw new InvalidDataException(
                $"The {context} payload contains malformed JSON.",
                ex);
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                $"The {context} payload contains malformed JSON.",
                ex);
        }

        int required =
            VersionBit |
            KindBit;

        if (requireLevel)
        {
            required |=
                LevelBit;
        }

        if (
            (seenFields & required) !=
                required
        )
        {
            throw new InvalidDataException(
                $"The {context} payload is missing required fields.");
        }

        return
            new ParsedJsonShape(
                version,
                kind,
                level);
    }

    private static void RequireNotSeen(
        int seenFields,
        int bit,
        string context,
        string fieldName)
    {
        if (
            (seenFields & bit) !=
            0
        )
        {
            throw new InvalidDataException(
                $"The {context} payload contains duplicate field '{fieldName}'.");
        }
    }

    private static int ReadIntegerElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        if (
            !string.Equals(
                reader.GetAttribute("type"),
                "number",
                StringComparison.Ordinal)
        )
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }

        string value =
            reader.ReadElementContentAsString();

        if (
            !int.TryParse(
                value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int result)
        )
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }

        return result;
    }

    private static string ReadStringElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        if (
            !string.Equals(
                reader.GetAttribute("type"),
                "string",
                StringComparison.Ordinal)
        )
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON string.");
        }

        return
            reader.ReadElementContentAsString();
    }

    private static void ValidateIdentity(
        int version,
        string kind,
        string expectedKind,
        string context)
    {
        if (
            version !=
                LoggingWireProtocol.ProtocolVersion
        )
        {
            throw new InvalidDataException(
                $"Unsupported Logging protocol version: {version}. Expected version {LoggingWireProtocol.ProtocolVersion}.");
        }

        if (
            !string.Equals(
                kind,
                expectedKind,
                StringComparison.Ordinal)
        )
        {
            throw new InvalidDataException(
                $"Unsupported {context} kind: '{kind ?? "<null>"}'. Expected '{expectedKind}'.");
        }
    }

    private static void ValidateLevel(
        string level,
        string context)
    {
        switch (level)
        {
            case "Off":
            case "Troubleshooting":
            case "Detailed":
                return;

            default:
                throw new InvalidDataException(
                    $"Unsupported {context} level: '{level ?? "<null>"}'.");
        }
    }

    private static int ReadBigEndianInt32(
        byte[] prefix)
    {
        return
            (prefix[0] << 24) |
            (prefix[1] << 16) |
            (prefix[2] << 8) |
            prefix[3];
    }

    private static void ValidatePayloadLength(
        int payloadLength)
    {
        if (
            payloadLength <= 0 ||
            payloadLength >
                LoggingWireProtocol.MaximumPayloadLength
        )
        {
            throw new InvalidDataException(
                $"Logging payload length {payloadLength} is outside the allowed range 1..{LoggingWireProtocol.MaximumPayloadLength}.");
        }
    }

    private static async Task ReadExactlyAsync(
        Stream stream,
        byte[] buffer,
        int offset,
        int count,
        string context,
        CancellationToken cancellationToken)
    {
        int remaining =
            count;

        while (remaining > 0)
        {
            int read =
                await stream
                    .ReadAsync(
                        buffer,
                        offset,
                        remaining,
                        cancellationToken)
                    .ConfigureAwait(false);

            if (read <= 0)
            {
                throw new EndOfStreamException(
                    $"The stream ended before the complete {context} was received.");
            }

            offset +=
                read;

            remaining -=
                read;
        }
    }

    private sealed class ParsedJsonShape
    {
        internal ParsedJsonShape(
            int version,
            string kind,
            string level)
        {
            Version =
                version;

            Kind =
                kind;

            Level =
                level;
        }

        internal int Version { get; }

        internal string Kind { get; }

        internal string Level { get; }
    }
}
