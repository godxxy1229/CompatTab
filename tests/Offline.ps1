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
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /reference:System.Web.Extensions.dll /out:bin\CommandPumpCheck.exe bin\ReleaseInfo.cs host\Target.cs host\Protocol.cs host\CommandPump.cs tests\CommandPump.cs
    if ($LASTEXITCODE) {throw 'Command pump test build failed'}
    & .\bin\CommandPumpCheck.exe
    if ($LASTEXITCODE) {throw 'Command pump checks failed'}
    & $csc /nologo /noconfig /platform:x86 /codepage:65001 /target:exe /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /main:CompatTab.StartupCheck /out:bin\StartupCheck.exe host\Program.cs host\CommandPump.cs host\Protocol.cs host\Target.cs tests\Startup.cs
    if ($LASTEXITCODE) {throw 'Startup test build failed'}
    & .\bin\StartupCheck.exe
    if ($LASTEXITCODE) {throw 'Startup checks failed'}
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /out:bin\GeometryCheck.exe host\WindowFinder.cs tests\WindowGeometry.cs
    if ($LASTEXITCODE) {throw 'Window geometry test build failed'}
    & .\bin\GeometryCheck.exe
    if ($LASTEXITCODE) {throw 'Window geometry checks failed'}
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /reference:System.Web.Extensions.dll /out:bin\ProfileCopyCheck.exe bin\ReleaseInfo.cs host\Target.cs host\Protocol.cs host\Profiles.cs host\Strings.cs tests\ProfileCopy.cs
    if ($LASTEXITCODE) {throw 'Profile copy test build failed'}
    & .\bin\ProfileCopyCheck.exe
    if ($LASTEXITCODE) {throw 'Profile copy checks failed'}
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /out:bin\LauncherCheck.exe host\Launcher.cs host\AppIcon.cs host\Target.cs host\Strings.cs tests\Launcher.cs
    if ($LASTEXITCODE) {throw 'Launcher test build failed'}
    & .\bin\LauncherCheck.exe
    if ($LASTEXITCODE) {throw 'Launcher checks failed'}
} finally { Pop-Location }
