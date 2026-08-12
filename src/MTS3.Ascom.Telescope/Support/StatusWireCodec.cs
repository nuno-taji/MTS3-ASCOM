using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace ASCOM.LocalServer.Support
{
    internal static class StatusWireCodec
    {
        internal const int ProtocolVersion = 1;
        internal const string StatusKind = "status";
        internal const int MaximumPayloadLength = 65536;

        internal static byte[] SerializeStatus(StatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            StatusWireMessage message = new StatusWireMessage(
                ProtocolVersion,
                StatusKind,
                snapshot.CapturedUtc
                    .ToUniversalTime()
                    .ToString("O", CultureInfo.InvariantCulture),
                snapshot.ConnectedAscomClientCount,
                snapshot.ConfiguredComPort,
                snapshot.CachedHardwareConnected,
                MapGotoState(snapshot.GotoState),
                MapMoveAxisState(snapshot.MoveAxisState),
                snapshot.IsCachedMotionActive);

            using (var payload = new MemoryStream())
            {
                CreateSerializer().WriteObject(payload, message);
                byte[] bytes = payload.ToArray();
                ValidatePayloadLength(bytes.Length);
                return bytes;
            }
        }

        internal static StatusWireMessage DeserializeStatus(byte[] payload)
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
                using (var stream = new MemoryStream(payload, false))
                {
                    message = CreateSerializer().ReadObject(stream) as StatusWireMessage;

                    if (message == null || stream.Position != stream.Length)
                    {
                        throw new SerializationException(
                            "The payload does not contain exactly one status message.");
                    }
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

        internal static byte[] FramePayload(byte[] payload)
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

        internal static StatusWireMessage ReadFrame(Stream stream)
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

        internal static async Task<StatusWireMessage> ReadFrameAsync(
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
                using (XmlDictionaryReader reader =
                    JsonReaderWriterFactory.CreateJsonReader(
                        payload,
                        XmlDictionaryReaderQuotas.Max))
                {
                    while (reader.Read())
                    {
                        if (reader.NodeType != XmlNodeType.Element)
                        {
                            continue;
                        }

                        string jsonType = reader.GetAttribute("type");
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
                            default: continue;
                        }

                        if ((seenFields & fieldBit) != 0)
                        {
                            throw new InvalidDataException(
                                $"The status payload contains duplicate field '{fieldName}'.");
                        }

                        seenFields |= fieldBit;
                        bool typeMatches =
                            string.Equals(jsonType, expectedType, StringComparison.Ordinal) ||
                            (fieldName == "configuredComPort" &&
                             string.Equals(jsonType, "null", StringComparison.Ordinal));

                        if (!typeMatches)
                        {
                            string requiredType = fieldName == "configuredComPort"
                                ? "a JSON string or null"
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
            }
            catch (XmlException ex)
            {
                throw new InvalidDataException(
                    "The status payload contains malformed JSON or does not match the version 1 contract.",
                    ex);
            }

            if (seenFields != allRequiredFields)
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

            int parsedValue;

            if (!int.TryParse(
                    value,
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out parsedValue))
            {
                throw new InvalidDataException(
                    $"The status field '{fieldName}' must be a JSON number representing an Int32 integer.");
            }
        }

        private static string MapGotoState(SupportGotoState state)
        {
            switch (state)
            {
                case SupportGotoState.Idle:
                    return "idle";
                case SupportGotoState.Starting:
                    return "starting";
                case SupportGotoState.Moving:
                    return "moving";
                case SupportGotoState.Settling:
                    return "settling";
                case SupportGotoState.Stopping:
                    return "stopping";
                case SupportGotoState.Unknown:
                default:
                    return "unknown";
            }
        }

        private static string MapMoveAxisState(SupportMoveAxisState state)
        {
            switch (state)
            {
                case SupportMoveAxisState.Idle:
                    return "idle";
                case SupportMoveAxisState.PrimaryPositive:
                    return "primaryPositive";
                case SupportMoveAxisState.PrimaryNegative:
                    return "primaryNegative";
                case SupportMoveAxisState.PrimaryStopping:
                    return "primaryStopping";
                case SupportMoveAxisState.SecondaryPositive:
                    return "secondaryPositive";
                case SupportMoveAxisState.SecondaryNegative:
                    return "secondaryNegative";
                case SupportMoveAxisState.SecondaryStopping:
                    return "secondaryStopping";
                case SupportMoveAxisState.Unknown:
                default:
                    return "unknown";
            }
        }

        private static void ValidateMessage(StatusWireMessage message)
        {
            if (message.Version != ProtocolVersion)
            {
                throw new InvalidDataException(
                    $"Unsupported status protocol version: {message.Version}. Expected version {ProtocolVersion}.");
            }

            if (!string.Equals(message.Kind, StatusKind, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Unsupported status message kind: '{message.Kind ?? "<null>"}'. Expected '{StatusKind}'.");
            }

            DateTime capturedUtc;

            if (string.IsNullOrEmpty(message.CapturedUtc) ||
                !DateTime.TryParseExact(
                    message.CapturedUtc,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out capturedUtc) ||
                capturedUtc.Kind != DateTimeKind.Utc)
            {
                throw new InvalidDataException(
                    "The capturedUtc value must be a valid UTC round-trip timestamp.");
            }

            ValidateGotoState(message.GotoState);
            ValidateMoveAxisState(message.MoveAxisState);
        }

        private static void ValidateGotoState(string state)
        {
            switch (state)
            {
                case "unknown":
                case "idle":
                case "starting":
                case "moving":
                case "settling":
                case "stopping":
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
                case "unknown":
                case "idle":
                case "primaryPositive":
                case "primaryNegative":
                case "primaryStopping":
                case "secondaryPositive":
                case "secondaryNegative":
                case "secondaryStopping":
                    return;
                default:
                    throw new InvalidDataException(
                        $"Unsupported MoveAxis state: '{state ?? "<null>"}'.");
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
            if (payloadLength < 1 || payloadLength > MaximumPayloadLength)
            {
                throw new InvalidDataException(
                    $"Status payload length must be between 1 and {MaximumPayloadLength} bytes, but was {payloadLength}.");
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
}
