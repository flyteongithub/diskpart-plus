using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Controls;
using System.Windows;
using DiskpartPlus.App.Localization;
using DiskpartPlus.App.Views;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;
using DiskpartPlus.Core.Templates;

namespace DiskpartPlus.App.Services;

/// <summary>
/// Asks for whatever an action needs and turns the answers into operations.
/// Safety is the planner's job, not this one. Every method returns null on cancel.
/// </summary>
internal static class DiskActions
{
    private sealed record LetterChoice(DriveLetter? Letter, bool None);

    public static IReadOnlyList<DiskOperation>? WipeAndReuse(Window owner, StorageSnapshot snapshot, DiskInfo disk)
    {
        var (form, read) = WipeAndReuseForm(owner, snapshot, disk);
        return form.Ask() ? read() : null;
    }

    // Split out so the UI check in CI can open the form without waiting for someone to click.
    internal static (FormDialog Form, Func<IReadOnlyList<DiskOperation>> Read) WipeAndReuseForm(Window owner, StorageSnapshot snapshot, DiskInfo disk)
    {
        var form = new FormDialog(owner, Ui.Get("Form.WipeTitle"), disk.DisplayName);

        var style = form.AddChoice(Ui.Get("Form.PartitionStyle"), StyleChoices());
        var fileSystem = form.AddChoice(Ui.Get("Form.FileSystem"), FileSystemChoices(includeRefs: false));
        var label = form.AddText(Ui.Get("Form.Label"), "DATA");
        var letter = form.AddChoice(Ui.Get("Form.DriveLetter"), LetterChoices(snapshot, includeNone: true));
        var zero = form.AddCheck(Ui.Get("Form.ZeroEverySector"), false);

        return (form, () => Core.Templates.WipeAndReuse.Build(disk.Number, new WipeAndReuseOptions
        {
            Style = FormDialog.ValueOf<PartitionStyle>(style),
            FileSystem = FormDialog.ValueOf<FileSystemKind>(fileSystem),
            Label = label.Text.Trim(),
            Assign = ToAssignment(FormDialog.ValueOf<LetterChoice>(letter)),
            ZeroEverySector = zero.IsChecked == true,
        }));
    }

    public static IReadOnlyList<DiskOperation>? CreatePartition(Window owner, StorageSnapshot snapshot, DiskInfo disk)
    {
        var form = new FormDialog(owner, Ui.Get("Form.CreatePartitionTitle"), disk.DisplayName);

        var kinds = new List<(string, NewPartitionKind)> { (Ui.Get("Form.Primary"), NewPartitionKind.Primary) };
        if (disk.Style == PartitionStyle.Gpt)
        {
            kinds.Add(("EFI", NewPartitionKind.Efi));
            kinds.Add(("MSR", NewPartitionKind.MicrosoftReserved));
        }

        var kind = form.AddChoice(Ui.Get("Form.Type"), kinds);
        var size = form.AddText(Ui.Get("Form.SizeMb"), string.Empty, Ui.Format("Form.EmptyAllFree", disk.LargestFreeExtent));
        var fileSystem = form.AddChoice(Ui.Get("Form.FileSystem"), NoneOr(FileSystemChoices(includeRefs: true)), selectedIndex: 1);
        var label = form.AddText(Ui.Get("Form.Label"), "DATA");
        var letter = form.AddChoice(Ui.Get("Form.DriveLetter"), LetterChoices(snapshot, includeNone: true));
        form.Validate = () => OptionalMegabytes(size.Text, out _) ? null : Ui.Get("Form.WholeMb");

        if (!form.Ask())
        {
            return null;
        }

        OptionalMegabytes(size.Text, out var megabytes);
        var chosenFileSystem = FormDialog.ValueOf<FileSystemKind?>(fileSystem);

        return
        [
            new CreatePartition(
                disk.Number,
                FormDialog.ValueOf<NewPartitionKind>(kind),
                megabytes is { } mb ? ByteSize.FromMegabytes(mb) : null,
                chosenFileSystem is { } fs ? new FormatSpec(fs, label.Text.Trim()) : null,
                ToAssignment(FormDialog.ValueOf<LetterChoice>(letter))),
        ];
    }

