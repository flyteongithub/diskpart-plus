using System.Buffers.Binary;
using System.Text;

namespace DiskpartPlus.Core.MacVolumes;

/// <summary>
/// Reads the volume names out of an APFS container. Read-only, and only touches the container
/// superblock, the object map and the volume superblocks, all of which stay readable even when
/// a volume is encrypted.
/// </summary>
/// <remarks>Field offsets follow Apple's "Apple File System Reference".</remarks>
public static class ApfsReader
{
    private const uint ContainerMagic = 0x4253584E; // "NXSB"
    private const uint VolumeMagic = 0x42535041;    // "APSB"
    private const int MaxVolumes = 100;
    private const int NodeHeaderSize = 56;
    private const int TreeInfoSize = 40;

    public static IReadOnlyList<MacVolume> ReadVolumes(ReadBytes read)
    {
        ArgumentNullException.ThrowIfNull(read);

        // A damaged or half-written container shouldn't take the disk list down with it.
        try
        {
            return Read(read);
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or InvalidDataException or OverflowException or IOException)
        {
            return [];
        }
    }

    private static List<MacVolume> Read(ReadBytes read)
    {
        var first = read(0, 4096);
        if (first.Length < 4096 || U32(first, 32) != ContainerMagic)
        {
            return [];
        }

        var blockSize = (int)U32(first, 36);
        if (blockSize is < 4096 or > 65536 || (blockSize & (blockSize - 1)) != 0)
        {
            return [];
        }

        byte[] Block(ulong number)
        {
            var bytes = read(checked((long)(number * (ulong)blockSize)), blockSize);
            return bytes.Length == blockSize ? bytes : throw new InvalidDataException("Short read.");
        }

        // Block 0 can be a little behind. The newest valid superblock in the checkpoint area wins.
        var super = Block(0);
        var xid = U64(super, 16);
        var descriptorBlocks = U32(super, 104);
        var descriptorBase = U64(super, 112);

        if ((descriptorBlocks & 0x80000000) == 0)
        {
            for (uint i = 0; i < Math.Min(descriptorBlocks, 4096u); i++)
            {
                var candidate = Block(descriptorBase + i);
                if (U32(candidate, 32) == ContainerMagic && ChecksumMatches(candidate) && U64(candidate, 16) > xid)
                {
                    super = candidate;
                    xid = U64(candidate, 16);
                }
            }
        }

        var objectMap = Block(U64(super, 160));
        var treeRoot = U64(objectMap, 48);
        var count = (int)Math.Min(U32(super, 180), (uint)MaxVolumes);

        var volumes = new List<MacVolume>();
        for (var i = 0; i < count; i++)
        {
            var volumeId = U64(super, 184 + (i * 8));
            if (volumeId == 0 || FindPhysicalAddress(Block, blockSize, treeRoot, volumeId, xid, depth: 0) is not { } address)
            {
                continue;
            }

            var volume = Block(address);
            if (U32(volume, 32) != VolumeMagic)
            {
                continue;
            }

            var nameBytes = volume.AsSpan(704, 256);
            var end = nameBytes.IndexOf((byte)0);
            var name = Encoding.UTF8.GetString(end >= 0 ? nameBytes[..end] : nameBytes);
            var encrypted = (U64(volume, 264) & 1) == 0;
            volumes.Add(new MacVolume(name, RoleOf(U16(volume, 964)), encrypted));
        }

        return volumes;
    }

    // Walks the object map B-tree to turn a volume's virtual ID into a block number.
    private static ulong? FindPhysicalAddress(Func<ulong, byte[]> block, int blockSize, ulong node, ulong objectId, ulong maxXid, int depth)
    {
        if (depth > 8)
        {
            return null;
        }

        var bytes = block(node);
        var flags = U16(bytes, 32);
        var keyCount = U32(bytes, 36);
        var tocOffset = U16(bytes, 40);
        var tocLength = U16(bytes, 42);

        var isRoot = (flags & 1) != 0;
        var isLeaf = (flags & 2) != 0;
        var fixedSize = (flags & 4) != 0;
        if (!fixedSize || keyCount > 4096)
        {
            return null;
        }

        var keyStart = NodeHeaderSize + tocOffset + tocLength;
        var valueEnd = blockSize - (isRoot ? TreeInfoSize : 0);

        ulong? found = null;
        ulong foundXid = 0;
        ulong? child = null;

        for (var i = 0; i < keyCount; i++)
        {
            var entry = NodeHeaderSize + tocOffset + (i * 4);
            var key = keyStart + U16(bytes, entry);
            var value = valueEnd - U16(bytes, entry + 2);
            var keyId = U64(bytes, key);
            var keyXid = U64(bytes, key + 8);

            if (isLeaf)
            {
                if (keyId == objectId && keyXid <= maxXid && (found is null || keyXid >= foundXid))
                {
                    found = U64(bytes, value + 8);
                    foundXid = keyXid;
                }
            }
            else if (keyId < objectId || (keyId == objectId && keyXid <= maxXid))
            {
                child = U64(bytes, value);
            }
        }

        return isLeaf ? found : child is { } next ? FindPhysicalAddress(block, blockSize, next, objectId, maxXid, depth + 1) : null;
    }

    private static MacVolumeRole RoleOf(ushort role) => role switch
    {
        0 => MacVolumeRole.None,
        1 => MacVolumeRole.System,
        2 => MacVolumeRole.User,
        4 => MacVolumeRole.Recovery,
        8 => MacVolumeRole.VirtualMemory,
        16 => MacVolumeRole.Preboot,
        32 => MacVolumeRole.Installer,
        64 => MacVolumeRole.Data,
        192 => MacVolumeRole.Update,
        _ => MacVolumeRole.Other,
    };

    // APFS objects carry a Fletcher-64 checksum in their first 8 bytes.
    internal static bool ChecksumMatches(byte[] block)
    {
        const ulong Modulus = 0xFFFFFFFF;
        ulong sum1 = 0, sum2 = 0;

        for (var i = 8; i + 4 <= block.Length; i += 4)
        {
            sum1 = (sum1 + U32(block, i)) % Modulus;
            sum2 = (sum2 + sum1) % Modulus;
        }

        var check1 = Modulus - ((sum1 + sum2) % Modulus);
        var check2 = Modulus - ((sum1 + check1) % Modulus);
        return U64(block, 0) == ((check2 << 32) | check1);
    }

    private static ushort U16(byte[] b, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(offset, 2));

    private static uint U32(byte[] b, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(offset, 4));

    private static ulong U64(byte[] b, int offset) => BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(offset, 8));
}
