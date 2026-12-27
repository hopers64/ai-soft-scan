<#
Repairs the specific "Code 39" scanner failure of a USB-connected Kyocera MA2001w.

Symptom on the affected PC:
  Device Manager shows "Kyocera MA2001w" (USB interface MI_01) with Code 39.
  Windows declares usbscan.sys in the Kyocera driver package, but the file is
  missing from C:\Windows\System32\drivers and from the staged Kyocera package.

What the script does:
  1. Checks the MA2001w scanner interface (USB\VID_0482&PID_0D82&MI_01).
  2. Copies the valid Microsoft-signed usbscan.sys from the Windows inbox
     DriverStore into C:\Windows\System32\drivers (only if it is missing).
  3. Restarts the device and checks that its problem code is gone.

Usage (the script asks for elevation itself if needed):
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\fix-kyocera-ma2001w-scanner.ps1

Read-only check of the current state:
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\fix-kyocera-ma2001w-scanner.ps1 -CheckOnly
#>

[CmdletBinding()]
param(
    [switch]$CheckOnly,
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'
$script:DevicePattern = 'USB\VID_0482&PID_0D82&MI_01\*'
$script:Target = Join-Path $env:WINDIR 'System32\drivers\usbscan.sys'

function Exit-Script {
    param([int]$Code, [string]$Message)
    if ($Message) { Write-Host $Message }
    if (-not $NoPause -and -not $CheckOnly -and $Host.Name -eq 'ConsoleHost') {
        [void](Read-Host 'Press Enter to close')
    }
    exit $Code
}

function Get-ScannerInterface {
    @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -like $script:DevicePattern })
}

function Get-ProblemCode {
    param([string]$InstanceId)
    $value = Get-PnpDeviceProperty -InstanceId $InstanceId -KeyName 'DEVPKEY_Device_ProblemCode' -ErrorAction SilentlyContinue
    if ($null -eq $value -or $null -eq $value.Data) { return -1 }
    return [int]$value.Data
}

function Test-MicrosoftUsbScan {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    $sig = Get-AuthenticodeSignature -LiteralPath $Path
    return ($sig.Status -eq 'Valid' -and $sig.SignerCertificate.Subject -match 'Microsoft')
}

