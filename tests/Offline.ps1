$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & node tools/release.cjs
    if ($LASTEXITCODE) {throw 'Metadata failed'}
    & node .\tests\target.cjs
    if ($LASTEXITCODE) {throw 'JS checks failed'}
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /reference:System.Web.Extensions.dll /out:bin\Offline.exe bin\ReleaseInfo.cs host\Target.cs host\SiteSession.cs host\Protocol.cs tests\Offline.cs
    if ($LASTEXITCODE) {throw 'Test build failed'}
    & .\bin\Offline.exe
    if ($LASTEXITCODE) {throw 'Native checks failed'}
} finally { Pop-Location }
