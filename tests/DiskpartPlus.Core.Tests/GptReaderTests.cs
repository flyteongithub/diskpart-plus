using System.Buffers.Binary;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;
using DiskpartPlus.Core.Planning;
using DiskpartPlus.Core.Safety;

namespace DiskpartPlus.Core.Tests;

public class GptReaderTests
{
    [Theory]
    [InlineData(512)]
    [InlineData(4096)]
    public void Reads_every_flag_keyed_by_start_offset(int sectorSize)
    {
        var disk = FakeGpt(sectorSize, (2048, 0x8000000000000001), (4096, 0x4000000000000000));

        var attributes = GptReader.ReadAttributes((offset, count) => disk.AsSpan((int)offset, count).ToArray());

        Assert.Equal(2, attributes.Count);
        Assert.Equal(GptAttributeFlags.RequiredPartition | GptAttributeFlags.NoDriveLetter, attributes[2048L * sectorSize]);
        Assert.Equal(GptAttributeFlags.Hidden, attributes[4096L * sectorSize]);
    }

    [Fact]
    public void No_gpt_means_no_answers()
    {
        var blank = new byte[64 * 1024];
        Assert.Empty(GptReader.ReadAttributes((offset, count) => blank.AsSpan((int)offset, count).ToArray()));
        Assert.Empty(GptReader.ReadAttributes((_, _) => throw new IOException("unplugged")));
    }

    [Fact]
    public void Uninitialised_disk_counts_as_all_free()
    {
        var blank = TestDisks.UsbStick with { Number = 7, Style = PartitionStyle.Raw, Partitions = [], LargestFreeExtent = ByteSize.Zero };
        var context = new PlanningContext(TestDisks.Snapshot(blank)) { FileExists = _ => false };

        var plan = OperationPlanner.Create(
            [
                new ConvertPartitionStyle(7, PartitionStyle.Gpt),
                new CreatePartition(7, Size: ByteSize.FromMegabytes(8)) { SetType = PartitionTypes.Apfs },
                new CreatePartition(7, Size: ByteSize.FromMegabytes(8)) { SetType = PartitionTypes.HfsPlus },
            ],
            context);

        Assert.True(plan.CanRun, string.Join("\n", plan.Issues));

        var tooBig = OperationPlanner.Create([new ConvertPartitionStyle(7, PartitionStyle.Gpt), new CreatePartition(7, Size: blank.Size)], context);
        Assert.Contains(tooBig.Issues, i => i.Code == IssueCodes.NotEnoughSpace);
    }

    private static byte[] FakeGpt(int sectorSize, params (long FirstLba, ulong Attributes)[] partitions)
    {
        var disk = new byte[sectorSize * 40];
        var header = disk.AsSpan(sectorSize);
        "EFI PART"u8.CopyTo(header);
        BinaryPrimitives.WriteInt64LittleEndian(header[72..], 2);
        BinaryPrimitives.WriteInt32LittleEndian(header[80..], 128);
        BinaryPrimitives.WriteInt32LittleEndian(header[84..], 128);

        for (var i = 0; i < partitions.Length; i++)
        {
            var entry = disk.AsSpan(2 * sectorSize + i * 128, 128);
            PartitionTypes.BasicData.GptId!.Value.TryWriteBytes(entry);
            BinaryPrimitives.WriteInt64LittleEndian(entry[32..], partitions[i].FirstLba);
            BinaryPrimitives.WriteInt64LittleEndian(entry[40..], partitions[i].FirstLba + 100);
            BinaryPrimitives.WriteUInt64LittleEndian(entry[48..], partitions[i].Attributes);
        }

        return disk;
    }
}
