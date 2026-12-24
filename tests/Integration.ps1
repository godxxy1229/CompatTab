param([string]$Root = (Join-Path $PSScriptRoot '..'),[switch]$Signed)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
. (Join-Path $Root 'tools\Signing.ps1')
$setup = Join-Path $Root 'bin\CompatTab-Setup.exe'
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\CompatTab'
$viewer = Join-Path $folder 'CompatTab.exe'
$manifest = Join-Path $folder 'org.compattab.viewer.json'
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\org.compattab.viewer'
$apps = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CompatTab'
$feature = 'HKCU:\Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION'
$profiles = foreach ($pair in @(7,7000),@(8,8888),@(9,9999),@(10,10001),@(11,11001)) {
    $name = "org.compattab.viewer.ie$($pair[0])"
    [pscustomobject]@{
        Name = $name; Mode = $pair[1]; File = "CompatTabIE$($pair[0]).exe"
        Viewer = Join-Path $folder "CompatTabIE$($pair[0]).exe"
        Manifest = Join-Path $folder "$name.json"
        Key = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$name"
    }
}
function Get-CompatMode([string]$File = 'CompatTab.exe') { (Get-ItemProperty -LiteralPath $feature -ErrorAction SilentlyContinue).$File }
function Test-CompatProfiles {
    $expected = (Get-FileHash -LiteralPath (Join-Path $Root 'bin\CompatTab.exe')).Hash
    foreach ($item in $profiles) {
        if ((Get-CompatMode $item.File) -ne $item.Mode) { throw "Wrong IE mode for $($item.File)" }
        if ((Get-Item -LiteralPath $item.Key).GetValue('') -ne $item.Manifest) { throw "Registration failed for $($item.Name)" }
        $json = Get-Content -LiteralPath $item.Manifest -Raw -Encoding utf8 | ConvertFrom-Json
        if ($json.name -ne $item.Name -or $json.path -ne $item.Viewer -or $json.allowed_origins.Count -ne 1 -or
            $json.allowed_origins[0] -ne "chrome-extension://$id/") { throw "Invalid manifest for $($item.Name)" }
        if ((Get-FileHash -LiteralPath $item.Viewer).Hash -ne $expected) { throw "Payload hash mismatch for $($item.File)" }
    }
}
function Invoke-CompatSetup([string]$Option) {
    $run = Start-Process -FilePath $setup -ArgumentList $Option -Wait -PassThru -WindowStyle Hidden
    if ($run.ExitCode -ne 0) { throw "Setup $Option exited $($run.ExitCode)" }
}
function Test-CompatClean {
    $found = @($profiles | Where-Object { (Test-Path -LiteralPath $_.Key) -or $null -ne (Get-CompatMode $_.File) })
    if ($found.Count -or (Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $apps) -or $null -ne (Get-CompatMode)) {
        throw 'Requires a clean test account without a CompatTab installation.'
    }
}
Test-CompatClean
$test = Join-Path $PSScriptRoot 'chrome.cjs'
& node $test $Root --unregistered
if ($LASTEXITCODE) { throw 'Missing-host test failed' }
$id = & node -p "require('./tools/release.cjs').id"
if ($LASTEXITCODE -or $id -notmatch '^[a-p]{32}$') {throw 'Check project root'}
Test-CompatClean
$installed=$false
try {
    Invoke-CompatSetup --install-auto
    $installed=$true
    if ($null -ne (Get-CompatMode)) {throw 'Unexpected IE emulation value'}
    Test-CompatProfiles
    Invoke-CompatSetup --install
    Invoke-CompatSetup --install
    if ((Get-CompatMode) -ne 11001 -or (Get-Item -LiteralPath $key).GetValue('') -ne $manifest) { throw 'Registration failed' }
    $native = Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json
    if ($native.path -ne $viewer -or $native.allowed_origins.Count -ne 1 -or $native.allowed_origins[0] -ne "chrome-extension://$id/") { throw 'Invalid host manifest' }
    if ((Get-FileHash -LiteralPath $viewer).Hash -ne (Get-FileHash -LiteralPath (Join-Path $Root 'bin\CompatTab.exe')).Hash) {throw 'Payload hash mismatch'}
    Test-CompatProfiles
    if ($Signed) {
        foreach ($file in @($viewer,$setup,(Join-Path $folder 'CompatTab-Setup.exe')) + $profiles.Viewer) {
            Assert-CompatSignature $file
        }
        Write-Output 'PASS installed app and setup signatures and timestamps'
    }
    foreach ($file in @($viewer) + $profiles.Viewer) {
        $wrong=Start-Process -FilePath $file -ArgumentList 'chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/' -Wait -PassThru -WindowStyle Hidden
        if ($wrong.ExitCode -ne 2) {throw "Unexpected origin accepted by $file"}
    }
    Write-Output 'PASS install, re-install, manifests, IE modes, origin checks and extracted payloads'
    & node $test $Root
    if ($LASTEXITCODE) { throw 'Browser integration failed' }
    & node $test $Root --move
    if ($LASTEXITCODE) { throw 'Moving the confirmation tab failed' }
} finally {
    if ($installed) { Invoke-CompatSetup --uninstall }
    Test-CompatClean
    Write-Output 'PASS temporary registration removed'
}
