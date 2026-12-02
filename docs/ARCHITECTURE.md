# Architecture

The risky part (deciding what to run) is plain .NET in `DiskpartPlus.Core`, so it's unit tested away from Windows and the UI.

```
UI picks an action
  -> DiskOperation records        e.g. FormatPartition(disk 3, partition 1, NTFS)
  -> OperationPlanner             validates each step, works out risk, builds the script
  -> OperationPlan                issues, risk, script, target fingerprints
  -> review screen                destructive plans only
  -> same-drive check             re-read disks, refuse if disk N changed
  -> DiskpartRunner               diskpart /s, output streamed live
  -> re-read disks                confirm the change happened
```

| Project | Does | Depends on |
|---|---|---|
| `DiskpartPlus.Core` | Models, partition types, operations, safety rules, planner, script builder | nothing |
| `DiskpartPlus.Windows` | Reads disks (storage API) and runs diskpart | Core, System.Management |
| `DiskpartPlus.App` | WPF UI | Core, Windows |

## Reading disks

- Disk state comes from the storage API over CIM (`MSFT_Disk`, `MSFT_Partition`, `MSFT_Volume`, `MSFT_PhysicalDisk` via `CimStorageInventory`), never from diskpart's text. diskpart output is translated, rounded and slow.
- Page file: `Win32_PageFileUsage`. BitLocker: `Win32_EncryptableVolume`.
- Read-only raw reads through `\\.\PhysicalDriveN`: `GptReader` for GPT attributes the API hides, `ApfsReader` and `HfsPlusReader` for Mac volume names. They return nothing rather than throw.
- Nothing writes to a raw disk. Every change goes through diskpart.

## Script rules (`DiskpartScriptBuilder`)

- The only place with diskpart syntax.
- Every operation selects its own target.
- No `noerr`: diskpart stops at the first error.
- Labels and paths can't contain quotes or line breaks (no command injection).
- Each step gets a `rem` comment.

## Planning

`OperationPlanner.Create` walks the steps and tracks what earlier steps will have done (after `clean` the disk is RAW, so partition 2 no longer exists).

- `OperationValidator`: will diskpart accept it (FAT32 over 32 GB, label length, letter in use...).
- `SafetyPolicy`: blocks destructive changes on critical disks. Only other warning is `clean all` on an SSD.
- Every issue has a code in `IssueCodes`.

| Risk | Examples | App |
|---|---|---|
| Safe | assign letter, attach VHD | runs straight away |
| Caution | shrink, offline, convert empty disk | runs straight away |
| Destructive | format, delete, `clean` | review screen, "Erase disk n" |
| Critical | `clean all` | review screen, "Wipe disk n" |

Critical disk: holds the running Windows, the boot EFI partition, the page file or the app itself. Other partitions on it are fine.

Disk numbers aren't stable, so plans fingerprint each target (number, size, unique ID, serial, name) and `CheckTargetsStillMatch` re-checks right before running.

## Running

- Script goes to a unique temp folder, deleted afterwards.
- One diskpart at a time, with a gap between runs (Microsoft recommends ~15 s).
- Success = exit code 0, then re-read the disks. Never parse text.
- Only `clean all` can be stopped; killing anything else can leave a disk half written.

Learned from real diskpart:

- Failures return Windows error codes (e.g. `0x80070057`), not the documented 0-5. Non-zero = failed.
- Scripts must be in the OEM code page. UTF-8/UTF-16 come out garbled; unrepresentable characters are blocked.
- `convert gpt` adds a 16 MB MSR first, so the data partition isn't always partition 1.
- Extend can reclaim a little more than shrink took.

## Other

- `WindowsInstallLayout` builds Setup's partition layout as normal operations, so it goes through the same planner.
- Text is in `Strings.resx` (Core and App), looked up by `TextSource`, `{l:Tr Key}` in XAML. Language is saved to `%LocalAppData%\DiskpartPlus\settings.json`. Tests check keys and placeholders.
- `--render-to <folder>` saves light/dark PNGs of the UI without running diskpart. CI runs it in English and German on a virtual Mac-style disk.
- The manifest requires admin. Side effect: no drag and drop from Explorer, so VHD paths use a file dialog.
