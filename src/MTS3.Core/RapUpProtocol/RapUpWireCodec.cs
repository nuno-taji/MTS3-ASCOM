using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;
using MTS3.Core.StatusProtocol;

namespace MTS3.Core.RapUpProtocol;

public static class RapUpWireCodec
{
    public static byte[] FramePayload(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        int length = payload.Length;

        ValidatePayloadLength(length);

        var frame =
            new byte[4 + length];

        frame[0] = (byte)(length >> 24);
        frame[1] = (byte)(length >> 16);
        frame[2] = (byte)(length >> 8);
        frame[3] = (byte)length;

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

    public static byte[] SerializeSnapshotRequest(
        RapUpSnapshotRequestWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateRequestMessage(message);

        using var payload = new MemoryStream();

        CreateSerializer(
            typeof(RapUpSnapshotRequestWireMessage))
            .WriteObject(
                payload,
                message);

        byte[] bytes =
            payload.ToArray();

        ValidatePayloadLength(
            bytes.Length);

        return bytes;
    }

    public static RapUpSnapshotRequestWireMessage DeserializeSnapshotRequest(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ValidateRequestJsonShape(payload);

        RapUpSnapshotRequestWireMessage message;

        try
        {
            using var stream =
                new MemoryStream(
                    payload,
                    false);

            message =
                CreateSerializer(
                    typeof(RapUpSnapshotRequestWireMessage))
                    .ReadObject(stream)
                    as RapUpSnapshotRequestWireMessage
                ?? throw new SerializationException(
                    "The payload does not contain exactly one Rap-up snapshot request.");

            if (stream.Position != stream.Length)
            {
                throw new SerializationException(
                    "The payload does not contain exactly one Rap-up snapshot request.");
            }
        }
        catch (SerializationException ex)
        {
            throw new InvalidDataException(
                "The Rap-up request payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        ValidateRequestMessage(message);

        return message;
    }

    public static byte[] SerializeSnapshotResponse(
        RapUpSnapshotResponseWireMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        ValidateResponseMessage(message);

        using var payload = new MemoryStream();

        CreateSerializer(
            typeof(RapUpSnapshotResponseWireMessage))
            .WriteObject(
                payload,
                message);

        byte[] bytes =
            payload.ToArray();

        ValidatePayloadLength(
            bytes.Length);

        return bytes;
    }

    public static RapUpSnapshotResponseWireMessage DeserializeSnapshotResponse(
        byte[] payload)
    {
        if (payload == null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        ValidatePayloadLength(
            payload.Length);

        ValidateResponseJsonShape(payload);

        RapUpSnapshotResponseWireMessage message;

        try
        {
            using var stream =
                new MemoryStream(
                    payload,
                    false);

            message =
                CreateSerializer(
                    typeof(RapUpSnapshotResponseWireMessage))
                    .ReadObject(stream)
                    as RapUpSnapshotResponseWireMessage
                ?? throw new SerializationException(
                    "The payload does not contain exactly one Rap-up snapshot response.");

            if (stream.Position != stream.Length)
            {
                throw new SerializationException(
                    "The payload does not contain exactly one Rap-up snapshot response.");
            }
        }
        catch (SerializationException ex)
        {
            throw new InvalidDataException(
                "The Rap-up response payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }

        ValidateResponseMessage(message);

        return message;
    }

    private static DataContractJsonSerializer CreateSerializer(
        Type type)
    {
        return new DataContractJsonSerializer(type);
    }

    private static void ValidateRequestJsonShape(
        byte[] payload)
    {
        ValidateSingleJsonValue(
            payload,
            "Rap-up request");

        try
        {
            using XmlDictionaryReader reader =
                JsonReaderWriterFactory.CreateJsonReader(
                    payload,
                    XmlDictionaryReaderQuotas.Max);

            reader.MoveToContent();

            ValidateObjectType(
                reader,
                "Rap-up request");

            const int versionBit = 1 << 0;
            const int kindBit = 1 << 1;
            const int allRequiredFields =
                versionBit |
                kindBit;

            int seenFields = 0;

            ReadObjectStart(reader);

            while (MoveToNextObjectField(reader))
            {
                string fieldName =
                    reader.LocalName;

                int fieldBit;

                switch (fieldName)
                {
                    case "version":
                        fieldBit = versionBit;
                        break;

                    case "kind":
                        fieldBit = kindBit;
                        break;

                    default:
                        reader.Skip();
                        continue;
                }

                RejectDuplicateField(
                    seenFields,
                    fieldBit,
                    "Rap-up request",
                    fieldName);

                seenFields |= fieldBit;

                switch (fieldName)
                {
                    case "version":
                        ValidateIntegerElement(
                            reader,
                            "Rap-up request",
                            fieldName);
                        break;

                    case "kind":
                        ValidateRequiredStringElement(
                            reader,
                            "Rap-up request",
                            fieldName);
                        break;
                }
            }

            ReadObjectEnd(reader);

            if (seenFields != allRequiredFields)
            {
                throw new InvalidDataException(
                    "The Rap-up request payload is missing one or more required version 1 fields.");
            }

            ValidateDocumentEnd(
                reader,
                "Rap-up request");
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                "The Rap-up request payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }
    }

    private static void ValidateResponseJsonShape(
        byte[] payload)
    {
        ValidateSingleJsonValue(
            payload,
            "Rap-up response");

        try
        {
            using XmlDictionaryReader reader =
                JsonReaderWriterFactory.CreateJsonReader(
                    payload,
                    XmlDictionaryReaderQuotas.Max);

            reader.MoveToContent();

            ValidateObjectType(
                reader,
                "Rap-up response");

            const int versionBit = 1 << 0;
            const int kindBit = 1 << 1;
            const int incidentsBit = 1 << 2;
            const int allRequiredFields =
                versionBit |
                kindBit |
                incidentsBit;

            int seenFields = 0;

            ReadObjectStart(reader);

            while (MoveToNextObjectField(reader))
            {
                string fieldName =
                    reader.LocalName;

                int fieldBit;

                switch (fieldName)
                {
                    case "version":
                        fieldBit = versionBit;
                        break;

                    case "kind":
                        fieldBit = kindBit;
                        break;

                    case "incidents":
                        fieldBit = incidentsBit;
                        break;

                    default:
                        reader.Skip();
                        continue;
                }

                RejectDuplicateField(
                    seenFields,
                    fieldBit,
                    "Rap-up response",
                    fieldName);

                seenFields |= fieldBit;

                switch (fieldName)
                {
                    case "version":
                        ValidateIntegerElement(
                            reader,
                            "Rap-up response",
                            fieldName);
                        break;

                    case "kind":
                        ValidateRequiredStringElement(
                            reader,
                            "Rap-up response",
                            fieldName);
                        break;

                    case "incidents":
                        ValidateIncidentArray(
                            reader);
                        break;
                }
            }

            ReadObjectEnd(reader);

            if (seenFields != allRequiredFields)
            {
                throw new InvalidDataException(
                    "The Rap-up response payload is missing one or more required version 1 fields.");
            }

            ValidateDocumentEnd(
                reader,
                "Rap-up response");
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException(
                "The Rap-up response payload contains malformed JSON or does not match the version 1 contract.",
                ex);
        }
    }

    private static void ValidateIncidentArray(
        XmlDictionaryReader reader)
    {
        ValidateArrayType(
            reader,
            "Rap-up incidents");

        bool isEmpty =
            reader.IsEmptyElement;

        reader.ReadStartElement();

        if (isEmpty)
        {
            return;
        }

        while (true)
        {
            reader.MoveToContent();

            if (reader.NodeType == XmlNodeType.EndElement)
            {
                reader.ReadEndElement();
                return;
            }

            if (reader.NodeType != XmlNodeType.Element ||
                !string.Equals(
                    reader.LocalName,
                    "item",
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "The Rap-up incidents field must contain only JSON object elements.");
            }

            ValidateIncidentObject(reader);
        }
    }

    private static void ValidateIncidentObject(
        XmlDictionaryReader reader)
    {
        ValidateObjectType(
            reader,
            "Rap-up incident");

        const int capturedUtcBit = 1 << 0;
        const int issueCodeBit = 1 << 1;
        const int detailBit = 1 << 2;
        const int statusAtIncidentBit = 1 << 3;
        const int beforeIncidentBit = 1 << 4;
        const int afterIncidentBit = 1 << 5;

        const int allRequiredFields =
            capturedUtcBit |
            issueCodeBit |
            detailBit |
            statusAtIncidentBit |
            beforeIncidentBit |
            afterIncidentBit;

        int seenFields = 0;

        ReadObjectStart(reader);

        while (MoveToNextObjectField(reader))
        {
            string fieldName =
                reader.LocalName;

            int fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                    fieldBit = capturedUtcBit;
                    break;

                case "issueCode":
                    fieldBit = issueCodeBit;
                    break;

                case "detail":
                    fieldBit = detailBit;
                    break;

                case "statusAtIncident":
                    fieldBit = statusAtIncidentBit;
                    break;

                case "beforeIncident":
                    fieldBit = beforeIncidentBit;
                    break;

                case "afterIncident":
                    fieldBit = afterIncidentBit;
                    break;

                default:
                    reader.Skip();
                    continue;
            }

            RejectDuplicateField(
                seenFields,
                fieldBit,
                "Rap-up incident",
                fieldName);

            seenFields |= fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                case "issueCode":
                    ValidateRequiredStringElement(
                        reader,
                        "Rap-up incident",
                        fieldName);
                    break;

                case "detail":
                    ValidateNullableStringElement(
                        reader,
                        "Rap-up incident",
                        fieldName);
                    break;

                case "statusAtIncident":
                    ValidateNullableStatusObject(
                        reader);
                    break;

                case "beforeIncident":
                case "afterIncident":
                    ValidateNullableEventArray(
                        reader,
                        fieldName);
                    break;
            }
        }

        ReadObjectEnd(reader);

        if (seenFields != allRequiredFields)
        {
            throw new InvalidDataException(
                "A Rap-up incident is missing one or more required version 1 fields.");
        }
    }

    private static void ValidateNullableStatusObject(
        XmlDictionaryReader reader)
    {
        string? jsonType =
            reader.GetAttribute("type");

        if (string.Equals(
                jsonType,
                "null",
                StringComparison.Ordinal))
        {
            reader.Skip();
            return;
        }

        ValidateStatusObject(reader);
    }

    private static void ValidateStatusObject(
        XmlDictionaryReader reader)
    {
        ValidateObjectType(
            reader,
            "Rap-up statusAtIncident");

        const int capturedUtcBit = 1 << 0;
        const int clientCountBit = 1 << 1;
        const int configuredComPortBit = 1 << 2;
        const int cachedHardwareConnectedBit = 1 << 3;
        const int gotoStateBit = 1 << 4;
        const int moveAxisStateBit = 1 << 5;
        const int isCachedMotionActiveBit = 1 << 6;

        const int allRequiredFields =
            capturedUtcBit |
            clientCountBit |
            configuredComPortBit |
            cachedHardwareConnectedBit |
            gotoStateBit |
            moveAxisStateBit |
            isCachedMotionActiveBit;

        int seenFields = 0;

        ReadObjectStart(reader);

        while (MoveToNextObjectField(reader))
        {
            string fieldName =
                reader.LocalName;

            int fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                    fieldBit = capturedUtcBit;
                    break;

                case "connectedAscomClientCount":
                    fieldBit = clientCountBit;
                    break;

                case "configuredComPort":
                    fieldBit = configuredComPortBit;
                    break;

                case "cachedHardwareConnected":
                    fieldBit = cachedHardwareConnectedBit;
                    break;

                case "gotoState":
                    fieldBit = gotoStateBit;
                    break;

                case "moveAxisState":
                    fieldBit = moveAxisStateBit;
                    break;

                case "isCachedMotionActive":
                    fieldBit = isCachedMotionActiveBit;
                    break;

                default:
                    reader.Skip();
                    continue;
            }

            RejectDuplicateField(
                seenFields,
                fieldBit,
                "Rap-up statusAtIncident",
                fieldName);

            seenFields |= fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                case "gotoState":
                case "moveAxisState":
                    ValidateRequiredStringElement(
                        reader,
                        "Rap-up statusAtIncident",
                        fieldName);
                    break;

                case "connectedAscomClientCount":
                    ValidateIntegerElement(
                        reader,
                        "Rap-up statusAtIncident",
                        fieldName);
                    break;

                case "configuredComPort":
                    ValidateNullableStringElement(
                        reader,
                        "Rap-up statusAtIncident",
                        fieldName);
                    break;

                case "cachedHardwareConnected":
                case "isCachedMotionActive":
                    ValidateBooleanElement(
                        reader,
                        "Rap-up statusAtIncident",
                        fieldName);
                    break;
            }
        }

        ReadObjectEnd(reader);

        if (seenFields != allRequiredFields)
        {
            throw new InvalidDataException(
                "A Rap-up statusAtIncident object is missing one or more required version 1 fields.");
        }
    }

    private static void ValidateNullableEventArray(
        XmlDictionaryReader reader,
        string fieldName)
    {
        string? jsonType =
            reader.GetAttribute("type");

        if (string.Equals(
                jsonType,
                "null",
                StringComparison.Ordinal))
        {
            reader.Skip();
            return;
        }

        ValidateArrayType(
            reader,
            $"Rap-up {fieldName}");

        bool isEmpty =
            reader.IsEmptyElement;

        reader.ReadStartElement();

        if (isEmpty)
        {
            return;
        }

        while (true)
        {
            reader.MoveToContent();

            if (reader.NodeType == XmlNodeType.EndElement)
            {
                reader.ReadEndElement();
                return;
            }

            if (reader.NodeType != XmlNodeType.Element ||
                !string.Equals(
                    reader.LocalName,
                    "item",
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"The Rap-up {fieldName} field must contain only JSON object elements.");
            }

            ValidateEventContextObject(
                reader,
                fieldName);
        }
    }

    private static void ValidateEventContextObject(
        XmlDictionaryReader reader,
        string arrayName)
    {
        ValidateObjectType(
            reader,
            $"Rap-up {arrayName} event");

        const int capturedUtcBit = 1 << 0;
        const int categoryBit = 1 << 1;
        const int codeBit = 1 << 2;
        const int detailBit = 1 << 3;

        const int allRequiredFields =
            capturedUtcBit |
            categoryBit |
            codeBit |
            detailBit;

        int seenFields = 0;

        ReadObjectStart(reader);

        while (MoveToNextObjectField(reader))
        {
            string fieldName =
                reader.LocalName;

            int fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                    fieldBit = capturedUtcBit;
                    break;

                case "category":
                    fieldBit = categoryBit;
                    break;

                case "code":
                    fieldBit = codeBit;
                    break;

                case "detail":
                    fieldBit = detailBit;
                    break;

                default:
                    reader.Skip();
                    continue;
            }

            RejectDuplicateField(
                seenFields,
                fieldBit,
                $"Rap-up {arrayName} event",
                fieldName);

            seenFields |= fieldBit;

            switch (fieldName)
            {
                case "capturedUtc":
                case "category":
                case "code":
                    ValidateRequiredStringElement(
                        reader,
                        $"Rap-up {arrayName} event",
                        fieldName);
                    break;

                case "detail":
                    ValidateNullableStringElement(
                        reader,
                        $"Rap-up {arrayName} event",
                        fieldName);
                    break;
            }
        }

        ReadObjectEnd(reader);

        if (seenFields != allRequiredFields)
        {
            throw new InvalidDataException(
                $"A Rap-up {arrayName} event is missing one or more required version 1 fields.");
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
                    $"The Rap-up frame contains a truncated {description}.");
            }

            totalRead += read;
        }
    }