    public static IReadOnlyList<DiskOperation>? WindowsLayout(Window owner, StorageSnapshot snapshot, DiskInfo disk)
    {
        var form = new FormDialog(owner, Ui.Get("Form.LayoutTitle"), disk.DisplayName);
        var style = form.AddChoice(Ui.Get("Form.PartitionStyle"), new[] { ("GPT (UEFI)", PartitionStyle.Gpt), ("MBR (BIOS)", PartitionStyle.Mbr) });
        var system = form.AddText(Ui.Get("Form.SystemMb"), "260");
        var windows = form.AddText("Windows (GB)", string.Empty, Ui.Get("Form.WindowsSizeHelp"));
        var recovery = form.AddText(Ui.Get("Form.RecoveryMb"), "1024", Ui.Get("Form.ZeroNone"));
        var letter = form.AddChoice(Ui.Get("Form.WindowsLetter"), LetterChoices(snapshot, includeNone: true));

        form.Validate = () =>
            WholeNumber(system.Text, allowEmpty: false, out _) && WholeNumber(windows.Text, allowEmpty: true, out _) && WholeNumber(recovery.Text, allowEmpty: false, out _)
                ? null
                : Ui.Get("Form.WholeNumbers");

        if (!form.Ask())
        {
            return null;
        }

        WholeNumber(system.Text, false, out var systemMb);
        WholeNumber(windows.Text, true, out var windowsGb);
        WholeNumber(recovery.Text, false, out var recoveryMb);

        return WindowsInstallLayout.Build(disk, new WindowsInstallLayoutOptions
        {
            Style = FormDialog.ValueOf<PartitionStyle>(style),
            SystemSize = ByteSize.FromMegabytes(systemMb ?? 260),
            WindowsSize = windowsGb is { } gb ? ByteSize.FromGigabytes(gb) : null,
            RecoverySize = recoveryMb is > 0 ? ByteSize.FromMegabytes(recoveryMb.Value) : null,
            WindowsLetter = ToAssignment(FormDialog.ValueOf<LetterChoice>(letter)),
        });
    }

    public static IReadOnlyList<DiskOperation>? ConvertStyle(Window owner, DiskInfo disk)
    {
        var form = new FormDialog(owner, Ui.Get("Form.ConvertTitle"), disk.DisplayName);
        var target = form.AddChoice(Ui.Get("Form.ConvertTo"), StyleChoices(), selectedIndex: disk.Style == PartitionStyle.Gpt ? 1 : 0);
        var clean = form.AddCheck(Ui.Get("Form.CleanFirst"), disk.Partitions.Count > 0);

        if (!form.Ask())
        {
            return null;
        }

        var operations = new List<DiskOperation>();
        if (clean.IsChecked == true)
        {
            operations.Add(new CleanDisk(disk.Number));
        }

        operations.Add(new ConvertPartitionStyle(disk.Number, FormDialog.ValueOf<PartitionStyle>(target)));
        return operations;
    }

    public static IReadOnlyList<DiskOperation>? ChangeDiskId(Window owner, DiskInfo disk)
    {
        var suggested = disk.Style == PartitionStyle.Mbr
            ? RandomNumberGenerator.GetInt32(0x10000000, int.MaxValue).ToString("X8", CultureInfo.InvariantCulture)
            : Guid.NewGuid().ToString("D").ToUpperInvariant();

        var form = new FormDialog(owner, Ui.Get("Form.DiskIdTitle"), disk.DisplayName);
        var id = form.AddText(Ui.Get(disk.Style == PartitionStyle.Mbr ? "Form.NewIdHex" : "Form.NewIdGuid"), suggested);

        return form.Ask() ? [new SetDiskUniqueId(disk.Number, id.Text.Trim())] : null;
    }

