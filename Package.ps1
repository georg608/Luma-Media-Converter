#requires -Version 5.1
[CmdletBinding(DefaultParameterSetName='Signed')]
param(
    [Parameter(Mandatory, ParameterSetName='Signed')]
    [ValidatePattern('^[0-9A-Fa-f]{40}$')][string] $SignerThumbprint,
    [Parameter(Mandatory, ParameterSetName='Preview')][switch] $UnsignedPreview
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $app = 'build/Luma/Luma.exe'
    $auth = Get-AuthenticodeSignature -LiteralPath $app
    if ($UnsignedPreview) {
        if ($auth.Status -ne 'NotSigned') { throw 'Die Vorschau erwartet eine unsignierte EXE.' }
        $edition = 'unsigned'
    } else {
        if ($auth.Status -ne 'Valid' -or !$auth.TimeStamperCertificate -or $auth.SignerCertificate.Thumbprint -ne $SignerThumbprint) {
            throw 'Die EXE benötigt die erwartete gültige Authenticode-Signatur mit Zeitstempel.'
        }
        $edition = 'signed'
    }
    $version = [System.Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $app).Path).Version.ToString(3)
    $name = "Luma-$version-Windows-x64-$edition.zip"
    $dest = Join-Path $PSScriptRoot 'dist'
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    $path = Join-Path $dest $name
    $hashes = @{
        'bin/ffmpeg.exe'='ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07'
        'bin/ffprobe.exe'='DF0199F606FAA88E9AD192732A7C3987ACFB647663534C297772E17730611A08'
    }
    foreach ($rel in $hashes.Keys) {
        if ((Get-FileHash -LiteralPath "build/Luma/$rel").Hash -ne $hashes[$rel]) { throw "Geänderte Abhängigkeit $rel" }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::Open("$path.part", [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in @('Luma.exe','Anleitung.txt','LICENSE','FFmpeg-LICENSE.txt','FFmpeg-README.txt','bin/ffmpeg.exe','bin/ffprobe.exe')) {
            $src = (Resolve-Path -LiteralPath "build/Luma/$item").Path
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $src, "Luma/$item") | Out-Null
        }
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath "$path.part" -Destination $path -Force
    $digest = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $name" | Set-Content -LiteralPath "$path.sha256" -Encoding ascii
    Write-Output $path
} finally { Pop-Location }
