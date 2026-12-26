# Visual Studio pre build event:
# PowerShell.exe -ExecutionPolicy Bypass -NoProfile -File "$(ProjectDir)..\..\Scripts\PreBuildEventCommandLine.ps1" "$(TargetDir)"

param(
    [Parameter(
        Position = 0,
        Mandatory = $true)]
    [String]$OutPath
)

# Fix wrong path (if there is no blank in the path, a quote will be added to the end...)
if (-not($OutPath.StartsWith('"'))) {
    $OutPath = $OutPath.TrimEnd('"')
}

# NetBeauty will move all dependencies to the lib folder
$OutPath = $OutPath + "\lib"

# Create folder
if (-not(Test-Path -Path $OutPath -PathType Container)) {
    New-Item -ItemType Directory -Path $OutPath
}

################################################
### Generate MSTSCLib.dll and AxMSTSCLib.dll ###
################################################

# Test if files are already there...
if ((Test-Path -Path "$OutPath\MSTSCLib.dll") -and (Test-Path -Path "$OutPath\AxMSTSCLib.dll")) {
    Write-Host "MSTSCLib.dll and AxMSTSCLib.dll exist! Continue..."
    return
}

# Detect x86 or x64
$ProgramFiles_Path = ${Env:ProgramFiles(x86)}

if ([String]::IsNullOrEmpty($ProgramFiles_Path)) {
    $ProgramFiles_Path = $Env:ProgramFiles    
}

# Get aximp.exe, ildasm.exe and ilasm.exe from sdk
$AximpPath = ((Get-ChildItem -Path "$ProgramFiles_Path\Microsoft SDKs\Windows" -Recurse -Filter "aximp.exe" -File) | Sort-Object CreationTime -Descending | Select-Object -First 1).FullName
$IldasmPath = ((Get-ChildItem -Path "$ProgramFiles_Path\Microsoft SDKs\Windows" -Recurse -Filter "ildasm.exe" -File) | Sort-Object CreationTime | Select-Object -First 1).FullName
$IlasmPath = ((Get-ChildItem -Path "$($Env:windir)\Microsoft.NET\Framework\" -Recurse -Filter "ilasm.exe" -File) | Sort-Object CreationTime | Select-Object -First 1).FullName

if ([String]::IsNullOrEmpty($AximpPath) -or [String]::IsNullOrEmpty($IldasmPath) -or [String]::IsNullOrEmpty($IlasmPath)) {
    Write-Host "error : Could not find sdk tools:`naximp.exe`t=>`t$AximpPath`nildasm.exe`t=>`t$IldasmPath`nilasm.exe`t=>`t$IlasmPath"
    exit 1
}

# Run a tool in the temporary folder, the build must not continue if it fails
function Invoke-Tool {
    param(
        [String]$FilePath,
        [String]$ArgumentList
    )

    Write-Host "Using $FilePath"

    $Process = Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -WorkingDirectory $TempPath -Wait -NoNewWindow -PassThru

    if ($Process.ExitCode -ne 0) {
        throw "$FilePath failed with exit code $($Process.ExitCode)."
    }
}

# Replace text in the IL code, sending keys to a session fails at runtime without it
function Edit-IL {
    param(
        [String]$Path,
        [String]$Old,
        [String]$New
    )

    Write-Host "Replace ""$Old"" with ""$New"""

    $Content = Get-Content -Path $Path

    if (-not($Content | Select-String -SimpleMatch -Pattern $Old -Quiet)) {
        throw "Could not find ""$Old"" in $Path."
    }

    $Content.Replace($Old, $New) | Set-Content -Path $Path
}

# Create the files in a temporary folder and copy them at the end. Otherwise the next build would use the files of a
# run that failed.
$TempPath = Join-Path -Path ([System.IO.Path]::GetTempPath()) -ChildPath "NETworkManager_MSTSCLib_$([Guid]::NewGuid())"

try {
    $ErrorActionPreference = "Stop"

    New-Item -ItemType Directory -Path $TempPath | Out-Null

    # Create MSTSCLib.dll and AxMSTSCLib.dll
    Write-Host "Build MSTSCLib.dll and AxMSTSCLib.dll..."
    Invoke-Tool -FilePath $AximpPath -ArgumentList "$($Env:windir)\system32\mstscax.dll"

    # Modify MSTSCLib.dll to fix an issue with SendKeys (See: https://social.msdn.microsoft.com/Forums/windowsdesktop/en-US/9095625c-4361-4e0b-bfcf-be15550b60a8/imsrdpclientnonscriptablesendkeys?forum=windowsgeneraldevelopmentissues&prof=required)
    Write-Host "Modify MSTSCLib.dll..."

    $MSTSCLibDLLPath = "$TempPath\MSTSCLib.dll"
    $MSTSCLibILPath = "$TempPath\MSTSCLib.il"

    Invoke-Tool -FilePath $IldasmPath -ArgumentList """$MSTSCLibDLLPath"" /out=""$MSTSCLibILPath"""

    Edit-IL -Path $MSTSCLibILPath -Old "[in] bool& pbArrayKeyUp" -New "[in] bool[] marshal([+0]) pbArrayKeyUp"
    Edit-IL -Path $MSTSCLibILPath -Old "[in] int32& plKeyData" -New "[in] int32[] marshal([+0]) plKeyData"

    Invoke-Tool -FilePath $IlasmPath -ArgumentList "/dll ""$MSTSCLibILPath"" /output:""$MSTSCLibDLLPath"""

    Write-Host "Copy MSTSCLib.dll and AxMSTSCLib.dll to: $OutPath"
    Copy-Item -Path "$TempPath\MSTSCLib.dll", "$TempPath\AxMSTSCLib.dll" -Destination $OutPath
}
catch {
    Write-Host "error : Could not create MSTSCLib.dll and AxMSTSCLib.dll: $($_.Exception.Message)"
    exit 1
}
finally {
    Remove-Item -Path $TempPath -Recurse -Force -ErrorAction SilentlyContinue
}
