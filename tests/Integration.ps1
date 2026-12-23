param([string]$Root = (Join-Path $PSScriptRoot '..'),[switch]$Signed)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$setup = Join-Path $Root 'bin\CompatTab-Setup.exe'
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\CompatTab'
$viewer = Join-Path $folder 'CompatTab.exe'
$manifest = Join-Path $folder 'org.compattab.viewer.json'
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\org.compattab.viewer'
$apps = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CompatTab'
$feature = 'HKCU:\Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION'
function Get-CompatMode { (Get-ItemProperty -LiteralPath $feature -ErrorAction SilentlyContinue).'CompatTab.exe' }
function Invoke-CompatSetup([string]$Option) {
    $run = Start-Process -FilePath $setup -ArgumentList $Option -Wait -PassThru -WindowStyle Hidden
    if ($run.ExitCode -ne 0) { throw "Setup $Option exited $($run.ExitCode)" }
}
function Test-CompatClean {
    if ((Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $apps) -or $null -ne (Get-CompatMode)) {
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
    Invoke-CompatSetup --install
    Invoke-CompatSetup --install
    if ((Get-CompatMode) -ne 11001 -or (Get-Item -LiteralPath $key).GetValue('') -ne $manifest) { throw 'Registration failed' }
    $native = Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json
    if ($native.path -ne $viewer -or $native.allowed_origins.Count -ne 1 -or $native.allowed_origins[0] -ne "chrome-extension://$id/") { throw 'Invalid host manifest' }
    if ((Get-FileHash -LiteralPath $viewer).Hash -ne (Get-FileHash -LiteralPath (Join-Path $Root 'bin\CompatTab.exe')).Hash) {throw 'Payload hash mismatch'}
    if ($Signed) {
        foreach ($file in $viewer,$setup,(Join-Path $folder 'CompatTab-Setup.exe')) {
            $sig=Get-AuthenticodeSignature -LiteralPath $file
            if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or $sig.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'I-Movement Co., Ltd.') { throw 'Invalid signature' }
        }
        Write-Output 'PASS installed app and setup signatures and timestamps'
    }
    $wrong=Start-Process -FilePath $viewer -ArgumentList 'chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/' -Wait -PassThru -WindowStyle Hidden
    if ($wrong.ExitCode -ne 2) {throw 'Unexpected origin accepted'}
    Write-Output 'PASS install, re-install, manifest, origin check and extracted payload'
    & node $test $Root
    if ($LASTEXITCODE) { throw 'Browser integration failed' }
} finally {
    if ($installed) { Invoke-CompatSetup --uninstall }
    Test-CompatClean
    Write-Output 'PASS temporary registration removed'
}
