param(
    [string]$ExePath = 'I:\vera\Oreo\target\debug\vera20k.exe',
    [string]$Tag = 'mars-ui',
    [int]$Frames = 130,
    [int]$TimeoutSeconds = 180,
    [string]$SelIds = '166,16c,16d,167',
    [int]$SelectFrame = 20,
    [int]$ClearFrame = 100,
    [string]$ConfigIni = '',
    [string]$CaptureFrames = '',
    [int]$GestureProbeStartFrame = -1,
    [int]$HoldMsForProbe = 0,
    [string]$AppendMapIni = '',
    [ValidateSet('native','coreclr')][string]$Backend = 'native',
    [string]$BridgeDll = '',
    [switch]$GestureLongOnly,
    [int]$GestureOriginX = 200,
    [int]$GestureOriginY = 180,
    [string]$AssetDir = ''
)
# Muted hidden real-client probe for Mars. It loads the unmodified NativeAOT Mars
# pack plus the existing SelectionHighlight probe driver (only calls generic
# LocalSelection Replace/Clear on the listed retail fixture ids), deploys Mars'
# own generated UI assets into an isolated mod folder and captures swapchain PPM.
$ErrorActionPreference = 'Stop'
$root = 'I:\vera'
$mars = 'I:\Oreo.Extensions.Mars'
$out = Join-Path $mars 'artifacts\probes'
$template = Join-Path $root 'artifacts\d21-harness-prep\evidence\t1-grantdemo-20261222-220209\work\run'
$marsPack = Join-Path $mars 'Pack.Mars.NativeAot\bin\Release\net10.0\win-x64\publish\OreoPack.Mars.dll'
$driverPack = Join-Path $root 'artifacts\round86\mars\feature-selection-highlight\driver\bin\Release\net10.0\win-x64\publish\OreoPack.SelectionHighlightDriver.dll'
New-Item -ItemType Directory -Force -Path $out | Out-Null
if (Get-Process -Name vera20k -ErrorAction SilentlyContinue) { throw 'vera20k already running' }
$run = Join-Path $out ('run-' + $Tag + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $run | Out-Null
foreach ($item in @('spawnmap.map', 'VERA.INI', 'config.toml', 'spawn.ini')) {
    Copy-Item -LiteralPath (Join-Path $template $item) -Destination (Join-Path $run $item) -Force
}
$modName = 'MarsUI'
$modDir = Join-Path $run ('Mods\' + $modName)
New-Item -ItemType Directory -Force -Path $modDir | Out-Null
$assetSource = if ([string]::IsNullOrEmpty($AssetDir)) { Join-Path $mars 'assets\ui' } else { $AssetDir }
Copy-Item -Path (Join-Path $assetSource '*') -Destination $modDir -Force
if (-not [string]::IsNullOrEmpty($ConfigIni)) {
    Add-Content -LiteralPath (Join-Path $run 'spawnmap.map') -Value ("`n" + $ConfigIni.Trim() + "`n") -Encoding ascii
    Set-Content -LiteralPath (Join-Path $run 'probe-config.ini') -Value $ConfigIni -Encoding utf8
}
if (-not [string]::IsNullOrEmpty($AppendMapIni)) {
    Add-Content -LiteralPath (Join-Path $run 'spawnmap.map') -Value ("`n" + $AppendMapIni.Trim() + "`n") -Encoding ascii
}
New-Item -ItemType Directory -Force -Path (Join-Path $run 'logs') | Out-Null
$captureDir = Join-Path $run 'capture'
if (-not [string]::IsNullOrEmpty($CaptureFrames)) { New-Item -ItemType Directory -Force -Path $captureDir | Out-Null }
$names = @('OREO_NATIVE_EXTENSIONS','OREO_NATIVE_EXTENSIONS_MANIFEST','OREO_NATIVE_EXTENSIONS_MODS_DIR','OREO_EXT_BACKEND','OREO_CORECLR_PACK','OREO_CORECLR_RUNTIMECONFIG','OREO_HOSTFXR','OREO_D21_BYPASS','OREO_UI_GRANT_RAPID','VERA20K_SEL_HL_DRIVER_IDS','VERA20K_SEL_HL_DRIVER_SELECT_FRAME','VERA20K_SEL_HL_DRIVER_CLEAR_FRAME','VERA20K_UI_CAPTURE_DIR','VERA20K_UI_CAPTURE_FRAMES','VERA20K_SPAWN_HIDDEN_WINDOW','VERA20K_SPAWN_LEAVE_AT_FRAME','VERA20K_GESTURE_PROBE_START_FRAME','VERA20K_GESTURE_PROBE_ORIGIN_X','VERA20K_GESTURE_PROBE_ORIGIN_Y')
foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $null, 'Process') }
$coreClrPack = Join-Path $mars 'Pack.Mars.CoreClr\bin\Release\net10.0\OreoPack.Mars.CoreClr.dll'
$runtimeConfig = Join-Path $mars 'Pack.Mars.CoreClr\bin\Release\net10.0\OreoPack.Mars.CoreClr.runtimeconfig.json'
$bridge = if ($BridgeDll) { $BridgeDll } else { Join-Path $root 'ext-coreclr-bridge\target\release\oreo_coreclr_bridge.dll' }
if ($Backend -eq 'coreclr') {
    $packs = $coreClrPack
    [Environment]::SetEnvironmentVariable('OREO_NATIVE_EXTENSIONS', $bridge, 'Process')
    [Environment]::SetEnvironmentVariable('OREO_CORECLR_PACK', $coreClrPack, 'Process')
    [Environment]::SetEnvironmentVariable('OREO_CORECLR_RUNTIMECONFIG', $runtimeConfig, 'Process')
    [Environment]::SetEnvironmentVariable('OREO_EXT_BACKEND', 'coreclr', 'Process')
} else {
    $packs = "$marsPack;$driverPack"
    [Environment]::SetEnvironmentVariable('OREO_NATIVE_EXTENSIONS', $packs, 'Process')
}
[Environment]::SetEnvironmentVariable('VERA20K_SPAWN_HIDDEN_WINDOW', '1', 'Process')
[Environment]::SetEnvironmentVariable('VERA20K_SPAWN_LEAVE_AT_FRAME', "$Frames", 'Process')
[Environment]::SetEnvironmentVariable('VERA20K_SEL_HL_DRIVER_IDS', $SelIds, 'Process')
[Environment]::SetEnvironmentVariable('VERA20K_SEL_HL_DRIVER_SELECT_FRAME', "$SelectFrame", 'Process')
[Environment]::SetEnvironmentVariable('VERA20K_SEL_HL_DRIVER_CLEAR_FRAME', "$ClearFrame", 'Process')
if ($GestureProbeStartFrame -ge 0) {
    [Environment]::SetEnvironmentVariable('VERA20K_GESTURE_PROBE_START_FRAME', "$GestureProbeStartFrame", 'Process')
}
if ($GestureProbeStartFrame -ge 0 -and ($GestureOriginX -ne 200 -or $GestureOriginY -ne 180)) {
    [Environment]::SetEnvironmentVariable('VERA20K_GESTURE_PROBE_ORIGIN_X', "$GestureOriginX", 'Process')
    [Environment]::SetEnvironmentVariable('VERA20K_GESTURE_PROBE_ORIGIN_Y', "$GestureOriginY", 'Process')
}
if ($GestureLongOnly) {
    $names += 'VERA20K_GESTURE_PROBE_LONG_ONLY'
    [Environment]::SetEnvironmentVariable('VERA20K_GESTURE_PROBE_LONG_ONLY', '1', 'Process')
}
if ($HoldMsForProbe -gt 0 -and -not [string]::IsNullOrEmpty($ConfigIni)) {
    # Append a probe-only override (physical INI) for the long-press threshold.
    Add-Content -LiteralPath (Join-Path $run 'spawnmap.map') -Value "`n[Oreo.Extensions.Mars.UI.BatchBoarding]`nLongPressMilliseconds=$HoldMsForProbe`n" -Encoding ascii
}
if (-not [string]::IsNullOrEmpty($CaptureFrames)) {
    [Environment]::SetEnvironmentVariable('VERA20K_UI_CAPTURE_DIR', $captureDir, 'Process')
    [Environment]::SetEnvironmentVariable('VERA20K_UI_CAPTURE_FRAMES', $CaptureFrames, 'Process')
}
try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $ExePath
    $psi.Arguments = "-SPAWN -NOAUDIO --mod $modName"
    $psi.WorkingDirectory = $run
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    $stdout = $p.StandardOutput.ReadToEndAsync()
    $stderr = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($TimeoutSeconds * 1000)) { try { $p.Kill() } catch { }; throw "probe timeout pid=$($p.Id)" }
    $p.WaitForExit()
    $log = Join-Path $run 'logs\ra2.log'
    $raw = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
    $patterns = '\[MARS-UI-BAR\]|\[MARS-BOARD\]|\[SEL-HL\]|oreo_ext_ui|oreo_ui_capture|loaded oreo-pack|native extensions|panicked at|oreo_ext\].*(ERROR|WARN)'
    $markers = @($raw -split "`r?`n" | Where-Object { $_ -match $patterns } | ForEach-Object { $_.Trim() })
    $markers | Set-Content -LiteralPath (Join-Path $out ($Tag + '-markers.log')) -Encoding utf8
    if (Test-Path -LiteralPath $log) { Copy-Item -LiteralPath $log -Destination (Join-Path $out ($Tag + '-ra2.log')) -Force }
    Set-Content -LiteralPath (Join-Path $out ($Tag + '-console.txt')) -Value (($stdout.Result) + "`n---STDERR---`n" + ($stderr.Result)) -Encoding utf8
    $ppms = @(Get-ChildItem -LiteralPath $captureDir -Filter '*.ppm' -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { $_.Name })
    $result = [ordered]@{
        tag = $Tag; exe = $ExePath; exeSha256 = (Get-FileHash -LiteralPath $ExePath -Algorithm SHA256).Hash.ToLowerInvariant()
        backend = $Backend
        pack = if ($Backend -eq 'coreclr') { $coreClrPack } else { $marsPack }
        packSha256 = (Get-FileHash -LiteralPath $(if ($Backend -eq 'coreclr') { $coreClrPack } else { $marsPack }) -Algorithm SHA256).Hash.ToLowerInvariant()
        packBytes = (Get-Item -LiteralPath $(if ($Backend -eq 'coreclr') { $coreClrPack } else { $marsPack })).Length
        runDir = $run; exitCode = $p.ExitCode; frames = $Frames; selIds = $SelIds; selectFrame = $SelectFrame; clearFrame = $ClearFrame
        captureFrames = $CaptureFrames; ppmFiles = $ppms; markers = $markers; assetDir = $assetSource
        shutdownClean = ($raw -match 'VERA20k shut down cleanly'); extUnloaded = ($raw -match 'native extensions shutdown:')
    }
    $result | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $out ($Tag + '-result.json')) -Encoding utf8
    Write-Output ("OK tag={0} exit={1} markers={2} ppms={3} runDir={4}" -f $Tag, $p.ExitCode, $markers.Count, $ppms.Count, $run)
} finally {
    foreach ($name in $names) { Remove-Item ("Env:\" + $name) -ErrorAction SilentlyContinue }
}
