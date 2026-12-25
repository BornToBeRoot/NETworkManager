<#
    Prepare a release from the signed files (setup, portable and archive for x64 and ARM64) in a folder:

    1. Create NETworkManager_<version>_SHA256SUMS in the folder
    2. Update the Chocolatey package (Chocolatey/): version, changelog link, download URL and checksum
    3. Print the table for the release notes on GitHub

    The version is taken from the file names. The script can be run again at any time, with the same files the result is
    the same.

    Afterwards: check the changes (git diff) and publish the Chocolatey package with the printed commands, once the release
    is public.

    Examples:
        .\Prepare-Release.ps1 -Path ~\Downloads\Artifacts
        .\Prepare-Release.ps1 -Path ~\Downloads\Artifacts -PreRelease
        .\Prepare-Release.ps1 -Path ~\Downloads\Artifacts | Set-Clipboard     (copies only the table)
#>

[CmdletBinding()]
param (
    # Folder with the files of one release
    [Parameter(Mandatory = $true)]
    [string]$Path,

    # Don't update the Chocolatey package, it only contains stable releases
    [switch]$PreRelease
)

$ErrorActionPreference = "Stop"

$RepositoryRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$DownloadUrl = "https://github.com/BornToBeRoot/NETworkManager/releases/download"

# Full path, the .NET methods below don't know ~ and the current location
$Path = Convert-Path -Path $Path

# Get the version from the file names (NETworkManager_<version>_...), it is the version of the tag
$FoundNames = @(Get-ChildItem -Path $Path -File | Where-Object { $_.Name -match "^NETworkManager_.*\.(zip|msi)$" } | ForEach-Object { $_.Name })
$Versions = @($FoundNames | ForEach-Object { ($_ -split "_")[1] } | Select-Object -Unique)

if ($Versions.Count -ne 1) {
    throw "Expected the files of one version in $Path, found: $(if ($Versions.Count -eq 0) { "none" } else { $Versions -join ", " })"
}

$Version = $Versions[0]

# Files of a release in the order of the table (short name without "NETworkManager_<version>_")
$Names = "Setup_win-x64.msi", "Setup_win-arm64.msi", "Portable_win-x64.zip", "Portable_win-arm64.zip", "Archive_win-x64.zip", "Archive_win-arm64.zip"

$Missing = $Names | Where-Object { -not (Test-Path -Path (Join-Path $Path "NETworkManager_$($Version)_$_")) }

if ($Missing) {
    throw "Files of $Version are missing in $($Path): $($Missing -join ", ")"
}

# E.g. a new package type that is not in the list yet, it would have no checksum
$Unexpected = $FoundNames | Where-Object { $_ -notin ($Names | ForEach-Object { "NETworkManager_$($Version)_$_" }) }

if ($Unexpected) {
    throw "Unexpected files in $($Path): $($Unexpected -join ", ")"
}

$Files = foreach ($Name in $Names) {
    $FileName = "NETworkManager_$($Version)_$Name"

    [PSCustomObject]@{
        Name     = $Name
        FileName = $FileName
        Url      = "$DownloadUrl/$Version/$FileName"
        Hash     = (Get-FileHash -Path (Join-Path $Path $FileName) -Algorithm SHA256).Hash
    }
}

### 1. SHA256SUMS ###

# Format: <hash><two spaces><filename>, UTF-8 without BOM and LF line endings (sha256sum -c)
$SumFile = Join-Path $Path "NETworkManager_$($Version)_SHA256SUMS"
$Lines = $Files | ForEach-Object { "$($_.Hash)  $($_.FileName)`n" }

[System.IO.File]::WriteAllText($SumFile, -join $Lines, [System.Text.UTF8Encoding]::new($false))

Write-Host "Created $SumFile"

### 2. Chocolatey package ###

# Replace the value between the two groups of each pattern, which must match exactly once
function Update-File {
    param([string]$FilePath, [System.Collections.IDictionary]$Values)

    $Content = [System.IO.File]::ReadAllText($FilePath)

    foreach ($Pattern in $Values.Keys) {
        if ([regex]::Matches($Content, $Pattern).Count -ne 1) {
            throw "Expected one match of $Pattern in $FilePath"
        }

        $Content = $Content -replace $Pattern, "`${1}$($Values[$Pattern])`${2}"
    }

    # UTF-8 with BOM, required by Chocolatey
    [System.IO.File]::WriteAllText($FilePath, $Content, [System.Text.UTF8Encoding]::new($true))
}

if (-not $PreRelease) {
    $ChangelogName = $Version -replace "\.", "-"

    if (-not (Test-Path -Path (Join-Path $RepositoryRoot "Website/docs/changelog/$ChangelogName.md"))) {
        Write-Warning "The changelog $ChangelogName.md doesn't exist, the release notes link of the Chocolatey package won't work."
    }

    # x64 setup only, see chocolateyinstall.ps1
    $Setup = $Files[0]

    Update-File -FilePath (Join-Path $RepositoryRoot "Chocolatey/networkmanager.nuspec") -Values @{
        "(<version>).*(</version>)"                        = $Version
        "(<releaseNotes>.*/changelog/).*(</releaseNotes>)" = $ChangelogName
    }

    Update-File -FilePath (Join-Path $RepositoryRoot "Chocolatey/tools/chocolateyinstall.ps1") -Values @{
        "(url64bit\s*= ').*(')"   = $Setup.Url
        "(checksum64\s*= ').*(')" = $Setup.Hash
    }

    # choco pack omits a fourth part of 0 in the file name
    $PackageFileName = "NETworkManager.$($Version -replace "^(\d+\.\d+\.\d+)\.0$", '$1').nupkg"

    Write-Host "Updated the Chocolatey package to $Version. Publish it in the folder Chocolatey, once the release is public:`n"
    Write-Host "choco pack"
    Write-Host "choco push $PackageFileName --source https://push.chocolatey.org/ --api-key <key>`n"
}

### 3. Table for the release notes ###

Write-Host "Table for the release notes:`n"

Write-Output "| File | Checksum [SHA256] |"
Write-Output "|---|---|"

foreach ($File in $Files) {
    Write-Output "|[``$($File.Name)``]($($File.Url))| ``$($File.Hash)`` |"
}
