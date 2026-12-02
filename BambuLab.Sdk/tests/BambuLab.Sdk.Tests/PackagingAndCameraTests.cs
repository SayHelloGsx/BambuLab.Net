using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Exceptions;
using BambuLab.Sdk.Packaging;
using Xunit;

namespace BambuLab.Sdk.Tests;

public class PackagingAndCameraTests
{
    [Fact]
    public async Task ThreeMfPackageReader_ExtractsPlatesMetadataAndThumbnail()
    {
        var fakePng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        const string sliceXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <config>
          <plate>
            <metadata key="index" value="1"/>
            <metadata key="plater_name" value="Benchy Hull"/>
            <metadata key="prediction" value="2840"/>
            <metadata key="weight" value="14.6"/>
            <filament id="1" type="PLA" color="#00AE42" used_g="14.6" used_m="4.85"/>
          </plate>
        </config>
        """;

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var cfg = zip.CreateEntry("Metadata/slice_info.config");
            await using (var s = cfg.Open())
            {
                await s.WriteAsync(Encoding.UTF8.GetBytes(sliceXml));
            }

            var png = zip.CreateEntry("Metadata/plate_1.png");
            await using (var s = png.Open())
            {
                await s.WriteAsync(fakePng);
            }

            var gcode = zip.CreateEntry("Metadata/plate_1.gcode");
            await using (var s = gcode.Open())
            {
                await s.WriteAsync(Encoding.UTF8.GetBytes("G28\n"));
            }
        }

        ms.Position = 0;
        var summary = await ThreeMfPackageReader.ReadAsync(ms);
        Assert.Single(summary.Plates);
        var plate = summary.Plates[0];
        Assert.Equal(1, plate.PlateNumber);
        Assert.Equal("Benchy Hull", plate.Name);
        Assert.Equal(2840, plate.EstimatedTimeSeconds);
        Assert.Equal(14.6f, plate.TotalWeightGrams, 2);
        Assert.True(plate.HasGcode);
        Assert.Equal(fakePng, plate.ThumbnailPng);
        Assert.Single(plate.Filaments);
        Assert.Equal("PLA", plate.Filaments[0].Type);
    }

    [Fact]
    public async Task Port6000CameraClient_Builds80BytePacket_And_ReadsJpegFrame()
    {
        var authPacket = BambuPort6000CameraClient.BuildAuthPacket("87654321", "bblp");
        Assert.Equal(80, authPacket.Length);
        Assert.Equal(0x40u, BinaryPrimitives.ReadUInt32LittleEndian(authPacket.AsSpan(0, 4)));
        Assert.Equal(0x3000u, BinaryPrimitives.ReadUInt32LittleEndian(authPacket.AsSpan(4, 4)));
        Assert.Equal("bblp", Encoding.ASCII.GetString(authPacket, 16, 4));
        Assert.Equal("87654321", Encoding.ASCII.GetString(authPacket, 48, 8));

        var fakeJpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0xFF, 0xD9 };
        var frameStreamBytes = new byte[16 + fakeJpeg.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frameStreamBytes.AsSpan(0, 4), fakeJpeg.Length);
        Array.Copy(fakeJpeg, 0, frameStreamBytes, 16, fakeJpeg.Length);

        using var validStream = new MemoryStream(frameStreamBytes);
        var extracted = await BambuPort6000CameraClient.ReadSingleFrameFromStreamAsync(validStream);
        Assert.Equal(fakeJpeg, extracted);

        // Non-JPEG payload should throw BambuLabCameraException
        var badBytes = new byte[16 + 6];
        BinaryPrimitives.WriteInt32LittleEndian(badBytes.AsSpan(0, 4), 6);
        using var invalidStream = new MemoryStream(badBytes);
        await Assert.ThrowsAsync<BambuLabCameraException>(() =>
            BambuPort6000CameraClient.ReadSingleFrameFromStreamAsync(invalidStream));
    }
}
