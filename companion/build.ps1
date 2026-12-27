$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $dir
try { cargo build --release } finally { Pop-Location }
if ($LASTEXITCODE -ne 0) { throw "cargo build failed: $LASTEXITCODE" }
$out = Join-Path $dir 'dist'
New-Item -ItemType Directory -Force -Path $out | Out-Null
Copy-Item (Join-Path $dir 'target\release\JadeCursorCompanion.exe') (Join-Path $out 'JadeCursorCompanion.exe') -Force
Copy-Item (Join-Path (Split-Path -Parent $dir) 'paw-companion\bin\JadeCursorPaw.exe') (Join-Path $out 'JadeCursorPaw.exe') -Force
Get-ChildItem $out | Select-Object Name, Length
