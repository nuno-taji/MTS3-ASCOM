using System.Text;
using MTS3.Core.RapUpProtocol;
using MTS3.Core.StatusProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireCodecNestedContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string IncidentCapturedUtc =
        "2026-08-18T04:05:06.7890123Z";

    private const string StatusCapturedUtc =
        "2026-08-18T04:05:06.8000000Z";

    private const string BeforeCapturedUtc =
        "2026-08-18T04:05:06.9000000Z";

    private const string AfterCapturedUtc =
        "2026-08-18T04:05:07.0000000Z";

    private const string StatusJson =
        "{\"capturedUtc\":\"2026-08-18T04:05:06.8000000Z\"," +
        "\"connectedAscomClientCount\":2," +
        "\"configuredComPort\":\"COM17\"," +
        "\"cachedHardwareConnected\":true," +
        "\"gotoState\":\"idle\"," +
        "\"moveAxisState\":\"idle\"," +
        "\"isCachedMotionActive\":false}";

    private const string BeforeEventJson =
        "{\"capturedUtc\":\"2026-08-18T04:05:06.9000000Z\"," +
        "\"category\":\"FutureCategory\"," +
        "\"code\":\"FutureCode\"," +
        "\"detail\":\"BeforeDetail\"}";

    private const string AfterEventJson =
        "{\"capturedUtc\":\"2026-08-18T04:05:07.0000000Z\"," +
        "\"category\":\"GOTO\"," +
        "\"code\":\"Stopping\"," +
        "\"detail\":null}";

    private const string FullGoldenJson =
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[" +
        "{\"capturedUtc\":\"2026-08-18T04:05:06.7890123Z\"," +
        "\"issueCode\":\"FutureIncidentCode\"," +
        "\"detail\":\"IncidentDetail\"," +
        "\"statusAtIncident\":" + StatusJson + "," +
        "\"beforeIncident\":[" + BeforeEventJson + "]," +
        "\"afterIncident\":[" + AfterEventJson + "]}" +
        "]}";

    public static IEnumerable<object[]> GotoStateTokens()
    {
        yield return new object[] { StatusWireProtocol.GotoUnknown };
        yield return new object[] { StatusWireProtocol.GotoIdle };
        yield return new object[] { StatusWireProtocol.GotoStarting };
        yield return new object[] { StatusWireProtocol.GotoMoving };
        yield return new object[] { StatusWireProtocol.GotoSettling };
        yield return new object[] { StatusWireProtocol.GotoStopping };
    }

    public static IEnumerable<object[]> MoveAxisStateTokens()
    {
        yield return new object[] { StatusWireProtocol.MoveAxisUnknown };
        yield return new object[] { StatusWireProtocol.MoveAxisIdle };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryPositive };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryNegative };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryStopping };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryPositive };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryNegative };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryStopping };
    }

    [Fact]
    public void SerializeSnapshotResponse_FixedNestedResponse_ProducesExactGoldenJson()
    {
        byte[] payload =
            RapUpWireCodec.SerializeSnapshotResponse(
                CreateFixedResponse());

        Assert.Equal(
            FullGoldenJson,
            Utf8WithoutBom.GetString(payload));
    }

    [Fact]
    public void RoundTrip_FixedNestedResponse_PreservesEveryNestedField()
    {
        RapUpSnapshotResponseWireMessage decoded =
            RapUpWireCodec.DeserializeSnapshotResponse(
                RapUpWireCodec.SerializeSnapshotResponse(
                    CreateFixedResponse()));

        RapUpIncidentWireRecord[] incidents =
            Assert.IsType<RapUpIncidentWireRecord[]>(
                decoded.Incidents);

        RapUpIncidentWireRecord incident =
            Assert.Single(incidents);

        Assert.Equal(
            IncidentCapturedUtc,
            incident.CapturedUtc);
        Assert.Equal(
            "FutureIncidentCode",
            incident.IssueCode);
        Assert.Equal(
            "IncidentDetail",
            incident.Detail);

        RapUpStatusSnapshotWireRecord status =
            Assert.IsType<RapUpStatusSnapshotWireRecord>(
                incident.StatusAtIncident);

        Assert.Equal(
            StatusCapturedUtc,
            status.CapturedUtc);
        Assert.Equal(
            2,
            status.ConnectedAscomClientCount);
        Assert.Equal(
            "COM17",
            status.ConfiguredComPort);
        Assert.True(
            status.CachedHardwareConnected);
        Assert.Equal(
            StatusWireProtocol.GotoIdle,
            status.GotoState);
        Assert.Equal(
            StatusWireProtocol.MoveAxisIdle,
            status.MoveAxisState);
        Assert.False(
            status.IsCachedMotionActive);

        RapUpEventContextWireRecord[] before =
            Assert.IsType<RapUpEventContextWireRecord[]>(
                incident.BeforeIncident);

        RapUpEventContextWireRecord beforeEvent =
            Assert.Single(before);

        Assert.Equal(
            BeforeCapturedUtc,
            beforeEvent.CapturedUtc);
        Assert.Equal(
            "FutureCategory",
            beforeEvent.Category);
        Assert.Equal(
            "FutureCode",
            beforeEvent.Code);
        Assert.Equal(
            "BeforeDetail",
            beforeEvent.Detail);

        RapUpEventContextWireRecord[] after =
            Assert.IsType<RapUpEventContextWireRecord[]>(
                incident.AfterIncident);

        RapUpEventContextWireRecord afterEvent =
            Assert.Single(after);

        Assert.Equal(
            AfterCapturedUtc,
            afterEvent.CapturedUtc);
        Assert.Equal(
            "GOTO",
            afterEvent.Category);
        Assert.Equal(
            "Stopping",
            afterEvent.Code);
        Assert.Null(
            afterEvent.Detail);
    }

    [Fact]
    public void RoundTrip_PreservesNullAndEmptyNestedSemantics()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        IncidentCapturedUtc,
                        "NullHistoryIncident",
                        null,
                        null,
                        null,
                        null),
                    new RapUpIncidentWireRecord(
                        AfterCapturedUtc,
                        "EmptyHistoryIncident",
                        null,
                        null,
                        Array.Empty<RapUpEventContextWireRecord>(),
                        Array.Empty<RapUpEventContextWireRecord>())
                });

        RapUpSnapshotResponseWireMessage decoded =
            RapUpWireCodec.DeserializeSnapshotResponse(
                RapUpWireCodec.SerializeSnapshotResponse(
                    response));

        RapUpIncidentWireRecord[] incidents =
            Assert.IsType<RapUpIncidentWireRecord[]>(
                decoded.Incidents);

        Assert.Equal(
            2,
            incidents.Length);

        Assert.Null(
            incidents[0].Detail);
        Assert.Null(
            incidents[0].StatusAtIncident);
        Assert.Null(
            incidents[0].BeforeIncident);
        Assert.Null(
            incidents[0].AfterIncident);

        Assert.Null(
            incidents[1].Detail);
        Assert.Null(
            incidents[1].StatusAtIncident);

        RapUpEventContextWireRecord[] before =
            Assert.IsType<RapUpEventContextWireRecord[]>(
                incidents[1].BeforeIncident);

        RapUpEventContextWireRecord[] after =
            Assert.IsType<RapUpEventContextWireRecord[]>(
                incidents[1].AfterIncident);

        Assert.Empty(before);
        Assert.Empty(after);
    }

    [Theory]
    [MemberData(nameof(GotoStateTokens))]
    public void DeserializeSnapshotResponse_AcceptsEveryGotoStateToken(
        string state)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"gotoState\":\"idle\"",
                $"\"gotoState\":\"{state}\"");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Equal(
            state,
            incident.StatusAtIncident!.GotoState);
    }

    [Theory]
    [MemberData(nameof(MoveAxisStateTokens))]
    public void DeserializeSnapshotResponse_AcceptsEveryMoveAxisStateToken(
        string state)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"moveAxisState\":\"idle\"",
                $"\"moveAxisState\":\"{state}\"");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Equal(
            state,
            incident.StatusAtIncident!.MoveAxisState);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void DeserializeSnapshotResponse_AcceptsInt32ClientCountBoundaries(
        int clientCount)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"connectedAscomClientCount\":2",
                $"\"connectedAscomClientCount\":{clientCount}");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Equal(
            clientCount,
            incident.StatusAtIncident!.ConnectedAscomClientCount);
    }

    [Fact]
    public void DeserializeSnapshotResponse_ToleratesUnknownNestedFields()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"detail\":\"IncidentDetail\",\"statusAtIncident\"",
                "\"detail\":\"IncidentDetail\"," +
                "\"futureIncident\":{\"x\":1}," +
                "\"statusAtIncident\"");

        json =
            ReplaceOnce(
                json,
                "\"isCachedMotionActive\":false},\"beforeIncident\"",
                "\"isCachedMotionActive\":false," +
                "\"futureStatus\":[1,2]},\"beforeIncident\"");

        json =
            ReplaceOnce(
                json,
                "\"detail\":\"BeforeDetail\"}",
                "\"detail\":\"BeforeDetail\"," +
                "\"futureEvent\":true}");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Equal(
            "FutureIncidentCode",
            incident.IssueCode);

        Assert.Equal(
            StatusWireProtocol.GotoIdle,
            incident.StatusAtIncident!.GotoState);

        RapUpEventContextWireRecord beforeEvent =
            Assert.Single(incident.BeforeIncident!);

        Assert.Equal(
            "FutureCategory",
            beforeEvent.Category);
    }

    [Theory]
    [InlineData(
        "\"issueCode\":\"FutureIncidentCode\",",
        "")]
    [InlineData(
        "\"gotoState\":\"idle\",",
        "")]
    [InlineData(
        "\"category\":\"FutureCategory\",",
        "")]
    public void DeserializeSnapshotResponse_RejectsMissingRequiredNestedField(
        string oldValue,
        string newValue)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "\"issueCode\":\"FutureIncidentCode\",",
        "\"issueCode\":\"FutureIncidentCode\"," +
        "\"issueCode\":\"FutureIncidentCode\",")]
    [InlineData(
        "\"gotoState\":\"idle\",",
        "\"gotoState\":\"idle\"," +
        "\"gotoState\":\"idle\",")]
    [InlineData(
        "\"category\":\"FutureCategory\",",
        "\"category\":\"FutureCategory\"," +
        "\"category\":\"FutureCategory\",")]
    public void DeserializeSnapshotResponse_RejectsDuplicateKnownNestedField(
        string oldValue,
        string newValue)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "\"capturedUtc\":\"2026-08-18T04:05:06.7890123Z\"",
        "\"capturedUtc\":123")]
    [InlineData(
        "\"issueCode\":\"FutureIncidentCode\"",
        "\"issueCode\":123")]
    [InlineData(
        "\"detail\":\"IncidentDetail\"",
        "\"detail\":123")]
    [InlineData(
        "\"capturedUtc\":\"2026-08-18T04:05:06.8000000Z\"",
        "\"capturedUtc\":123")]
    [InlineData(
        "\"connectedAscomClientCount\":2",
        "\"connectedAscomClientCount\":2.0")]
    [InlineData(
        "\"configuredComPort\":\"COM17\"",
        "\"configuredComPort\":123")]
    [InlineData(
        "\"cachedHardwareConnected\":true",
        "\"cachedHardwareConnected\":\"true\"")]
    [InlineData(
        "\"gotoState\":\"idle\"",
        "\"gotoState\":123")]
    [InlineData(
        "\"moveAxisState\":\"idle\"",
        "\"moveAxisState\":false")]
    [InlineData(
        "\"isCachedMotionActive\":false",
        "\"isCachedMotionActive\":0")]
    [InlineData(
        "\"capturedUtc\":\"2026-08-18T04:05:06.9000000Z\"",
        "\"capturedUtc\":123")]
    [InlineData(
        "\"category\":\"FutureCategory\"",
        "\"category\":123")]
    [InlineData(
        "\"code\":\"FutureCode\"",
        "\"code\":null")]
    [InlineData(
        "\"detail\":\"BeforeDetail\"",
        "\"detail\":123")]
    public void DeserializeSnapshotResponse_RejectsWrongNestedPrimitiveTypes(
        string oldValue,
        string newValue)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsWrongStatusObjectType()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"statusAtIncident\":" + StatusJson,
                "\"statusAtIncident\":[]");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsWrongBeforeArrayType()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"beforeIncident\":[" + BeforeEventJson + "]",
                "\"beforeIncident\":{}");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsWrongAfterArrayType()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"afterIncident\":[" + AfterEventJson + "]",
                "\"afterIncident\":\"not-array\"");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData("beforeIncident")]
    [InlineData("afterIncident")]
    public void DeserializeSnapshotResponse_RejectsNullNestedEventElement(
        string arrayName)
    {
        string oldValue =
            arrayName == "beforeIncident"
                ? "\"beforeIncident\":[" + BeforeEventJson + "]"
                : "\"afterIncident\":[" + AfterEventJson + "]";

        string newValue =
            $"\"{arrayName}\":[null]";

        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData("beforeIncident")]
    [InlineData("afterIncident")]
    public void DeserializeSnapshotResponse_RejectsNonObjectNestedEventElement(
        string arrayName)
    {
        string oldValue =
            arrayName == "beforeIncident"
                ? "\"beforeIncident\":[" + BeforeEventJson + "]"
                : "\"afterIncident\":[" + AfterEventJson + "]";

        string newValue =
            $"\"{arrayName}\":[123]";

        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "2026-08-18T04:05:06.7890123Z",
        "2026-08-18T04:05:06.7890123")]
    [InlineData(
        "2026-08-18T04:05:06.8000000Z",
        "2026-08-18T04:05:06.8000000")]
    [InlineData(
        "2026-08-18T04:05:06.9000000Z",
        "2026-08-18T04:05:06.9000000")]
    [InlineData(
        "2026-08-18T04:05:07.0000000Z",
        "2026-08-18T04:05:07.0000000")]
    public void DeserializeSnapshotResponse_RejectsNonUtcNestedTimestamp(
        string validTimestamp,
        string invalidTimestamp)
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                validTimestamp,
                invalidTimestamp);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData("gotoState")]
    [InlineData("moveAxisState")]
    public void DeserializeSnapshotResponse_RejectsUnknownStatusStateToken(
        string propertyName)
    {
        string oldValue =
            propertyName == "gotoState"
                ? "\"gotoState\":\"idle\""
                : "\"moveAxisState\":\"idle\"";

        string newValue =
            $"\"{propertyName}\":\"unexpected\"";

        string json =
            ReplaceOnce(
                FullGoldenJson,
                oldValue,
                newValue);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotResponse_AcceptsNullConfiguredComPort()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"configuredComPort\":\"COM17\"",
                "\"configuredComPort\":null");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Null(
            incident.StatusAtIncident!.ConfiguredComPort);
    }

    [Fact]
    public void DeserializeSnapshotResponse_AcceptsNullNestedDetail()
    {
        string json =
            ReplaceOnce(
                FullGoldenJson,
                "\"detail\":\"IncidentDetail\"",
                "\"detail\":null");

        json =
            ReplaceOnce(
                json,
                "\"detail\":\"BeforeDetail\"",
                "\"detail\":null");

        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(json);

        RapUpIncidentWireRecord incident =
            Assert.Single(decoded.Incidents!);

        Assert.Null(
            incident.Detail);

        RapUpEventContextWireRecord before =
            Assert.Single(incident.BeforeIncident!);

        Assert.Null(
            before.Detail);
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullIssueCode()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        IncidentCapturedUtc,
                        null!,
                        null,
                        null,
                        null,
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(response));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsInvalidIncidentTimestamp()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        "2026-08-18T04:05:06.7890123",
                        "FutureIncidentCode",
                        null,
                        null,
                        null,
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(response));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsInvalidNestedStatusState()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        IncidentCapturedUtc,
                        "FutureIncidentCode",
                        null,
                        new RapUpStatusSnapshotWireRecord(
                            StatusCapturedUtc,
                            0,
                            null,
                            false,
                            "unexpected",
                            StatusWireProtocol.MoveAxisIdle,
                            false),
                        null,
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(response));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullNestedEventElement()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        IncidentCapturedUtc,
                        "FutureIncidentCode",
                        null,
                        null,
                        new RapUpEventContextWireRecord[]
                        {
                            null!
                        },
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(response));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullNestedEventCategory()
    {
        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        IncidentCapturedUtc,
                        "FutureIncidentCode",
                        null,
                        null,
                        new[]
                        {
                            new RapUpEventContextWireRecord(
                                BeforeCapturedUtc,
                                null!,
                                "FutureCode",
                                null)
                        },
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(response));
    }

    private static RapUpSnapshotResponseWireMessage CreateFixedResponse()
    {
        return new RapUpSnapshotResponseWireMessage(
            RapUpWireProtocol.ProtocolVersion,
            RapUpWireProtocol.SnapshotResponseKind,
            new[]
            {
                new RapUpIncidentWireRecord(
                    IncidentCapturedUtc,
                    "FutureIncidentCode",
                    "IncidentDetail",
                    new RapUpStatusSnapshotWireRecord(
                        StatusCapturedUtc,
                        2,
                        "COM17",
                        true,
                        StatusWireProtocol.GotoIdle,
                        StatusWireProtocol.MoveAxisIdle,
                        false),
                    new[]
                    {
                        new RapUpEventContextWireRecord(
                            BeforeCapturedUtc,
                            "FutureCategory",
                            "FutureCode",
                            "BeforeDetail")
                    },
                    new[]
                    {
                        new RapUpEventContextWireRecord(
                            AfterCapturedUtc,
                            "GOTO",
                            "Stopping",
                            null)
                    })
            });
    }

    private static RapUpSnapshotResponseWireMessage DeserializeJson(
        string json)
    {
        return RapUpWireCodec.DeserializeSnapshotResponse(
            Utf8WithoutBom.GetBytes(json));
    }

    private static string ReplaceOnce(
        string source,
        string oldValue,
        string newValue)
    {
        int index =
            source.IndexOf(
                oldValue,
                StringComparison.Ordinal);

        if (index < 0)
        {
            throw new InvalidOperationException(
                $"Replacement source was not found: {oldValue}");
        }

        int secondIndex =
            source.IndexOf(
                oldValue,
                index + oldValue.Length,
                StringComparison.Ordinal);

        if (secondIndex >= 0)
        {
            throw new InvalidOperationException(
                $"Replacement source was not unique: {oldValue}");
        }

        return source.Substring(0, index) +
            newValue +
            source.Substring(index + oldValue.Length);
    }
}
