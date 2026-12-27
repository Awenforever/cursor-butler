param(
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path -LiteralPath $compiler)) { throw '64-bit .NET Framework compiler required' }
    $out = 'bin'
    New-Item -ItemType Directory -Path $out -Force | Out-Null
    $sources = @('src\*.cs')
    $resources = Get-ChildItem -Path .\sounds\*.wav -File | Sort-Object Name | ForEach-Object {
        "/resource:$($_.FullName),$($_.Name)"
    }
    $hintAssets = Join-Path (Split-Path -Parent $PSScriptRoot) 'companion\assets'
    foreach ($n in @('hint_star_0.png','hint_star_1.png','hint_star_2.png','hint_star_3.png','hint_wand_0.png','hint_wand_1.png','hint_wand_2.png','hint_wand_3.png')) { $resources += "/resource:$hintAssets\$n,$n" }
    & $compiler /nologo /unsafe /codepage:65001 /optimize+ /platform:x64 /target:winexe /win32icon:src\cat.ico "/out:$out\JadeCursorPaw.exe" @resources @sources
    if ($LASTEXITCODE) { throw 'Build failed. Close any running copy in bin before rebuilding.' }
    if ($Test) {
        $check = Start-Process -FilePath "$out\JadeCursorPaw.exe" -ArgumentList '--test' -WindowStyle Hidden -PassThru
        if (!$check.WaitForExit(60000)) { $check.Kill(); throw 'Test timed out' }
        if ($check.ExitCode -ne 0) { throw "Animation or audio test failed ($($check.ExitCode))" }
        Write-Output 'PASS: 800 frames / 12 coats / 16 actions / 3 timed paw hits / 11 cues'
        Write-Output 'PASS: live motion at 30, 60 and 120 Hz / short and long chases, turns, wake-up, busy cursor, 12 Studio actions, triple swat, gesture switching, pet, 17-click burst, roll and paw placement'
    }
    Get-FileHash "$out\PawCursor.exe"
} finally {
    Pop-Location
}
