param([string]$OutputPath = 'TapMinimize.exe')
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows .NET Framework 4.x compiler was not found.' }
Push-Location $PSScriptRoot
try {
    & $compiler /nologo /target:winexe /optimize+ "/out:$OutputPath" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll src\TapMinimize.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Write-Host "Built $OutputPath"
} finally { Pop-Location }
