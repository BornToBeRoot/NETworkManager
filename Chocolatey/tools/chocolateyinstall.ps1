$ErrorActionPreference = 'Stop'

$packageName = 'NETworkManager'

# The MSI doesn't replace a version installed with InnoSetup (2024.4.21.0 or older), both would be installed
$innoSetupKey = Get-UninstallRegistryKey -SoftwareName 'NETworkManager*' -WarningAction SilentlyContinue |
  Where-Object { $_.Publisher -eq 'BornToBeRoot' -and $_.PSChildName -like '*_is1' }

if ($innoSetupKey) {
  throw 'NETworkManager 2024.4.21.0 or older is installed. Uninstall the entry "NETworkManager" (without a version number) in the Windows settings under Apps, then run the command again.'
}

# x64 only: the package dotnet-10.0-desktopruntime doesn't install the ARM64 runtime
$packageArgs = @{
  packageName    = $packageName
  fileType       = 'MSI'
  url64bit       = 'https://github.com/BornToBeRoot/NETworkManager/releases/download/2026.12.18.0/NETworkManager_2026.12.18.0_Setup_win-x64.msi'

  softwareName   = 'NETworkManager*'

  checksum64     = '3D2FFF1FE193D799374FB19A99D059491825CA417873A4772237CBFDCA6E1B2D'
  checksumType64 = 'sha256'

  silentArgs     = "/qn /norestart /l*v `"$($env:TEMP)\$($packageName).$($env:chocolateyPackageVersion).MsiInstall.log`""
  validExitCodes = @(0, 3010, 1641)
}

Install-ChocolateyPackage @packageArgs
