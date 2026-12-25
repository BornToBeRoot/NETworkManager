$ErrorActionPreference = 'Stop'

$packageName = 'NETworkManager'
$silentArgs = "/qn /norestart /l*v `"$($env:TEMP)\$($packageName).$($env:chocolateyPackageVersion).MsiUninstall.log`""
# https://msdn.microsoft.com/en-us/library/aa376931(v=vs.85).aspx
$validExitCodes = @(0, 3010, 1605, 1614, 1641)

# Other products can have a similar name (not case-sensitive), only uninstall the MSI of NETworkManager
[array]$key = Get-UninstallRegistryKey -SoftwareName 'NETworkManager*' |
  Where-Object { $_.Publisher -eq 'BornToBeRoot' -and $_.WindowsInstaller -eq 1 }

if ($key.Count -eq 1) {
  $key | ForEach-Object {
    # The product code must be the first argument, it comes directly after /x. The file is ignored for an MSI.
    Uninstall-ChocolateyPackage -PackageName $packageName `
      -FileType 'MSI' `
      -SilentArgs "$($_.PSChildName) $silentArgs" `
      -ValidExitCodes $validExitCodes `
      -File ''
  }
}
elseif ($key.Count -eq 0) {
  Write-Warning "$packageName has already been uninstalled by other means."
}
elseif ($key.Count -gt 1) {
  Write-Warning "$($key.Count) matches found!"
  Write-Warning "To prevent accidental data loss, no programs will be uninstalled."
  Write-Warning "Please alert package maintainer the following keys were matched:"
  $key | ForEach-Object { Write-Warning "- $($_.DisplayName)" }
}
