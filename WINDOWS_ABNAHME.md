# NEBULA Windows – öffentliche Abnahme

**Geplanter endgültiger Produktname:** Rocky Media Center. Bis zum Abschluss bleibt die vorhandene App-Identität unverändert.

Diese Checkliste ist für echte Gerätetests gemeinsam mit Andre gedacht. Automatische CI prüft die plattformneutralen Funktionen, Ressourcen, drei Architektur-Builds und Originalgrafiken. Sie ersetzt weder einen Windows-Oberflächentest noch einen tatsächlich abgespielten Stream. Keine der unten stehenden Geräte-Messungen wurde bereits durchgeführt.

## Letzter verifizierter Ausgangspunkt

- Entwicklungsbranch `development`, [#103 / Run 51823746143](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51823746143): Commit `ef99ffb2ca0a817bc0ecb74fdc97d7fd92c7a07c`, 428 Funktionstests grün, x86/x64/ARM64 kompiliert und als separate Artefakte vorhanden. Die Original-Skins (inkl. stummem Viking) und Icon/PNG wurden exakt geprüft. **#104** [Run 51825329993](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51825329993), Commit `45b48a2087fc18d8117381a6673a96ec30cd4155`: 439 Funktionstests und alle drei Architektur-Builds grün, zehn 510-Schlüssel-Sprachkataloge und XAML-Prüfung bestätigt. #104 ist der öffentliche Abnahme-Ausgangspunkt.
- Windows 10 ab Build 19041 / Windows 11; .NET 10 + WinUI 3. Aktuell nicht als MSIX gepackt. App-Ordner vollständig entpacken, nicht nur EXE herauskopieren. Die App besitzt derzeit kein Windows-TSL1-System (Nutzerentscheidung).
- Normale Builds enthalten keinen Personal-Bereich; die separate Personal-x64-Version wird später geprüft. Main bleibt bis zur ausdrücklichen Entscheidung unangetastet.

## Geräte und Leistung (noch offen)

| Gerät/Umgebung | Auflösung, Skalierung | Kaltstart bis Home | RAM Ruhe nach 1 min | RAM Radio/Musik/TV | CPU in Ruhe / aktiv |
| --- | --- | --- | --- | --- | --- |
| Schwaches Lenovo Windows-10-x64-Tablet | noch messen | — | — | — | — |
| Andres Gaming-Laptop / Windows x64 | noch messen | — | — | — | — |
| x86 und ARM64, wenn passende Geräte vorliegen | noch messen | — | — | — | — |

- [ ] Windows-Version, Architektur, RAM, Auflösung und Anzeige-Skalierung notieren. Nur native Windows-App starten (kein Android-Emulator). Am Lenovo insbesondere Touch und 125/150-%-Skalierung prüfen.
- [ ] Drei Kaltstarts, Startzeit bis zur bedienbaren Home-Ansicht und Task-Manager-RAM/CPU bei Home nach einer Minute; keine pauschalen Zielwerte vor realer Messung.
- [ ] Radio/Musik/TV/DivX jeweils einzeln starten, 5 min laufen lassen, stoppen und zurück zu Home. RAM und CPU vorher/nachher notieren; fünf Wiederholungen und 15 min Ruhe auf bleibendes Wachstum, Hintergrund-Audio, eingefrorene Oberfläche oder Neustarts prüfen.
- [ ] Viele Titel/Cover, 3.000+ Sender und größere M3U/EPG-Daten, schnelle Suchwechsel und Seitenwechsel; Reaktion der UI, keine unbeabsichtigten Downloads oder doppelten Player. Für große Listen zunächst synthetische oder nicht-sensitive Testdaten verwenden.

## Funktionsabnahme

- [ ] Home/Navigation: maximiertes oder resizbares Fenster, kleine Breiten, Touch, Menü erreichbar, Home-Karten und Radio-Panes 3/2/1 Spalten, große Schrift; F12 App-Vollbild, sichtbare Rückkehr per Touch, Fenstergröße/Position nach Rückkehr.
- [ ] Commander: zwei gleich große Querformat-Panes, Navigation und F-Leiste unten. F2/F3/F5/F6/F7/F8, Papierkorb mit ausschließlich entbehrlichen Testdateien, Kopieren/Verschieben/Abbruch/Namenskonflikt/Netzlaufwerk (eingeschränkte Operationen transparent), ZIP/7z/RAR Testarchive, Pfad und Dateiinformationen, keine Originale für destructive Tests verwenden.
- [ ] Radio: echte Such-/Favoriten-/eigene Sender, schneller Suchwechsel, schlechtes Netz, Wechsel native/Spektrum-Route, Pause/Stop/Mini-Player und Wiederaufnahme; DAB SPACE Logo und alle öffentlichen Skins inkl. Viking stummes Video/Runengriff. Radio-Wecker mit offenem Programm und wachem PC, Ersatzton, Einschlaftimer.
- [ ] Musik: lokale Musikbibliothek, Cover, Android-Playlist-Import, Wiedergabeliste/Position beim Neustart, Random/Repeat, EQ/Bass-Lab/Boost mit vorhandenem eigenem Testmaterial, Mini-Player, gleichzeitiges Starten anderer Medien beendet vorherigen medialen Pfad.
- [ ] TV: echte vorhandene öffentliche Quellen, >3.000 Kanäle bei verfügbarer Quelle, M3U lokale Datei und URL, Kanalgruppen/Filter, Quellenwechsel, Logoauswahl, EPG-Programme/Zeitleiste/Detail, Cache-Fallback ohne Internet, Player nach Verlassen frei.
- [ ] DivX: autorisierte/eigene lokale Testdateien, Decoderinventar und echte Wiedergabe geeigneter Formate; Fit/Fill/Zoom, ±10s Seek, Lautstärke/Tempo, fortsetzen, F12/Touch-Vollbild, native kompakte PiP-Rückkehr. Bei Fehler technischer Code und gegebenenfalls ausdrücklich ausgewählter externer öffentlicher Player; native Windows-Codecs sind nicht automatisch identisch mit Android/LibVLC. Nur bei konkretem Bedarf kompatible Zusatzroute prüfen.
- [ ] Browser: normale Adressleiste, Favoriten, Verlauf-Navigation, eigene Testseite mit deaktiviertem Rechtsklick und dynamischem DOM. Quellcode lesen/kopieren/TXT, abgeschnittene Anzeige und Unicode testen, Original-HTML nur nach bestätigtem GET unterscheiden, unerlaubte/fehlgeschlagene oder abweichende Antwort ergibt keine erfundene Originalanzeige; Seitenwechsel/Schließen bricht ab. Kein automatischer Quellcodespeicher, keine echten privaten Seiten im Test.
- [ ] eBook: lokales PDF/EPUB, Bücherregal, Cover, Aa-Einstellungen/Kapitel, MobileRead mit rechtmäßig frei verfügbarem Testbuch; Discovery Metadaten und Original-Webseite.
- [ ] Einstellungen/Backup: Sprachen nach Neustart vollständig, öffentliches Windows-Backup mit synthetischen Favoriten/Playlists/Logos, Voransicht und Neustart-Wiederherstellung, fehlgeschlagene Eingabe bewahrt Daten, bei mehreren Instanzen sichere Verzögerung. Windows-Backup ist nicht Android-kompatibel. Diagnose standardmäßig aus, bewusst aktivieren, lokal ansehen/Export/Löschen, keine privaten Inhalte oder Klartext-URLs im Diagnoseprotokoll.

## Sprach- und Layoutabnahme

- [ ] Alle zehn Sprachen nach Neustart: Deutsch, Englisch, Arabisch, Französisch, Türkisch, Amharisch, Russisch, Tschetschenisch, Persisch, Lettisch. Sichtbare Beschriftungen, längere Dialogtexte und F-Tasten auf schmalen Fenstern erreichbar; Übersetzungsgüte durch Sprecher prüfen.
- [ ] Arabisch/Persisch: Navigation, dialoge, Menüs in RTL; technische URLs/Quellcode/Dateipfade und Zeitzahlen in lesbarer LTR-Reihenfolge. TV-Zeitleiste chronologisch LTR, Sendername und Titel in gewählter Leseflussrichtung. Commander behält zwei Panes, F-Tastenkürzel, untenliegende Navigation. Dateinamen/Suchbegriffe beliebiger Sprache bleiben möglich. In anderen Sprachen normaler LTR-Fluss.
- [ ] Sprache ändern, Neustarthinweis beachten, App schließen und neu starten; Einstellung muss korrekt bleiben, nicht zu anderer Sprache springen. 
- [ ] Nutzung des neuen Produktnamens erst nach separatem Rebranding. Android: dieselbe installierte Edition (Personal→Personal, Share→Share), gleiche Paket-ID und bisherige Signatur, höherer versionCode, ohne Deinstallation, mit Testdaten. Da beide bisherigen APKs dieselbe App-ID haben, niemals Editionswechsel als Upgrade verwechseln. Windows als entpackte App aktualisieren, Verknüpfungen/Dateinamen prüfen und `%LOCALAPPDATA%/NEBULA/Windows` beibehalten.

## Offene gemeinsame Pakete

- [ ] Personal-Version nur x64; keine privaten Bestandteile in x86/x64/ARM64-Standardbuilds, möglichst schlanker PIN und app-eigener Ordner (kein Versprechen gegen OS-Administratoren/Windows-Verlauf sämtlicher Prozesse). TSL1 nicht für Windows.
- [ ] Gemeinsame Videothek Android/Windows nach dokumentiertem Plan, Android-Browser-Quellcode-Vorschau/Kopie/TXT. Android-Lizenz-/Signatur-/Identitätsdaten bleiben unverändert.
- [ ] Vor dem nächsten Android-Veröffentlichen klären, wie die beiden APK-Editionen auf GitHub verteilt werden sollen. Bestehende Downloads nicht unangekündigt ändern.
- [ ] Abschließende Umbenennung zu Rocky Media Center auf beiden Systemen, danach echte Updates und Stabilität prüfen; keine Umbenennung des Repositories ohne ausdrückliche Anweisung.

- [x] #116: 439 öffentliche +90 Personal-Funktionstests; vier Builds und fünf Artefakte incl. Personal und exakter DJane-Originalgrafik, Standardausgaben ohne private Ressourcen. Private Original-Webseiten als getrennte InPrivate-Sitzungen kompiliert; Android-nahe direkte native Providerverzeichnisse/Streamauflösung bewusst nicht behauptet. Echte private Geräteprüfung offen.
- [x] Abschlusswünsche vom 25.12 20:16 Windows Paket 1: kompakte Einstellungsrubriken Medien (Bücher, M3U-Verwaltung), Radio/TV (TV-Zeitung, Wecker und Sleep-Timer) und App/System (Sprachen, Diagnose, Backup, Über). Bestehende Bedienungen bleiben, einklappbare Rubriken und anklickbare Seiteneinstiege. Ein einziger vorhandener Playlist-Editor wechselt zwischen Live TV und Einstellungen, lokale Listen beim Aufklappen laden, kein automatisches TV-Netzwerk nur zum Verwalten. Gespeicherte M3U umbenennen mit stabiler GUID, aktiver Auswahl, identischer Kanal-/Quellenliste, Favoritenbezug, laufender Wiedergabe und Filter erhalten; Namensprüfung (eindeutig, 1–100 Zeichen), atomare bestehende Speicherung, bei Fehler Original erhalten. 12 neue gleichmäßige Ressourcenschlüssel in 10 Katalogen (522), 5 synthetische Rename-Tests plus 2 statische Rubrik-Prüfungen erwartet 446 Standard+90 Personal. Echte Einstellungen/Touch/TV-Gerätetest offen. Android-Pendants und Videothek folgen. Main bleibt unangetastet.

- [x] #117 verifiziert: 446 öffentliche +90 Personal-Funktionstests, vier Builds, fünf Artefakte incl. Editionstrennung/Originalgrafiken. Windows-Rubriken kompakt, M3U-Umbenennung mit unveränderter GUID/Quellen. Gerätetest offen, Android-Pendant folgt.
- [x] Videothek Paket 1 nach Android handoffs/VIDEOTHEK_PLAN.md: eigenständiger lokaler Windows-Metadatenkern MovieLibrary. Maximal 5000 Filmverweise, 128 eigene Regale, 32 Mehrfachzuordnungen pro Film, 8-MiB-Index. Originalvideos weder kopiert noch gelöscht; Pfad-/Größe-/Zeitstempelidentität, Duplikaterkennung, fehlende/ursächlich geänderte Datei bleibt auffindbar/ausdrückliche Neuverknüpfung setzt alten Wiedergabestand zurück. Bearbeitbare Filmtitel, Sortierung Titel/Hinzugefügt/Zuletzt angesehen, Suche, eigene Regale erstellen/umbenennen/löschen ohne Filmlöschung, Mehrfachzuordnungen, automatische Alle/Weiterschauen-Ansichten und begrenzte echte Player-Positionsdaten nach bestehender DivX-Regel. Vorhandenes titelgleiches Sidecar-Cover erkennen; manuell gewähltes JPEG/PNG-Cover bis 8 MiB separat kopieren, zurücksetzen ohne Original anzurühren. Atomic Metadata-Index, fehlerhafter Index nicht überschrieben; abgebrochene Registrierung erzeugt keine Teilliste. 19 neue synthetische Kernprüfungen, erwartet 465 normale +90 Personal. Keine echten Nutzerdateien bewegt. 
- [ ] Folge-CI, anschließend Holz-Filmregal UI, Cover-Decoderprüfung und Integration vorhandener DivX-Wiedergabe/Resume, lokale Mehrfach-/Ordnerimporte und Geräteabnahme; Android-Pendant danach. Main bleibt unangetastet.
