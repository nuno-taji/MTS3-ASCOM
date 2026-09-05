using System;
using System.Reflection;
using MTS3.Core.Communication;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class LoggingLevelContractTests
{
    private static readonly Assembly CoreAssembly =
        typeof(SerialTransport).Assembly;

    [Fact]
    public void CoreExposesExactlyThreeLoggingLevels()
    {
        Type? loggingLevelType =
            CoreAssembly.GetType(
                "MTS3.Core.LoggingProtocol.LoggingLevel");

        Assert.NotNull(loggingLevelType);
        Assert.True(loggingLevelType!.IsEnum);

        Assert.Equal(
            new[]
            {
                "Off",
                "Troubleshooting",
                "Detailed"
            },
            Enum.GetNames(loggingLevelType));
    }

    [Fact]
    public void LoggingPipeNameIsScopedToWindowsSession()
    {
        Type? protocolType =
            CoreAssembly.GetType(
                "MTS3.Core.LoggingProtocol.LoggingWireProtocol");

        Assert.NotNull(protocolType);

        MethodInfo? createPipeName =
            protocolType!.GetMethod(
                "CreateLoggingPipeName",
                BindingFlags.Public |
                BindingFlags.Static);

        Assert.NotNull(createPipeName);

        string? pipeName =
            createPipeName!.Invoke(
                null,
                new object[] { 42 })
            as string;

        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.Logging.v1.Session-42",
            pipeName);
    }
}