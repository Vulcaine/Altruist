using System.Buffers.Binary;

using Altruist.Physx.ThreeD;

namespace Tests.Physx.Heightmap;

public sealed class RawHeightmapLoaderTests
{
    private const int Width = 5;
    private const int Height = 4;
    private const float CellSizeX = 2f;
    private const float CellSizeZ = 4f;
    private const float HeightScale = 0.5f;

    // Halfway between columns 1 and 2, and between rows 0 and 1.
    private const float ProbeX = 3f;
    private const float ProbeZ = 2f;

    [Fact]
    public void LoadUInt16Heightmap_ShouldKeepDimensionsAndApplyTheHeightScale()
    {
        var heightfield = Load(flipZ: true);

        Assert.Equal(Width, heightfield.Width);
        Assert.Equal(Height, heightfield.Height);
        Assert.Equal(CellSizeX, heightfield.CellSizeX);
        Assert.Equal(CellSizeZ, heightfield.CellSizeZ);
        Assert.Equal(1f, heightfield.HeightScale);
    }

    [Fact]
    public void LoadUInt16Heightmap_ShouldReadTheLastRowFirstWhenZIsFlipped()
    {
        float height = Load(flipZ: true).SampleHeight(ProbeX, ProbeZ);

        Assert.Equal(Ramp(column: 1.5f, row: 2.5f) * HeightScale, height, precision: 4);
    }

    [Fact]
    public void LoadUInt16Heightmap_ShouldKeepTheRowOrderWhenZIsNotFlipped()
    {
        float height = Load(flipZ: false).SampleHeight(ProbeX, ProbeZ);

        Assert.Equal(Ramp(column: 1.5f, row: 0.5f) * HeightScale, height, precision: 4);
    }

    private static HeightfieldData Load(bool flipZ)
    {
        using var stream = new MemoryStream(RampTerrain());
        return new RawHeightmapLoader().LoadUInt16Heightmap(stream, new RawHeightmapLoadOptions
        {
            Width = Width,
            Height = Height,
            CellSizeX = CellSizeX,
            CellSizeZ = CellSizeZ,
            HeightScale = HeightScale,
            FlipZ = flipZ,
        });
    }

    // Linear in both directions, so bilinear sampling is exact; steps above 255 use both bytes of a sample.
    private static float Ramp(float column, float row) => 300f * column + 7f * row;

    private static byte[] RampTerrain()
    {
        var bytes = new byte[Width * Height * sizeof(ushort)];
        for (int row = 0; row < Height; row++)
            for (int column = 0; column < Width; column++)
                BinaryPrimitives.WriteUInt16LittleEndian(
                    bytes.AsSpan((row * Width + column) * sizeof(ushort)), (ushort)Ramp(column, row));
        return bytes;
    }
}
