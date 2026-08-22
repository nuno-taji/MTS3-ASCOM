using System.Reflection;
using System.Runtime.Serialization;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireResultContractTests
{
    [Fact]
    public void Protocol_DefinesExactResultKinds()
    {
        Assert.Equal(
            "startFramingResult",
            FramingWireProtocol.StartResultKind);

        Assert.Equal(
            "stopFramingResult",
            FramingWireProtocol.StopResultKind);
    }

    [Fact]
    public void StartResult_ConstructorPreservesFields()
    {
        var message =
            new FramingStartResultWireMessage(
                1,
                "startFramingResult",
                "01234567-89ab-cdef-0123-456789abcdef",
                true);

        Assert.Equal(1, message.Version);
        Assert.Equal(
            "startFramingResult",
            message.Kind);
        Assert.Equal(
            "01234567-89ab-cdef-0123-456789abcdef",
            message.FramingSessionId);
        Assert.True(message.Accepted);
    }

    [Fact]
    public void StopResult_ConstructorPreservesFields()
    {
        var message =
            new FramingStopResultWireMessage(
                1,
                "stopFramingResult",
                "01234567-89ab-cdef-0123-456789abcdef",
                false);

        Assert.Equal(1, message.Version);
        Assert.Equal(
            "stopFramingResult",
            message.Kind);
        Assert.Equal(
            "01234567-89ab-cdef-0123-456789abcdef",
            message.FramingSessionId);
        Assert.False(message.Accepted);
    }

    [Theory]
    [InlineData(typeof(FramingStartResultWireMessage))]
    [InlineData(typeof(FramingStopResultWireMessage))]
    public void ResultDto_HasExactWireMembers(
        Type messageType)
    {
        Assert.NotNull(
            messageType.GetCustomAttribute<DataContractAttribute>());

        AssertWireMember(
            messageType,
            nameof(FramingStartResultWireMessage.Version),
            "version",
            1);

        AssertWireMember(
            messageType,
            nameof(FramingStartResultWireMessage.Kind),
            "kind",
            2);

        AssertWireMember(
            messageType,
            nameof(FramingStartResultWireMessage.FramingSessionId),
            "framingSessionId",
            3);

        AssertWireMember(
            messageType,
            nameof(FramingStartResultWireMessage.Accepted),
            "accepted",
            4);

        PropertyInfo[] dataMembers =
            messageType
                .GetProperties(
                    BindingFlags.Instance |
                    BindingFlags.Public)
                .Where(
                    property =>
                        property.GetCustomAttribute<DataMemberAttribute>()
                        != null)
                .ToArray();

        Assert.Equal(
            4,
            dataMembers.Length);
    }

    private static void AssertWireMember(
        Type messageType,
        string propertyName,
        string wireName,
        int order)
    {
        PropertyInfo property =
            Assert.IsAssignableFrom<PropertyInfo>(
                messageType.GetProperty(
                    propertyName,
                    BindingFlags.Instance |
                    BindingFlags.Public));

        DataMemberAttribute attribute =
            Assert.IsType<DataMemberAttribute>(
                property.GetCustomAttribute<DataMemberAttribute>());

        Assert.Equal(
            wireName,
            attribute.Name);

        Assert.Equal(
            order,
            attribute.Order);

        Assert.True(
            attribute.IsRequired);
    }
}
