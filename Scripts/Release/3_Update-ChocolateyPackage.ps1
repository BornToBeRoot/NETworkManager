<#
    Update the Chocolatey package (Chocolatey/) to the version of a release: version and changelog link in the nuspec,
    download URL and checksum of the x64 setup in chocolateyinstall.ps1.

    Path: folder with the files of the release and the SHA256SUMS file (created by 1_Create-SHA256SUMS.ps1).

    Afterwards: check the changes (git diff), then "choco pack" and "choco push" in the folder Chocolatey.
#>

[CmdletBinding()]

param (
    [Parameter(Mandatory = $true)]
    [string]$Path
)

$ErrorActionPreference = "Stop"

$SumFiles = @(Get-ChildItem -Path $Path -File -Filter "NETworkManager_*_SHA256SUMS")

if ($SumFiles.Count -ne 1) {
    throw "Expected one SHA256SUMS file in $Path, found: $($SumFiles.Count) (run 1_Create-SHA256SUMS.ps1 first)"
}

# Get the version from the file name (NETworkManager_<version>_SHA256SUMS), it is the version of the tag
$Version = ($SumFiles[0].Name -split "_")[1]
$SetupFileName = "NETworkManager_$($Version)_Setup_win-x64.msi"

# Line format: <hash><two spaces><filename>
$Checksum = Get-Content -Path $SumFiles[0].FullName | ForEach-Object {
    $Hash, $FileName = $_ -split "  ", 2

    if ($FileName -eq $SetupFileName) { $Hash }
}

if (-not ($Checksum -match "^[0-9A-Fa-f]{64}$")) {
    throw "No checksum of $SetupFileName found in $($SumFiles[0].FullName)"
}

$RepositoryRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$ChangelogName = $Version -replace "\.", "-"

if (-not (Test-Path -Path (Join-Path $RepositoryRoot "Website/docs/changelog/$ChangelogName.md"))) {
    Write-Warning "The changelog $ChangelogName.md doesn't exist, the release notes link of the package won't work."
}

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

Update-File -FilePath (Join-Path $RepositoryRoot "Chocolatey/networkmanager.nuspec") -Values @{
    "(<version>).*(</version>)"                       = $Version
    "(<releaseNotes>.*/changelog/).*(</releaseNotes>)" = $ChangelogName
}

Update-File -FilePath (Join-Path $RepositoryRoot "Chocolatey/tools/chocolateyinstall.ps1") -Values @{
    "(url64bit\s*= '.*/releases/download/).*(')" = "$Version/$SetupFileName"
    "(checksum64\s*= ').*(')"                    = $Checksum
}

Write-Output "Chocolatey package updated to $Version ($Checksum)"
