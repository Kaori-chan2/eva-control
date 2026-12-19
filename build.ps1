<#
  Builds EVA Control from source on Windows.

    .\build.ps1                  everything: sound module + tests + app + portable ZIP + setup EXE
    .\build.ps1 -SkipInstaller   without the setup EXE (no Inno Setup needed)
    .\build.ps1 -SkipTests       without running the sound module's offline tests

  Needs (all free):
    - .NET 8 SDK                                   https://dotnet.microsoft.com/download/dotnet/8.0
    - Visual Studio 2022 Build Tools with "Desktop development with C++" and a Windows 10/11 SDK
    - Inno Setup 6 (only for the setup EXE)        https://jrsoftware.org/isinfo.php

  Output: dist\EVAControl-<version>-Setup.exe, dist\EVAControl-<version>-Portable-win-x64.zip, dist\SHA256SUMS.txt
  Nothing is installed or changed on this PC by building.
#>
param(
    [string]$Version = '1.0.0',
    [switch]$SkipInstaller,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$Root  = $PSScriptRoot
$Build = Join-Path $Root 'build'
$Dist  = Join-Path $Root 'dist'

function Step($t) { Write-Host "`n== $t" -ForegroundColor Cyan }
function Fail($t) { Write-Host "ERROR: $t" -ForegroundColor Red; exit 1 }

Remove-Item $Build, $Dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $Build, $Dist | Out-Null

# ---------------------------------------------------------------- sound module
Step 'Sound module (EvaApo.dll)'
# RNNoise is used exactly as published (engine\third_party\rnnoise). Microsoft's C compiler has no
# variable-length arrays, so a build copy gets fixed sizes, each well above what RNNoise ever uses
# (its constants: PITCH_FRAME_SIZE 960, PITCH_MAX_PERIOD 768, PITCH_BUF_SIZE 1728).
$rn = Join-Path $Build 'rnnoise'
Copy-Item (Join-Path $Root 'engine\third_party\rnnoise') $rn -Recurse
$fixes = @{
    'pitch.c'    = @(@('opus_val16 x_lp4[len>>2];', 'opus_val16 x_lp4[512];      /* [240] */'),
                     @('opus_val16 y_lp4[lag>>2];', 'opus_val16 y_lp4[1024];     /* [387] */'),
                     @('opus_val32 xcorr[max_pitch>>1];', 'opus_val32 xcorr[1024];     /* [294] */'),
                     @('opus_val32 yy_lookup[maxperiod+1];', 'opus_val32 yy_lookup[1024]; /* [385] */'))
    'celt_lpc.c' = @(,@('opus_val16 xx[n];', 'opus_val16 xx[2048];        /* [864] */'))
}
foreach ($file in $fixes.Keys) {
    $p = Join-Path $rn "src\$file"
    $text = [IO.File]::ReadAllText($p)
    foreach ($f in $fixes[$file]) {
        $n = ([regex]::Matches($text, [regex]::Escape($f[0]))).Count
        if ($n -ne 1) { Fail "RNNoise patch: '$($f[0])' found $n times in $file" }
        $text = $text.Replace($f[0], $f[1])
    }
    [IO.File]::WriteAllText($p, $text)
}
$engineOut = Join-Path $Build 'engine'
& cmd.exe /c "`"$Root\engine\build.cmd`" `"$engineOut`" `"$rn`""
if ($LASTEXITCODE -ne 0) { Fail 'sound module build failed' }

if (-not $SkipTests) {
    Step 'Sound module offline tests (no audio device is touched)'
    & (Join-Path $engineOut 'EvaApoTest.exe') (Join-Path $engineOut 'EvaApo.dll')
    if ($LASTEXITCODE -ne 0) { Fail 'sound module tests failed' }
}

# ---------------------------------------------------------------- app
Step 'App (EVAControl.exe, self-contained: users need no .NET install)'
$appOut = Join-Path $Build 'app'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& dotnet publish (Join-Path $Root 'app\EVAControl.csproj') -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:SelfContained=true -p:DebugType=none -o $appOut --nologo
if ($LASTEXITCODE -ne 0) { Fail 'app build failed' }
Remove-Item (Join-Path $appOut '*.xml') -ErrorAction SilentlyContinue        # API docs of the WebView2 package
$eng = New-Item -ItemType Directory -Force -Path (Join-Path $appOut 'engine')
Copy-Item (Join-Path $engineOut 'EvaApo.dll') $eng
Copy-Item (Join-Path $Root 'installer\eva-engine-setup.ps1') $eng
Copy-Item (Join-Path $Root 'LICENSE'), (Join-Path $Root 'THIRD-PARTY-NOTICES.md') $appOut

# ---------------------------------------------------------------- portable ZIP
Step 'Portable ZIP'
$readme = @"
EVA Control $Version - portable

1. Unzip this folder anywhere (for example Documents\EVA Control) and run EVAControl.exe.
2. The equalizer, microphone settings and noise suppression need the sound module:
   open Settings in the program and press "Install" next to "Sound module" (Windows asks for
   administrator permission once).
3. To remove the sound module later, run this in an administrator PowerShell window, in this folder:
     powershell -ExecutionPolicy Bypass -File engine\eva-engine-setup.ps1 -Action uninstall
   It restores Windows' audio settings exactly as they were.

Your settings are stored in %APPDATA%\EVAControl.
Unofficial software, not affiliated with Wraith. MIT license.
"@
Set-Content -Path (Join-Path $appOut 'README-portable.txt') -Value $readme -Encoding utf8
$zip = Join-Path $Dist "EVAControl-$Version-Portable-win-x64.zip"
# Standard ZIP with "/" in paths (Windows PowerShell's own zip tools write "\", which other unzip tools mangle).
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$fs = [IO.File]::Open($zip, [IO.FileMode]::Create)
$za = New-Object IO.Compression.ZipArchive($fs, [IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem $appOut -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($appOut.Length).TrimStart('\').Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $_.FullName, $rel, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $za.Dispose(); $fs.Dispose() }
Remove-Item (Join-Path $appOut 'README-portable.txt')

# ---------------------------------------------------------------- setup EXE
if (-not $SkipInstaller) {
    Step 'Setup EXE (Inno Setup)'
    $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
            Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { Fail 'Inno Setup 6 not found (install it, or use -SkipInstaller)' }
    & $iscc "/DAppVersion=$Version" "/DSourceDir=$appOut" "/O$Dist" (Join-Path $Root 'installer\EVAControl.iss')
    if ($LASTEXITCODE -ne 0) { Fail 'setup build failed' }
}

# ---------------------------------------------------------------- checksums
Step 'Checksums'
$sums = Get-ChildItem $Dist -File | Where-Object Name -ne 'SHA256SUMS.txt' | ForEach-Object { "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name }
Set-Content -Path (Join-Path $Dist 'SHA256SUMS.txt') -Value $sums -Encoding ascii
Get-ChildItem $Dist | ForEach-Object { "{0,-48} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
Write-Host "`nDone." -ForegroundColor Green
