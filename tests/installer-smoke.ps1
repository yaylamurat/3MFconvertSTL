$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$app = $null
$installed = $false
try {
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B82C52A-831C-47AD-BF17-2510884F208A}_is1'
    if (Test-Path -LiteralPath $key) { throw 'Existing installation detected; smoke test skipped to preserve it.' }
    $testDir = Join-Path (Get-Location) ('build\install-smoke-' + [guid]::NewGuid().ToString('N'))
    $setup = (Resolve-Path 'dist\3MFSTL-Setup-1.0.0.exe').Path
    $log = Join-Path (Get-Location) 'build\install-smoke.log'
    $p = Start-Process -FilePath $setup -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOICONS','/TASKS=',('/DIR="'+$testDir+'"'),('/LOG="'+$log+'"')) -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Install failed: $($p.ExitCode)" }
    $installed = $true
    foreach ($file in @('3MFSTL.exe','3MFSTL.exe.config','KULLANIM.md','Ornekler\20mm-kup.3mf','unins000.exe')) {
        if (-not (Test-Path -LiteralPath (Join-Path $testDir $file))) { throw "Missing file: $file" }
    }
    foreach ($notice in @('LICENSE','THIRD-PARTY-NOTICES.txt')) {
        $installedNotice = Get-FileHash -LiteralPath (Join-Path $testDir $notice)
        $sourceNotice = Get-FileHash -LiteralPath $notice
        if ($installedNotice.Hash -ne $sourceNotice.Hash) { throw "Installed notice differs from source: $notice" }
    }
    if ((Get-FileHash -LiteralPath (Join-Path $testDir '3MFSTL.exe')).Hash -ne (Get-FileHash -LiteralPath 'dist\3MFSTL.exe').Hash) { throw 'Installed EXE differs from release.' }
    $app = Start-Process -FilePath (Join-Path $testDir '3MFSTL.exe') -WindowStyle Hidden -PassThru
    if (-not $app.WaitForInputIdle(10000)) { throw 'Application did not become idle.' }
    $app.Refresh()
    if ($app.HasExited) { throw 'Application exited before validation.' }
    Write-Output 'PASS installed application starts and reaches input-idle state.'
} finally {
    if ($app -and -not $app.HasExited) {
        $closed = $app.CloseMainWindow()
        if (-not $closed) { Stop-Process -Id $app.Id }
        if (-not $app.WaitForExit(10000)) { Stop-Process -Id $app.Id }
    }
    if ($installed) {
        $uninstall = Start-Process -FilePath (Join-Path $testDir 'unins000.exe') -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -WindowStyle Hidden -Wait -PassThru
        if ($uninstall.ExitCode -ne 0) { throw "Uninstall failed: $($uninstall.ExitCode)" }
        if ((Test-Path -LiteralPath (Join-Path $testDir '3MFSTL.exe')) -or (Test-Path -LiteralPath $key)) { throw 'Uninstall left application or registry entry behind.' }
        Write-Output 'PASS silent installation, release file identity, silent uninstall and registry cleanup.'
    }
    Pop-Location
}