    public static IReadOnlyList<DiskOperation>? Format(Window owner, PartitionInfo partition)
    {
        var form = new FormDialog(owner, Ui.Get("Form.FormatTitle"), Ui.Format("Form.PartitionSubtitle", partition.DiskNumber, partition.Number));
        var fileSystem = form.AddChoice(Ui.Get("Form.FileSystem"), FileSystemChoices(includeRefs: true), selectedIndex: partition.Size > ByteSize.FromGigabytes(32) ? 1 : 0);
        var label = form.AddText(Ui.Get("Form.Label"), partition.Volume?.Label ?? "DATA");
        var unit = form.AddChoice(Ui.Get("Form.AllocationUnit"), new (string, int?)[] { (Ui.Get("Form.Default"), null), ("4 KB", 4096), ("64 KB", 65536) });
        var quick = form.AddCheck(Ui.Get("Form.QuickFormat"), true);

        if (!form.Ask())
        {
            return null;
        }

        var spec = new FormatSpec(FormDialog.ValueOf<FileSystemKind>(fileSystem), label.Text.Trim(), quick.IsChecked == true, FormDialog.ValueOf<int?>(unit));
        return [new FormatPartition(partition.DiskNumber, partition.Number, spec)];
    }

    public static IReadOnlyList<DiskOperation> Delete(PartitionInfo partition) =>
        [new DeletePartition(partition.DiskNumber, partition.Number, Override: partition.Type.NeedsOverrideToDelete)];

    public static IReadOnlyList<DiskOperation>? ChangeLetter(Window owner, StorageSnapshot snapshot, PartitionInfo partition)
    {
        var title = partition.Letter is { } current ? Ui.Format("Form.ChangeLetterTitle", current.WithColon) : Ui.Get("Form.DriveLetter");
        var form = new FormDialog(owner, title, Ui.Format("Form.PartitionSubtitle", partition.DiskNumber, partition.Number));
        var letter = form.AddChoice(Ui.Get("Form.DriveLetter"), LetterChoices(snapshot, includeNone: false));

        if (!form.Ask())
        {
            return null;
        }

        var choice = FormDialog.ValueOf<LetterChoice>(letter);
        return [new AssignDriveLetter(partition.DiskNumber, partition.Number, choice.Letter, Replacing: partition.Letter)];
    }

    public static IReadOnlyList<DiskOperation>? RemoveLetter(PartitionInfo partition) =>
        partition.Letter is { } letter ? [new RemoveDriveLetter(partition.DiskNumber, partition.Number, letter)] : null;

    public static IReadOnlyList<DiskOperation>? Extend(Window owner, PartitionInfo partition)
    {
        var form = new FormDialog(owner, Ui.Get("Form.ExtendTitle"), Ui.Format("Form.PartitionSubtitle", partition.DiskNumber, partition.Number));
        var size = form.AddText(Ui.Get("Form.GrowByMb"), string.Empty, Ui.Get("Form.EmptyAllAfter"));
        form.Validate = () => OptionalMegabytes(size.Text, out _) ? null : Ui.Get("Form.WholeMb");

        if (!form.Ask())
        {
            return null;
        }

        OptionalMegabytes(size.Text, out var megabytes);
        return [new ExtendPartition(partition.DiskNumber, partition.Number, megabytes is { } mb ? ByteSize.FromMegabytes(mb) : null)];
    }

    public static IReadOnlyList<DiskOperation>? Shrink(Window owner, PartitionInfo partition)
    {
        var free = partition.Volume?.FreeSpace;
        var form = new FormDialog(owner, Ui.Get("Form.ShrinkTitle"), Ui.Format("Form.PartitionSubtitle", partition.DiskNumber, partition.Number));
        var size = form.AddText(Ui.Get("Form.ShrinkByMb"), "1024", free is { } f ? Ui.Format("Form.FreeAmount", f) : null);
        form.Validate = () => OptionalMegabytes(size.Text, out var mb) && mb is > 0 ? null : Ui.Get("Form.WholeMb");

        if (!form.Ask())
        {
            return null;
        }

        OptionalMegabytes(size.Text, out var megabytes);
        return [new ShrinkPartition(partition.DiskNumber, partition.Number, ByteSize.FromMegabytes(megabytes ?? 0))];
    }

