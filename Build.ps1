param([switch]$Sign,[string]$SignTool)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools\Signing.ps1')
Push-Location $PSScriptRoot
function Invoke-CompatSignature([string]$File) {
    # /sha1 selects the certificate in the Windows store. Both digests use SHA-256.
    & $SignTool sign /sha1 $certificate.Thumbprint /fd sha256 /tr http://timestamp.globalsign.com/tsa/r6advanced1 /td sha256 $File
    if ($LASTEXITCODE) { throw "Signing failed for $File" }
    & $SignTool verify /pa /tw $File
    if ($LASTEXITCODE) { throw "Signature verification failed for $File" }
    Assert-CompatSignature $File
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
        $certificate = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
            Where-Object { (Test-CompatCertificate $_) -and $_.HasPrivateKey } | Select-Object -First 1
        if (!$certificate) { throw 'Approved code-signing certificate not found in CurrentUser\My.' }
        & node tools/release.cjs --production
    } else { & node tools/release.cjs }
    if ($LASTEXITCODE) {throw 'Build metadata check failed'}
    # Explorer reads the Windows icon. The windows themselves load the resource.
    $common=@('/nologo','/platform:x86','/target:winexe','/optimize+','/codepage:65001','/reference:System.Web.Extensions.dll','/win32icon:bin\CompatTab.ico','/resource:bin\CompatTab.ico,CompatTab.ico')
    $sources=@('bin\ReleaseInfo.cs')
    if ($Sign) {
        # Keep Windows publisher metadata consistent with the verified signing certificate.
        $publisher = $certificate.GetNameInfo('SimpleName',$false).Replace('"','""')
        ('[assembly: System.Reflection.AssemblyCompany(@"' + $publisher + '")]') |
            Set-Content -LiteralPath bin\Publisher.cs -Encoding UTF8
        $sources += 'bin\Publisher.cs'
    }
    & $csc @common /out:bin\CompatTab.exe @sources host\*.cs
    if ($LASTEXITCODE) { throw 'Viewer build failed' }
    if ($Sign) {Invoke-CompatSignature bin\CompatTab.exe}
    & $csc @common /out:bin\CompatTab-Setup.exe /resource:bin\CompatTab.exe,CompatTab.exe @sources tools\Setup*.cs
    if ($LASTEXITCODE) { throw 'Setup build failed' }
    if ($Sign) {Invoke-CompatSignature bin\CompatTab-Setup.exe}
    Write-Output 'Built bin\CompatTab.exe and bin\CompatTab-Setup.exe'
} finally { Pop-Location }
