param([switch]$StoreOnly,[switch]$SourceOnly,[switch]$Sign,[switch]$UseSigned,[string]$SignTool,[switch]$Preview)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'tools\Signing.ps1')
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
    if ($Preview) {
        if ($StoreOnly -or $SourceOnly -or $Sign -or $UseSigned -or $SignTool) {throw 'Use -Preview on its own'}
        $files=@(& node tools/release.cjs --preview-files)
        if ($LASTEXITCODE -or !$files.Count) {throw 'Preview check failed'}
    } elseif ($StoreOnly -or $SourceOnly) {
        & node tools/release.cjs --stage
        if ($LASTEXITCODE) {throw 'Store build failed'}
    } elseif ($UseSigned) {
        & node tools/release.cjs --production
        if ($LASTEXITCODE) {throw "Store ID check failed"}
        $nativeVersion=& node -p "require('./tools/release.cjs').version"
        foreach ($file in 'bin\CompatTab.exe','bin\CompatTab-Setup.exe') {
            Assert-CompatSignature $file
            if ((Get-Item -LiteralPath $file).VersionInfo.FileVersion -ne "$nativeVersion.0") {throw "Check $file version"}
        }
        $Sign=$true
    } else { & .\Build.ps1 -Sign:$Sign -SignTool $SignTool }
    New-Item -ItemType Directory -Force -Path dist | Out-Null
    $version=(Get-Content extension\manifest.json -Raw -Encoding UTF8 | ConvertFrom-Json).version
    $folder='dist'
    if ($Preview) {
        $folder="dist/CompatTab-Preview-$version"
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $extension="$folder/CompatTab-Extension-$version-preview.zip"
        New-CompatArchive $extension extension $files
    } else {
        $files=Get-Content bin\files.txt
        $extension="$folder/CompatTab-Store-$version.zip"
        New-CompatArchive $extension bin/store $files
    }
    if ($StoreOnly) {return}
    $source="$folder/CompatTab-Source-$version.zip"
    $root=$PWD.Path
    $src=@('Build.ps1','Package.ps1','README.md','PRIVACY.md','LICENSE','BUILD.md','.gitignore')
    $src+=@($files | ForEach-Object {"extension/$_"})
    $src+=@(Get-ChildItem host,tools,tests,docs -Recurse -File -Include *.cs,*.md,*.ps1,*.cjs,*.html | ForEach-Object {$_.FullName.Substring($root.Length+1).Replace('\','/')})
    New-CompatArchive $source . ($src | Sort-Object -Unique)
    if ($SourceOnly) {return}
    $artifacts=@($extension,$source)
    if ($Preview) {
        & node tools/preview.cjs
        if ($LASTEXITCODE) {throw 'Offline preview failed'}
        $artifacts+="$folder/CompatTab-Preview.html"
        $sums="$folder/SHA256SUMS-preview.txt"
    } else {
        $setup=if ($Sign) {'dist/CompatTab-Setup.exe'} else {'dist/CompatTab-Setup-unsigned.exe'}
        Copy-Item -LiteralPath bin\CompatTab-Setup.exe -Destination $setup -Force
        $artifacts+=$setup
        $sums=if ($Sign) {'dist/SHA256SUMS.txt'} else {'dist/SHA256SUMS-test.txt'}
    }
    $artifacts | ForEach-Object {
        (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)
    } | Set-Content -LiteralPath $sums -Encoding ascii
} finally {Pop-Location}