    public static IReadOnlyList<DiskOperation>? ChangeType(Window owner, DiskInfo disk, PartitionInfo partition)
    {
        var types = PartitionTypes.All
            .Where(t => disk.Style == PartitionStyle.Gpt ? t.GptId is not null : t.MbrId is not null)
            .ToList();

        var form = new FormDialog(owner, Ui.Get("Form.ChangeTypeTitle"), Ui.Format("Form.PartitionSubtitle", disk.Number, partition.Number));
        var choice = form.AddChoice(Ui.Get("Form.NewType"), types.Select(t => (t.Name, t)), selectedIndex: Math.Max(0, types.IndexOf(partition.Type)));

        return form.Ask() ? [new SetPartitionType(disk.Number, partition.Number, FormDialog.ValueOf<PartitionType>(choice))] : null;
    }

    public static IReadOnlyList<DiskOperation>? GptAttributes(Window owner, PartitionInfo partition)
    {
        var current = partition.GptAttributes;
        var form = new FormDialog(owner, Ui.Get("Form.GptTitle"), Ui.Format("Form.PartitionSubtitle", partition.DiskNumber, partition.Number));
        var noLetter = form.AddCheck(Ui.Get("Form.NoDefaultLetter"), current.HasFlag(GptAttributeFlags.NoDriveLetter));
        var hidden = form.AddCheck(Ui.Get("Common.Hidden"), current.HasFlag(GptAttributeFlags.Hidden));
        var readOnly = form.AddCheck(Ui.Get("Common.ReadOnly"), current.HasFlag(GptAttributeFlags.ReadOnly));
        var shadow = form.AddCheck(Ui.Get("Form.ShadowCopy"), current.HasFlag(GptAttributeFlags.ShadowCopy));
        var required = form.AddCheck(Ui.Get("Form.Required"), current.HasFlag(GptAttributeFlags.RequiredPartition));

        if (!form.Ask())
        {
            return null;
        }

        var flags = GptAttributeFlags.None;
        if (noLetter.IsChecked == true) flags |= GptAttributeFlags.NoDriveLetter;
        if (hidden.IsChecked == true) flags |= GptAttributeFlags.Hidden;
        if (readOnly.IsChecked == true) flags |= GptAttributeFlags.ReadOnly;
        if (shadow.IsChecked == true) flags |= GptAttributeFlags.ShadowCopy;
        if (required.IsChecked == true) flags |= GptAttributeFlags.RequiredPartition;

        return [new SetGptAttributes(partition.DiskNumber, partition.Number, flags)];
    }

    public static IReadOnlyList<DiskOperation>? CreateVirtualDisk(Window owner, StorageSnapshot snapshot)
    {
        var (form, read) = CreateVirtualDiskForm(owner, snapshot);
        return form.Ask() ? read() : null;
    }

    internal static (FormDialog Form, Func<IReadOnlyList<DiskOperation>> Read) CreateVirtualDiskForm(Window owner, StorageSnapshot snapshot)
    {
        var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Ui.Get("Form.DefaultVhdName"));
        var form = new FormDialog(owner, Ui.Get("Form.CreateVhdTitle"));
        var path = form.AddPath(Ui.Get("Form.File"), defaultPath, save: true, "VHDX (*.vhdx)|*.vhdx|VHD (*.vhd)|*.vhd", ".vhdx");
        var size = form.AddText(Ui.Get("Form.SizeGb"), "20");
        var allocation = form.AddChoice(Ui.Get("Form.Type"), new[] { (Ui.Get("Form.Expandable"), VirtualDiskAllocation.Expandable), (Ui.Get("Form.Fixed"), VirtualDiskAllocation.Fixed) });
        var setup = form.AddCheck(Ui.Get("Form.CreateAndFormat"), true);
        var style = form.AddChoice(Ui.Get("Form.PartitionStyle"), StyleChoices());
        var fileSystem = form.AddChoice(Ui.Get("Form.FileSystem"), FileSystemChoices(includeRefs: true), selectedIndex: 1);
        var label = form.AddText(Ui.Get("Form.Label"), "VHD");
        var letter = form.AddChoice(Ui.Get("Form.DriveLetter"), LetterChoices(snapshot, includeNone: true));

