<#
  EVA Control sound module setup.

    eva-engine-setup.ps1 -Action plan        shows what would change; changes nothing (default)
    eva-engine-setup.ps1 -Action install     installs (administrator)
    eva-engine-setup.ps1 -Action uninstall   restores everything from the backup (administrator)
    eva-engine-setup.ps1 -Action update      replaces only the module file with a newer build (administrator)
    eva-engine-setup.ps1 -Action repair      re-applies the settings folder permissions (administrator)

  What install does, in order:
    1. Refuses to run if Equalizer APO is still active on an EVA device (uninstall it first).
    2. Copies EvaApo.dll to "C:\Program Files\EVAControl" and registers it.
    3. Creates C:\ProgramData\EVAControl\engine.cfg (no processing) that the app may edit.
    4. Backs up every audio-effect value it will touch to HKLM\SOFTWARE\EVAControl\Backup.
    5. Puts the module on the EVA USB devices only:
         speakers   -> stream effect slot   (SFX)
         microphone -> endpoint effect slot (EFX, also used by Discord's voice mode)
    6. Restarts the Windows audio service so the change takes effect.
  Uninstall reverses 6..2 using the backup and removes the settings folder. Bluetooth devices are not touched.
  Install can be run again at any time: it updates the module file and adds EVA devices seen since.

  -Log writes everything to C:\ProgramData\EVAControl\setup.log (used by the installer and the app).
#>
param(
    [ValidateSet('plan', 'install', 'uninstall', 'update', 'repair')] [string]$Action = 'plan',
    [string]$Dll = (Join-Path $PSScriptRoot 'EvaApo.dll'),
    [switch]$Log
)
$ErrorActionPreference = 'Stop'

$ClsidSfx   = '{02F5C086-7942-4A7A-83AA-4BD45831976F}'
$ClsidEfx   = '{90D0C079-45C2-4578-86C9-1F3875029204}'
$EqApoClsid = '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}'
$KeySfx     = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5'
$KeyEfx     = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},7'
$KeyEfxModes = '{d3993a3f-99c2-4402-b5ec-a92a0367664b},7'   # processing modes the endpoint effect runs in
$ModeDefault = '{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}'
$ModeComm    = '{98951333-B9CD-48B1-A0A3-FF40682D73F7}'
$ModeRaw     = '{9E90EA20-B493-4FD1-A1A8-7E1361A956CF}'
$MMDev      = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio'
$InstallDir = Join-Path $env:ProgramFiles 'EVAControl'
$DataDir    = Join-Path $env:ProgramData 'EVAControl'
$BackupKey  = 'HKLM:\SOFTWARE\EVAControl\Backup'

