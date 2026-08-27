using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class StatusWireCommunicationSynchronizationTests
{
    private const string LegacyJson =
        "{\"version\":1,\"kind\":\"status\",\"capturedUtc\":\"2026-08-27T01:02:03.4567890Z\",\"connectedAscomClientCount\":1,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"idle\",\"moveAxisState\":\"idle\",\"isCachedMotionActive\":false,\"publicMotion\":\"tracking\"}";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void
        StatusWireV1_CommunicationSynchronized_IsOptionalNullableBoolean()
    {
        Assert.Equal(
            1,
            StatusWireProtocol.ProtocolVersion);

        PropertyInfo? property =
            typeof(StatusWireMessage).GetProperty(
                "CommunicationSynchronized",
                BindingFlags.Instance |
                BindingFlags.Public);

        Assert.NotNull(property);

        Assert.Equal(
            typeof(bool?),
            property!.PropertyType);

        DataMemberAttribute? member =
            property.GetCustomAttribute<DataMemberAttribute>();

        Assert.NotNull(member);

        Assert.Equal(
            "communicationSynchronized",
            member!.Name);

        Assert.Equal(
            11,
            member.Order);

        Assert.False(
            member.IsRequired);

        Assert.False(
            member.EmitDefaultValue);

        ConstructorInfo? constructor =
            typeof(StatusWireMessage)
                .GetConstructors()
                .SingleOrDefault(
                    candidate =>
                    {
                        ParameterInfo[] parameters =
                            candidate.GetParameters();

                        return
                            parameters.Length == 11 &&
                            parameters[9].ParameterType ==
                                typeof(string) &&
                            parameters[10].ParameterType ==
                                typeof(bool?);
                    });

        Assert.NotNull(constructor);

        ParameterInfo communicationParameter =
            constructor!.GetParameters()[10];

        Assert.True(
            communicationParameter.IsOptional);

        Assert.Null(
            communicationParameter.DefaultValue);

        StatusWireMessage legacy =
            DeserializeJson(
                LegacyJson);

        Assert.Null(
            property.GetValue(
                legacy));

        Assert.Equal(
            LegacyJson,
            SerializeJson(
                legacy));

        StatusWireMessage trueDecoded =
            DeserializeJson(
                AddCommunicationField(
                    LegacyJson,
                    "true"));

        Assert.Equal(
            (bool?)true,
            (bool?)property.GetValue(
                trueDecoded));

        StatusWireMessage falseDecoded =
            DeserializeJson(
                AddCommunicationField(
                    LegacyJson,
                    "false"));

        Assert.Equal(
            (bool?)false,
            (bool?)property.GetValue(
                falseDecoded));

        StatusWireMessage nullDecoded =
            DeserializeJson(
                AddCommunicationField(
                    LegacyJson,
                    "null"));

        Assert.Null(
            property.GetValue(
                nullDecoded));

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                AddCommunicationField(
                    LegacyJson,
                    "\"yes\"")));

        StatusWireMessage trueMessage =
            CreateMessage(
                constructor,
                true);

        Assert.Equal(
            AddCommunicationField(
                LegacyJson,
                "true"),
            SerializeJson(
                trueMessage));

        StatusWireMessage falseMessage =
            CreateMessage(
                constructor,
                false);

        Assert.Equal(
            AddCommunicationField(
                LegacyJson,
                "false"),
            SerializeJson(
                falseMessage));

        StatusWireMessage nullMessage =
            CreateMessage(
                constructor,
                null);

        Assert.Equal(
            LegacyJson,
            SerializeJson(
                nullMessage));
    }

    private static StatusWireMessage CreateMessage(
        ConstructorInfo constructor,
        bool? communicationSynchronized)
    {
        return
            Assert.IsType<StatusWireMessage>(
                constructor.Invoke(
                    new object?[]
                    {
                        StatusWireProtocol.ProtocolVersion,
                        StatusWireProtocol.StatusKind,
                        "2026-08-27T01:02:03.4567890Z",
                        1,
                        "COM17",
                        true,
                        StatusWireProtocol.GotoIdle,
                        StatusWireProtocol.MoveAxisIdle,
                        false,
                        StatusWireProtocol.PublicMotionTracking,
                        communicationSynchronized
                    }));
    }

    private static StatusWireMessage DeserializeJson(
        string json)
    {
        return
            StatusWireCodec.DeserializeStatus(
                Utf8WithoutBom.GetBytes(
                    json));
    }

    private static string SerializeJson(
        StatusWireMessage message)
    {
        return
            Utf8WithoutBom.GetString(
                StatusWireCodec.SerializeStatus(
                    message));
    }

    private static string AddCommunicationField(
        string json,
        string jsonValue)
    {
        Assert.EndsWith(
            "}",
            json);

        return
            json.Substring(
                0,
                json.Length - 1) +
            ",\"communicationSynchronized\":" +
            jsonValue +
            "}";
    }
}