using System.Globalization;
using DiskpartPlus.Core.Localization;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;
using DiskpartPlus.Core.Planning;

namespace DiskpartPlus.Core.Safety;

/// <summary>
/// Catches things diskpart would reject, so the user gets one clear line up front instead of an
/// error halfway through a script. Only blockers, no nagging.
/// </summary>
internal static class OperationValidator
{
    private static readonly ByteSize Fat32FormatLimit = ByteSize.FromGigabytes(32);
    private static readonly ByteSize MinimumVirtualDisk = ByteSize.FromMegabytes(3);
    private static readonly ByteSize MaximumVhd = ByteSize.FromGigabytes(2040);
    private static readonly ByteSize MaximumVhdx = ByteSize.FromTerabytes(64);

    public static void Check(DiskOperation operation, PlanState state, List<PlanIssue> issues)
    {
        switch (operation)
        {
            case CleanDisk clean:
                CheckWritableDisk(clean, state, issues);
                break;

            case ConvertPartitionStyle convert:
                CheckConvert(convert, state, issues);
                break;

            case SetDiskOnline online:
                state.ResolveDisk(online, issues);
                break;

            case SetDiskReadOnly readOnly:
                CheckOnlineDisk(readOnly, state, issues);
                break;

            case SetDiskUniqueId uniqueId:
                CheckUniqueId(uniqueId, state, issues);
                break;

            case CreatePartition create:
                CheckCreate(create, state, issues);
                break;

            case FormatPartition format:
                CheckFormat(format, state, issues);
                break;

            case DeletePartition delete:
                CheckWritablePartition(delete, state, issues);
                break;

            case ExtendPartition extend:
                CheckExtend(extend, state, issues);
                break;

            case ShrinkPartition shrink:
                CheckShrink(shrink, state, issues);
                break;

            case AssignDriveLetter assign:
                CheckAssign(assign, state, issues);
                break;

            case RemoveDriveLetter remove:
                CheckRemoveLetter(remove, state, issues);
                break;

            case SetPartitionType setType:
                CheckSetType(setType, state, issues);
                break;

            case SetGptAttributes attributes:
                CheckGptAttributes(attributes, state, issues);
                break;

            case CreateVirtualDisk create:
                CheckCreateVirtualDisk(create, state, issues);
                break;

            case AttachVirtualDisk attach:
                CheckAttach(attach, state, issues);
                break;

            case DetachVirtualDisk detach:
                if (CheckPath(detach, state, issues) && state.Snapshot.FindVirtualDisk(detach.FilePath) is null)
                {
                    issues.Add(Blocker(IssueCodes.NotAttached, Text.Get("Issue.NotAttached"), detach));
                }

                break;
        }
    }

    private static DiskInfo? CheckOnlineDisk(DiskScopedOperation operation, PlanState state, List<PlanIssue> issues)
    {
        var disk = state.ResolveDisk(operation, issues);
        if (disk is { IsOffline: true })
        {
            issues.Add(Blocker(IssueCodes.DiskOffline, Text.Format("Issue.DiskOffline", disk.Number), operation));
        }

        return disk;
    }

    private static DiskInfo? CheckWritableDisk(DiskScopedOperation operation, PlanState state, List<PlanIssue> issues)
    {
        var disk = CheckOnlineDisk(operation, state, issues);
        if (disk is { IsReadOnly: true })
        {
            issues.Add(Blocker(IssueCodes.DiskReadOnly, Text.Format("Issue.DiskReadOnly", disk.Number), operation));
        }

        return disk;
    }

    private static PartitionInfo? CheckWritablePartition(PartitionScopedOperation operation, PlanState state, List<PlanIssue> issues)
    {
        var disk = CheckWritableDisk(operation, state, issues);
        return disk is null ? null : state.ResolvePartition(operation, issues);
    }

    private static void CheckConvert(ConvertPartitionStyle convert, PlanState state, List<PlanIssue> issues)
    {
        if (convert.To is not (PartitionStyle.Gpt or PartitionStyle.Mbr))
        {
            issues.Add(Blocker(IssueCodes.InvalidStyle, Text.Get("Issue.PickStyle"), convert));
            return;
        }

        var disk = CheckWritableDisk(convert, state, issues);
        if (disk is null)
        {
            return;
        }

        if (!state.IsEmpty(disk))
        {
            issues.Add(Blocker(IssueCodes.DiskNotEmpty,
                Text.Format("Issue.HasPartitions", disk.Number), convert));
        }
        else if (state.StyleOf(disk) == convert.To)
        {
            issues.Add(Blocker(IssueCodes.AlreadyThatStyle,
                Text.Format("Issue.AlreadyStyle", disk.Number, Style(convert.To)), convert));
        }
    }