    private static void ValidatePayloadLength(
        int payloadLength)
    {
        if (payloadLength < 1 ||
            payloadLength > RapUpWireProtocol.MaximumPayloadLength)
        {
            throw new InvalidDataException(
                $"Rap-up payload length must be between 1 and {RapUpWireProtocol.MaximumPayloadLength} bytes, but was {payloadLength}.");
        }
    }

    private static void ValidateSingleJsonValue(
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
        bool rootClosed = false;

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

            if (value == (byte)'}' ||
                value == (byte)']')
            {
                depth--;

                if (depth < 0)
                {
                    throw new InvalidDataException(
                        $"The {context} payload must contain exactly one JSON object.");
                }

                if (depth == 0)
                {
                    index++;
                    rootClosed = true;
                    break;
                }
            }
        }

        if (!rootClosed)
        {
            throw new InvalidDataException(
                $"The {context} payload must contain exactly one JSON object.");
        }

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
    }

    private static bool IsJsonWhitespace(
        byte value)
    {
        return value == 0x20 ||
            value == 0x09 ||
            value == 0x0A ||
            value == 0x0D;
    }

    private static void ValidateObjectType(
        XmlDictionaryReader reader,
        string context)
    {
        if (reader.NodeType != XmlNodeType.Element ||
            !string.Equals(
                reader.GetAttribute("type"),
                "object",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} payload element must be a JSON object.");
        }
    }

    private static void ValidateArrayType(
        XmlDictionaryReader reader,
        string context)
    {
        if (reader.NodeType != XmlNodeType.Element ||
            !string.Equals(
                reader.GetAttribute("type"),
                "array",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} field must be a JSON array.");
        }
    }

    private static void ValidateRequiredStringElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        if (!string.Equals(
                reader.GetAttribute("type"),
                "string",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON string.");
        }

        reader.Skip();
    }

    private static void ValidateNullableStringElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        string? jsonType =
            reader.GetAttribute("type");

        if (!string.Equals(
                jsonType,
                "string",
                StringComparison.Ordinal) &&
            !string.Equals(
                jsonType,
                "null",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON string or null.");
        }

        reader.Skip();
    }

    private static void ValidateBooleanElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        if (!string.Equals(
                reader.GetAttribute("type"),
                "boolean",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON boolean.");
        }

        reader.Skip();
    }

    private static void ValidateIntegerElement(
        XmlDictionaryReader reader,
        string context,
        string fieldName)
    {
        if (!string.Equals(
                reader.GetAttribute("type"),
                "number",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }

        string value =
            reader.ReadElementContentAsString();

        if (!int.TryParse(
                value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out _))
        {
            throw new InvalidDataException(
                $"The {context} field '{fieldName}' must be a JSON number representing an Int32 integer.");
        }
    }

    private static void RejectDuplicateField(
        int seenFields,
        int fieldBit,
        string context,
        string fieldName)
    {
        if ((seenFields & fieldBit) != 0)
        {
            throw new InvalidDataException(
                $"The {context} payload contains duplicate field '{fieldName}'.");
        }
    }

    private static void ReadObjectStart(
        XmlDictionaryReader reader)
    {
        reader.ReadStartElement();
    }

    private static bool MoveToNextObjectField(
        XmlDictionaryReader reader)
    {
        reader.MoveToContent();

        if (reader.NodeType == XmlNodeType.EndElement)
        {
            return false;
        }

        if (reader.NodeType != XmlNodeType.Element)
        {
            throw new InvalidDataException(
                "A Rap-up JSON object contains an invalid member.");
        }

        return true;
    }

    private static void ReadObjectEnd(
        XmlDictionaryReader reader)
    {
        reader.ReadEndElement();
    }

    private static void ValidateDocumentEnd(
        XmlDictionaryReader reader,
        string context)
    {
        reader.MoveToContent();

        if (!reader.EOF)
        {
            throw new InvalidDataException(
                $"The {context} payload must contain exactly one JSON object.");
        }
    }

    private static void ValidateRequestMessage(
        RapUpSnapshotRequestWireMessage message)
    {
        if (message.Version != RapUpWireProtocol.ProtocolVersion)
        {
            throw new InvalidDataException(
                $"Unsupported Rap-up protocol version: {message.Version}. Expected version {RapUpWireProtocol.ProtocolVersion}.");
        }

        if (!string.Equals(
                message.Kind,
                RapUpWireProtocol.SnapshotRequestKind,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported Rap-up request kind: '{message.Kind ?? "<null>"}'. Expected '{RapUpWireProtocol.SnapshotRequestKind}'.");
        }
    }

    private static void ValidateResponseMessage(
        RapUpSnapshotResponseWireMessage message)
    {
        if (message.Version != RapUpWireProtocol.ProtocolVersion)
        {
            throw new InvalidDataException(
                $"Unsupported Rap-up protocol version: {message.Version}. Expected version {RapUpWireProtocol.ProtocolVersion}.");
        }

        if (!string.Equals(
                message.Kind,
                RapUpWireProtocol.SnapshotResponseKind,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported Rap-up response kind: '{message.Kind ?? "<null>"}'. Expected '{RapUpWireProtocol.SnapshotResponseKind}'.");
        }

        RapUpIncidentWireRecord[]? incidents =
            message.Incidents;

        if (incidents == null)
        {
            throw new InvalidDataException(
                "The Rap-up response incidents array must not be null.");
        }

        foreach (RapUpIncidentWireRecord? incident in incidents)
        {
            if (incident == null)
            {
                throw new InvalidDataException(
                    "The Rap-up response incidents array must not contain null elements.");
            }

            ValidateIncidentMessage(incident);
        }
    }

    private static void ValidateIncidentMessage(
        RapUpIncidentWireRecord incident)
    {
        ValidateUtcTimestamp(
            incident.CapturedUtc,
            "incident capturedUtc");

        ValidateRequiredDiagnosticString(
            incident.IssueCode,
            "incident issueCode");

        if (incident.StatusAtIncident != null)
        {
            ValidateStatusMessage(
                incident.StatusAtIncident);
        }

        ValidateEventArrayMessage(
            incident.BeforeIncident,
            "beforeIncident");

        ValidateEventArrayMessage(
            incident.AfterIncident,
            "afterIncident");
    }

    private static void ValidateStatusMessage(
        RapUpStatusSnapshotWireRecord status)
    {
        ValidateUtcTimestamp(
            status.CapturedUtc,
            "statusAtIncident capturedUtc");

        ValidateGotoState(
            status.GotoState);

        ValidateMoveAxisState(
            status.MoveAxisState);
    }

    private static void ValidateEventArrayMessage(
        RapUpEventContextWireRecord[]? events,
        string arrayName)
    {
        if (events == null)
        {
            return;
        }

        foreach (RapUpEventContextWireRecord? record in events)
        {
            if (record == null)
            {
                throw new InvalidDataException(
                    $"The Rap-up {arrayName} array must not contain null elements.");
            }

            ValidateUtcTimestamp(
                record.CapturedUtc,
                $"{arrayName} capturedUtc");

            ValidateRequiredDiagnosticString(
                record.Category,
                $"{arrayName} category");

            ValidateRequiredDiagnosticString(
                record.Code,
                $"{arrayName} code");
        }
    }

    private static void ValidateRequiredDiagnosticString(
        string? value,
        string fieldName)
    {
        if (value == null)
        {
            throw new InvalidDataException(
                $"The Rap-up {fieldName} value must not be null.");
        }
    }

    private static void ValidateUtcTimestamp(
        string? value,
        string fieldName)
    {
        if (!DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTime capturedUtc) ||
            capturedUtc.Kind != DateTimeKind.Utc)
        {
            throw new InvalidDataException(
                $"The Rap-up {fieldName} value must be a valid UTC round-trip timestamp.");
        }
    }

    private static void ValidateGotoState(
        string? state)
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
                    $"Unsupported Rap-up GOTO state: '{state ?? "<null>"}'.");
        }
    }

    private static void ValidateMoveAxisState(
        string? state)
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
                    $"Unsupported Rap-up MoveAxis state: '{state ?? "<null>"}'.");
        }
    }
}
