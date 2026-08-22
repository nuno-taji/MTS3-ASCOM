using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace MTS3.Core.FramingProtocol;

public static class FramingWireCodec
{
    public static string ReadMessageKind(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        const string context =
            "Framing message";

        ValidateSingleJsonObject(
            payload,
            context);

        bool sawKind = false;
        string? kind = null;

        try
        {
            using XmlDictionaryReader reader =
                JsonReaderWriterFactory.CreateJsonReader(
                    payload,
                    XmlDictionaryReaderQuotas.Max);

            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element ||
                    reader.Depth != 1 ||
                    !string.Equals(
                        reader.LocalName,
                        "kind",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                if (sawKind)
                {
                    throw new InvalidDataException(
                        "The Framing message payload contains duplicate field 'kind'.");
                }

                sawKind = true;

                string? jsonType =
                    reader.GetAttribute("type");

                if (!string.Equals(
                        jsonType,
                        "string",
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        "The Framing message field 'kind' must be a JSON string.");
                }

                using (XmlReader subtree =
                       reader.ReadSubtree())
                {
                    subtree.Read();

                    kind =
                        subtree.ReadElementContentAsString();
                }
            }
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                "The Framing message payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        if (!sawKind ||
            kind == null)
        {
            throw new InvalidDataException(
                "The Framing message payload is missing required field 'kind'.");
        }

        return kind;
    }
    public static byte[] FramePayload(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        int length =
            payload.Length;

        ValidatePayloadLength(length);

        var frame =
            new byte[4 + length];

        frame[0] =
            (byte)(length >> 24);

        frame[1] =
            (byte)(length >> 16);

        frame[2] =
            (byte)(length >> 8);

        frame[3] =
            (byte)length;

        Buffer.BlockCopy(
            payload,
            0,
            frame,
            4,
            length);

        return frame;
    }

    public static async Task<byte[]> ReadPayloadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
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
            ReadBigEndianInt32(prefix);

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

    public static byte[] SerializeStart(
        FramingStartWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateStartMessage(message);

        return SerializeMessage(message);
    }

    public static FramingStartWireMessage DeserializeStart(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidateJsonShape(
            payload,
            includeMotionFields: true,
            "Framing Start");

        FramingStartWireMessage message =
            DeserializeMessage<FramingStartWireMessage>(
                payload,
                "Framing Start");

        ValidateStartMessage(message);

        return message;
    }

    public static byte[] SerializeStop(
        FramingStopWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateStopMessage(message);

        return SerializeMessage(message);
    }

    public static FramingStopWireMessage DeserializeStop(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidateJsonShape(
            payload,
            includeMotionFields: false,
            "Framing Stop");

        FramingStopWireMessage message =
            DeserializeMessage<FramingStopWireMessage>(
                payload,
                "Framing Stop");

        ValidateStopMessage(message);

        return message;
    }

    public static byte[] SerializeHeartbeat(
        FramingHeartbeatWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateHeartbeatMessage(message);

        return SerializeMessage(message);
    }

    public static FramingHeartbeatWireMessage DeserializeHeartbeat(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidateJsonShape(
            payload,
            includeMotionFields: false,
            "Framing Heartbeat");

        FramingHeartbeatWireMessage message =
            DeserializeMessage<FramingHeartbeatWireMessage>(
                payload,
                "Framing Heartbeat");

        ValidateHeartbeatMessage(message);

        return message;
    }

    public static byte[] SerializeStartResult(
        FramingStartResultWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateStartResultMessage(message);

        return SerializeMessage(message);
    }

    public static FramingStartResultWireMessage DeserializeStartResult(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidateJsonShape(
            payload,
            includeMotionFields: false,
            "Framing Start Result",
            includeAcceptedField: true);

        FramingStartResultWireMessage message =
            DeserializeMessage<FramingStartResultWireMessage>(
                payload,
                "Framing Start Result");

        ValidateStartResultMessage(message);

        return message;
    }

    public static byte[] SerializeStopResult(
        FramingStopResultWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateStopResultMessage(message);

        return SerializeMessage(message);
    }

