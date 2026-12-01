using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace DiskpartPlus.Windows.Inventory;

/// <summary>
/// Read-only access to a whole physical disk (\\.\PhysicalDriveN), used to read Mac volume names
/// that Windows can't mount. It never writes.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class RawDiskReader : IDisposable
{
    // Raw disk reads have to start and end on sector boundaries. 4096 covers 512 and 4K sectors.
    private const int Alignment = 4096;

    private readonly SafeFileHandle _handle;

    public RawDiskReader(int diskNumber)
    {
        _handle = File.OpenHandle($@"\\.\PhysicalDrive{diskNumber}", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    }

    public byte[] Read(long offset, int count)
    {
        if (offset < 0 || count <= 0)
        {
            return [];
        }

        var start = offset / Alignment * Alignment;
        var end = (offset + count + Alignment - 1) / Alignment * Alignment;
        var buffer = new byte[end - start];

        var filled = 0;
        while (filled < buffer.Length)
        {
            var read = RandomAccess.Read(_handle, buffer.AsSpan(filled), start + filled);
            if (read <= 0)
            {
                break;
            }

            filled += read;
        }

        var skip = (int)(offset - start);
        var available = Math.Max(0, Math.Min(count, filled - skip));
        return buffer.AsSpan(skip, available).ToArray();
    }

    public void Dispose() => _handle.Dispose();
}
