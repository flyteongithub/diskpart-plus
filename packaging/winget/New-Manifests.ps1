# Writes the winget manifests for a release, with the hashes of the .exe files next to it.
#   ./packaging/winget/New-Manifests.ps1 -Version 0.3.0 -Folder . -Out winget
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $Folder = '.',
    [string] $Out = 'winget'
)

$ErrorActionPreference = 'Stop'
$id = 'flyteongithub.DiskpartPlus'
$repo = 'https://github.com/flyteongithub/diskpart-plus'
$schema = '1.12.0'
$target = Join-Path $Out "manifests/f/flyteongithub/DiskpartPlus/$Version"
New-Item -ItemType Directory -Force $target | Out-Null

function Hash($rid) {
    $file = Join-Path $Folder "DiskpartPlus-$Version-$rid.exe"
    (Get-FileHash $file -Algorithm SHA256).Hash
}

function Write-Manifest($name, $type, $body) {
    $text = "# yaml-language-server: `$schema=https://aka.ms/winget-manifest.$type.$schema.schema.json`n`n$body`nManifestType: $type`nManifestVersion: $schema`n"
    [IO.File]::WriteAllText((Join-Path $target $name), $text.Replace("`r`n", "`n"))
}

Write-Manifest "$id.yaml" 'version' @"
PackageIdentifier: $id
PackageVersion: $Version
DefaultLocale: en-US
"@

Write-Manifest "$id.installer.yaml" 'installer' @"
PackageIdentifier: $id
PackageVersion: $Version
InstallerType: portable
Commands:
- diskpartplus
MinimumOSVersion: 10.0.19045.0
ReleaseDate: $(Get-Date -Format 'yyyy-MM-dd')
Installers:
- Architecture: x64
  InstallerUrl: $repo/releases/download/v$Version/DiskpartPlus-$Version-win-x64.exe
  InstallerSha256: $(Hash 'win-x64')
- Architecture: arm64
  InstallerUrl: $repo/releases/download/v$Version/DiskpartPlus-$Version-win-arm64.exe
  InstallerSha256: $(Hash 'win-arm64')
"@

Write-Manifest "$id.locale.en-US.yaml" 'defaultLocale' @"
PackageIdentifier: $id
PackageVersion: $Version
PackageLocale: en-US
Publisher: flyte
PublisherUrl: https://github.com/flyteongithub
PublisherSupportUrl: $repo/issues
Author: flyte
PackageName: Diskpart+
PackageUrl: $repo
License: MIT
LicenseUrl: $repo/blob/main/LICENSE
ShortDescription: A modern GUI for diskpart. Everything diskpart can do, without typing it all out.
Description: |-
  Diskpart+ puts a proper interface on Windows' built-in diskpart. Wipe and reuse Mac and Linux drives,
  create, format, extend and shrink partitions, convert between GPT and MBR, clear stuck read-only flags
  and manage VHD and VHDX files.
Moniker: diskpartplus
Tags:
- diskpart
- disk
- partition
- gpt
- mbr
- vhd
- apfs
ReleaseNotesUrl: $repo/releases/tag/v$Version
"@

Write-Manifest "$id.locale.de-DE.yaml" 'locale' @"
PackageIdentifier: $id
PackageVersion: $Version
PackageLocale: de-DE
Publisher: flyte
PackageName: Diskpart+
License: MIT
ShortDescription: Eine moderne Oberfläche für diskpart. Alles, was diskpart kann, ohne alles abzutippen.
Description: |-
  Diskpart+ setzt eine richtige Oberfläche auf das in Windows eingebaute diskpart. Mac- und Linux-Laufwerke
  löschen und neu einrichten, Partitionen erstellen, formatieren, erweitern und verkleinern, zwischen GPT und MBR
  konvertieren, hängende Schreibschutz-Flags entfernen und VHD- und VHDX-Dateien verwalten.
"@

Get-ChildItem $target | ForEach-Object { $_.FullName }
