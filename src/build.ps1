$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force -Path (Join-Path $dir 'dist') | Out-Null
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:"$dir\cursor.ico" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:"$dir\dist\JadeCursorTray.exe" "$dir\UiKit.cs" "$dir\JadeCursorColorPicker.cs" "$dir\JadeCursorUi.cs" "$dir\JadeCursorNet.cs" "$dir\JadeCursorCompanion.cs" "$dir\JadeCursorTray.cs"
if ($LASTEXITCODE -ne 0) { throw "csc failed (tray): $LASTEXITCODE" }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:"$dir\cursor.ico" /out:"$dir\dist\JadeCursorSetup.exe" "$dir\UiKit.cs" "$dir\JadeCursorSetup.cs"
if ($LASTEXITCODE -ne 0) { throw "csc failed (setup): $LASTEXITCODE" }
$comp = Join-Path (Split-Path -Parent $dir) 'companion\dist\JadeCursorCompanion.exe'
if (Test-Path $comp) { Copy-Item $comp (Join-Path $dir 'dist\JadeCursorCompanion.exe') -Force }
Get-ChildItem (Join-Path $dir 'dist\*.exe') | Select-Object Name, Length
