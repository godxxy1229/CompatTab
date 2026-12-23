# SHA-256 of the approved public code-signing certificate (DER). Review on renewal.
function Test-CompatCertificate([Security.Cryptography.X509Certificates.X509Certificate2]$Certificate) {
    if (!$Certificate) { return $false }
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $digest = [BitConverter]::ToString($sha.ComputeHash($Certificate.RawData)).Replace('-','')
        return $digest -eq '683BAE11D8CF913801568C837D866341CD5074222970FFC97527401C36746BD7'
    } finally { $sha.Dispose() }
}

function Assert-CompatSignature([string]$File) {
    $sig = Get-AuthenticodeSignature -LiteralPath $File
    if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or
        !(Test-CompatCertificate $sig.SignerCertificate)) {
        throw "Check the signature, timestamp and signing certificate on $File"
    }
}
