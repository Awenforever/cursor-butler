$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force -Path (Join-Path $dir 'dist') | Out-Null
$ha = Join-Path (Split-Path -Parent $dir) 'companion\assets'
$trayArgs = @('/nologo','/target:winexe','/optimize+','/codepage:65001',"/win32icon:$dir\cursor.ico","/resource:$dir\assets\cat_logo.png,cat_logo.png",'/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',"/out:$dir\dist\JadeCursorTray.exe")
foreach ($n in @('hint_star_0.png','hint_star_1.png','hint_star_2.png','hint_star_3.png','hint_wand_0.png','hint_wand_1.png','hint_wand_2.png','hint_wand_3.png')) {
  $trayArgs += "/resource:$ha\$n,$n"
}
foreach ($s in @('UiKit.cs','JadeCursorColorPicker.cs','JadeCursorUi.cs','JadeCursorNet.cs','JadeCursorCompanion.cs','JadeCursorCompanionPreview.cs','JadeCursorHintStyleForm.cs','JadeCursorTray.cs')) {
  $trayArgs += "$dir\$s"
}
& $csc @trayArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed (tray): $LASTEXITCODE" }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:"$dir\cursor.ico" /out:"$dir\dist\JadeCursorSetup.exe" "$dir\UiKit.cs" "$dir\JadeCursorSetup.cs"
if ($LASTEXITCODE -ne 0) { throw "csc failed (setup): $LASTEXITCODE" }
$comp = Join-Path (Split-Path -Parent $dir) 'companion\dist\JadeCursorCompanion.exe'
if (Test-Path $comp) { Copy-Item $comp (Join-Path $dir 'dist\JadeCursorCompanion.exe') -Force }
Get-ChildItem (Join-Path $dir 'dist\*.exe') | Select-Object Name, Length
