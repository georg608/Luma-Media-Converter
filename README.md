# Luma Media Converter

Luma konvertiert Videos, Tonspuren und Bilder lokal unter Windows. Du kannst einer Datei mehrere Ausgabeformate zuweisen, indem du sie in der Warteschlange duplizierst und die Einstellungen mit der Pinnnadel fixierst.

![Luma mit Warteschlange und Videoeinstellungen](docs/Luma.png)

## Erste Schritte

Unter **Releases** findest du nach der ersten Veröffentlichung das Windows-ZIP. Entpacke den gesamten Ordner und öffne `Luma.exe`. Der Unterordner `bin` muss neben der EXE bleiben. Voraussetzung ist Windows x64 mit .NET Framework 4.8.

Die erste Testversion trägt den Zusatz `unsigned`. Windows kann beim Öffnen eine Warnung anzeigen. Zur Kontrolle kannst du den Wert von `Get-FileHash .\Luma-1.0.0-Windows-x64-unsigned.zip` mit der beiliegenden SHA-256-Datei vergleichen. Die Prüfsumme bestätigt die Übereinstimmung der Dateien. Sie weist keine Herausgeberidentität nach.

## Was lässt sich konvertieren?

| Ziel | Beispiele |
| --- | --- |
| Video | MP4, MOV, WebM und MKV mit H.264, HEVC, AV1, VP9 oder ProRes je nach Container |
| Audio | Tonspuren als MP3, AAC, WAV, FLAC oder Opus exportieren |
| Bilder | Einzelbilder aus Videos speichern, PNG in WebP umwandeln, GIFs und APNGs erstellen |

Für H.264, HEVC und AV1 testet Luma verfügbare Encoder von AMD, Intel und NVIDIA. Die Automatik wechselt bei einem Fehler zur CPU. Filter und Decodierung laufen auf der CPU. Mit „Kopieren“ kannst du kompatible Spuren ohne Neukodierung in einen anderen Container übertragen.

Luma verwendet jeweils die erste Bild- und Tonspur. Untertitel, weitere Spuren und Anhänge entfallen. Die Unterstützung einzelner Eingabeformate hängt vom mitgelieferten FFmpeg ab. [Alle Ziele und Anwendungsbeispiele](docs/Anleitung.txt)

## Selbst bauen

Auf einem Windows-x64-Rechner in PowerShell im Projektordner ausführen.

```powershell
.\Build.ps1 -Test
.\build\Luma\Luma.exe
```

Der Build verwendet den C#-Compiler des .NET Framework. Er lädt [FFmpeg 9.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) und prüft das Archiv mit SHA-256. Für einen Offline-Build kannst du mit `-FFmpegArchive` den absoluten Pfad zum Originalarchiv angeben. Die Tests erzeugen ihre Eingabedateien selbst.

[Build, Signatur und Veröffentlichung](docs/Release.md) · [Lizenz](LICENSE)

## Lizenz

Luma steht unter der GNU General Public License Version 3 (GPL-3.0-only). FFmpeg und FFprobe werden als separate Programme aufgerufen. Das verwendete [Paket von Gyan Doshi](https://www.gyan.dev/ffmpeg/builds/) steht unter GPLv3. [FFmpeg-Quellstand](https://github.com/FFmpeg/FFmpeg/commit/74e4393595) und Build-Informationen sind in der Dokumentation des Pakets angegeben.
