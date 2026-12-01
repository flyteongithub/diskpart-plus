using System.Buffers.Binary;
using DiskpartPlus.Core.MacVolumes;
using DiskpartPlus.Core.Models;

namespace DiskpartPlus.Core.Partitions;

/// <summary>
/// Reads the attribute bits straight out of a GPT partition table. Windows only reports a few of
/// these, and only for basic data partitions, so a recovery partition's flags would otherwise look empty.
/// </summary>
public static class GptReader
{
    private const int MaxEntries = 1024;

    /// <summary>Attributes keyed by the byte offset each partition starts at. Empty if there's no readable GPT.</summary>
    public static IReadOnlyDictionary<long, GptAttributeFlags> ReadAttributes(ReadBytes read)
    {
        try
        {
            // The header sits in the second sector, and we don't know the sector size yet.
            foreach (var sectorSize in new[] { 512, 4096 })
            {
                var header = read(sectorSize, 92);
                if (header.Length == 92 && header.AsSpan(0, 8).SequenceEqual("EFI PART"u8))
                {
                    return ReadEntries(read, header, sectorSize);
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or IOException or OverflowException)
        {
        }

        return new Dictionary<long, GptAttributeFlags>();
    }

    private static Dictionary<long, GptAttributeFlags> ReadEntries(ReadBytes read, byte[] header, int sectorSize)
    {
        var result = new Dictionary<long, GptAttributeFlags>();
        var tableLba = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(72));
        var count = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(80));
        var entrySize = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(84));
        if (tableLba < 2 || count is <= 0 or > MaxEntries || entrySize is < 128 or > 1024)
        {
            return result;
        }

        var table = read(checked(tableLba * sectorSize), count * entrySize);
        for (var offset = 0; offset + entrySize <= table.Length; offset += entrySize)
        {
            var entry = table.AsSpan(offset, entrySize);

            // An all-zero type means the slot is unused.
            if (!entry[..16].ContainsAnyExcept((byte)0))
            {
                continue;
            }

            var firstLba = BinaryPrimitives.ReadInt64LittleEndian(entry[32..]);
            var attributes = BinaryPrimitives.ReadUInt64LittleEndian(entry[48..]);
            result[checked(firstLba * sectorSize)] = (GptAttributeFlags)attributes;
        }

        return result;
    }
}
