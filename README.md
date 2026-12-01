<h1 align="center">
  <img src="src/DiskpartPlus.App/Assets/DiskpartPlus.png" width="64" alt=""><br>
  Diskpart+
</h1>

<p align="center">
  A clean, modern GUI for Windows' built-in <code>diskpart</code>.<br>
  Everything diskpart can do, without typing it all out.
</p>

<p align="center">
  <a href="https://github.com/flyteongithub/diskpart-plus/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/flyteongithub/diskpart-plus?include_prereleases&label=download"></a>
  <a href="https://github.com/flyteongithub/diskpart-plus/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/flyteongithub/diskpart-plus/actions/workflows/ci.yml/badge.svg"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-green"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
    <img src="docs/screenshot-light.png" alt="Diskpart+ showing a drive from a Mac with an EFI partition and an APFS container" width="860">
  </picture>
</p>

## Download and run

1. Grab the latest `.exe` from **[Releases](https://github.com/flyteongithub/diskpart-plus/releases/latest)**. Pick `win-x64` for almost any PC, or `win-arm64` for Snapdragon and other ARM laptops.
2. Double-click it. It's a single file with nothing to install. Windows asks for admin rights because diskpart needs them.
3. The app isn't code-signed yet, so Windows may say **"Windows protected your PC"**. Click **More info**, then **Run anyway**.

Want a throwaway disk to try things on? **Virtual disk > Create...** makes one in seconds.

## Why

diskpart can do far more than Disk Management, but every job is a string of typed commands: `list disk`, `select disk 2`, `clean`, `convert gpt`, `create partition primary`, `format fs=exfat quick`, `assign`. Diskpart+ puts a proper interface on top of diskpart, so the same job is a couple of clicks.

## What it does

**See what you've got**
- Every disk, partition and volume with its size, file system, label and drive letter
- Real names for Mac (APFS, HFS+), Linux and Windows partition types instead of "Unknown"
- The volumes inside a Mac drive by name, like "Macintosh HD", and whether they're encrypted
- Drive type at a glance (NVMe, SSD, HDD, USB, virtual) and which disk Windows is running from

**Partitions and drive letters**
- Create, delete, format, extend and shrink partitions
- Assign, change and remove drive letters
- Delete protected partitions (EFI, recovery, OEM) that Disk Management greys out

**Whole disks**
- **Wipe and reuse** in one step: clear a Mac or Linux drive and get back one clean exFAT or NTFS partition
- `clean` and `clean all`
- Convert between GPT and MBR
- Clear a stuck read-only flag on "write protected" drives
- Bring disks online or take them offline
- Fix duplicate disk IDs, which often happen after cloning a drive
- Set partition type IDs and GPT attributes
- Windows install layout: EFI, MSR, Windows and recovery partitions in one go, ready for Windows Setup or `dism /apply-image`

**Virtual disks**
- Create, attach and detach VHD and VHDX files

In English and German. It follows your Windows language, or pick one from the globe button.

## What it can't do

Diskpart+ can tell you a partition is APFS or HFS+, show the names of the volumes inside and wipe it, but it can't open it or copy files off it. Windows has no driver for Mac file systems, so diskpart only ever sees them as raw partitions. If there's anything on the drive you need, back it up on a Mac first.

## Roadmap

- [x] Engine: models, safety rules, planner and script builder
- [x] Windows layer: reads disks through the storage API and runs diskpart
- [x] WPF app
- [x] First preview release
- [x] Windows install layout template (EFI, MSR, Windows and recovery partitions)
- [x] Show the volume names inside APFS and HFS+ containers
- [x] Translations (English and German so far, more welcome)
- [ ] Code signing, so the SmartScreen warning goes away (pipeline ready, waiting on SignPath Foundation)
- [ ] winget package (manifests ready, waiting on the first submission)

## Requirements

- Windows 10 (22H2) or Windows 11, x64 or ARM64
- Administrator rights

## Building from source

You'll need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/flyteongithub/diskpart-plus.git
cd diskpart-plus
dotnet test
dotnet run --project src/DiskpartPlus.App
```

The engine tests run on any OS. The app and the real diskpart tests need Windows. The real diskpart tests only run as administrator with `DISKPARTPLUS_INTEGRATION=1` set, and they only ever touch throwaway VHDX files in your temp folder.

To build the single-file .exe yourself:

```
dotnet publish src/DiskpartPlus.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Project layout

```
src/
  DiskpartPlus.Core/            the engine: models, safety rules, planner, script builder
  DiskpartPlus.Windows/         reads disks through the storage API and runs diskpart
  DiskpartPlus.App/             the WPF app
tests/
  DiskpartPlus.Core.Tests/      unit tests for the engine
  DiskpartPlus.Windows.Tests/   real diskpart tests on throwaway virtual disks
docs/
  ARCHITECTURE.md               how the pieces fit together
  RELEASING.md                  releases, code signing and winget
packaging/
  winget/                       builds the winget manifests for a release
```

## Contributing

Issues and pull requests are welcome. Have a read of [CONTRIBUTING.md](CONTRIBUTING.md) first, especially the part about testing on virtual disks instead of real ones. Translations are a great first contribution and only need a text editor.

## Licence

[MIT](LICENSE) © flyteongithub

Diskpart+ is an independent project. It isn't affiliated with or endorsed by Microsoft. It changes partitions on real disks, so keep backups.
