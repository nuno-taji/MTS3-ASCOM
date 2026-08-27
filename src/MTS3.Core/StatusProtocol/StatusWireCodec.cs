using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace MTS3.Core.StatusProtocol;

public static class StatusWireCodec
{
    public static byte[] SerializeStatus(StatusWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateMessage(message);

        using var payload = new MemoryStream();
        CreateSerializer().WriteObject(payload, message);
        byte[] bytes = payload.ToArray();
        ValidatePayloadLength(bytes.Length);
        return bytes;
    }

    public static StatusWireMessage DeserializeStatus(byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidatePayloadLength(payload.Length);
        ValidateJsonShape(payload);

        StatusWireMessage message;

        try
        {
            using var stream = new MemoryStream(payload, false);
            message = CreateSerializer().ReadObject(stream) as StatusWireMessage
                ?? throw new SerializationException(
                    "The payload does not contain exactly one status message.");

            if (stream.Position != stream.Length)
            {
                throw new SerializationException(
                    "The payload does not contain exactly one status message.");
            }
        }
        catch (SerializationException ex)
        {
            throw new InvalidDataException(
                "The status payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        ValidateMessage(message);
        return message;
    }

    public static byte[] FramePayload(byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        int length = payload.Length;
        ValidatePayloadLength(length);

        var frame = new byte[4 + length];
        frame[0] = (byte)(length >> 24);
        frame[1] = (byte)(length >> 16);
        frame[2] = (byte)(length >> 8);
        frame[3] = (byte)length;
        Buffer.BlockCopy(payload, 0, frame, 4, length);
        return frame;
    }

    public static StatusWireMessage ReadFrame(Stream stream)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        var prefix = new byte[4];
        ReadExactly(stream, prefix, 0, prefix.Length, "4-byte frame prefix");

        int payloadLength = ReadBigEndianInt32(prefix);
        ValidatePayloadLength(payloadLength);

        var payload = new byte[payloadLength];
        ReadExactly(stream, payload, 0, payload.Length, "frame payload");
        return DeserializeStatus(payload);
    }

    public static async Task<StatusWireMessage> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        var prefix = new byte[4];
        await ReadExactlyAsync(
                stream,
                prefix,
                0,
                prefix.Length,
                "4-byte frame prefix",
                cancellationToken)
            .ConfigureAwait(false);

        int payloadLength = ReadBigEndianInt32(prefix);
        ValidatePayloadLength(payloadLength);

        var payload = new byte[payloadLength];
        await ReadExactlyAsync(
                stream,
                payload,
                0,
                payload.Length,
                "frame payload",
                cancellationToken)
            .ConfigureAwait(false);

        return DeserializeStatus(payload);
    }

    private static DataContractJsonSerializer CreateSerializer()
    {
        return new DataContractJsonSerializer(
            typeof(StatusWireMessage));
    }

