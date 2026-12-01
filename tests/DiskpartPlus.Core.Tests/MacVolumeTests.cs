using System.Buffers.Binary;
using System.IO.Compression;
using DiskpartPlus.Core.MacVolumes;

namespace DiskpartPlus.Core.Tests;

/// <summary>Runs the readers against real images made on a Mac. See Fixtures/NOTICE.md.</summary>
public class MacVolumeTests
{
    [Fact]
    public void Reads_the_volume_name_from_an_apfs_container()
    {
        var volume = Assert.Single(ApfsReader.ReadVolumes(Reader(Image("apfs.raw"))));

        Assert.Equal("apfs_test", volume.Name);
        Assert.False(volume.Encrypted);
        Assert.True(volume.IsUserFacing);
    }

    [Fact]
    public void Reads_the_name_of_an_encrypted_apfs_volume_inside_a_gpt_disk()
    {
        var image = Image("apfs_encrypted.dmg");
        var partitionStart = FirstGptPartitionOffset(image);

        var volume = Assert.Single(ApfsReader.ReadVolumes(Reader(image, partitionStart)));

        Assert.Equal("SingleVolume", volume.Name);
        Assert.True(volume.Encrypted);
    }

    [Fact]
    public void Reads_the_volume_name_from_hfs_plus()
    {
        Assert.Equal("hfsplus_test", HfsPlusReader.ReadVolumeName(Reader(Image("hfsplus.raw"))));
    }

    [Fact]
    public void Each_reader_ignores_the_other_format()
    {
        Assert.Empty(ApfsReader.ReadVolumes(Reader(Image("hfsplus.raw"))));
        Assert.Null(HfsPlusReader.ReadVolumeName(Reader(Image("apfs.raw"))));
    }

    [Fact]
    public void Garbage_and_short_reads_give_nothing_instead_of_throwing()
    {
        var random = new Random(42);
        var noise = new byte[1024 * 1024];
        random.NextBytes(noise);

        Assert.Empty(ApfsReader.ReadVolumes(Reader(noise)));
        Assert.Null(HfsPlusReader.ReadVolumeName(Reader(noise)));
        Assert.Empty(ApfsReader.ReadVolumes((_, _) => []));
        Assert.Null(HfsPlusReader.ReadVolumeName((_, _) => []));

        // A real container cut off halfway.
        var truncated = Image("apfs.raw")[..(64 * 1024)];
        Assert.Empty(ApfsReader.ReadVolumes(Reader(truncated)));
    }

    [Fact]
    public void Corrupt_container_fields_dont_throw()
    {
        var image = Image("apfs.raw");

        // Point the object map somewhere silly.
        BinaryPrimitives.WriteUInt64LittleEndian(image.AsSpan(160, 8), ulong.MaxValue / 2);

        Assert.Empty(ApfsReader.ReadVolumes(Reader(image)));
    }

    [Fact]
    public void Housekeeping_volumes_are_not_user_facing()
    {
        Assert.False(new MacVolume("Preboot", MacVolumeRole.Preboot).IsUserFacing);
        Assert.False(new MacVolume("VM", MacVolumeRole.VirtualMemory).IsUserFacing);
        Assert.True(new MacVolume("Macintosh HD - Data", MacVolumeRole.Data).IsUserFacing);
    }

    private static byte[] Image(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".gz");
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var memory = new MemoryStream();
        gzip.CopyTo(memory);
        return memory.ToArray();
    }

    private static ReadBytes Reader(byte[] image, long start = 0) => (offset, count) =>
    {
        var from = start + offset;
        if (from < 0 || from >= image.Length)
        {
            return [];
        }

        var length = (int)Math.Min(count, image.Length - from);
        return image.AsSpan((int)from, length).ToArray();
    };

    // Reads the GPT partition table at LBA 1 and returns the byte offset of the first partition.
    private static long FirstGptPartitionOffset(byte[] image)
    {
        var entriesLba = BinaryPrimitives.ReadInt64LittleEndian(image.AsSpan(512 + 72, 8));
        var firstLba = BinaryPrimitives.ReadInt64LittleEndian(image.AsSpan((int)(entriesLba * 512) + 32, 8));
        return firstLba * 512;
    }
}
