using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireProtocolTests
{
    [Fact]
    public void Version1Identity_UsesExactProtocolTokens()
    {
        Assert.Equal(
            1,
            RapUpWireProtocol.ProtocolVersion);
        Assert.Equal(
            "rapUpSnapshotRequest",
            RapUpWireProtocol.SnapshotRequestKind);
        Assert.Equal(
            "rapUpSnapshot",
            RapUpWireProtocol.SnapshotResponseKind);
    }

    [Fact]
    public void CreateRapUpPipeName_Zero_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.RapUp.v1.Session-0",
            RapUpWireProtocol.CreateRapUpPipeName(0));
    }

    [Fact]
    public void CreateRapUpPipeName_PositiveSessionId_UsesExactProtocolName()
    {
        Assert.Equal(
            "ASCOM.MtsMTS3Telescope.Center.RapUp.v1.Session-42",
            RapUpWireProtocol.CreateRapUpPipeName(42));
    }
}
