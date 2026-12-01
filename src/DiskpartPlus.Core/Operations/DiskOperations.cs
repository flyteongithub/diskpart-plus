using DiskpartPlus.Core.Localization;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Partitions;

namespace DiskpartPlus.Core.Operations;

/// <summary>Removes every partition from the disk. With ZeroEverySector it also writes zeros over the whole thing.</summary>
public sealed record CleanDisk(int DiskNumber, bool ZeroEverySector = false) : DiskScopedOperation(DiskNumber)
{
    public override string Describe() => Text.Format(ZeroEverySector ? "Op.CleanAll" : "Op.Clean", DiskNumber);
}

/// <summary>Switches an empty disk between GPT and MBR.</summary>
public sealed record ConvertPartitionStyle(int DiskNumber, PartitionStyle To) : DiskScopedOperation(DiskNumber)
{
    public override string Describe() => Text.Format("Op.Convert", DiskNumber, To.ToString().ToUpperInvariant());
}

public sealed record SetDiskOnline(int DiskNumber, bool Online) : DiskScopedOperation(DiskNumber)
{
    public override string Describe() => Text.Format(Online ? "Op.Online" : "Op.Offline", DiskNumber);
}

/// <summary>Sets or clears the read-only flag. Clearing it fixes a lot of "write protected" USB sticks.</summary>
public sealed record SetDiskReadOnly(int DiskNumber, bool ReadOnly) : DiskScopedOperation(DiskNumber)
{
    public override string Describe() => Text.Format(ReadOnly ? "Op.ReadOnlyOn" : "Op.ReadOnlyOff", DiskNumber);
}

/// <summary>
/// Changes the disk's ID. Useful when two disks clash after cloning and Windows keeps one of them offline.
/// GPT disks take a GUID. MBR disks take 8 hex digits.
/// </summary>
public sealed record SetDiskUniqueId(int DiskNumber, string Id) : DiskScopedOperation(DiskNumber)
{
    public override string Describe() => Text.Format("Op.DiskId", DiskNumber, Id);
}

/// <summary>
/// Creates a partition. It can also format it, give it a letter and set its type and flags in the
/// same go, while diskpart still has the new partition selected.
/// </summary>
public sealed record CreatePartition(
    int DiskNumber,
    NewPartitionKind Kind = NewPartitionKind.Primary,
    ByteSize? Size = null,
    FormatSpec? Format = null,
    DriveAssignment? Assign = null) : DiskScopedOperation(DiskNumber)
{
    /// <summary>Changes the type after creating it, like marking it as a recovery partition.</summary>
    public PartitionType? SetType { get; init; }

    public GptAttributeFlags? Attributes { get; init; }

    /// <summary>Marks it active, which BIOS machines boot from. MBR only.</summary>
    public bool Active { get; init; }

    public override string Describe()
    {
        var key = Kind switch
        {
            NewPartitionKind.Efi => "Op.CreateEfi",
            NewPartitionKind.MicrosoftReserved => "Op.CreateMsr",
            _ => "Op.CreatePrimary",
        };

        var size = Size is { } s ? s.ToString() : Text.Get("Op.AllFreeSpace");
        var text = Text.Format(key, DiskNumber, size);

        if (Format is not null)
        {
            text += $", {Format.Describe()}";
        }

        if (Assign is not null)
        {
            text += $", {Assign.Describe()}";
        }

        if (SetType is not null)
        {
            text += Text.Format("Op.AndType", SetType.Name);
        }

        if (Active)
        {
            text += Text.Get("Op.AndActive");
        }

        return text;
    }
}
