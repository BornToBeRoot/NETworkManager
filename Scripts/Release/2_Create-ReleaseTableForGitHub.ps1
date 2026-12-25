[CmdletBinding()]

param (
    [Parameter(Mandatory = $true)]
    [string]$Path
)

$Path = $Path.TrimEnd("\")

if (-not (Test-Path -Path $Path -PathType Container)) {
    Write-Error "Path does not exist or is not a directory: $Path"
    return
}

$RepoUrl = "https://github.com/BornToBeRoot/NETworkManager"

$SumFiles = @(Get-ChildItem -Path $Path -File -Filter "NETworkManager_*_SHA256SUMS")

if ($SumFiles.Count -ne 1) {
    Write-Error "Expected one SHA256SUMS file in $Path, found: $($SumFiles.Count) (run 1_Create-SHA256SUMS.ps1 first)"
    return
}

$SumFile = $SumFiles[0].FullName

# Get the version from the file name (NETworkManager_<version>_SHA256SUMS), it is the version of the tag
$Version = ($SumFiles[0].Name -split "_")[1]

Write-Output "| File | Checksum [SHA256] |"
Write-Output "|---|---|"

Get-Content -Path $SumFile | ForEach-Object {
    # Line format: <hash><two spaces><filename>
    $Hash, $FileName = $_ -split "  ", 2
    $DownloadUrl = "$RepoUrl/releases/download/$Version/$FileName"

    # Short name for the table (without "NETworkManager_<version>_"), e.g. Setup_win-x64.msi
    $Name = $FileName -replace "^NETworkManager_$([regex]::Escape($Version))_", ""

    # Format: |[`<name>`](<download url>)| `<hash>` |
    Write-Output "|[``$Name``]($DownloadUrl)| ``$Hash`` |"
}
