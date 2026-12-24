$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /out:bin\Prompt.exe host\SitePrompt.cs host\Strings.cs host\WindowFinder.cs tests\Prompt.cs
    if ($LASTEXITCODE) {throw 'Prompt test build failed'}
    & .\bin\Prompt.exe
    if ($LASTEXITCODE) {throw 'Prompt checks failed'}
} finally { Pop-Location }
