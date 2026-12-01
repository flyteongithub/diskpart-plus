Diskpart+ is a modern GUI for Windows' built-in diskpart.

## Download

- **win-x64** for almost every PC
- **win-arm64** for ARM PCs, like Snapdragon laptops

Single file, nothing to install. Run it, accept the admin prompt. It isn't code-signed yet, so if Windows shows "Windows protected your PC", click **More info** then **Run anyway**.

## What's new in 0.3.0

- **Windows install layout** under **More**: EFI, MSR, Windows and recovery partitions in one go, on GPT or MBR. Leave the Windows size empty to fill the disk, or give one and the rest becomes a data partition.
- **Mac volume names.** APFS and HFS+ partitions now show the volumes inside, like "Macintosh HD", and whether they're encrypted. Hover the type for the full list with roles.
- **German.** The app follows your Windows language, or pick one from the globe button at the top.
- GPT attributes are now read from the partition table itself, so recovery partitions show their real flags and editing them keeps the "required" bit.
- Fixed: creating a partition on a brand new uninitialised disk said there was no free space.

## 0.2.1

- Tidier action rows: the common actions up front, the rest under **More**. The two virtual disk buttons are now one menu.
- Hover tooltips on every action, including greyed-out ones.
- Partition type descriptions moved to a tooltip on the Type column.

## 0.2.0

- No more typing to confirm. Format, delete and clean show one review screen with a red "Erase disk N" button.
- Everything else runs straight away, with output in the diskpart output panel.
- Warnings cut down to `clean all` on an SSD. Shorter text everywhere.

## Known limitations

- Not code-signed yet.
- Can wipe Mac drives and show their volume names, but can't open APFS or HFS+ or copy files off them.
- Every diskpart operation is tested against real diskpart on Windows VMs, but not yet on lots of real hardware. Try it on a virtual disk first and report anything odd.
