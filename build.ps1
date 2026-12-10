param([switch]$SkipInstaller, [switch]$SkipTests, [string]$InnoCompiler)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path dist,build -Force | Out-Null
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework C# derleyicisi bulunamadı.' }
    Add-Type -AssemblyName System.Drawing
    $bitmap = New-Object Drawing.Bitmap 64,64
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([Drawing.Color]::FromArgb(0,107,94))
    $pen = New-Object Drawing.Pen ([Drawing.Color]::White),3
    $outline = [Drawing.Point[]]@([Drawing.Point]::new(32,10),[Drawing.Point]::new(52,21),[Drawing.Point]::new(52,44),[Drawing.Point]::new(32,55),[Drawing.Point]::new(12,44),[Drawing.Point]::new(12,21))
    $graphics.DrawPolygon($pen,$outline)
    $graphics.DrawLine($pen,12,21,32,33); $graphics.DrawLine($pen,52,21,32,33); $graphics.DrawLine($pen,32,33,32,55)
    $icon = [Drawing.Icon]::FromHandle($bitmap.GetHicon())
    $stream = [IO.File]::Create((Join-Path $PSScriptRoot 'build\app.ico'))
    try { $icon.Save($stream) } finally { $stream.Dispose(); $icon.Dispose(); $pen.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
    $references = @('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
    & $compiler /nologo /codepage:65001 /utf8output /target:winexe /platform:anycpu /optimize+ /win32manifest:src\app.manifest /win32icon:build\app.ico /out:dist\3MFSTL.exe @references src\Program.cs src\MainForm.cs src\Converter.cs
    if ($LASTEXITCODE -ne 0) { throw 'Uygulama derlenemedi.' }
    Copy-Item -LiteralPath src\App.config -Destination dist\3MFSTL.exe.config -Force
    Copy-Item -LiteralPath README.md -Destination dist\KULLANIM.md -Force
    Copy-Item -LiteralPath LICENSE,THIRD-PARTY-NOTICES.txt -Destination dist -Force
    if (-not $SkipTests) {
        & $compiler /nologo /codepage:65001 /utf8output /target:exe /platform:anycpu /optimize+ /win32manifest:src\app.manifest /win32icon:build\app.ico /out:build\ConverterTests.exe @references src\Converter.cs src\MainForm.cs tests\ConverterTests.cs
        if ($LASTEXITCODE -ne 0) { throw 'Testler derlenemedi.' }
        & .\build\ConverterTests.exe
        if ($LASTEXITCODE -ne 0) { throw 'Dönüştürme testleri başarısız.' }
    }
    if (-not $SkipInstaller) {
        $candidates = @($InnoCompiler, (Join-Path $PSScriptRoot 'tools\InnoSetup\ISCC.exe'), "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe", "$env:ProgramFiles\Inno Setup 7\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe")
        $iscc = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
        if (-not $iscc) { throw 'Inno Setup bulunamadı. Kurun veya -InnoCompiler ile ISCC.exe yolunu verin.' }
        & $iscc /Qp installer.iss
        if ($LASTEXITCODE -ne 0) { throw 'Inno Setup kurulumu derlenemedi.' }
    }
    Write-Host 'Hazır: dist\3MFSTL.exe'
    if (-not $SkipInstaller) { Write-Host 'Kurulum: dist\3MFSTL-Setup-1.0.0.exe' }
} finally { Pop-Location }
