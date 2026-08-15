using MTS3.Core.StatusProtocol;

namespace MTS3.Core.Tests;

public sealed class StatusWireProtocolTests
{
    [Fact]
    public void CreateStatusPipeName_Zero_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.Status.v1.Session-0",
            StatusWireProtocol.CreateStatusPipeName(0));
    }

    [Fact]
    public void CreateStatusPipeName_PositiveSessionId_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.Status.v1.Session-42",
            StatusWireProtocol.CreateStatusPipeName(42));
    }
}
