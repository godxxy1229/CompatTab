$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & node tools/release.cjs
    if ($LASTEXITCODE) {throw 'Invalid metadata'}
    $work=New-Item -ItemType Directory -Path (Join-Path $PWD ('bin\modes-'+[Guid]::NewGuid().ToString('N')))
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /main:CompatTab.ModeCheck /reference:System.Web.Extensions.dll "/out:$($work.FullName)\CompatTab.exe" bin\ReleaseInfo.cs host\*.cs tests\Modes.cs
    if ($LASTEXITCODE) {throw 'Profile test build failed'}
    & node tests/modes.cjs $work.FullName
    if ($LASTEXITCODE) {throw 'Profile tests failed'}
} finally {Pop-Location}
