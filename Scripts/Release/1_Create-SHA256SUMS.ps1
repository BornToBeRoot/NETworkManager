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

$Files = Get-ChildItem -Path $Path -File |
Where-Object { $_.Name.StartsWith("NETworkManager_") -and ($_.Name.EndsWith(".zip") -or $_.Name.EndsWith(".msi")) } |
Sort-Object -Descending

# Get the version from the file names (NETworkManager_<version>_...), it is the version of the tag
$Versions = @($Files | ForEach-Object { ($_.Name -split "_")[1] } | Select-Object -Unique)

if ($Versions.Count -ne 1) {
    Write-Error "Expected the files of one version in $Path, found: $(if ($Versions.Count -eq 0) { "none" } else { $Versions -join ", " })"
    return
}

$SumFile = Join-Path $Path "NETworkManager_$($Versions[0])_SHA256SUMS"

if (Test-Path $SumFile) {
    Remove-Item $SumFile
}

$Files |
Get-FileHash -Algorithm SHA256 |
ForEach-Object {
    # Format: <hash><two spaces><filename> + LF ending
    $Line = "$($_.Hash)  $([System.IO.Path]::GetFileName($_.Path))"
    # Use UTF-8 without BOM and LF line endings
    [System.IO.File]::AppendAllText($SumFile, "$Line`n", [System.Text.UTF8Encoding]::new($false))
}
