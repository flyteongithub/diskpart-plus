using System.Windows.Media;
using System.Windows;
using DiskpartPlus.App.Localization;
using DiskpartPlus.Core.MacVolumes;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Partitions;

namespace DiskpartPlus.App.ViewModels;

public sealed class PartitionViewModel(PartitionInfo partition)
{
    public PartitionInfo Partition { get; } = partition;

    public int Number => Partition.Number;

    public string LetterText => Partition.Letter?.WithColon ?? string.Empty;

    public string Label => Partition.Volume?.Label is { Length: > 0 } label ? label : MacNames;

    public string TypeName => Partition.Type.Name;

    /// <summary>Shown when hovering the type: what it's for, plus every volume inside a Mac partition.</summary>
    public string? TypeTip
    {
        get
        {
            var lines = new List<string>();
            if (Partition.Type.Notes is { } note)
            {
                lines.Add(note);
            }

            if (Partition.MacVolumes.Count > 0)
            {
                lines.AddRange(Partition.MacVolumes.Select(v => v.Role == MacVolumeRole.None ? v.Name : $"{v.Name} ({RoleName(v.Role)})"));
            }

            return lines.Count == 0 ? null : string.Join("\n", lines);
        }
    }

    public string FileSystemText
    {
        get
        {
            if (Partition.Volume is not null)
            {
                return Partition.FileSystem.DisplayName();
            }

            if (Partition.Type.Family == PartitionFamily.Apple)
            {
                var name = Partition.Type == PartitionTypes.Apfs ? "APFS" : Partition.Type.ShortName ?? Partition.Type.Name;
                return Partition.MacVolumes.Any(v => v.Encrypted) ? Ui.Format("Partition.Encrypted", name) : name;
            }

            return Partition.Type.Family == PartitionFamily.Linux ? Ui.Get("Partition.CantRead") : string.Empty;
        }
    }

    private static string RoleName(MacVolumeRole role) => role switch
    {
        MacVolumeRole.User => Ui.Get("Role.User"),
        MacVolumeRole.Data => Ui.Get("Role.Data"),
        MacVolumeRole.Recovery => Ui.Get("Role.Recovery"),
        MacVolumeRole.Installer => Ui.Get("Role.Installer"),
        MacVolumeRole.VirtualMemory => "VM",
        MacVolumeRole.Other => Ui.Get("Role.Other"),
        _ => role.ToString(),
    };

    // The names people would recognise, like "Macintosh HD". Housekeeping volumes only if that's all there is.
    private string MacNames
    {
        get
        {
            var volumes = Partition.MacVolumes.Where(v => v.IsUserFacing).ToList();
            return string.Join(", ", (volumes.Count > 0 ? volumes : Partition.MacVolumes).Select(v => v.Name));
        }
    }

    public string SizeText => Partition.Size.ToString();

    public string FreeText => Partition.Volume is { FileSystem: not (FileSystemKind.None or FileSystemKind.Unknown) } volume
        ? volume.FreeSpace.ToString()
        : string.Empty;

    public string Notes
    {
        get
        {
            var notes = new List<string>();
            if (Partition.IsBoot) notes.Add("Windows");
            if (Partition.IsSystem) notes.Add(Ui.Get("Common.BootFiles"));
            if (Partition.HoldsPagefile) notes.Add(Ui.Get("Common.PageFile"));
            if (Partition.HostsApplication) notes.Add(Ui.Get("Common.RunsHere"));
            if (Partition.Volume?.IsBitLockerProtected == true) notes.Add("BitLocker");
            if (Partition.IsHidden) notes.Add(Ui.Get("Common.Hidden"));
            return string.Join(" · ", notes);
        }
    }
}

public sealed class SegmentViewModel
{
    private SegmentViewModel()
    {
    }

    public PartitionViewModel? Partition { get; private init; }

    public string Label { get; private init; } = string.Empty;

    public string Detail { get; private init; } = string.Empty;

    public string ToolTip { get; private init; } = string.Empty;

    public double Weight { get; private init; }

    public Brush Fill { get; private init; } = Palette.Unknown;

    public Brush TextBrush { get; private init; } = Palette.White;

    public Brush Stroke { get; private init; } = Brushes.Transparent;

    public Thickness StrokeThickness { get; private init; }

    public static SegmentViewModel For(PartitionViewModel partition)
    {
        var p = partition.Partition;
        var name = string.IsNullOrEmpty(partition.Label) ? p.Type.ShortName ?? p.Type.Name : partition.Label;
        var label = p.Letter is { } letter ? $"{letter.WithColon} {name}" : name;
        var detail = string.IsNullOrEmpty(partition.FileSystemText) ? p.Size.ToString() : $"{p.Size} {partition.FileSystemText}";

        return new SegmentViewModel
        {
            Partition = partition,
            Label = label,
            Detail = detail,
            ToolTip = $"Partition {p.Number}: {label}\n{p.Type.Name}\n{detail}",
            Weight = p.Size.Bytes,
            Fill = Palette.ForPartition(p.Type),
        };
    }

    public static SegmentViewModel Free(ByteSize size, string? label = null) => FreeSegment(size, label ?? Ui.Get("Segment.Unallocated"));

    private static SegmentViewModel FreeSegment(ByteSize size, string label) => new()
    {
        Label = label,
        Detail = size.ToString(),
        ToolTip = $"{label}\n{size}",
        Weight = size.Bytes,
        Fill = Palette.FreeFill,
        TextBrush = Palette.FreeText,
        Stroke = Palette.FreeStroke,
        StrokeThickness = new Thickness(1),
    };
}
