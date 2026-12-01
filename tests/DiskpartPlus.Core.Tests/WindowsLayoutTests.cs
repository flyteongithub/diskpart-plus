using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;
using DiskpartPlus.Core.Planning;
using DiskpartPlus.Core.Safety;
using DiskpartPlus.Core.Templates;

namespace DiskpartPlus.Core.Tests;

public class WindowsLayoutTests
{
    private static OperationPlan Plan(IEnumerable<DiskOperation> operations) =>
        OperationPlanner.Create(operations, TestDisks.Context());

    [Fact]
    public void Gpt_layout_matches_windows_setup()
    {
        var plan = Plan(WindowsInstallLayout.Build(TestDisks.DataDisk));
        var windowsMb = TestDisks.DataDisk.Size.WholeMegabytes - 96 - 260 - 1024;

        Assert.True(plan.CanRun);
        Assert.Equal(
            new[]
            {
                "select disk 3", "clean",
                "select disk 3", "convert gpt",
                "select disk 3", "create partition efi size=260", "format fs=fat32 label=\"System\" quick",
                "select disk 3", $"create partition primary size={windowsMb}", "format fs=ntfs label=\"Windows\" quick", "assign",
                "select disk 3", "create partition primary", "format fs=ntfs label=\"Recovery\" quick",
                "set id=de94bba4-06d1-4d40-a16a-bfd50179d6ac override", "gpt attributes=0x8000000000000001",
            },
            plan.Script!.Commands.ToList());
    }

    [Fact]
    public void Mbr_layout_has_an_active_system_partition_and_type_27_recovery()
    {
        var plan = Plan(WindowsInstallLayout.Build(TestDisks.DataDisk, new WindowsInstallLayoutOptions { Style = PartitionStyle.Mbr, SystemSize = ByteSize.FromMegabytes(100) }));
        var commands = plan.Script!.Commands.ToList();

        Assert.True(plan.CanRun);
        Assert.Contains("convert mbr", commands);
        Assert.Contains("active", commands);
        Assert.Contains("set id=27 override", commands);
        Assert.DoesNotContain(commands, c => c.StartsWith("gpt attributes", StringComparison.Ordinal));
        Assert.DoesNotContain(commands, c => c.StartsWith("create partition efi", StringComparison.Ordinal));
    }

    [Fact]
    public void A_windows_size_adds_a_data_partition_before_recovery()
    {
        var options = new WindowsInstallLayoutOptions { WindowsSize = ByteSize.FromGigabytes(500) };
        var creates = WindowsInstallLayout.Build(TestDisks.DataDisk, options).OfType<CreatePartition>().ToList();

        Assert.Equal(4, creates.Count);
        Assert.Equal("Windows", creates[1].Format!.Label);
        Assert.Equal(ByteSize.FromGigabytes(500), creates[1].Size);
        Assert.Equal("Data", creates[2].Format!.Label);
        Assert.Equal(PartitionTypes.WindowsRecovery, creates[3].SetType);
        Assert.Null(creates[3].Size);
        Assert.True(Plan(WindowsInstallLayout.Build(TestDisks.DataDisk, options)).CanRun);
    }

    [Fact]
    public void Without_recovery_windows_fills_the_disk()
    {
        var creates = WindowsInstallLayout.Build(TestDisks.DataDisk, new WindowsInstallLayoutOptions { RecoverySize = null })
            .OfType<CreatePartition>().ToList();

        Assert.Equal(2, creates.Count);
        Assert.Null(creates[1].Size);
    }

    [Fact]
    public void A_windows_partition_bigger_than_the_disk_is_blocked()
    {
        var plan = Plan(WindowsInstallLayout.Build(TestDisks.DataDisk, new WindowsInstallLayoutOptions { WindowsSize = ByteSize.FromTerabytes(4) }));

        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.NotEnoughSpace);
    }

    [Fact]
    public void Wont_lay_out_the_windows_disk()
    {
        Assert.False(Plan(WindowsInstallLayout.Build(TestDisks.WindowsDisk)).CanRun);
    }

    [Fact]
    public void Type_flags_and_active_have_to_fit_the_disk()
    {
        DiskOperation[] wrong =
        [
            new CleanDisk(3),
            new ConvertPartitionStyle(3, PartitionStyle.Gpt),
            new CreatePartition(3, Size: ByteSize.FromGigabytes(1)) { Active = true },
            new CreatePartition(3, Size: ByteSize.FromGigabytes(1)) { SetType = PartitionTypes.MbrWindowsRecovery },
        ];

        var plan = Plan(wrong);

        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.MbrOnly);
        Assert.Contains(plan.Issues, i => i.Code == IssueCodes.TypeDoesNotFitDisk);
        Assert.Contains(Plan([new CleanDisk(2), new ConvertPartitionStyle(2, PartitionStyle.Mbr), new CreatePartition(2) { Attributes = GptAttributeFlags.Hidden }]).Issues, i => i.Code == IssueCodes.GptOnly);
    }
}
