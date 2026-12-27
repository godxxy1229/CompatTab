param([switch]$Fullscreen,[switch]$Stress)
$ErrorActionPreference='Stop'
if ($Stress -and !$Fullscreen) { throw 'Use -Fullscreen -Stress on an isolated Windows test desktop.' }
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & node tools/release.cjs
    if ($LASTEXITCODE) {throw 'Metadata failed'}
    New-Item -ItemType Directory -Force -Path bin\engine-test | Out-Null
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /main:CompatTab.EngineCheck /reference:System.Web.Extensions.dll /out:bin\engine-test\CompatTab.exe bin\ReleaseInfo.cs host\*.cs tests\Engine.cs tests\WindowStack.cs
    if ($LASTEXITCODE) {throw 'Engine test build failed'}
    if ($Stress) { & node tests\engine.cjs --fullscreen --stress }
    elseif ($Fullscreen) { & node tests\engine.cjs --fullscreen }
    else { & node tests\engine.cjs }
    if ($LASTEXITCODE) {throw 'Engine test failed'}
} finally {Pop-Location}
