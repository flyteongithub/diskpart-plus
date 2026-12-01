using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;

namespace DiskpartPlus.Core.Templates;

public sealed record WindowsInstallLayoutOptions
{
    /// <summary>GPT for UEFI machines, MBR for old BIOS ones.</summary>
    public PartitionStyle Style { get; init; } = PartitionStyle.Gpt;

    /// <summary>The EFI partition on GPT, or the active system partition on MBR.</summary>
    public ByteSize SystemSize { get; init; } = ByteSize.FromMegabytes(260);

    /// <summary>Null gives Windows everything that's left. Set it to put a data partition after Windows.</summary>
    public ByteSize? WindowsSize { get; init; }

    /// <summary>Null leaves out the recovery partition.</summary>
    public ByteSize? RecoverySize { get; init; } = ByteSize.FromMegabytes(1024);

    public DriveAssignment? WindowsLetter { get; init; } = DriveAssignment.NextFree;

    public FileSystemKind DataFileSystem { get; init; } = FileSystemKind.Ntfs;

    public string DataLabel { get; init; } = "Data";
}

/// <summary>
/// Lays a disk out the way Windows Setup does: system partition, Windows, then recovery at the
/// end, ready to install or apply an image to. Follows Microsoft's sample diskpart scripts,
/// except sizes are worked out up front instead of shrinking afterwards.
/// </summary>
public static class WindowsInstallLayout
{
    // Room for partition tables, alignment and the MSR that "convert gpt" adds by itself.
    private static readonly ByteSize Headroom = ByteSize.FromMegabytes(96);

    // A data partition smaller than this isn't worth making.
    private static readonly ByteSize SmallestDataPartition = ByteSize.FromGigabytes(1);

    public static IReadOnlyList<DiskOperation> Build(DiskInfo disk, WindowsInstallLayoutOptions? options = null)
    {
        options ??= new WindowsInstallLayoutOptions();
        var gpt = options.Style == PartitionStyle.Gpt;
        var recovery = options.RecoverySize is { } r && r.WholeMegabytes > 0 ? r : (ByteSize?)null;

        var operations = new List<DiskOperation>
        {
            new CleanDisk(disk.Number),
            new ConvertPartitionStyle(disk.Number, options.Style),
            gpt
                ? new CreatePartition(disk.Number, NewPartitionKind.Efi, options.SystemSize, new FormatSpec(FileSystemKind.Fat32, "System"))
                : new CreatePartition(disk.Number, NewPartitionKind.Primary, options.SystemSize, new FormatSpec(FileSystemKind.Ntfs, "System")) { Active = true },
        };

        // Everything after the system partition, less the recovery partition at the end.
        var usable = disk.Size - Headroom - options.SystemSize - (recovery ?? ByteSize.Zero);
        var fill = recovery is null ? (ByteSize?)null : usable;
        var chosen = options.WindowsSize;

        // Too big is left for the planner to report. Too little left over for a data partition
        // just means Windows fills the space.
        var addData = chosen is { } c && c <= usable && usable - c >= SmallestDataPartition;
        var windowsSize = chosen is { } w && (w > usable || addData) ? w : fill;

        operations.Add(new CreatePartition(disk.Number, NewPartitionKind.Primary, windowsSize, new FormatSpec(FileSystemKind.Ntfs, "Windows"), options.WindowsLetter));

        if (addData)
        {
            var dataSize = recovery is null ? (ByteSize?)null : usable - chosen!.Value;
            operations.Add(new CreatePartition(disk.Number, NewPartitionKind.Primary, dataSize, new FormatSpec(options.DataFileSystem, options.DataLabel), DriveAssignment.NextFree));
        }

        if (recovery is not null)
        {
            // The recovery partition takes whatever is left, which is the requested size plus a little slack.
            operations.Add(new CreatePartition(disk.Number, NewPartitionKind.Primary, Format: new FormatSpec(FileSystemKind.Ntfs, "Recovery"))
            {
                SetType = gpt ? PartitionTypes.WindowsRecovery : PartitionTypes.MbrWindowsRecovery,
                Attributes = gpt ? GptAttributeFlags.RequiredPartition | GptAttributeFlags.NoDriveLetter : null,
            });
        }

        return operations;
    }
}
