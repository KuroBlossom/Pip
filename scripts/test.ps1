#Requires -Version 7.2
[CmdletBinding()]
param([switch]$Desktop)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $project = 'src/Pip/Pip.csproj'
    dotnet restore $project --locked-mode --configfile NuGet.Config -r win-x64 -p:PipTests=true
    if ($LASTEXITCODE -ne 0) { throw 'Test restore failed.' }
    dotnet publish $project -c Debug --no-restore -r win-x64 --self-contained false -p:PipTests=true -o artifacts/testing
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    node ./tests/test-feed.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic telemetry checks failed.' }
    node ./tests/test-auto.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Pairing checks failed.' }
    node ./tests/test-usage.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Usage checks failed.' }
    if ($Desktop) { node ./tests/test-community.cjs --desktop }
    else { node ./tests/test-community.cjs }
    if ($LASTEXITCODE -ne 0) { throw 'Community checks failed.' }
    if ($Desktop) {
        New-Item -ItemType Directory -Force -Path artifacts/hud-review | Out-Null
        Set-Location artifacts/testing
        foreach ($arguments in @('--render ../hud-review', '--smoke next-smoke.txt')) {
            $process = Start-Process -FilePath ./Pip.exe -ArgumentList $arguments -WindowStyle Hidden -PassThru
            if (!$process.WaitForExit(60000) -or $process.ExitCode -ne 0) {
                throw "Desktop checks failed for $arguments. See artifacts/testing and artifacts/hud-review."
            }
        }
        Get-Content ../hud-review/dialogue-checks.txt, ../hud-review/field-checks.txt, next-smoke.txt
        if (!(Select-String -Path next-smoke.txt -SimpleMatch 'click-through passed.')) { throw 'UI checks failed.' }
    }
} finally {
    Pop-Location
}
