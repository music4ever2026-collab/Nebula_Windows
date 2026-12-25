# NEBULA Windows

NEBULA für Windows 10 und Windows 11 – eigenständige Windows-Anwendung mit gemeinsamer Produktidee zur Android-Version.

## Geplante Umbenennung: Rocky Media Center

Da es bereits Medien-Apps mit dem Namen Nebula gibt, erhält unser gemeinsames Android- und Windows-Projekt nach Abschluss der laufenden Entwicklungsarbeiten den neuen Namen **Rocky Media Center**. Bis dahin bleibt die sichtbare App-Bezeichnung NEBULA erhalten. Die Umbenennung soll bestehende Updates ermöglichen: Android-Paket-IDs und Signaturen sowie Windows-App-Identität, Datenpfade und Einstellungen bleiben erhalten. Die bestehende Android-Versionsnummer wird für das Update erhöht. Die eigentliche Umbenennung, neue Logos und Artefaktnamen folgen als eigenes Abschlusspaket.

## Entwicklungsstand

Navigation, Radio, Live TV/M3U/EPG, Musikbibliothek, Browser, Einschlaftimer und DivX-Lokalvideoplayer sind vorhanden. Commander Explorer bietet zwei Fenster im Android-Querformat-Stil, Navigation unten und F-Tastenleiste. Das eBook-Regal, Radio-Wecker, Discovery, öffentliche Radio-/Musik-Skins einschließlich Viking, Kodi-Vollbild (F12) und native Mini-Player sind ebenfalls im Entwicklungsbranch vorhanden. Der DivX-Bereich fragt die lokal installierten Windows-Decoder ab, bietet bei fehlgeschlagener nativer Wiedergabe einen ausdrücklich wählbaren externen Player und zeigt technische Fehlercodes. Konkrete Medien- und Gerätekompatibilität muss praktisch geprüft werden; LibVLC ist derzeit nicht in Windows gebündelt. Siehe [Portierungsübersicht](PORT_MATRIX.md) und [Handoff](HANDOFF.md) für geprüften CI-Stand, offene Windows-Gerätetests und die nächsten Pakete. In den Einstellungen kann ein öffentliches Windows-JSON-Backup der TV-Playlists, TV-Zeitung, Logos und Radio-/Browserfavoriten erstellt und nach ausdrücklicher Bestätigung beim nächsten Start wiederhergestellt werden. Das Windows-Format ist nicht mit der Android-Datensicherung gleichzusetzen. Das freiwillige Diagnoseprotokoll in Einstellungen enthält nur feste öffentliche Ereigniscodes, bleibt lokal und ist standardmäßig deaktiviert (maximal 2 MiB). Die drei normalen Builds bleiben ohne Privatbereich. Über NEBULA in Einstellungen zeigt das originale Android-Produktlogo, tatsächlich kompilierte Windows-Version, Architektur und öffentliche Credits. Die ursprüngliche Icon-Grafik stammt aus der lesenden Android-Referenz und wird als 7-größiges ICO eingebunden. Eine separate [Personal-Version nur für x64](PERSONAL_WINDOWS_PLAN.md) ist nach Abschluss der öffentlichen Portierung in Entwicklung. Die Buildtrennung und der lokale Dateikern wurden separat kompiliert und geprüft. Die Personal-Entwicklungsversion erhält den Android-analogen sechs-Tap-Einstieg über den Commander-Titel und einen eigenen PIN-/Passwortzugang; Dateiaktionen zum Kopie-Import, markierten Export, Umbenennen und bestätigten Löschen sind im Entwicklungszweig vorgesehen; interne Vorschauen/Viewer folgen. Auf Nutzerentscheidung separat als Personal-x64-CI-Artefakt erhältlich, die drei normalen Varianten bleiben vollständig ohne Personal-Komponenten. Die [Videothek](https://github.com/music4ever2026-collab/Nebula2026/blob/development/handoffs/VIDEOTHEK_PLAN.md) ist als gemeinsames Abschlusspaket für Windows und Android geplant.

Der Windows-Browser erhält zusätzlich eine Quellcode-Ansicht: den aktuellen geladenen HTML-Seitenaufbau (DOM) kann man anzeigen, kopieren und als TXT speichern. Eine getrennte Original-HTML-Ansicht liest nach ausdrücklicher Bestätigung die tatsächlich verfügbare Antwort einer einmal erneut per GET geöffneten Seite. Original und DOM werden klar unterschieden. Der entsprechende Android-Viewer folgt als eigenes Arbeitspaket.

Die [Windows-Abnahme- und Leistungstestliste](WINDOWS_ABNAHME.md) unterscheidet automatisierte CI-Prüfungen von noch offenen echten Tests am Windows-PC bzw. schwächeren Lenovo-Tablet.

## Technologie

- C# und .NET 10 LTS
- WinUI 3 / Windows App SDK
- Zielplattform: Windows 10 (ab Build 19041) und Windows 11
- Architekturziele: x86, x64 und ARM64
- Separate CI-Builds und Artefakte für jede Architektur

## Projekt öffnen

1. Visual Studio 2026 mit Workload **.NET-Desktopentwicklung** und **Windows App SDK / WinUI** installieren.
2. `Nebula.Windows.sln` öffnen.
3. Konfiguration **Debug** und die gewünschte Plattform (**x86**, **x64** oder **ARM64**) wählen.
4. Projekt `src/Nebula.Windows` starten.

## Entwicklungsregeln

- Produktentwicklung auf dem Branch `development`.
- `main` bleibt unangetastet.
- Windows wird als eigenständige Anwendung entwickelt; Android bleibt unverändert.
- Priorität: schlanke Oberfläche, Streaming und Browser.
- Keine Build- oder Testerfolge ohne tatsächlich verifizierten CI-Lauf behaupten.

## Hinweise zur Kompatibilität

Die Anwendung verwendet WinUI 3 und das Windows App SDK. Die konkrete Mindestversion wird mit den CI-Builds und Tests auf Windows 10/11 abgesichert. Windows 8/8.1 ist kein Ziel.


> Geplante Abschlussarbeiten (25.12.2026): Einstellungen für Android und Windows in kompakte Rubriken gliedern, gespeicherte M3U-Listen umbenennbar machen, separate Personal-M3U-Verwaltung mit internem Videoplayer in beiden Systemen. Entwicklung ausschließlich auf dem vereinbarten Entwicklungsbranch.

> Aktualisierung 25.12.2026: DJane bleibt Android-exklusiv; kein DJane-Code oder Bild in Windows, auch nicht Personal. Viking bleibt in allen Windows-Editionen (Full HD, 30 fps). Weitere eigene Retro-Visualizer für Musik und Internetradio auf beiden Plattformen geplant.

> Neue Windows-Retro-Visualisierungen: **RETRO LCD**, **ANALOG RMS**, **CRT SCOPE** für Musik und Internetradio im Cockpit. Ausschließlich aus tatsächlich verfügbaren internen PCM-Daten; bei fehlendem PCM keine erfundene Bewegung. Android-Pendants folgen. Geräteabnahme noch offen.

> Unter DivX öffnet die Videothek ein eigenes Filmregal mit lokalen Filmdateien, Cover, eigenen Regalen, Suche und „Weiterschauen“. Originalvideos werden nicht kopiert oder gelöscht. Die Windows-Geräteabnahme steht noch aus; Android folgt.
