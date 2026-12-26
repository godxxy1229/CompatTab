param([switch]$Shots,[string]$Output='bin\setup-tests')
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & node tools/release.cjs
    if ($LASTEXITCODE) {throw 'Invalid release configuration'}
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    # Runs at the same time need separate folders.
    $check=[IO.Path]::Combine($PWD.Path,$Output)
    New-Item -Path $check -ItemType Directory -Force | Out-Null
    & $csc /nologo /platform:x86 /target:winexe "/out:$check\CompatTab.exe" tests\DummyApp.cs bin\ReleaseInfo.cs
    if ($LASTEXITCODE) {throw 'Test payload build failed'}
    & $csc /nologo /platform:x86 /target:exe /codepage:65001 /main:CompatTab.InstallerCheck /reference:System.Web.Extensions.dll /win32icon:bin\CompatTab.ico "/resource:$check\CompatTab.exe,CompatTab.exe" "/out:$check\InstallerCheck.exe" tools\Setup*.cs bin\ReleaseInfo.cs tests\InstallerCheck.cs tests\SetupUi.cs
    if ($LASTEXITCODE) {throw 'Test setup build failed'}
    & "$check\InstallerCheck.exe"
    if ($LASTEXITCODE) {throw 'Installer checks failed'}
    if ($Shots) {
        & "$check\InstallerCheck.exe" --shots
        if ($LASTEXITCODE) {throw 'Setup screenshots failed'}
    }
} finally {Pop-Location}