    public static FramingStopResultWireMessage DeserializeStopResult(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidateJsonShape(
            payload,
            includeMotionFields: false,
            "Framing Stop Result",
            includeAcceptedField: true);

        FramingStopResultWireMessage message =
            DeserializeMessage<FramingStopResultWireMessage>(
                payload,
                "Framing Stop Result");

        ValidateStopResultMessage(message);

        return message;
    }
    private static byte[] SerializeMessage<T>(
        T message)
    {
        using var payload =
            new MemoryStream();

        CreateSerializer(typeof(T))
            .WriteObject(
                payload,
                message);

        return payload.ToArray();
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
                CreateSerializer(typeof(T))
                    .ReadObject(stream)
                    as T
                ?? throw new SerializationException(
                    $"The payload does not contain exactly one {context} message.");

            if (stream.Position != stream.Length)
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

    private static DataContractJsonSerializer CreateSerializer(
        Type type)
    {
        return new DataContractJsonSerializer(type);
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

    private static async Task ReadExactlyAsync(
        Stream stream,
        byte[] buffer,
        int offset,
        int count,
        string description,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;

        while (totalRead < count)
        {
            int read =
                await stream.ReadAsync(
                        buffer,
                        offset + totalRead,
                        count - totalRead,
                        cancellationToken)
                    .ConfigureAwait(false);

            if (read == 0)
            {
                throw new EndOfStreamException(
                    $"The Framing frame contains a truncated {description}.");
            }

            totalRead += read;
        }
    }

    private static void ValidatePayloadLength(
        int payloadLength)
    {
        if (payloadLength < 1 ||
            payloadLength >
                FramingWireProtocol.MaximumPayloadLength)
        {
            throw new InvalidDataException(
                $"Framing payload length must be between 1 and {FramingWireProtocol.MaximumPayloadLength} bytes, but was {payloadLength}.");
        }
    }

    private static void ValidateJsonShape(
        byte[] payload,
        bool includeMotionFields,
        string context,
        bool includeAcceptedField = false)
    {
        ValidateSingleJsonObject(
            payload,
            context);

        const int versionBit = 1 << 0;
        const int kindBit = 1 << 1;
        const int framingSessionIdBit = 1 << 2;
        const int axisBit = 1 << 3;
        const int directionBit = 1 << 4;
        const int speedBit = 1 << 5;
        const int acceptedBit = 1 << 6;

        int allRequiredFields =
            versionBit |
            kindBit |
            framingSessionIdBit;

        if (includeMotionFields)
        {
            allRequiredFields |=
                axisBit |
                directionBit |
                speedBit;
        }

        if (includeAcceptedField)
        {
            allRequiredFields |=
                acceptedBit;
        }

        int seenFields = 0;
        bool sawRoot = false;

        try
        {
            using XmlDictionaryReader reader =
                JsonReaderWriterFactory.CreateJsonReader(
                    payload,
                    XmlDictionaryReaderQuotas.Max);

            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                string? jsonType =
                    reader.GetAttribute("type");

                if (reader.Depth == 0)
                {
                    sawRoot = true;

                    if (!string.Equals(
                            jsonType,
                            "object",
                            StringComparison.Ordinal))
                    {
                        throw new InvalidDataException(
                            $"The {context} payload must contain a JSON object.");
                    }

                    continue;
                }

                if (reader.Depth != 1)
                {
                    continue;
                }

                string fieldName =
                    reader.LocalName;

                int fieldBit;
                string expectedType;
                bool requireInteger = false;

                switch (fieldName)
                {
                    case "version":
                        fieldBit = versionBit;
                        expectedType = "number";
                        requireInteger = true;
                        break;

                    case "kind":
                        fieldBit = kindBit;
                        expectedType = "string";
                        break;

                    case "framingSessionId":
                        fieldBit = framingSessionIdBit;
                        expectedType = "string";
                        break;

                    case "axis" when includeMotionFields:
                        fieldBit = axisBit;
                        expectedType = "string";
                        break;

                    case "direction" when includeMotionFields:
                        fieldBit = directionBit;
                        expectedType = "string";
                        break;

                    case "speed" when includeMotionFields:
                        fieldBit = speedBit;
                        expectedType = "string";
                        break;

                    case "accepted" when includeAcceptedField:
                        fieldBit = acceptedBit;
                        expectedType = "boolean";
                        break;

                    default:
                        continue;
                }

                if ((seenFields & fieldBit) != 0)
                {
                    throw new InvalidDataException(
                        $"The {context} payload contains duplicate field '{fieldName}'.");
                }

                seenFields |= fieldBit;

                if (!string.Equals(
                        jsonType,
                        expectedType,
                        StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        $"The {context} field '{fieldName}' must be a JSON {expectedType}.");
                }

                if (requireInteger)
                {
                    ValidateIntegerValue(
                        reader,
                        context,
                        fieldName);
                }
            }
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                $"The {context} payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        if (!sawRoot)
        {
            throw new InvalidDataException(
                $"The {context} payload must contain exactly one JSON object.");
        }

        if (seenFields != allRequiredFields)
        {
            throw new InvalidDataException(
                $"The {context} payload is missing one or more required version 1 fields.");
        }
    }

    private static void ValidateSingleJsonObject(
        byte[] payload,
        string context)
    {
        int index = 0;

        while (index < payload.Length &&
               IsJsonWhitespace(payload[index]))
        {
            index++;
        }

        if (index >= payload.Length ||
            payload[index] != (byte)'{')
        {
            throw new InvalidDataException(
                $"The {context} payload must contain exactly one JSON object.");
        }

        int depth = 0;
        bool inString = false;
        bool escaped = false;

        for (; index < payload.Length; index++)
        {
            byte value =
                payload[index];

            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                    continue;
                }

                if (value == (byte)'\\')
                {
                    escaped = true;
                    continue;
                }

                if (value == (byte)'"')
                {
                    inString = false;
                }

                continue;
            }

            if (value == (byte)'"')
            {
                inString = true;
                continue;
            }

            if (value == (byte)'{' ||
                value == (byte)'[')
            {
                depth++;
                continue;
            }

            if (value != (byte)'}' &&
                value != (byte)']')
            {
                continue;
            }

            depth--;

            if (depth < 0)
            {
                throw new InvalidDataException(
                    $"The {context} payload must contain exactly one JSON object.");
            }

            if (depth != 0)
            {
                continue;
            }

            index++;

            while (index < payload.Length &&
                   IsJsonWhitespace(payload[index]))
            {
                index++;
            }

            if (index != payload.Length)
            {
                throw new InvalidDataException(
                    $"The {context} payload must contain exactly one JSON object.");
            }

            return;
        }

        throw new InvalidDataException(
            $"The {context} payload must contain exactly one JSON object.");
    }

