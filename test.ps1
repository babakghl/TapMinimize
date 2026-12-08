$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force .test | Out-Null
    & $compiler /nologo /target:exe /main:Tests /out:.test\Tests.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll src\TapMinimize.cs tests\Tests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & .\.test\Tests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
} finally { Pop-Location }
