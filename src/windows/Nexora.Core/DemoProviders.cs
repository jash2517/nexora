namespace Nexora.Core;

public sealed record DemoSnapshotData(
    string MediaTitle,
    string MediaArtist,
    int VolumePercent,
    int CpuPercent,
    double MemoryUsedGb,
    double MemoryTotalGb)
{
    public static readonly DemoSnapshotData Sample = new(
        "Midnight City (Demo Fixture)",
        "Nexora Demo Audio",
        68,
        18,
        7.4,
        16.0);
}
