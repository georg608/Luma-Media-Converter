# Windows-Build und Veröffentlichung

## Prüfen

1. Starte im Projektordner ` .\Build.ps1 -Test`. Die Tests prüfen unter anderem Formatkombinationen, Namenskonflikte, Abbruch und CPU-Rückfall.
2. Öffne `build\Luma\Luma.exe` und teste die Oberfläche mit einer Bild-, Video- und Audiodatei.
3. Für einen unsignierten Teststand erzeugt `.\Package.ps1 -UnsignedPreview` ein ZIP mit der Endung `-unsigned.zip` und eine SHA-256-Datei. Der Workflow ist manuell startbar. Er führt den Build und die Tests aus und stellt nur die eigene EXE als Build-Artefakt bereit. Er veröffentlicht keine Releases.

## Authenticode

Für eine öffentliche Signatur wird eine verifizierte Signieridentität benötigt. Für bereits veröffentlichte und aktiv gepflegte Open-Source-Projekte kommt eine Bewerbung bei der [SignPath Foundation](https://signpath.org/terms) infrage. Nach einer Zusage den verifizierten GitHub-Build gemäß den Vorgaben des Anbieters verbinden. Nur die selbst gebaute Luma.exe zur Signatur vorlegen. Schlüssel, Tokens und Zertifikatsdateien gehören nicht ins Repository.

Die signierte Luma.exe aus demselben Build in `build\Luma` einsetzen. Vor dem Verpacken die Herausgeberidentität unabhängig beim Signaturdienst prüfen. Den folgenden Fingerabdruck aus dem dort bestätigten Zertifikat beziehen.

```powershell
Get-AuthenticodeSignature .\build\Luma\Luma.exe | Format-List Status,SignerCertificate,TimeStamperCertificate
.\Package.ps1 -SignerThumbprint (Read-Host 'Bestätigter Zertifikatfingerabdruck')
```

Das Skript prüft den Windows-Signaturstatus, den Zertifikatfingerabdruck und das Vorhandensein eines Zeitstempels. Es vergleicht auch die mitgelieferten FFmpeg- und FFprobe-Dateien mit den festgelegten Hashwerten. Die Kennzeichnung „signed“ bezieht sich allein auf Luma.exe. Ein erneuter Build überschreibt die signierte EXE.

## Release-Entwurf

Lege unter **Releases → Draft a new release** einen Entwurf für den geprüften Commit an. Füge nur das aktuelle ZIP aus `dist` und die gleichnamige SHA-256-Datei hinzu. Nach jeder neuen Signatur müssen beide Dateien ersetzt werden. Prüfe vor Freigabe den Quellcodezugang für alle verteilten Komponenten, einschließlich der zum FFmpeg-Build gehörenden Bibliotheken und Buildskripte. Verlinke die vollständigen passenden Quellen direkt beim Download. Siehe [GPLv3, Abschnitt 6](LICENSE) und [GitHub Releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository).
