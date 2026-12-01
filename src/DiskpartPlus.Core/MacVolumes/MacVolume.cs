namespace DiskpartPlus.Core.MacVolumes;

/// <summary>Reads <paramref name="count"/> bytes starting <paramref name="offset"/> bytes into a partition.</summary>
public delegate byte[] ReadBytes(long offset, int count);

public enum MacVolumeRole
{
    None,
    System,
    User,
    Data,
    Preboot,
    Recovery,
    VirtualMemory,
    Installer,
    Update,
    Other,
}

/// <summary>A volume inside a Mac partition. One for HFS+, one or more for an APFS container.</summary>
public sealed record MacVolume(string Name, MacVolumeRole Role = MacVolumeRole.None, bool Encrypted = false)
{
    /// <summary>The volumes people care about. Preboot, recovery, VM and the like are housekeeping.</summary>
    public bool IsUserFacing => Role is MacVolumeRole.None or MacVolumeRole.System or MacVolumeRole.User or MacVolumeRole.Data;
}
