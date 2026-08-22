using System.Reflection;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingPipeNameContractTests
{
    [Fact]
    public void
        CreateFramingPipeName_Zero_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.Framing.v1.Session-0",
            InvokeCreateFramingPipeName(
                0));
    }

    [Fact]
    public void
        CreateFramingPipeName_PositiveSessionId_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.Framing.v1.Session-42",
            InvokeCreateFramingPipeName(
                42));
    }

    private static string
        InvokeCreateFramingPipeName(
            int sessionId)
    {
        MethodInfo? method =
            typeof(FramingWireProtocol)
                .GetMethod(
                    "CreateFramingPipeName",
                    BindingFlags.Public |
                    BindingFlags.Static,
                    null,
                    new[]
                    {
                        typeof(int)
                    },
                    null);

        Assert.NotNull(
            method);

        object? result =
            method!.Invoke(
                null,
                new object[]
                {
                    sessionId
                });

        return
            Assert.IsType<string>(
                result);
    }
}