        form.Validate = () => long.TryParse(size.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var gb) && gb > 0
            ? null
            : Ui.Get("Form.WholeGb");

        return (form, () => ReadVirtualDiskForm(path, size, allocation, setup, style, fileSystem, label, letter));
    }

    private static IReadOnlyList<DiskOperation> ReadVirtualDiskForm(
        TextBox path, TextBox size, ComboBox allocation, CheckBox setup, ComboBox style, ComboBox fileSystem, TextBox label, ComboBox letter)
    {
        var gigabytes = long.Parse(size.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
        VirtualDiskSetup? diskSetup = setup.IsChecked == true
            ? new VirtualDiskSetup(
                FormDialog.ValueOf<PartitionStyle>(style),
                new FormatSpec(FormDialog.ValueOf<FileSystemKind>(fileSystem), label.Text.Trim()),
                ToAssignment(FormDialog.ValueOf<LetterChoice>(letter)))
            : null;

        return
        [
            new Core.Operations.CreateVirtualDisk(
                path.Text.Trim(),
                ByteSize.FromGigabytes(gigabytes),
                FormDialog.ValueOf<VirtualDiskAllocation>(allocation),
                Attach: true,
                Setup: diskSetup),
        ];
    }

    public static IReadOnlyList<DiskOperation>? AttachVirtualDisk(Window owner)
    {
        var form = new FormDialog(owner, Ui.Get("Form.AttachVhdTitle"));
        var path = form.AddPath(Ui.Get("Form.File"), string.Empty, save: false, Ui.Get("Form.VhdOpenFilter"), ".vhdx");
        var readOnly = form.AddCheck(Ui.Get("Common.ReadOnly"), false);

        return form.Ask() ? [new Core.Operations.AttachVirtualDisk(path.Text.Trim(), readOnly.IsChecked == true)] : null;
    }

    public static IReadOnlyList<DiskOperation>? DetachVirtualDisk(DiskInfo disk) =>
        disk.Location is { } location ? [new Core.Operations.DetachVirtualDisk(location)] : null;

    private static (string, PartitionStyle)[] StyleChoices() =>
    [
        ("GPT", PartitionStyle.Gpt),
        ("MBR", PartitionStyle.Mbr),
    ];

    private static List<(string, FileSystemKind)> FileSystemChoices(bool includeRefs)
    {
        var choices = new List<(string, FileSystemKind)>
        {
            ("exFAT", FileSystemKind.ExFat),
            ("NTFS", FileSystemKind.Ntfs),
            ("FAT32", FileSystemKind.Fat32),
        };

        if (includeRefs)
        {
            choices.Add(("ReFS", FileSystemKind.Refs));
        }

        return choices;
    }

    private static IEnumerable<(string, FileSystemKind?)> NoneOr(IEnumerable<(string Text, FileSystemKind Value)> choices) =>
        new (string, FileSystemKind?)[] { (Ui.Get("Form.NoFileSystem"), null) }.Concat(choices.Select(c => (c.Text, (FileSystemKind?)c.Value)));

    private static List<(string, LetterChoice)> LetterChoices(StorageSnapshot snapshot, bool includeNone)
    {
        var choices = new List<(string, LetterChoice)> { (Ui.Get("Form.NextFree"), new LetterChoice(null, false)) };
        if (includeNone)
        {
            choices.Add((Ui.Get("Form.NoLetter"), new LetterChoice(null, true)));
        }

        choices.AddRange(snapshot.AvailableLetters().Select(l => (l.WithColon, new LetterChoice(l, false))));
        return choices;
    }

    private static DriveAssignment? ToAssignment(LetterChoice choice) =>
        choice.None ? null : new DriveAssignment(choice.Letter);

    private static bool WholeNumber(string text, bool allowEmpty, out long? value)
    {
        value = null;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return allowEmpty;
        }

        if (long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            value = number;
            return true;
        }

        return false;
    }

    private static bool OptionalMegabytes(string text, out long? megabytes)
    {
        megabytes = null;
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0)
        {
            megabytes = value;
            return true;
        }

        return false;
    }
}
