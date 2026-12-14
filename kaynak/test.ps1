param([switch]$Online)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /platform:anycpu /out:..\dist\Tests.exe /r:System.Runtime.Serialization.dll Engine.cs Windows.cs Updates.cs Tests.cs
    if ($LASTEXITCODE) { throw "Test build failed" }
    Set-Location ..\dist
    if ($Online) { & .\Tests.exe online } else { & .\Tests.exe }
    if ($LASTEXITCODE) { throw "Tests failed" }
} finally { Pop-Location }