    private static void CheckUniqueId(SetDiskUniqueId uniqueId, PlanState state, List<PlanIssue> issues)
    {
        var disk = CheckWritableDisk(uniqueId, state, issues);
        if (disk is null)
        {
            return;
        }

        var style = state.StyleOf(disk);
        var valid = style switch
        {
            PartitionStyle.Gpt => Guid.TryParse(uniqueId.Id, out _),
            PartitionStyle.Mbr => uniqueId.Id.Length == 8
                && uint.TryParse(uniqueId.Id, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
                && value != 0,
            _ => false,
        };

        if (!valid)
        {
            var key = style switch
            {
                PartitionStyle.Gpt => "Issue.DiskIdGuid",
                PartitionStyle.Mbr => "Issue.DiskIdHex",
                _ => "Issue.DiskIdNoStyle",
            };
            issues.Add(Blocker(IssueCodes.InvalidDiskId, Text.Format(key, disk.Number), uniqueId));
        }
    }

    private static void CheckCreate(CreatePartition create, PlanState state, List<PlanIssue> issues)
    {
        var disk = CheckWritableDisk(create, state, issues);
        if (disk is null)
        {
            return;
        }

        var style = state.StyleOf(disk);
        if (create.Kind is NewPartitionKind.Efi or NewPartitionKind.MicrosoftReserved && style != PartitionStyle.Gpt)
        {
            issues.Add(Blocker(IssueCodes.GptOnly, Text.Get("Issue.EfiMsrNeedGpt"), create));
        }

        var free = state.FreeSpaceOn(disk);
        if (create.Size is { } size)
        {
            if (size.WholeMegabytes < 1)
            {
                issues.Add(Blocker(IssueCodes.TooSmall, Text.Get("Issue.Min1Mb"), create));
            }
            else if (size > free)
            {
                issues.Add(Blocker(IssueCodes.NotEnoughSpace, Text.Format("Issue.OnlyFree", free), create));
            }
        }
        else if (free.WholeMegabytes < 1)
        {
            issues.Add(Blocker(IssueCodes.NotEnoughSpace, Text.Format("Issue.NoFreeSpace", disk.Number), create));
        }

        if (create.Format is not null)
        {
            CheckFormatSpec(create.Format, create.Size ?? free, create, state, issues);
        }

        if (create.Assign?.Letter is { } letter && state.IsLetterTaken(letter))
        {
            issues.Add(Blocker(IssueCodes.LetterInUse, Text.Format("Issue.LetterTaken", letter.WithColon), create));
        }

        // Type and flags apply to the disk as it will be by this step.
        var styleAfter = style == PartitionStyle.Raw ? PartitionStyle.Mbr : style;
        if (create.SetType is { } type && type.DiskpartId(styleAfter) is null)
        {
            issues.Add(Blocker(IssueCodes.TypeDoesNotFitDisk, Text.Format("Issue.TypeNotValid", type.Name, Style(styleAfter)), create));
        }

        if (create.Attributes is not null && styleAfter != PartitionStyle.Gpt)
        {
            issues.Add(Blocker(IssueCodes.GptOnly, Text.Get("Issue.GptOnly"), create));
        }

        if (create.Active && styleAfter != PartitionStyle.Mbr)
        {
            issues.Add(Blocker(IssueCodes.MbrOnly, Text.Get("Issue.MbrActiveOnly"), create));
        }
    }

    private static void CheckFormat(FormatPartition format, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(format, state, issues);
        if (partition is null)
        {
            return;
        }

        CheckFormatSpec(format.Format, partition.Size, format, state, issues);
    }

    private static void CheckFormatSpec(FormatSpec spec, ByteSize size, DiskOperation operation, PlanState state, List<PlanIssue> issues)
    {
        var fs = spec.FileSystem;
        if (!fs.CanFormatTo())
        {
            issues.Add(Blocker(IssueCodes.CantFormatTo, Text.Get("Issue.CantFormat"), operation));
            return;
        }

        if (spec.Label.Length > fs.MaxLabelLength())
        {
            issues.Add(Blocker(IssueCodes.LabelTooLong,
                Text.Format("Issue.LabelTooLong", fs.DisplayName(), fs.MaxLabelLength()), operation));
        }

        if (fs.FindBadLabelChar(spec.Label) is { } bad)
        {
            var message = char.IsControl(bad)
                ? Text.Format("Issue.LabelControlChar", fs.DisplayName())
                : Text.Format("Issue.LabelBadChar", fs.DisplayName(), bad);
            issues.Add(Blocker(IssueCodes.LabelBadCharacter, message, operation));
        }
        else if (!state.Context.ScriptCanHold(spec.Label))
        {
            issues.Add(Blocker(IssueCodes.UnsupportedCharacters,
                Text.Get("Issue.LabelCodePage"), operation));
        }

        if (fs == FileSystemKind.Fat32 && size > Fat32FormatLimit)
        {
            issues.Add(Blocker(IssueCodes.Fat32TooLarge,
                Text.Get("Issue.Fat32TooBig"), operation));
        }
    }

    private static void CheckExtend(ExtendPartition extend, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(extend, state, issues);
        if (partition is null || state.Snapshot.FindDisk(extend.DiskNumber) is not { } disk)
        {
            return;
        }

        if (partition.FileSystem is not (FileSystemKind.Ntfs or FileSystemKind.Refs or FileSystemKind.None))
        {
            issues.Add(Blocker(IssueCodes.UnsupportedFileSystem,
                Text.Get("Issue.ExtendFs"), extend));
        }

        // The free space has to come straight after the partition.
        var next = disk.Partitions.Where(p => p.Offset > partition.Offset).Select(p => p.Offset).DefaultIfEmpty(disk.Size).Min();
        var room = ByteSize.Max(next - partition.End, ByteSize.Zero);

        if (room.WholeMegabytes < 1)
        {
            issues.Add(Blocker(IssueCodes.NoSpaceAfter, Text.Get("Issue.NoSpaceAfter"), extend));
        }
        else if (extend.By is { } by && by > room)
        {
            issues.Add(Blocker(IssueCodes.NotEnoughSpace, Text.Format("Issue.OnlyFreeAfter", room), extend));
        }
    }

    private static void CheckShrink(ShrinkPartition shrink, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(shrink, state, issues);
        if (partition is null)
        {
            return;
        }

        if (partition.FileSystem != FileSystemKind.Ntfs)
        {
            issues.Add(Blocker(IssueCodes.UnsupportedFileSystem,
                Text.Get("Issue.ShrinkFs"), shrink));
            return;
        }

        if (shrink.By.WholeMegabytes < 1)
        {
            issues.Add(Blocker(IssueCodes.TooSmall, Text.Get("Issue.Min1Mb"), shrink));
        }
        else if (partition.Volume is { } volume && shrink.By >= volume.FreeSpace)
        {
            issues.Add(Blocker(IssueCodes.NotEnoughSpace,
                Text.Format("Issue.OnlyFreeOn", volume.FreeSpace), shrink));
        }
    }

    private static void CheckAssign(AssignDriveLetter assign, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(assign, state, issues);
        if (partition is null)
        {
            return;
        }

        if (assign.Replacing is { } old)
        {
            if (partition.Letter != old)
            {
                issues.Add(Blocker(IssueCodes.LetterMismatch, Text.Format("Issue.DoesntHaveLetter", old.WithColon), assign));
            }
        }
        else if (partition.Letter is { } existing)
        {
            issues.Add(Blocker(IssueCodes.AlreadyHasLetter,
                Text.Format("Issue.AlreadyHasLetter", existing.WithColon), assign));
        }

        if (assign.Letter is { } letter && letter != assign.Replacing && state.IsLetterTaken(letter))
        {
            issues.Add(Blocker(IssueCodes.LetterInUse, Text.Format("Issue.LetterTaken", letter.WithColon), assign));
        }
    }

    private static void CheckRemoveLetter(RemoveDriveLetter remove, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(remove, state, issues);
        if (partition is not null && partition.Letter != remove.Letter)
        {
            issues.Add(Blocker(IssueCodes.LetterMismatch, Text.Format("Issue.DoesntHaveLetter", remove.Letter.WithColon), remove));
        }
    }

    private static void CheckSetType(SetPartitionType setType, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(setType, state, issues);
        if (partition is null || state.Snapshot.FindDisk(setType.DiskNumber) is not { } disk)
        {
            return;
        }

        var style = state.StyleOf(disk);
        if (setType.Type.DiskpartId(style) is null)
        {
            issues.Add(Blocker(IssueCodes.TypeDoesNotFitDisk,
                Text.Format("Issue.TypeNotValid", setType.Type.Name, Style(style)), setType));
        }
    }

    private static void CheckGptAttributes(SetGptAttributes attributes, PlanState state, List<PlanIssue> issues)
    {
        var partition = CheckWritablePartition(attributes, state, issues);
        if (partition is not null && state.Snapshot.FindDisk(attributes.DiskNumber) is { } disk && state.StyleOf(disk) != PartitionStyle.Gpt)
        {
            issues.Add(Blocker(IssueCodes.GptOnly, Text.Get("Issue.GptOnly"), attributes));
        }
    }

    private static void CheckCreateVirtualDisk(CreateVirtualDisk create, PlanState state, List<PlanIssue> issues)
    {
        if (!CheckPath(create, state, issues))
        {
            return;
        }

        if (state.Context.FileExists(create.FilePath))
        {
            issues.Add(Blocker(IssueCodes.FileExists,
                Text.Format("Issue.FileExists", create.FilePath), create));
        }

        var isVhdx = create.FilePath.EndsWith(".vhdx", StringComparison.OrdinalIgnoreCase);
        var limit = isVhdx ? MaximumVhdx : MaximumVhd;

        if (create.MaximumSize < MinimumVirtualDisk)
        {
            issues.Add(Blocker(IssueCodes.TooSmall, Text.Get("Issue.Min3Mb"), create));
        }
        else if (create.MaximumSize > limit)
        {
            issues.Add(Blocker(IssueCodes.VirtualDiskTooBig,
                Text.Get(isVhdx ? "Issue.VhdxMax" : "Issue.VhdMax"), create));
        }

        if (create.Setup is { } setup)
        {
            if (setup.Style is not (PartitionStyle.Gpt or PartitionStyle.Mbr))
            {
                issues.Add(Blocker(IssueCodes.InvalidStyle, Text.Get("Issue.PickStyle"), create));
            }

            CheckFormatSpec(setup.Format, create.MaximumSize, create, state, issues);

            if (setup.Assign?.Letter is { } letter && state.IsLetterTaken(letter))
            {
                issues.Add(Blocker(IssueCodes.LetterInUse, Text.Format("Issue.LetterTaken", letter.WithColon), create));
            }
        }
    }

    private static void CheckAttach(AttachVirtualDisk attach, PlanState state, List<PlanIssue> issues)
    {
        if (!CheckPath(attach, state, issues))
        {
            return;
        }

        if (!state.Context.FileExists(attach.FilePath))
        {
            issues.Add(Blocker(IssueCodes.FileMissing, Text.Format("Issue.FileMissing", attach.FilePath), attach));
        }
        else if (state.Snapshot.FindVirtualDisk(attach.FilePath) is { } disk)
        {
            issues.Add(Blocker(IssueCodes.AlreadyAttached, Text.Format("Issue.AlreadyAttached", disk.Number), attach));
        }
    }

    private static bool CheckPath(VirtualDiskFileOperation operation, PlanState state, List<PlanIssue> issues)
    {
        var path = operation.FilePath;
        var looksRooted = path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/';
        var isUnc = path.StartsWith(@"\\", StringComparison.Ordinal);
        var rightExtension = path.EndsWith(".vhd", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".vhdx", StringComparison.OrdinalIgnoreCase);
        var cleanCharacters = !path.Any(c => c == '"' || char.IsControl(c));

        if ((looksRooted || isUnc) && rightExtension && cleanCharacters)
        {
            if (state.Context.ScriptCanHold(path))
            {
                return true;
            }

            issues.Add(Blocker(IssueCodes.UnsupportedCharacters,
                Text.Get("Issue.PathCodePage"), operation));
            return false;
        }

        issues.Add(Blocker(IssueCodes.InvalidPath,
            Text.Get("Issue.PathFormat"), operation));
        return false;
    }

    private static string Style(PartitionStyle style) => style == PartitionStyle.Raw ? Text.Get("Style.Raw") : style.ToString().ToUpperInvariant();

    private static PlanIssue Blocker(string code, string message, DiskOperation operation) =>
        new(IssueSeverity.Blocker, code, message) { Operation = operation };
}
