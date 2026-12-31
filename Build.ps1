#requires -Version 5.1
param([string] $FFmpegArchive, [switch] $Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'build/Luma'
    New-Item -ItemType Directory -Force -Path "$out/bin" | Out-Null
    if (!$FFmpegArchive) {
        $FFmpegArchive = Join-Path $PSScriptRoot 'build/ffmpeg-9.1.zip'
        if (!(Test-Path -LiteralPath $FFmpegArchive)) {
            $uri = 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip'
            Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile "$FFmpegArchive.part"
            Move-Item -LiteralPath "$FFmpegArchive.part" -Destination $FFmpegArchive
        }
    }
    $expected = 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD'
    if ((Get-FileHash -LiteralPath $FFmpegArchive -Algorithm SHA256).Hash -ne $expected) {
        throw 'FFmpeg 9.1 hat eine unerwartete SHA-256-Prüfsumme. Build gestoppt.'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $FFmpegArchive).Path)
    try {
        $items = @{'bin/ffmpeg.exe'='bin/ffmpeg.exe'; 'bin/ffprobe.exe'='bin/ffprobe.exe';
            'LICENSE'='FFmpeg-LICENSE.txt'; 'README.txt'='FFmpeg-README.txt'}
        foreach ($name in $items.Keys) {
            $entry = $archive.GetEntry("ffmpeg-9.1-essentials_build/$name")
            if (!$entry) { throw "Fehlender Eintrag $name" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $out $items[$name]), $true)
        }
    } finally { $archive.Dispose() }
    & ./src/build.ps1
    Copy-Item -LiteralPath src/Luma.exe,LICENSE,docs/Anleitung.txt -Destination $out
    if ($Test) {
        $csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
        & $csc /nologo /codepage:65001 /platform:x64 /nowarn:0649 /r:System.Web.Extensions.dll /out:build\Check.exe src\Engine.cs tests\Conversions.cs
        if ($LASTEXITCODE) { throw 'Testprogramm konnte nicht kompiliert werden.' }
        & ./build/Check.exe
        if ($LASTEXITCODE) { throw 'Konvertierungstest fehlgeschlagen.' }
    }
} finally { Pop-Location }
