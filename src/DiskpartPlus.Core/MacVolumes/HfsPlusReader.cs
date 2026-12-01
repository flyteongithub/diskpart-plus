using System.Buffers.Binary;
using System.Text;

namespace DiskpartPlus.Core.MacVolumes;

/// <summary>
/// Reads the volume name of an HFS+ (Mac OS Extended) volume. The name isn't in the volume
/// header, it's the key of the root folder's record, which is the first record in the catalog.
/// </summary>
/// <remarks>Offsets follow Apple's Technical Note TN1150. Everything in HFS+ is big-endian.</remarks>
public static class HfsPlusReader
{
    private const ushort HfsPlusSignature = 0x482B; // "H+"
    private const ushort HfsxSignature = 0x4858;    // "HX"
    private const uint RootParentId = 1;

    public static string? ReadVolumeName(ReadBytes read)
    {
        ArgumentNullException.ThrowIfNull(read);

        try
        {
            return Read(read);
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or InvalidDataException or OverflowException or IOException)
        {
            return null;
        }
    }

    private static string? Read(ReadBytes read)
    {
        var header = read(1024, 512);
        if (header.Length < 512 || U16(header, 0) is not (HfsPlusSignature or HfsxSignature))
        {
            return null;
        }

        var blockSize = U32(header, 0x28);
        if (blockSize is < 512 or > 1048576 || (blockSize & (blockSize - 1)) != 0)
        {
            return null;
        }

        // The catalog file's first eight extents, straight from its fork data in the header.
        var extents = new (ulong Start, ulong Count)[8];
        for (var i = 0; i < 8; i++)
        {
            extents[i] = (U32(header, 0x120 + (i * 8)), U32(header, 0x124 + (i * 8)));
        }

        byte[] CatalogRead(ulong offset, int count)
        {
            ulong position = 0;
            foreach (var (start, length) in extents)
            {
                var size = length * blockSize;
                if (offset < position + size)
                {
                    var bytes = read(checked((long)((start * blockSize) + (offset - position))), count);
                    return bytes.Length == count ? bytes : throw new InvalidDataException("Short read.");
                }

                position += size;
            }

            throw new InvalidDataException("Outside the catalog.");
        }

        var catalogHeader = CatalogRead(0, 512);
        var nodeSize = U16(catalogHeader, 32);
        var firstLeaf = U32(catalogHeader, 24);
        if (nodeSize is < 512 or > 32768 || (nodeSize & (nodeSize - 1)) != 0)
        {
            return null;
        }

        var leaf = CatalogRead((ulong)firstLeaf * nodeSize, nodeSize);
        var isLeafNode = (sbyte)leaf[8] == -1;
        if (!isLeafNode || U16(leaf, 10) == 0)
        {
            return null;
        }

        var record = U16(leaf, nodeSize - 2);
        if (U32(leaf, record + 2) != RootParentId)
        {
            return null;
        }

        var length16 = U16(leaf, record + 6);
        if (length16 is 0 or > 255)
        {
            return null;
        }

        // Mac stores names decomposed (é as e plus an accent). Windows expects them composed.
        return Encoding.BigEndianUnicode.GetString(leaf, record + 8, length16 * 2).Normalize(NormalizationForm.FormC);
    }

    private static ushort U16(byte[] b, int offset) => BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(offset, 2));

    private static uint U32(byte[] b, int offset) => BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(offset, 4));
}
