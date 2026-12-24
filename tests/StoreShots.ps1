# Create the localized store screenshots in dist\CompatTab-Screens-<version>.
# Nothing is installed, registered or shown on the desktop. See the notes at the top of store.cjs.
param([string]$Chrome=$env:COMPATTAB_TEST_CHROME,[string]$Playwright=$env:COMPATTAB_PLAYWRIGHT)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$work=Join-Path $root "bin\store-shots-$PID"
$saved=$env:COMPATTAB_TEST_CHROME,$env:COMPATTAB_PLAYWRIGHT
$created=$false
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $created=$true
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /reference:System.Web.Extensions.dll "/out:$work\StoreCapture.exe" "$PSScriptRoot\StoreCapture.cs"
    if ($LASTEXITCODE) {throw 'Capture tool build failed'}
    $env:COMPATTAB_TEST_CHROME=$Chrome
    $env:COMPATTAB_PLAYWRIGHT=$Playwright
    & node "$PSScriptRoot\store.cjs" $work
    if ($LASTEXITCODE) {throw 'Store screenshots failed'}
} finally {
    $env:COMPATTAB_TEST_CHROME,$env:COMPATTAB_PLAYWRIGHT=$saved
    if ($created) {
        $capture=Join-Path $work 'StoreCapture.exe'
        if (Test-Path -LiteralPath $capture) {Remove-Item -LiteralPath $capture}
        if (!(Get-ChildItem -LiteralPath $work -Force)) {Remove-Item -LiteralPath $work}
    }
}
