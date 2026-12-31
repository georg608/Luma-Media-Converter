$ErrorActionPreference = 'Stop'
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $PSScriptRoot
try {
    $argsList = @(
        '/nologo', '/optimize+', '/platform:x64', '/codepage:65001', '/nowarn:0649',
        '/target:winexe', '/out:Luma.exe', '/win32icon:Luma.ico',
        '/resource:Window.xaml', '/resource:logo.png', '/resource:glass.png',
        '/r:System.Web.Extensions.dll', '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll',
        "/r:$fx\WPF\PresentationFramework.dll", "/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\WindowsBase.dll", 'Engine.cs', 'Luma.cs'
    )
    & "$fx\csc.exe" @argsList
    if ($LASTEXITCODE -ne 0) { throw 'Compilerfehler' }
} finally { Pop-Location }
