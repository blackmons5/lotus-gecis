$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /out:IconBuild.exe Icon.cs
    if ($LASTEXITCODE) { throw "Icon build failed" }
    & .\IconBuild.exe
    if ($LASTEXITCODE) { throw "Icon generation failed" }
    $null = New-Item -ItemType Directory -Path ..\dist -Force
    & $compiler /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:Lotus.ico /out:..\dist\LotusGecis.exe /r:System.Runtime.Serialization.dll Windows.cs Engine.cs Panel.cs Updates.cs Version.cs
    if ($LASTEXITCODE) { throw "Build failed" }
} finally { Pop-Location }
