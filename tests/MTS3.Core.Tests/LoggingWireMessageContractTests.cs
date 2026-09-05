using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class LoggingWireMessageContractTests
{
    private static readonly Assembly CoreAssembly =
        typeof(LoggingWireProtocol).Assembly;

    [Fact]
    public void LoggingWireProtocolDefinesV1SettingsContract()
    {
        Assert.Equal(
            1,
            ReadProtocolConstant<int>(
                "ProtocolVersion"));

        Assert.Equal(
            "loggingGet",
            ReadProtocolConstant<string>(
                "GetRequestKind"));

        Assert.Equal(
            "loggingSet",
            ReadProtocolConstant<string>(
                "SetRequestKind"));

        Assert.Equal(
            "loggingState",
            ReadProtocolConstant<string>(
                "StateResponseKind"));

        Assert.Equal(
            65536,
            ReadProtocolConstant<int>(
                "MaximumPayloadLength"));
    }

    [Fact]
    public void GetRequestHasExactVersionAndKindContract()
    {
        Type type =
            GetLoggingType(
                "LoggingGetRequestWireMessage");

        AssertWireType(type);

        AssertPublicPropertyNames(
            type,
            "Kind",
            "Version");

        AssertDataMember(
            type,
            "Version",
            typeof(int),
            "version",
            1);

        AssertDataMember(
            type,
            "Kind",
            typeof(string),
            "kind",
            2);

        ConstructorInfo constructor =
            GetConstructor(
                type,
                typeof(int),
                typeof(string));

        object message =
            constructor.Invoke(
                new object[]
                {
                    1,
                    "loggingGet"
                });

        Assert.Equal(
            1,
            GetPropertyValue<int>(
                type,
                message,
                "Version"));

        Assert.Equal(
            "loggingGet",
            GetPropertyValue<string>(
                type,
                message,
                "Kind"));
    }

    [Fact]
    public void SetRequestHasExactVersionKindAndLevelContract()
    {
        Type type =
            GetLoggingType(
                "LoggingSetRequestWireMessage");

        AssertWireType(type);

        AssertPublicPropertyNames(
            type,
            "Kind",
            "Level",
            "Version");

        AssertDataMember(
            type,
            "Version",
            typeof(int),
            "version",
            1);

        AssertDataMember(
            type,
            "Kind",
            typeof(string),
            "kind",
            2);

        AssertDataMember(
            type,
            "Level",
            typeof(string),
            "level",
            3);

        ConstructorInfo constructor =
            GetConstructor(
                type,
                typeof(int),
                typeof(string),
                typeof(string));

        object message =
            constructor.Invoke(
                new object[]
                {
                    1,
                    "loggingSet",
                    "Detailed"
                });

        Assert.Equal(
            1,
            GetPropertyValue<int>(
                type,
                message,
                "Version"));

        Assert.Equal(
            "loggingSet",
            GetPropertyValue<string>(
                type,
                message,
                "Kind"));

        Assert.Equal(
            "Detailed",
            GetPropertyValue<string>(
                type,
                message,
                "Level"));
    }

    [Fact]
    public void StateResponseHasExactVersionKindAndLevelContract()
    {
        Type type =
            GetLoggingType(
                "LoggingStateResponseWireMessage");

        AssertWireType(type);

        AssertPublicPropertyNames(
            type,
            "Kind",
            "Level",
            "Version");

        AssertDataMember(
            type,
            "Version",
            typeof(int),
            "version",
            1);

        AssertDataMember(
            type,
            "Kind",
            typeof(string),
            "kind",
            2);

        AssertDataMember(
            type,
            "Level",
            typeof(string),
            "level",
            3);

        ConstructorInfo constructor =
            GetConstructor(
                type,
                typeof(int),
                typeof(string),
                typeof(string));

        object message =
            constructor.Invoke(
                new object[]
                {
                    1,
                    "loggingState",
                    "Troubleshooting"
                });

        Assert.Equal(
            1,
            GetPropertyValue<int>(
                type,
                message,
                "Version"));

        Assert.Equal(
            "loggingState",
            GetPropertyValue<string>(
                type,
                message,
                "Kind"));

        Assert.Equal(
            "Troubleshooting",
            GetPropertyValue<string>(
                type,
                message,
                "Level"));
    }

    private static T ReadProtocolConstant<T>(
        string name)
    {
        FieldInfo field =
            typeof(LoggingWireProtocol).GetField(
                name,
                BindingFlags.Public |
                BindingFlags.Static);

        Assert.NotNull(field);
        Assert.True(
            field.IsLiteral,
            $"{name} must be a public const field.");
        Assert.False(field.IsInitOnly);

        return
            Assert.IsType<T>(
                field.GetRawConstantValue());
    }

    private static Type GetLoggingType(
        string typeName)
    {
        Type type =
            CoreAssembly.GetType(
                "MTS3.Core.LoggingProtocol." +
                typeName,
                false);

        Assert.NotNull(type);

        return type;
    }

    private static void AssertWireType(
        Type type)
    {
        Assert.True(type.IsPublic);
        Assert.True(type.IsSealed);

        Assert.NotNull(
            type.GetCustomAttribute<
                DataContractAttribute>());
    }

    private static void AssertPublicPropertyNames(
        Type type,
        params string[] expected)
    {
        string[] actual =
            type.GetProperties(
                    BindingFlags.Instance |
                    BindingFlags.Public)
                .Select(
                    property =>
                        property.Name)
                .OrderBy(
                    name =>
                        name,
                    StringComparer.Ordinal)
                .ToArray();

        string[] sortedExpected =
            expected
                .OrderBy(
                    name =>
                        name,
                    StringComparer.Ordinal)
                .ToArray();

        Assert.Equal(
            sortedExpected,
            actual);
    }

    private static void AssertDataMember(
        Type type,
        string propertyName,
        Type propertyType,
        string wireName,
        int order)
    {
        PropertyInfo property =
            type.GetProperty(
                propertyName,
                BindingFlags.Instance |
                BindingFlags.Public);

        Assert.NotNull(property);

        Assert.Equal(
            propertyType,
            property.PropertyType);

        Assert.True(property.CanRead);

        Assert.NotNull(
            property.SetMethod);

        Assert.True(
            property.SetMethod.IsPrivate,
            $"{type.Name}.{propertyName} setter must be private.");

        DataMemberAttribute member =
            property.GetCustomAttribute<
                DataMemberAttribute>();

        Assert.NotNull(member);

        Assert.Equal(
            wireName,
            member.Name);

        Assert.Equal(
            order,
            member.Order);

        Assert.True(member.IsRequired);
    }

    private static ConstructorInfo GetConstructor(
        Type type,
        params Type[] parameterTypes)
    {
        ConstructorInfo constructor =
            type.GetConstructor(
                parameterTypes);

        Assert.NotNull(constructor);

        return constructor;
    }

    private static T GetPropertyValue<T>(
        Type type,
        object instance,
        string propertyName)
    {
        PropertyInfo property =
            type.GetProperty(
                propertyName,
                BindingFlags.Instance |
                BindingFlags.Public);

        Assert.NotNull(property);

        return
            Assert.IsType<T>(
                property.GetValue(instance));
    }
}