param([switch]$Sign,[string]$SignTool)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
function Invoke-CompatSignature([string]$File) {
    & $SignTool sign /n I-Movement /fd sha256 /tr http://timestamp.globalsign.com/tsa/r6advanced1 /td sha256 $File
    if ($LASTEXITCODE) { throw "Signing failed for $File" }
    & $SignTool verify /pa /tw $File
    if ($LASTEXITCODE) { throw "Signature verification failed for $File" }
    $sig=Get-AuthenticodeSignature -LiteralPath $File
    if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or
        $sig.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'I-Movement Co., Ltd.') {
        throw "Check the signature, timestamp and publisher on $File"
    }
}
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $csc)) { throw 'Install .NET Framework 4.8 with the x86 compiler.' }
    if ($Sign) {
        if (!$SignTool) {
            $sdk = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
            $SignTool = Get-ChildItem "$sdk\10.*\x64\signtool.exe" | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
        }
        if (!$SignTool -or !(Test-Path -LiteralPath $SignTool)) {throw 'Windows SDK SignTool required'}
        & node tools/release.cjs --production
    } else { & node tools/release.cjs }
    if ($LASTEXITCODE) {throw 'Build metadata check failed'}
    $common=@('/nologo','/platform:x86','/target:winexe','/optimize+','/codepage:65001','/reference:System.Web.Extensions.dll','/win32icon:bin\CompatTab.ico')
    & $csc @common /out:bin\CompatTab.exe bin\ReleaseInfo.cs host\*.cs
    if ($LASTEXITCODE) { throw 'Viewer build failed' }
    if ($Sign) {Invoke-CompatSignature bin\CompatTab.exe}
    & $csc @common /out:bin\CompatTab-Setup.exe /resource:bin\CompatTab.exe,CompatTab.exe bin\ReleaseInfo.cs tools\Setup*.cs
    if ($LASTEXITCODE) { throw 'Setup build failed' }
    if ($Sign) {Invoke-CompatSignature bin\CompatTab-Setup.exe}
    Write-Output 'Built bin\CompatTab.exe and bin\CompatTab-Setup.exe'
} finally { Pop-Location }
