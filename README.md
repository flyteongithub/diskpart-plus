<h1 align="center">
  <img src="src/DiskpartPlus.App/Assets/DiskpartPlus.png" width="64" alt=""><br>
  Diskpart+
</h1>

<p align="center">A modern GUI for Windows' built-in <code>diskpart</code>.</p>

<p align="center">
  <a href="https://github.com/flyteongithub/diskpart-plus/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/flyteongithub/diskpart-plus?include_prereleases&label=download"></a>
  <a href="https://github.com/flyteongithub/diskpart-plus/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/flyteongithub/diskpart-plus/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-green"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
    <img src="docs/screenshot-light.png" alt="Diskpart+ showing a drive from a Mac with an EFI partition and an APFS container" width="860">
  </picture>
</p>

## Download

1. Get the `.exe` from **[Releases](https://github.com/flyteongithub/diskpart-plus/releases/latest)**: `win-x64` for most PCs, `win-arm64` for ARM laptops.
2. Run it and accept the admin prompt. Nothing to install. Windows 10 22H2 or 11.
3. It isn't code-signed, so on **"Windows protected your PC"** click **More info**, then **Run anyway**.

To try things safely, **Virtual disk > Create...** makes a throwaway disk.

## What it does

- Shows every disk, partition and volume, with real names for Mac (APFS, HFS+), Linux and Windows partition types
- Shows the volumes inside a Mac drive by name and whether they're encrypted
- Create, delete, format, extend and shrink partitions; change drive letters
- Delete protected partitions (EFI, recovery, OEM) that Disk Management greys out
- **Wipe and reuse**: turn a Mac or Linux drive back into one exFAT or NTFS partition in one step
- `clean`, `clean all`, GPT/MBR conversion, clear read-only flags, online/offline, fix duplicate disk IDs
- Windows install layout (EFI, MSR, Windows, recovery) in one go
- Create, attach and detach VHD/VHDX files
- English and German

It can't open Mac file systems or copy files off them; Windows has no driver for them. It changes real disks, so keep backups.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet test
dotnet run --project src/DiskpartPlus.App
```

The real diskpart tests only run as admin with `DISKPARTPLUS_INTEGRATION=1`, and only touch throwaway VHDX files. See [CONTRIBUTING.md](CONTRIBUTING.md) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Licence

[MIT](LICENSE). Not affiliated with Microsoft.