    private static bool IsJsonWhitespace(
        byte value)
    {
        return value == (byte)' ' ||
               value == (byte)'\t' ||
               value == (byte)'\r' ||
               value == (byte)'\n';
    }

    private static void ValidateIntegerValue(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        string value;

        using (XmlReader subtree =
               reader.ReadSubtree())
        {
            subtree.Read();

            value =
                subtree.ReadElementContentAsString();
        }

        if (!int.TryParse(
                value,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out _))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }
    }

    private static void ValidateStartMessage(
        FramingStartWireMessage message)
    {
        ValidateIdentity(
            message.Version,
            message.Kind,
            FramingWireProtocol.StartKind,
            message.FramingSessionId,
            "Framing Start");

        switch (message.Axis)
        {
            case FramingWireProtocol.AxisPrimary:
            case FramingWireProtocol.AxisSecondary:
                break;

            default:
                throw new InvalidDataException(
                    $"Unsupported Framing axis: '{message.Axis ?? "<null>"}'.");
        }

        switch (message.Direction)
        {
            case FramingWireProtocol.DirectionPositive:
            case FramingWireProtocol.DirectionNegative:
                break;

            default:
                throw new InvalidDataException(
                    $"Unsupported Framing direction: '{message.Direction ?? "<null>"}'.");
        }

        switch (message.Speed)
        {
            case FramingWireProtocol.SpeedFine:
            case FramingWireProtocol.SpeedFast:
                break;

            default:
                throw new InvalidDataException(
                    $"Unsupported Framing speed: '{message.Speed ?? "<null>"}'.");
        }
    }

    private static void ValidateStopMessage(
        FramingStopWireMessage message)
    {
        ValidateIdentity(
            message.Version,
            message.Kind,
            FramingWireProtocol.StopKind,
            message.FramingSessionId,
            "Framing Stop");
    }

    private static void ValidateHeartbeatMessage(
        FramingHeartbeatWireMessage message)
    {
        ValidateIdentity(
            message.Version,
            message.Kind,
            FramingWireProtocol.HeartbeatKind,
            message.FramingSessionId,
            "Framing Heartbeat");
    }

    private static void ValidateStartResultMessage(
        FramingStartResultWireMessage message)
    {
        ValidateIdentity(
            message.Version,
            message.Kind,
            FramingWireProtocol.StartResultKind,
            message.FramingSessionId,
            "Framing Start Result");
    }

    private static void ValidateStopResultMessage(
        FramingStopResultWireMessage message)
    {
        ValidateIdentity(
            message.Version,
            message.Kind,
            FramingWireProtocol.StopResultKind,
            message.FramingSessionId,
            "Framing Stop Result");
    }
    private static void ValidateIdentity(
        int version,
        string kind,
        string expectedKind,
        string framingSessionId,
        string context)
    {
        if (version != FramingWireProtocol.ProtocolVersion)
        {
            throw new InvalidDataException(
                $"Unsupported Framing protocol version: {version}. Expected version {FramingWireProtocol.ProtocolVersion}.");
        }

        if (!string.Equals(
                kind,
                expectedKind,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported {context} message kind: '{kind ?? "<null>"}'. Expected '{expectedKind}'.");
        }

        if (string.IsNullOrEmpty(framingSessionId) ||
            !Guid.TryParseExact(
                framingSessionId,
                "D",
                out Guid parsedSessionId) ||
            parsedSessionId == Guid.Empty ||
            !string.Equals(
                parsedSessionId.ToString("D"),
                framingSessionId,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "The framingSessionId value must be a non-empty GUID in D format.");
        }
    }
}
