using DiskpartPlus.Core.Localization;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Partitions;

namespace DiskpartPlus.Core.Operations;

public sealed record FormatPartition(int DiskNumber, int PartitionNumber, FormatSpec Format)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() =>
        Text.Format("Op.Format", DiskNumber, PartitionNumber, Format.Describe());
}

/// <summary>
/// Deletes a partition. Override is needed for anything that isn't a plain data partition,
/// like EFI, recovery or a Mac partition. That's the case Disk Management greys out.
/// </summary>
public sealed record DeletePartition(int DiskNumber, int PartitionNumber, bool Override = false)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() =>
        Text.Format(Override ? "Op.DeleteOverride" : "Op.Delete", DiskNumber, PartitionNumber);
}

/// <summary>Grows a partition into the free space straight after it. A null size means "all of it".</summary>
public sealed record ExtendPartition(int DiskNumber, int PartitionNumber, ByteSize? By = null)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() => By is { } by
        ? Text.Format("Op.ExtendBy", DiskNumber, PartitionNumber, by)
        : Text.Format("Op.ExtendAll", DiskNumber, PartitionNumber);
}

public sealed record ShrinkPartition(int DiskNumber, int PartitionNumber, ByteSize By)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() => Text.Format("Op.Shrink", DiskNumber, PartitionNumber, By);
}

/// <summary>
/// Gives a partition a letter. Set Replacing when it already has one and you want to change it.
/// A null Letter means "the next free one".
/// </summary>
public sealed record AssignDriveLetter(int DiskNumber, int PartitionNumber, DriveLetter? Letter = null, DriveLetter? Replacing = null)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe()
    {
        var target = Letter is { } letter ? letter.WithColon : Text.Get("Op.TheNextFreeLetter");
        return Replacing is { } old
            ? Text.Format("Op.ChangeLetter", old.WithColon, DiskNumber, PartitionNumber, target)
            : Text.Format("Op.GiveLetter", DiskNumber, PartitionNumber, target);
    }
}

public sealed record RemoveDriveLetter(int DiskNumber, int PartitionNumber, DriveLetter Letter)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() =>
        Text.Format("Op.RemoveLetter", Letter.WithColon, DiskNumber, PartitionNumber);
}

public sealed record SetPartitionType(int DiskNumber, int PartitionNumber, PartitionType Type)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() =>
        Text.Format("Op.SetType", DiskNumber, PartitionNumber, Type.Name);
}

public sealed record SetGptAttributes(int DiskNumber, int PartitionNumber, GptAttributeFlags Attributes)
    : PartitionScopedOperation(DiskNumber, PartitionNumber)
{
    public override string Describe() =>
        Text.Format("Op.SetAttributes", DiskNumber, PartitionNumber, $"0x{(ulong)Attributes:X16}");
}