$LogFile = $null
function Say($text, $color = 'Gray')
{
    Write-Host $text -ForegroundColor $color
    if ($LogFile) { try { Add-Content -Path $LogFile -Value ("{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $text) -Encoding utf8 } catch { } }
}

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal $id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# EVA endpoints connected over USB (dongle + cable), present or not.
function Get-EvaEndpoints {
    foreach ($flow in 'Render', 'Capture') {
        foreach ($ep in Get-ChildItem "$MMDev\$flow") {
            $p = Get-ItemProperty (Join-Path $ep.PSPath 'Properties') -ErrorAction SilentlyContinue
            if (-not $p) { continue }
            $iface = $p.'{b3f8fa53-0004-438e-9003-51a46e139bfc},6'
            $enum  = $p.'{a45c254e-df1c-4efd-8020-67d146a850e0},24'
            $inst  = $p.'{b3f8fa53-0004-438e-9003-51a46e139bfc},2'
            if ("$iface" -notmatch 'EVA' -or "$enum" -ne 'USB' -or "$inst" -notmatch 'VID_3654&PID_4A55') { continue }
            [pscustomobject]@{
                Flow  = $flow
                Guid  = $ep.PSChildName
                Name  = $p.'{a45c254e-df1c-4efd-8020-67d146a850e0},2'
                State = (Get-ItemProperty $ep.PSPath).DeviceState
                Fx    = Join-Path $ep.PSPath 'FxProperties'
                Sub   = "SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\$flow\$($ep.PSChildName)\FxProperties"
                Value = if ($flow -eq 'Render') { $KeySfx } else { $KeyEfx }
                Clsid = if ($flow -eq 'Render') { $ClsidSfx } else { $ClsidEfx }
                # Everything written for this endpoint. The microphone also needs a mode list for the
                # endpoint slot: without one Windows never loads an endpoint effect there.
                Sets  = if ($flow -eq 'Render') { @(@{ N = $KeySfx; K = 'String'; V = $ClsidSfx }) }
                        else { @(@{ N = $KeyEfx; K = 'String'; V = $ClsidEfx },
                                 @{ N = $KeyEfxModes; K = 'MultiString'; V = [string[]]@($ModeDefault, $ModeComm, $ModeRaw) }) }
            }
        }
    }
}

# Opens an audio FxProperties key asking only for what administrators are allowed: read + set value.
function Open-FxKey([string]$sub) {
    $rights = [Security.AccessControl.RegistryRights]'QueryValues, SetValue'
    $k = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($sub, [Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree, $rights)
    if (-not $k) { throw "Audio settings key not found: $sub" }
    $k
}

function Get-FxValue($ep, $name) {
    if (-not (Test-Path $ep.Fx)) { return $null }
    (Get-Item $ep.Fx).GetValue($name, $null)
}

function Show-Plan($eps) {
    Say "EVA devices that would get the sound module:" 'Cyan'
    foreach ($e in $eps) {
        $cur = Get-FxValue $e $e.Value
        $slot = if ($e.Flow -eq 'Render') { 'speaker, SFX' } else { 'mic, EFX' }
        $state = if ($e.State -eq 1) { 'connected' } else { 'not connected' }
        Say ("  {0,-8} {1}  [{2}]  {3}  now: {4}" -f $e.Flow, $e.Guid, $slot, $state, $(if ($cur) { $cur } else { '(empty)' }))
    }
    $eq = $eps | Where-Object { "$(Get-FxValue $_ $KeySfx)$(Get-FxValue $_ $KeyEfx)" -match [regex]::Escape($EqApoClsid) }
    if ($eq) { Say "Equalizer APO is still active on $($eq.Count) of these devices: uninstall it and restart first." 'Yellow' }
    else { Say "Equalizer APO is not active on them." 'Green' }
    Say "Module file: $Dll  ->  $InstallDir\EvaApo.dll"
    Say "Settings file: $DataDir\engine.cfg"
    Say "Backup: $BackupKey"
}

# The app (any user) edits the settings; the Windows audio engine (audiodg.exe, running as
# LOCAL SERVICE) reads them and writes its diagnostic log there.
function Set-DataDirAccess {
    New-Item -ItemType Directory -Force -Path $DataDir | Out-Null
    $acl = Get-Acl $DataDir
    foreach ($sid in 'S-1-5-32-545', 'S-1-5-19') {      # BUILTIN\Users, NT AUTHORITY\LOCAL SERVICE (any Windows language)
        $id = New-Object Security.Principal.SecurityIdentifier($sid)
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($id, 'Modify', 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    Set-Acl $DataDir $acl
    Get-ChildItem $DataDir -File | ForEach-Object { $a = Get-Acl $_.FullName; $a.SetAccessRuleProtection($false, $true); Set-Acl $_.FullName $a }
}

function Install-Engine($eps) {
    $eq = $eps | Where-Object { "$(Get-FxValue $_ $KeySfx)$(Get-FxValue $_ $KeyEfx)" -match [regex]::Escape($EqApoClsid) }
    if ($eq) { throw "Equalizer APO is still active on an EVA device. Uninstall Equalizer APO, restart, then run this again." }
    if (-not (Test-Path $Dll)) { throw "Module not found: $Dll" }

    Say "1/5 Copying the module" 'Cyan'
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    $target = Join-Path $InstallDir 'EvaApo.dll'
    if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq (Get-FileHash $Dll).Hash) { Say "    already up to date" }
    else {
        Stop-Service -Name Audiosrv -Force
        try { Copy-Item $Dll $target -Force } finally { Start-Service -Name Audiosrv }
    }

    Say "2/5 Registering it" 'Cyan'
    $r = Start-Process regsvr32.exe -ArgumentList '/s', "`"$InstallDir\EvaApo.dll`"" -Wait -PassThru
    if ($r.ExitCode -ne 0) { throw "regsvr32 failed with code $($r.ExitCode)" }

    Say "3/5 Creating the settings folder" 'Cyan'
    Set-DataDirAccess
    $cfg = Join-Path $DataDir 'engine.cfg'
    if (-not (Test-Path $cfg)) { Set-Content -Path $cfg -Value '# EVA Control engine settings - no processing yet' -Encoding ascii }

    Say "4/5 Backing up and setting the audio effect slots" 'Cyan'
    foreach ($e in $eps) {
        if (-not (Test-Path $e.Fx)) { Say "    $($e.Flow) $($e.Guid): no effect settings key, skipped" 'Yellow'; continue }
        $bk = "$BackupKey\$($e.Flow)\$($e.Guid)"
        if (-not (Test-Path $bk)) { New-Item -Force -Path $bk | Out-Null }
        $bkItem = Get-Item $bk
        $k = Get-Item $e.Fx
        $fx = Open-FxKey $e.Sub
        try {
            foreach ($set in $e.Sets) {
                # Back up each value once, before its first change (also when an install is resumed).
                $known = ($bkItem.GetValueNames() -contains $set.N) -or ($bkItem.GetValueNames() -contains "__absent:$($set.N)") -or ($bkItem.GetValue('__absent', '') -eq $set.N)
                if (-not $known) {
                    $old = $k.GetValue($set.N, $null)
                    if ($null -eq $old) { New-ItemProperty -Path $bk -Name "__absent:$($set.N)" -Value 1 -PropertyType DWord | Out-Null }
                    else { New-ItemProperty -Path $bk -Name $set.N -Value $old -PropertyType ($k.GetValueKind($set.N).ToString()) | Out-Null }
                }
                $fx.SetValue($set.N, $set.V, [Microsoft.Win32.RegistryValueKind]$set.K)
            }
        } finally { $fx.Close() }
        Say "    $($e.Flow) $($e.Guid): set"
    }

    Say "5/5 Restarting the Windows audio service" 'Cyan'
    Restart-Service -Name Audiosrv -Force
    Say "Done. The sound module is active on the EVA devices." 'Green'
}

function Uninstall-Engine {
    if (-not (Test-Path $BackupKey)) { Say "No backup found: nothing of ours is installed on the audio devices." 'Yellow' }
    else {
        Say "1/4 Restoring the original audio effect slots" 'Cyan'
        foreach ($flowKey in Get-ChildItem $BackupKey) {
            foreach ($b in Get-ChildItem $flowKey.PSPath) {
                $sub = "SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\$($flowKey.PSChildName)\$($b.PSChildName)\FxProperties"
                $bkItem = Get-Item $b.PSPath
                if (-not (Test-Path "HKLM:\$sub")) { continue }
                $fx = Open-FxKey $sub
                try {
                    foreach ($name in $bkItem.GetValueNames()) {
                        if ($name -eq '__absent') { $fx.DeleteValue($bkItem.GetValue($name), $false) }
                        elseif ($name.StartsWith('__absent:')) { $fx.DeleteValue($name.Substring(9), $false) }
                        else { $fx.SetValue($name, $bkItem.GetValue($name), $bkItem.GetValueKind($name)) }
                    }
                } finally { $fx.Close() }
                Say "    $($flowKey.PSChildName) $($b.PSChildName): restored"
            }
        }
        Remove-Item 'HKLM:\SOFTWARE\EVAControl' -Recurse
    }
    Say "2/4 Restarting the Windows audio service (releases the module)" 'Cyan'
    Restart-Service -Name Audiosrv -Force
    Say "3/4 Unregistering" 'Cyan'
    $dllPath = Join-Path $InstallDir 'EvaApo.dll'
    if (Test-Path $dllPath) { Start-Process regsvr32.exe -ArgumentList '/u', '/s', "`"$dllPath`"" -Wait | Out-Null }
    Say "4/4 Removing files" 'Cyan'
    Remove-Item $dllPath -ErrorAction SilentlyContinue
    if (Test-Path $dllPath) { Say "    The module file is still in use; it will be gone after the next restart." 'Yellow'
        Add-Type -Namespace W -Name K -MemberDefinition '[DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern bool MoveFileEx(string a, string b, int f);'
        [W.K]::MoveFileEx($dllPath, $null, 4) | Out-Null }
    Remove-Item $DataDir -Recurse -Force -ErrorAction SilentlyContinue      # settings + logs of the module
    Say "Done. Windows audio is back to how it was before the install." 'Green'
}

try {
function Update-Engine {
    if (-not (Test-Path $Dll)) { throw "Module not found: $Dll" }
    Say "1/3 Stopping the Windows audio service (releases the old module)" 'Cyan'
    Stop-Service -Name Audiosrv -Force
    try {
        Say "2/3 Replacing the module file (the old one is kept as EvaApo.previous.dll)" 'Cyan'
        $target = Join-Path $InstallDir 'EvaApo.dll'
        for ($i = 0; $i -lt 20 -and (Get-Process audiodg -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
        if (Test-Path $target) { Copy-Item $target (Join-Path $InstallDir 'EvaApo.previous.dll') -Force }
        $copied = $false
        for ($i = 0; $i -lt 10 -and -not $copied; $i++) {
            try { Copy-Item $Dll $target -Force -ErrorAction Stop; $copied = $true } catch { Start-Sleep -Milliseconds 500 }
        }
        if (-not $copied) { throw "The old module file is still in use; nothing was changed. Restart the PC and try again." }
        if ((Get-FileHash $target).Hash -ne (Get-FileHash $Dll).Hash) { throw "Copy check failed." }
        Say "    copied and verified" 'Green'
    } finally {
        Say "3/3 Starting the Windows audio service" 'Cyan'
        Start-Service -Name Audiosrv
    }
    Say "Done. The new module is in use." 'Green'
}

if ($Log) {
    New-Item -ItemType Directory -Force -Path $DataDir -ErrorAction SilentlyContinue | Out-Null
    $LogFile = Join-Path $DataDir 'setup.log'
    if ((Test-Path $LogFile) -and (Get-Item $LogFile).Length -gt 256KB) { Remove-Item $LogFile -Force }
    Say "---- $Action (EVA Control sound module setup)"
}
$eps = @(Get-EvaEndpoints)
switch ($Action) {
    'plan' { Show-Plan $eps }
    'install' {
        if (-not (Test-Admin)) { throw 'Run this as administrator.' }
        Show-Plan $eps; Install-Engine $eps
    }
    'uninstall' {
        if (-not (Test-Admin)) { throw 'Run this as administrator.' }
        Uninstall-Engine
    }
    'update' {
        if (-not (Test-Admin)) { throw 'Run this as administrator.' }
        Update-Engine
    }
    'repair' {
        if (-not (Test-Admin)) { throw 'Run this as administrator.' }
        Say "Re-applying settings folder permissions" 'Cyan'
        Set-DataDirAccess
        (Get-Acl $DataDir).Access | ForEach-Object { Say ("    {0}: {1}" -f $_.IdentityReference, $_.FileSystemRights) }
        Say "Done." 'Green'
    }
}
} catch {
    Say "ERROR: $($_.Exception.Message)" 'Red'
    Say "Nothing after this step was changed. Run -Action uninstall to remove what was done so far." 'Yellow'
    exit 1
}
