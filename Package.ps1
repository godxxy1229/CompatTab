param([switch]$StoreOnly,[switch]$SourceOnly,[switch]$Sign,[switch]$UseSigned,[string]$SignTool)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Push-Location $PSScriptRoot
function New-CompatArchive([string]$File,[string]$Base,[string[]]$Items) {
    $dest=Join-Path $PWD $File
    $folder=(Resolve-Path -LiteralPath $Base).Path
    $stream=[IO.File]::Create($dest)
    try {
        $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in $Items) {
                if ($name.Contains('..') -or $name.Contains('\') -or [IO.Path]::IsPathRooted($name)) {throw 'Invalid file name'}
                $entry=$zip.CreateEntry($name)
                $entry.LastWriteTime=[DateTimeOffset]::new(2026,1,1,0,0,0,[TimeSpan]::Zero)
                $output=$entry.Open()
                try {
                    $inputFile=[IO.File]::OpenRead((Join-Path $folder $name))
                    try {$inputFile.CopyTo($output)} finally {$inputFile.Dispose()}
                } finally {$output.Dispose()}
            }
        } finally {$zip.Dispose()}
    } finally {$stream.Dispose()}
    $zip=[IO.Compression.ZipFile]::OpenRead($dest)
    try {
        if (Compare-Object $Items $zip.Entries.FullName) {throw 'Unexpected archive contents'}
        foreach ($entry in $zip.Entries) {
            $src=$entry.Open()
            try {
                $hash=[Security.Cryptography.SHA256]::Create()
                try {$actual=[BitConverter]::ToString($hash.ComputeHash($src)).Replace('-','')} finally {$hash.Dispose()}
                if ($actual -ne (Get-FileHash -LiteralPath (Join-Path $folder $entry.FullName)).Hash) {throw "Bad file $($entry.FullName)"}
            } finally {$src.Dispose()}
        }
    } finally {$zip.Dispose()}
    Write-Output "Verified $File"
}
try {
    if (($StoreOnly -or $SourceOnly) -and ($Sign -or $UseSigned)) {throw "Choose a single packaging mode"}
    if ($UseSigned -and $Sign) {throw "Choose -Sign or -UseSigned"}
    if ($StoreOnly -or $SourceOnly) {
        & node tools/release.cjs --stage
        if ($LASTEXITCODE) {throw 'Store build failed'}
    } elseif ($UseSigned) {
        & node tools/release.cjs --production
        if ($LASTEXITCODE) {throw "Store ID check failed"}
        $nativeVersion=& node -p "require('./tools/release.cjs').version"
        foreach ($file in 'bin\CompatTab.exe','bin\CompatTab-Setup.exe') {
            $sig=Get-AuthenticodeSignature -LiteralPath $file
            if ($sig.Status -ne "Valid" -or !$sig.TimeStamperCertificate -or $sig.SignerCertificate.GetNameInfo("SimpleName",$false) -ne "I-Movement Co., Ltd.") {throw "Check $file signature"}
            if ((Get-Item -LiteralPath $file).VersionInfo.FileVersion -ne "$nativeVersion.0") {throw "Check $file version"}
        }
        $Sign=$true
    } else { & .\Build.ps1 -Sign:$Sign -SignTool $SignTool }
    New-Item -ItemType Directory -Force -Path dist | Out-Null
    $version=(Get-Content extension\manifest.json -Raw -Encoding UTF8 | ConvertFrom-Json).version
    $files=Get-Content bin\files.txt
    $store="dist/CompatTab-Store-$version.zip"
    New-CompatArchive $store bin/store $files
    if ($StoreOnly) {return}
    $source="dist/CompatTab-Source-$version.zip"
    $root=$PWD.Path
    $src=@('Build.ps1','Package.ps1','README.md','PRIVACY.md','LICENSE','BUILD.md','.gitignore')
    $src+=@($files | ForEach-Object {"extension/$_"})
    $src+=@(Get-ChildItem host,tools,tests,docs -Recurse -File -Include *.cs,*.md,*.ps1,*.cjs,*.html | ForEach-Object {$_.FullName.Substring($root.Length+1).Replace('\','/')})
    New-CompatArchive $source . ($src | Sort-Object -Unique)
    if ($SourceOnly) {return}
    $setup=if ($Sign) {'dist/CompatTab-Setup.exe'} else {'dist/CompatTab-Setup-unsigned.exe'}
    Copy-Item -LiteralPath bin\CompatTab-Setup.exe -Destination $setup -Force
    $sums=if ($Sign) {'dist/SHA256SUMS.txt'} else {'dist/SHA256SUMS-test.txt'}
    @($store,$source,$setup) | ForEach-Object {
        (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)
    } | Set-Content -LiteralPath $sums -Encoding ascii
} finally {Pop-Location}
