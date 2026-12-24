$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    New-Item -ItemType Directory -Force -Path bin\java-test | Out-Null
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x86 /codepage:65001 /target:exe /out:bin\java-test\Java.exe host\JavaSupport.cs tests\Java.cs
    if ($LASTEXITCODE) {throw 'Java test build failed'}
    & .\bin\java-test\Java.exe
    if ($LASTEXITCODE) {throw 'Java checks failed'}
} finally { Pop-Location }
