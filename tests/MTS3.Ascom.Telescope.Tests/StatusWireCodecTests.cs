using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class StatusWireCodecTests
    {
        private static readonly UTF8Encoding Utf8WithoutBom =
            new UTF8Encoding(false, true);

        private static readonly string[] ExpectedPropertyNames =
        {
            "version",
            "kind",
            "capturedUtc",
            "connectedAscomClientCount",
            "configuredComPort",
            "cachedHardwareConnected",
            "gotoState",
            "moveAxisState",
            "isCachedMotionActive"
        };

        public static IEnumerable<object[]> GotoStates()
        {
            yield return new object[] { "Unknown", "unknown" };
            yield return new object[] { "Idle", "idle" };
            yield return new object[] { "Starting", "starting" };
            yield return new object[] { "Moving", "moving" };
            yield return new object[] { "Settling", "settling" };
            yield return new object[] { "Stopping", "stopping" };
        }

        public static IEnumerable<object[]> MoveAxisStates()
        {
            yield return new object[] { "Unknown", "unknown" };
            yield return new object[] { "Idle", "idle" };
            yield return new object[] { "PrimaryPositive", "primaryPositive" };
            yield return new object[] { "PrimaryNegative", "primaryNegative" };
            yield return new object[] { "PrimaryStopping", "primaryStopping" };
            yield return new object[] { "SecondaryPositive", "secondaryPositive" };
            yield return new object[] { "SecondaryNegative", "secondaryNegative" };
            yield return new object[] { "SecondaryStopping", "secondaryStopping" };
        }

        [Fact]
        public void SerializeStatus_UsesExactVersion1Contract()
        {
            DriverReflection reflection = DriverReflection.Load();
            DateTime capturedUtc =
                new DateTime(2026, 8, 12, 1, 2, 3, 456, DateTimeKind.Utc)
                    .AddTicks(7890);
            object snapshot = reflection.CreateStatusSnapshot(
                capturedUtc,
                2,
                "COM17",
                true,
                "Moving",
                "PrimaryPositive");

            byte[] payload = reflection.SerializeStatusWire(snapshot);
            string json = Utf8WithoutBom.GetString(payload);

            Assert.False(payload.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.Equal(ExpectedPropertyNames, ReadPropertyNames(json));
            Assert.Contains("\"version\":1", json);
            Assert.Contains("\"kind\":\"status\"", json);
            Assert.Contains(
                $"\"capturedUtc\":\"{capturedUtc:O}\"",
                json);
            Assert.Contains("\"gotoState\":\"moving\"", json);
            Assert.Contains("\"moveAxisState\":\"primaryPositive\"", json);
            Assert.DoesNotContain("\"gotoState\":2", json);
            Assert.DoesNotContain("\"moveAxisState\":2", json);
            Assert.DoesNotContain("__type", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SupportGotoState", json);
            Assert.DoesNotContain("SupportMoveAxisState", json);
        }

        [Fact]
        public void RoundTrip_PreservesEveryStatusField()
        {
            DriverReflection reflection = DriverReflection.Load();
            DateTime capturedUtc =
                new DateTime(2026, 8, 12, 12, 34, 56, DateTimeKind.Utc)
                    .AddTicks(1234567);
            object snapshot = reflection.CreateStatusSnapshot(
                capturedUtc,
                3,
                "COM42",
                true,
                "Settling",
                "SecondaryNegative");

            byte[] payload = reflection.SerializeStatusWire(snapshot);
            byte[] frame = reflection.FrameStatusPayload(payload);
            object decoded;

            using (var stream = new MemoryStream(frame, false))
            {
                decoded = reflection.ReadStatusWireFrame(stream);
            }

            Assert.Equal(1, Read<int>(reflection, decoded, "Version"));
            Assert.Equal("status", Read<string>(reflection, decoded, "Kind"));
            Assert.Equal(capturedUtc.ToString("O"), Read<string>(reflection, decoded, "CapturedUtc"));
            Assert.Equal(3, Read<int>(reflection, decoded, "ConnectedAscomClientCount"));
            Assert.Equal("COM42", Read<string>(reflection, decoded, "ConfiguredComPort"));
            Assert.True(Read<bool>(reflection, decoded, "CachedHardwareConnected"));
            Assert.Equal("settling", Read<string>(reflection, decoded, "GotoState"));
            Assert.Equal("secondaryNegative", Read<string>(reflection, decoded, "MoveAxisState"));
            Assert.True(Read<bool>(reflection, decoded, "IsCachedMotionActive"));
        }

        [Theory]
        [MemberData(nameof(GotoStates))]
        public void RoundTrip_AllGotoStatesUseStableStrings(
            string internalState,
            string expectedWireState)
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshot(
                DateTime.UtcNow,
                0,
                null,
                false,
                internalState,
                "Idle");

            object decoded = reflection.DeserializeStatusWire(
                reflection.SerializeStatusWire(snapshot));

            Assert.Equal(
                expectedWireState,
                Read<string>(reflection, decoded, "GotoState"));
        }

        [Theory]
        [MemberData(nameof(MoveAxisStates))]
        public void RoundTrip_AllMoveAxisStatesUseStableStrings(
            string internalState,
            string expectedWireState)
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshot(
                DateTime.UtcNow,
                0,
                null,
                false,
                "Idle",
                internalState);

            object decoded = reflection.DeserializeStatusWire(
                reflection.SerializeStatusWire(snapshot));

            Assert.Equal(
                expectedWireState,
                Read<string>(reflection, decoded, "MoveAxisState"));
        }

        [Fact]
        public void ConfiguredComPort_NullRoundTrips()
        {
            DriverReflection reflection = DriverReflection.Load();

            object nullSnapshot = reflection.CreateStatusSnapshot(
                DateTime.UtcNow,
                0,
                null,
                false,
                "Idle",
                "Idle");
            byte[] nullPayload = reflection.SerializeStatusWire(nullSnapshot);
            object nullDecoded = reflection.DeserializeStatusWire(nullPayload);

            Assert.Contains(
                "\"configuredComPort\":null",
                Utf8WithoutBom.GetString(nullPayload));
            Assert.Null(Read<string?>(reflection, nullDecoded, "ConfiguredComPort"));

            object emptySnapshot = reflection.CreateStatusSnapshot(
                DateTime.UtcNow,
                0,
                string.Empty,
                false,
                "Idle",
                "Idle");
            object emptyDecoded = reflection.DeserializeStatusWire(
                reflection.SerializeStatusWire(emptySnapshot));

            Assert.Equal(
                string.Empty,
                Read<string>(reflection, emptyDecoded, "ConfiguredComPort"));
        }

        [Fact]
        public void Frame_UsesFourByteBigEndianLength()
        {
            DriverReflection reflection = DriverReflection.Load();
            byte[] payload = Utf8WithoutBom.GetBytes("{\"known\":true}");

            byte[] frame = reflection.FrameStatusPayload(payload);

            int length = payload.Length;
            Assert.Equal((byte)(length >> 24), frame[0]);
            Assert.Equal((byte)(length >> 16), frame[1]);
            Assert.Equal((byte)(length >> 8), frame[2]);
            Assert.Equal((byte)length, frame[3]);
            Assert.Equal(payload, frame.Skip(4).ToArray());
        }

        [Fact]
        public async Task ReadFrame_HandlesFragmentedPrefixAndPayload()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshot(
                DateTime.UtcNow,
                1,
                "COM_FRAGMENTED",
                false,
                "Starting",
                "Idle");
            byte[] frame = reflection.FrameStatusPayload(
                reflection.SerializeStatusWire(snapshot));

            object oneByteDecoded;
            using (var stream = new FragmentedReadStream(frame, 1))
            {
                oneByteDecoded = reflection.ReadStatusWireFrame(stream);
            }

            object twoByteDecoded;
            using (var stream = new FragmentedReadStream(frame, 2))
            {
                twoByteDecoded = await reflection.ReadStatusWireFrameAsync(
                    stream,
                    CancellationToken.None);
            }

            Assert.Equal("starting", Read<string>(reflection, oneByteDecoded, "GotoState"));
            Assert.Equal("COM_FRAGMENTED", Read<string>(reflection, oneByteDecoded, "ConfiguredComPort"));
            Assert.Equal("starting", Read<string>(reflection, twoByteDecoded, "GotoState"));
            Assert.Equal("COM_FRAGMENTED", Read<string>(reflection, twoByteDecoded, "ConfiguredComPort"));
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
            DriverReflection reflection = DriverReflection.Load();

            using (var stream = new MemoryStream(
                new[] { first, second, third, fourth },
                false))
            {
                Assert.Throws<InvalidDataException>(
                    () => reflection.ReadStatusWireFrame(stream));
            }
        }

        [Fact]
        public void ReadFrame_RejectsTruncatedPrefix()
        {
            DriverReflection reflection = DriverReflection.Load();

            for (int length = 0; length < 4; length++)
            {
                using (var stream = new MemoryStream(new byte[length], false))
                {
                    Assert.Throws<EndOfStreamException>(
                        () => reflection.ReadStatusWireFrame(stream));
                }
            }
        }

        [Fact]
        public void ReadFrame_RejectsTruncatedPayload()
        {
            DriverReflection reflection = DriverReflection.Load();
            byte[] truncatedFrame = { 0, 0, 0, 5, (byte)'{', (byte)'}' };

            using (var stream = new MemoryStream(truncatedFrame, false))
            {
                Assert.Throws<EndOfStreamException>(
                    () => reflection.ReadStatusWireFrame(stream));
            }
        }

        [Fact]
        public void Deserialize_RejectsMalformedJson()
        {
            DriverReflection reflection = DriverReflection.Load();

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(
                    Utf8WithoutBom.GetBytes("{not-json")));
        }

        [Fact]
        public void Deserialize_RejectsNonObjectRoot()
        {
            DriverReflection reflection = DriverReflection.Load();

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(
                    Utf8WithoutBom.GetBytes("[]")));
        }

        [Fact]
        public void Deserialize_RejectsMissingRequiredKnownField()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection).Replace(
                ",\"gotoState\":\"idle\"",
                string.Empty);

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(
                    Utf8WithoutBom.GetBytes(json)));
        }

        [Fact]
        public void Deserialize_RejectsDuplicateKnownField()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection);
            json = json.Insert(
                json.Length - 1,
                ",\"gotoState\":\"idle\"");

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(
                    Utf8WithoutBom.GetBytes(json)));
        }

        [Theory]
        [InlineData("version", "\"version\":1", "\"version\":\"1\"")]
        [InlineData(
            "connectedAscomClientCount",
            "\"connectedAscomClientCount\":0",
            "\"connectedAscomClientCount\":\"7\"")]
        [InlineData(
            "configuredComPort",
            "\"configuredComPort\":null",
            "\"configuredComPort\":123")]
        [InlineData(
            "cachedHardwareConnected",
            "\"cachedHardwareConnected\":false",
            "\"cachedHardwareConnected\":\"false\"")]
        [InlineData(
            "isCachedMotionActive",
            "\"isCachedMotionActive\":false",
            "\"isCachedMotionActive\":\"true\"")]
        [InlineData("kind", "\"kind\":\"status\"", "\"kind\":1")]
        [InlineData("gotoState", "\"gotoState\":\"idle\"", "\"gotoState\":false")]
        [InlineData("version", "\"version\":1", "\"version\":1.5")]
        [InlineData(
            "connectedAscomClientCount",
            "\"connectedAscomClientCount\":0",
            "\"connectedAscomClientCount\":7.5")]
        [InlineData("version", "\"version\":1", "\"version\":2147483648")]
        public void Deserialize_RejectsWrongPrimitiveTypes(
            string fieldName,
            string original,
            string replacement)
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection).Replace(original, replacement);

            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(Utf8WithoutBom.GetBytes(json)));

            Assert.Contains(
                fieldName,
                exception.Message,
                StringComparison.Ordinal);
        }

        [Fact]
        public void ValidPrimitiveTypes_StillRoundTrip()
        {
            DriverReflection reflection = DriverReflection.Load();
            byte[] payload = reflection.SerializeStatusWire(
                reflection.CreateStatusSnapshot(
                    DateTime.UtcNow,
                    7,
                    "COM_VALID",
                    true,
                    "Moving",
                    "SecondaryPositive"));

            object decoded = reflection.DeserializeStatusWire(payload);

            Assert.Equal(7, Read<int>(
                reflection,
                decoded,
                "ConnectedAscomClientCount"));
            Assert.Equal("COM_VALID", Read<string>(
                reflection,
                decoded,
                "ConfiguredComPort"));
            Assert.True(Read<bool>(
                reflection,
                decoded,
                "CachedHardwareConnected"));
        }

        [Fact]
        public void Deserialize_RejectsUnsupportedVersion()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection)
                .Replace("\"version\":1", "\"version\":2");

            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(Utf8WithoutBom.GetBytes(json)));

            Assert.Contains("version", exception.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Deserialize_RejectsUnsupportedKind()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection)
                .Replace("\"kind\":\"status\"", "\"kind\":\"control\"");

            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(Utf8WithoutBom.GetBytes(json)));

            Assert.Contains("kind", exception.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Deserialize_ToleratesUnknownExtraFields()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection);
            json = json.Insert(
                json.Length - 1,
                ",\"futureField\":\"ignored\"");

            object decoded = reflection.DeserializeStatusWire(
                Utf8WithoutBom.GetBytes(json));

            Assert.Equal("status", Read<string>(reflection, decoded, "Kind"));
        }

        [Theory]
        [InlineData("gotoState", "unexpected")]
        [InlineData("moveAxisState", "unexpected")]
        public void Deserialize_RejectsUnrecognizedStateStrings(
            string propertyName,
            string invalidValue)
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection);
            json = json.Replace(
                $"\"{propertyName}\":\"idle\"",
                $"\"{propertyName}\":\"{invalidValue}\"");

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(Utf8WithoutBom.GetBytes(json)));
        }

        [Fact]
        public void Deserialize_RejectsNonUtcCapturedValue()
        {
            DriverReflection reflection = DriverReflection.Load();
            string json = CreateValidJson(reflection);
            Match match = Regex.Match(
                json,
                "\\\"capturedUtc\\\":\\\"(?<value>[^\\\"]+)\\\"");
            Assert.True(match.Success);
            json = json.Replace(
                match.Groups["value"].Value,
                "2026-08-12T12:34:56.0000000");

            Assert.Throws<InvalidDataException>(
                () => reflection.DeserializeStatusWire(Utf8WithoutBom.GetBytes(json)));
        }

        [Fact]
        public void UnknownInternalStates_EncodeAsUnknown()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshotWithUnknownInternalStates();

            object decoded = reflection.DeserializeStatusWire(
                reflection.SerializeStatusWire(snapshot));

            Assert.Equal("unknown", Read<string>(reflection, decoded, "GotoState"));
            Assert.Equal("unknown", Read<string>(reflection, decoded, "MoveAxisState"));
            Assert.True(Read<bool>(reflection, decoded, "IsCachedMotionActive"));
        }

        private static string CreateValidJson(DriverReflection reflection)
        {
            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(2026, 8, 12, 12, 34, 56, DateTimeKind.Utc),
                0,
                null,
                false,
                "Idle",
                "Idle");

            return Utf8WithoutBom.GetString(
                reflection.SerializeStatusWire(snapshot));
        }

        private static string[] ReadPropertyNames(string json)
        {
            return Regex.Matches(json, "\\\"(?<name>[A-Za-z][A-Za-z0-9]*)\\\":")
                .Cast<Match>()
                .Select(match => match.Groups["name"].Value)
                .ToArray();
        }

        private static T Read<T>(
            DriverReflection reflection,
            object message,
            string propertyName)
        {
            return reflection.ReadStatusWireMessageProperty<T>(
                message,
                propertyName);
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

                int available = bytes.Length - position;
                int copyCount = Math.Min(
                    Math.Min(count, maximumChunkSize),
                    available);
                Buffer.BlockCopy(bytes, position, buffer, offset, copyCount);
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
                    return Task.FromCanceled<int>(cancellationToken);
                }

                return Task.FromResult(Read(buffer, offset, count));
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin)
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
}