try {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    $isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

    if (-not $CheckOnly -and -not $isAdmin) {
        Write-Host 'Administrator rights are required. Requesting elevation...'
        $argLine = '-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
        if ($NoPause) { $argLine += ' -NoPause' }
        Start-Process -FilePath 'powershell.exe' -ArgumentList $argLine -Verb RunAs
        exit 0
    }

    $devices = Get-ScannerInterface
    if ($devices.Count -eq 0) {
        Exit-Script 2 'MA2001w scanner interface was not found. Check that the printer is switched on and connected to this PC by USB, then run the script again. No changes were made.'
    }

    $device = $devices[0]
    $problem = Get-ProblemCode -InstanceId $device.InstanceId
    $service = Get-Service -Name usbscan -ErrorAction SilentlyContinue
    Write-Host ("Device : {0}" -f $device.FriendlyName)
    Write-Host ("Instance: {0}" -f $device.InstanceId)
    Write-Host ("Status : {0}; problem code: {1}; usbscan.sys exists: {2}" -f $device.Status, $problem, (Test-Path -LiteralPath $script:Target))

    if ($problem -eq 0) {
        $svcState = if ($service) { $service.Status } else { 'service not found' }
        Exit-Script 0 ("Scanner interface is already healthy (problem code 0; usbscan service: {0}). No changes were made." -f $svcState)
    }

    if ($problem -ne 39) {
        Exit-Script 2 ("Expected Code 39, but the current problem code is {0}. This script repairs only the missing usbscan.sys case. No changes were made." -f $problem)
    }

    if ($CheckOnly) {
        Exit-Script 1 'Code 39 is present. The repair is needed and would require administrator rights. No changes were made (check-only mode).'
    }

    Write-Host 'Searching for the Microsoft-signed inbox usbscan.sys...'
    $repo = Join-Path $env:WINDIR 'System32\DriverStore\FileRepository'
    $candidates = @(Get-ChildItem -LiteralPath $repo -Directory -Filter 'sti.inf_amd64_*' -ErrorAction SilentlyContinue |
        ForEach-Object {
            $candidate = Join-Path $_.FullName 'usbscan.sys'
            if (Test-Path -LiteralPath $candidate) { Get-Item -LiteralPath $candidate }
        } | Sort-Object LastWriteTime -Descending)

    $source = $null
    foreach ($candidate in $candidates) {
        if (Test-MicrosoftUsbScan -Path $candidate.FullName) { $source = $candidate; break }
    }
    if (-not $source) {
        throw 'A valid Microsoft-signed usbscan.sys was not found in the Windows DriverStore. The repair was not performed.'
    }
    Write-Host ("Inbox source: {0} ({1} bytes)" -f $source.FullName, $source.Length)

    if (Test-Path -LiteralPath $script:Target) {
        if (-not (Test-MicrosoftUsbScan -Path $script:Target)) {
            throw 'usbscan.sys already exists in System32\drivers but has no valid Microsoft signature. The script did not overwrite it.'
        }
        Write-Host 'usbscan.sys is already present and valid; file copy is not needed.'
    }
    else {
        Copy-Item -LiteralPath $source.FullName -Destination $script:Target -ErrorAction Stop
        Write-Host 'Copied the signed usbscan.sys to System32\drivers.'
    }

    if (-not (Test-MicrosoftUsbScan -Path $script:Target)) {
        throw 'Signature verification of the copied usbscan.sys failed.'
    }
    Write-Host ("Destination : {0} ({1} bytes, signature valid)" -f $script:Target, (Get-Item -LiteralPath $script:Target).Length)

    Write-Host 'Restarting the Kyocera MA2001w scanner interface...'
    $restartOutput = & pnputil.exe /restart-device $device.InstanceId 2>&1
    $restartExit = $LASTEXITCODE
    Write-Host ("pnputil exit code: {0}" -f $restartExit)
    Start-Sleep -Seconds 3

    $device = Get-PnpDevice -InstanceId $device.InstanceId -ErrorAction Stop
    $problem = Get-ProblemCode -InstanceId $device.InstanceId
    if ($device.Status -ne 'OK' -or $problem -ne 0) {
        Write-Host 'Device is still not OK; trying a disable/enable cycle...'
        Disable-PnpDevice -InstanceId $device.InstanceId -Confirm:$false -ErrorAction Continue
        Start-Sleep -Seconds 2
        Enable-PnpDevice -InstanceId $device.InstanceId -Confirm:$false -ErrorAction Continue
        Start-Sleep -Seconds 3
        $device = Get-PnpDevice -InstanceId $device.InstanceId -ErrorAction Stop
        $problem = Get-ProblemCode -InstanceId $device.InstanceId
    }

    $service = Get-Service -Name usbscan -ErrorAction SilentlyContinue
    $svcState = if ($service) { $service.Status } else { 'not found' }
    Write-Host ("Result: device status={0}; problem code={1}; usbscan service={2}" -f $device.Status, $problem, $svcState)

    if ($device.Status -eq 'OK' -and $problem -eq 0) {
        Exit-Script 0 'READY: the scanner driver is loaded. Close any old error dialog, reopen the scanning application and try scanning again.'
    }
    Exit-Script 1 'The driver file was processed, but the device is still not OK. Restart Windows and check Device Manager again.'
}
catch {
    Write-Host ("ERROR: {0}" -f $_.Exception.Message) -ForegroundColor Red
    if (-not $NoPause -and -not $CheckOnly -and $Host.Name -eq 'ConsoleHost') {
        [void](Read-Host 'Press Enter to close')
    }
    exit 1
}