    private static void ValidateJsonShape(byte[] payload)
    {
        const int allRequiredFields = (1 << 9) - 1;
        int seenFields = 0;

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

                string? jsonType = reader.GetAttribute("type");

                if (reader.Depth == 0)
                {
                    if (!string.Equals(
                            jsonType,
                            "object",
                            StringComparison.Ordinal))
                    {
                        throw new InvalidDataException(
                            "The status payload must contain a JSON object.");
                    }

                    continue;
                }

                if (reader.Depth != 1)
                {
                    continue;
                }

                string fieldName = reader.LocalName;
                int fieldBit;
                string expectedType;
                bool requireInteger = false;

                switch (fieldName)
                {
                    case "version": fieldBit = 1 << 0; expectedType = "number"; requireInteger = true; break;
                    case "kind": fieldBit = 1 << 1; expectedType = "string"; break;
                    case "capturedUtc": fieldBit = 1 << 2; expectedType = "string"; break;
                    case "connectedAscomClientCount": fieldBit = 1 << 3; expectedType = "number"; requireInteger = true; break;
                    case "configuredComPort": fieldBit = 1 << 4; expectedType = "string"; break;
                    case "cachedHardwareConnected": fieldBit = 1 << 5; expectedType = "boolean"; break;
                    case "gotoState": fieldBit = 1 << 6; expectedType = "string"; break;
                    case "moveAxisState": fieldBit = 1 << 7; expectedType = "string"; break;
                    case "isCachedMotionActive": fieldBit = 1 << 8; expectedType = "boolean"; break;
                    case "publicMotion": fieldBit = 1 << 9; expectedType = "string"; break;
                    case "communicationSynchronized": fieldBit = 1 << 10; expectedType = "boolean"; break;
                    default: continue;
                }

                if ((seenFields & fieldBit) != 0)
                {
                    throw new InvalidDataException(
                        $"The status payload contains duplicate field '{fieldName}'.");
                }

                seenFields |= fieldBit;
                bool allowsNull =
                    fieldName == "configuredComPort" ||
                    fieldName == "communicationSynchronized";

                bool typeMatches =
                    string.Equals(jsonType, expectedType, StringComparison.Ordinal) ||
                    (allowsNull &&
                     string.Equals(jsonType, "null", StringComparison.Ordinal));

                if (!typeMatches)
                {
                    string requiredType = allowsNull
                        ? $"a JSON {expectedType} or null"
                        : $"a JSON {expectedType}";
                    throw new InvalidDataException(
                        $"The status field '{fieldName}' must be {requiredType}.");
                }

                if (requireInteger)
                {
                    ValidateIntegerValue(fieldName, reader);
                }
            }
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                "The status payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        if ((seenFields & allRequiredFields) != allRequiredFields)
        {
            throw new InvalidDataException(
                "The status payload is missing one or more required version 1 fields.");
        }
    }

    private static void ValidateIntegerValue(
        string fieldName,
        XmlDictionaryReader reader)
    {
        string value;

        using (XmlReader subtree = reader.ReadSubtree())
        {
            subtree.Read();
            value = subtree.ReadElementContentAsString();
        }

        if (!int.TryParse(
                value,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out _))
        {
            throw new InvalidDataException(
                $"The status field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }
    }

    private static void ValidateMessage(StatusWireMessage message)
    {
        if (message.Version != StatusWireProtocol.ProtocolVersion)
        {
            throw new InvalidDataException(
                $"Unsupported status protocol version: {message.Version}. Expected version {StatusWireProtocol.ProtocolVersion}.");
        }

        if (!string.Equals(
                message.Kind,
                StatusWireProtocol.StatusKind,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported status message kind: '{message.Kind ?? "<null>"}'. Expected '{StatusWireProtocol.StatusKind}'.");
        }

        if (string.IsNullOrEmpty(message.CapturedUtc) ||
            !DateTime.TryParseExact(
                message.CapturedUtc,
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTime capturedUtc) ||
            capturedUtc.Kind != DateTimeKind.Utc)
        {
            throw new InvalidDataException(
                "The capturedUtc value must be a valid UTC round-trip timestamp.");
        }

        ValidateGotoState(message.GotoState);
        ValidateMoveAxisState(message.MoveAxisState);

        if (message.PublicMotion != null)
        {
            ValidatePublicMotion(message.PublicMotion);
        }
    }

    private static void ValidateGotoState(string state)
    {
        switch (state)
        {
            case StatusWireProtocol.GotoUnknown:
            case StatusWireProtocol.GotoIdle:
            case StatusWireProtocol.GotoStarting:
            case StatusWireProtocol.GotoMoving:
            case StatusWireProtocol.GotoSettling:
            case StatusWireProtocol.GotoStopping:
                return;
            default:
                throw new InvalidDataException(
                    $"Unsupported GOTO state: '{state ?? "<null>"}'.");
        }
    }

    private static void ValidateMoveAxisState(string state)
    {
        switch (state)
        {
            case StatusWireProtocol.MoveAxisUnknown:
            case StatusWireProtocol.MoveAxisIdle:
            case StatusWireProtocol.MoveAxisPrimaryPositive:
            case StatusWireProtocol.MoveAxisPrimaryNegative:
            case StatusWireProtocol.MoveAxisPrimaryStopping:
            case StatusWireProtocol.MoveAxisSecondaryPositive:
            case StatusWireProtocol.MoveAxisSecondaryNegative:
            case StatusWireProtocol.MoveAxisSecondaryStopping:
                return;
            default:
                throw new InvalidDataException(
                    $"Unsupported MoveAxis state: '{state ?? "<null>"}'.");
        }
    }

    private static void ValidatePublicMotion(string motion)
    {
        switch (motion)
        {
            case StatusWireProtocol.PublicMotionUnknown:
            case StatusWireProtocol.PublicMotionTracking:
            case StatusWireProtocol.PublicMotionGoto:
            case StatusWireProtocol.PublicMotionManualSlew:
            case StatusWireProtocol.PublicMotionFraming:
            case StatusWireProtocol.PublicMotionStopping:
                return;
            default:
                throw new InvalidDataException(
                    $"Unsupported public motion: '{motion ?? "<null>"}'.");
        }
    }

    private static int ReadBigEndianInt32(byte[] prefix)
    {
        return
            (prefix[0] << 24) |
            (prefix[1] << 16) |
            (prefix[2] << 8) |
            prefix[3];
    }

    private static void ValidatePayloadLength(int payloadLength)
    {
        if (payloadLength < 1 ||
            payloadLength > StatusWireProtocol.MaximumPayloadLength)
        {
            throw new InvalidDataException(
                $"Status payload length must be between 1 and {StatusWireProtocol.MaximumPayloadLength} bytes, but was {payloadLength}.");
        }
    }

    private static void ReadExactly(
        Stream stream,
        byte[] buffer,
        int offset,
        int count,
        string description)
    {
        int totalRead = 0;

        while (totalRead < count)
        {
            int read = stream.Read(
                buffer,
                offset + totalRead,
                count - totalRead);

            if (read == 0)
            {
                throw new EndOfStreamException(
                    $"The status frame contains a truncated {description}.");
            }

            totalRead += read;
        }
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
            int read = await stream.ReadAsync(
                    buffer,
                    offset + totalRead,
                    count - totalRead,
                    cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                throw new EndOfStreamException(
                    $"The status frame contains a truncated {description}.");
            }

            totalRead += read;
        }
    }
}
