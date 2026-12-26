# Rocky Media Center – Windows

Ehemals **NEBULA Windows**. Eigenständiges Windows-Mediacenter für Windows 10 (ab Build 19041) und Windows 11, im gemeinsamen Stil der Android-App. Weil bereits andere Medien-Apps Nebula heißen, erhält das gemeinsame Projekt den Namen **Rocky Media Center**.

## Funktionsumfang

- Live-TV, M3U-Dateien und URL-Listen mit Umbenennen, Senderkategorien und TV-Zeitung.
- Internetradio, Musikbibliothek, Playlists, Equalizer/Bass-Lab, Radio-Wecker, Sleep-Timer, Mini-Player.
- Originale Skins einschließlich Viking (Full HD) und Skull; drei eigene Retro-Visualisierungen: RETRO LCD, ANALOG RMS und CRT SCOPE.
- DivX mit nativer Wiedergabe/Codecübersicht, Vollbild, Bild-im-Bild, Filmregale mit Cover/Weiterschauen ohne Kopie der Originalvideos.
- Commander mit zwei Fenstern, F-Tastenleiste, sicheren Dateioperationen und Archivfunktionen (ZIP, AES-ZIP, 7z, unverschlüsseltes RAR entpacken).
- eBook-Regal für PDF und EPUB, Discovery, Browser mit DOM-/verfügbarer Original-HTML-Ansicht und TXT-Export.
- F12 für echtes App-Vollbild (sichtbare Touch-Rückkehr), kompakte Einstellungen, zehn Sprachkataloge.
- Separate Personal-Version mit eigenem geschütztem App-Ordner, lokalen internen Viewern, privater M3U-Verwaltung und weiteren Personal-Funktionen. Kein Personal-Code oder Personal-Ressourcen in den drei Standard-Builds. DJane bleibt ausschließlich Android; Viking ist in allen Windows-Versionen enthalten.

## Entwicklungsbuilds

Version 1.2.0; native Windows-App ohne MSIX. Die automatische Build-Matrix erzeugt:

| Ausgabe | Actions-Artefakt | Ausführbare Datei im entpackten Ordner |
| --- | --- | --- |
| Standard x86 | `rocky-media-center-win-x86` | `Nebula.Windows.exe` |
| Standard x64 | `rocky-media-center-win-x64` | `Nebula.Windows.exe` |
| Standard ARM64 | `rocky-media-center-win-arm64` | `Nebula.Windows.exe` |
| Personal x64 | `rocky-media-center-personal-win-x64` | `Nebula.Windows.Personal.exe` |

Die vollständigen ZIP-Artefakte unter [Actions](https://github.com/music4ever2026-collab/Nebula_Windows/actions) herunterladen, in einen Ordner entpacken und die passende EXE daraus starten. Nicht nur die EXE einzeln herauskopieren. Für Personal ist ausschließlich der x64-Build vorgesehen.

**Kompatibilität:** Die bestehenden internen Assembly-/EXE-Namen, Manifest-Identität, Datenpfade `%LOCALAPPDATA%/NEBULA/Windows` und `%LOCALAPPDATA%/NEBULA/PersonalWindows` sowie Sicherungsformate und Einstellungen bleiben absichtlich unverändert. Neue sichtbare Produktnamen und Dateiversionsinformationen sind davon getrennt. Bestehende Originalgrafiken/Icons und Viking-Video bleiben unverändert; die Auswahl verwendet weiterhin die alten stabilen Skin-Schlüssel. Kein Windows-TSL1-System. Reale Geräteabnahme sowie Laufzeit-, Speicher-, Codec- und Update-Tests am PC/Tablet folgen gemeinsam; CI ersetzt sie nicht.

## Entwicklung

- C# und .NET 10, WinUI 3 / Windows App SDK, Visual Studio 2026 mit .NET-Desktopentwicklung.
- Technische Projektdateien `Nebula.Windows.sln` und `src/Nebula.Windows/Nebula.Windows.csproj` bleiben aus Kompatibilitätsgründen bestehen.
- Ausschließlich Branch `development`. `main` bleibt unangetastet, solange Andre nicht ausdrücklich „Please Main überschreiben“ sagt. Keine manuell ausgelösten Builds oder Hardwaretests durch den Assistenten.
- Automatischer Build und Prüfungen aller vier Editionen; [Geräteabnahme](WINDOWS_ABNAHME.md) und [Übergabe](HANDOFF.md) dokumentieren tatsächliche Prüfungen und offene Punkte.

Android: [Rocky Media Center 1.2](https://github.com/music4ever2026-collab/Nebula2026/releases). Android-Paket-ID und Signaturkonfiguration wurden bei der Umbenennung beibehalten; dieselbe Edition ohne Deinstallation aktualisieren.

Entwickelt gemeinsam von Andre Schlüter und Robo-Rocky. 🤝


### M3U-Export (26.12.2026)
- [x] Gespeicherte TV-/Radio-M3U-Playlisten als portable UTF-8-M3U-Datei direkt aus der lokalen Bibliothek exportieren, auch ohne ursprüngliche Import-URL. Die Liste bleibt unverändert; mehrere gespeicherte Quellen werden als einzelne Einträge ausgegeben; Namen, Gruppen, Logo, TVG-ID/-Typ und Stream-Adressen werden übernommen (Steuerzeichen und Anführungszeichen in Metadaten normalisiert).
- [x] Ziel durch System-Dateidialog wählen; Hinweis auf möglicherweise enthaltene Zugangsdaten. Kein erneuter Netzwerkabruf; kein automatischer Upload; private Playlist-Verwaltung bleibt getrennt.
- [x] Begrenzte, dateibasierte Ausgabe und synthetische Export-/Import-Tests ergänzt.
- [ ] Automatische CI und echter Export-/Reimport-Test am Gerät prüfen. Es können nur bereits gespeicherte Stream-Adressen exportiert werden, nicht verloren gegangene ursprüngliche Listen-URLs oder nicht gespeicherte Zusatzheader. Abgelaufene Links werden durch Export nicht erneuert.
