# NEBULA Windows – Handoff & Projektstatus

> Dieses Dokument ist das verbindliche Arbeitsgedächtnis für die Fortsetzung des Projekts. Bei jeder abgeschlossenen Arbeit wird es aktualisiert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 10.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Aktueller Branch-HEAD beim Erstellen dieses Handoffs:** `809ee07b133c39d62603bef13542686a7e2259fd`  
**Aktueller CI-Status beim Erstellen:** Run #15 (`48587321296`) für diesen HEAD läuft noch (`in_progress`). Noch kein grüner Abschluss bestätigt.

---

## 1. Verbindliche Projektregeln

- Ausschließlich auf `development` entwickeln und committen.
- `main` bleibt vollständig unangetastet, außer der Nutzer sagt ausdrücklich: **„Bitte Main überschreiben“**.
- Vor jeder Dateiänderung den aktuellen Branch-Stand sowie Dateiinhalt und SHA abrufen. Updates mit dem aktuellen SHA durchführen.
- Keine Build-, Test- oder Funktions-Erfolge behaupten, die nicht durch CI, Logs oder einen tatsächlichen Test belegt sind.
- Nach jedem Commit den direkten Actions-Link mitteilen: https://github.com/music4ever2026-collab/Nebula_Windows/actions
- Änderungen in kleinen, nachvollziehbaren Schritten durchführen. Zusammengehörige Arbeiten möglichst bündeln, damit nicht unnötig viele CI-Läufe parallel ausgelöst werden.
- Windows 10 und Windows 11 sind Zielsysteme. Windows 8/8.1 sind ausdrücklich nicht vorgesehen.
- Zielarchitekturen: x86, x64 und ARM64.
- Die Anwendung soll ressourcenschonend laufen, besonders auf leistungsschwächeren Windows-Tablets.
- Android-Projekt bleibt getrennt und unverändert: https://github.com/music4ever2026-collab/Nebula2026
- Android-Paketname/Application-ID nicht verändern: `de.firetvstick2k2.nebulastream`.

## 2. Ziel und technische Basis

NEBULA Windows ist eine eigenständige Windows-Portierung der NEBULA-Medienanwendung. Die Produktidee und die relevanten Funktionen sollen sich an der Android-Version orientieren. Die Windows-Implementierung muss Windows-gerecht, stabil und ressourcenschonend sein.

- Sprache/Framework: C# / .NET 10
- UI: WinUI 3 / Windows App SDK
- Mindestziel: Windows 10, Build 19041
- Windows App SDK derzeit: 1.8.250907003
- Build-Artefakte getrennt für x86, x64 und ARM64
- Projektdatei: `src/Nebula.Windows/Nebula.Windows.csproj`
- CI: `.github/workflows/windows-build.yml`

## 3. Multilanguage – verbindliche Vorgabe

Die Windows-Version wird von Beginn an mehrsprachig aufgebaut. Maßgeblich ist dieselbe Sprachliste wie in der Android-App. Keine fest im XAML oder C# verteilten sichtbaren UI-Texte; Texte gehören in lokalisierte Ressourcen.

Android-Sprachliste aus `app/src/main/res/xml/locales_config.xml`:

1. Deutsch (`de`)
2. Englisch (`en`)
3. Arabisch (`ar`)
4. Französisch (`fr`)
5. Türkisch (`tr`)
6. Amharisch (`am`)
7. Russisch (`ru`)
8. Tschetschenisch (`ce`)
9. Persisch (`fa`)
10. Lettisch (`lv`)

Vorgaben:
- Deutsch ist Standardsprache/Fallback.
- Windows-Systemsprache automatisch berücksichtigen.
- Zusätzlich später eine eigene Sprachauswahl in NEBULA-Einstellungen anbieten; Auswahl speichern und beim nächsten Start anwenden.
- Arabisch und Persisch benötigen korrekte RTL-Unterstützung (Ausrichtung, Layout, Navigation und Textfluss).
- Alle sichtbaren Bereiche lokalisieren: Navigation, Startseite, Dialoge, Einstellungen, Statusmeldungen, Fehlermeldungen, Menüs, Medienmodule, Lizenz-/Info-Bereiche und später hinzukommende Funktionen.
- Neue UI-Funktionen müssen ihre Ressourcen direkt zusammen mit der Funktion erhalten.
- Übersetzungen sollen vollständig und sprachlich geprüft sein; keine stillen deutschen oder englischen Resttexte in anderen Sprachen.

### Bisher angelegte Windows-Ressourcen

Unter `src/Nebula.Windows/Strings/<locale>/Resources.resw` sind beim letzten Tree-Check vorhanden:

- `de-DE`
- `en-US`
- `ar`
- `fr`
- `tr`
- `am`
- `ru`
- `ce`
- `fa`

**Noch fehlend:** `lv` (Lettisch). Die zehnte Sprache darf nicht als fertig gelten, bevor die Ressourcendatei angelegt und geprüft ist.

Die aktuellen Ressourcen enthalten zunächst die Texte für das Grundgerüst/Startdashboard und die Navigation. Das ist noch keine vollständige Übersetzung der gesamten App.

## 4. Bereits umgesetzt

### Grundgerüst und Build-Pipeline
- [x] Repository und `development`-Arbeitsbranch angelegt.
- [x] WinUI-3-/C#-Grundgerüst mit Start, Live TV, Radio, Musik und Browser vorbereitet.
- [x] CI-Matrix für x86, x64 und ARM64 eingerichtet.
- [x] Restore/Build-Aufruf auf Projektdatei korrigiert.
- [x] Architekturabhängige Artefaktpfade korrigiert.
- [x] Nutzer hat Run #4 als grün bestätigt (Build und Artefakt-Upload der drei Architekturen laut damaligem Stand).

### Mehrsprachigkeits-Grundlage – begonnen, noch nicht abgenommen
- [x] Android-Sprachliste aus dem Quellprojekt ausgelesen.
- [x] Windows-Ressourcenordner für neun der zehn Sprachen angelegt.
- [x] Startdashboard-XAML auf `x:Uid`-Ressourcen umgestellt.
- [x] Erste lokalisierte Texte für Navigation, Dashboard, Seitenbezeichnungen und Spracheinstellungen angelegt.

**Wichtig: Diese Lokalisierungsarbeit ist noch nicht fertig und noch nicht als CI-grün bestätigt.** Die aktuelle Änderungskette erzeugte mehrere Commits und CI-Läufe; beim Stand dieses Dokuments läuft Run #15.

## 5. Bekannte offene Punkte / zuerst prüfen

- [ ] Run #15 vollständig abwarten und Logs für x86, x64 und ARM64 prüfen.
- [ ] Fehlende Lettisch-Ressourcen (`lv`) ergänzen.
- [ ] Aktuelle Lokalisierungsimplementierung technisch prüfen. Insbesondere ruft `MainWindow.xaml.cs` `FindName("PageTitle")` auf, während im aktuellen `MainWindow.xaml` kein Element mit diesem Namen vorhanden ist. Die Seitentitel-Anzeige ist daher noch nicht korrekt verdrahtet.
- [ ] Sicherstellen, dass alle Ressourcen durch WinUI 3/Windows App SDK korrekt kompiliert und zur Laufzeit aufgelöst werden.
- [ ] Ressourcen-Keys und `x:Uid`-Namen vollständig auf Übereinstimmung prüfen.
- [ ] RTL-Verhalten für Arabisch und Persisch technisch umsetzen und visuell testen.
- [ ] Automatische Erkennung der Windows-Anzeigesprache mit sauberem Deutsch-Fallback verifizieren.
- [ ] Eigene Sprachauswahl in den NEBULA-Einstellungen implementieren und Auswahl persistent speichern.
- [ ] Alle sichtbaren Texte aus XAML/C# in Ressourcen auslagern.
- [ ] Übersetzungs-Vollständigkeit für alle zehn Sprachen prüfen.

## 6. Grober Entwicklungsfahrplan

Die Reihenfolge ist ein Arbeitsplan. Einzelne Punkte werden erst nach Umsetzung und Prüfung abgehakt.

### Phase A – Fundament
- [x] Projekt-Skelett und Grundnavigation
- [x] CI-Grundlage für x86/x64/ARM64
- [ ] CI für aktuelle Lokalisierungsänderungen erfolgreich abschließen
- [ ] Mehrsprachigkeit vollständig und stabil integrieren
- [ ] Responsives, ressourcenschonendes Windows-Grundlayout
- [ ] Einheitliche Architektur für Navigation, Seiten und Einstellungen

### Phase B – Kernfunktionen
- [ ] Einstellungen und persistente Benutzeroptionen
- [ ] Radio-Modul
- [ ] Live-TV-/Playlist-Modul
- [ ] Musikbibliothek und Player
- [ ] Browser-/Streaming-Modul
- [ ] Gemeinsame Wiedergabesteuerung und Medienstatus
- [ ] Fehlerbehandlung, Diagnose und Protokollierung

### Phase C – Funktionsausbau und Android-Abgleich
- [ ] Android-Funktionsumfang systematisch mit Windows abgleichen
- [ ] Für jede Funktion Windows-taugliche Umsetzung festlegen
- [ ] Unterstützte Formate/Codecs und Gerätefähigkeiten sauber erkennen
- [ ] Lizenz-, Info- und Versionsbereiche entsprechend dem abgestimmten Produktumfang
- [ ] Barrierefreiheit, Tastatur-/Mausbedienung und Touchbedienung
- [ ] RTL- und Übersetzungsprüfung über alle Seiten

### Phase D – Qualität und Veröffentlichung
- [ ] Tests auf Windows 10 und Windows 11
- [ ] Tests x86, x64 und ARM64 (soweit passende Geräte/Runner verfügbar)
- [ ] Leistungstest auf schwächerem Windows-Tablet
- [ ] Stabilitäts- und Regressionstests
- [ ] Release-/Installer-Konzept und Artefakte
- [ ] Dokumentation und Release-Hinweise
- [ ] Release erst nach nachvollziehbarer Abnahme

## 7. Letzter bekannter Git-/CI-Stand

- Letzter bekannter Branch-HEAD: `809ee07b133c39d62603bef13542686a7e2259fd`
- Commit-Nachricht: `Add fa Windows resources`
- Run #15: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48587321296
- Status beim Erstellen: `in_progress` – Ergebnis offen.
- Allgemeine Actions-Übersicht: https://github.com/music4ever2026-collab/Nebula_Windows/actions

Frühere Build-Historie: Run #4 wurde vom Nutzer als grün bestätigt. Run #2 scheiterte an NETSDK1134 beim Restore/Build der Solution; Run #3 baute die drei Architekturen erfolgreich, scheiterte jedoch am Artefaktpfad. Diese Probleme wurden anschließend korrigiert. Aktuelle Statusmeldungen haben Vorrang vor älteren Einträgen und müssen bei jeder Fortsetzung neu geprüft werden.

## 8. Arbeitsweise bei jeder Fortsetzung

1. Dieses Handoff zuerst lesen.
2. Aktuellen Branch-HEAD und Actions-Status abrufen.
3. Prüfen, ob seit dem Handoff neue Commits/Änderungen existieren.
4. Den nächsten offenen Punkt aus Abschnitt 5/6 auswählen.
5. Vor Dateiänderungen Dateiinhalt und SHA frisch abrufen.
6. Kleine, logisch zusammengehörige Änderung umsetzen.
7. CI-Run und relevante Logs prüfen.
8. Dieses Handoff aktualisieren: erledigte Punkte abhaken, neue Erkenntnisse/Fehler/SHAs/Run-Status eintragen.
9. Nutzer mit Commit- und Actions-Link informieren.

**Nächster konkreter Schritt:** Run #15 prüfen, danach die begonnene Lokalisierung vervollständigen und technisch sauber verdrahten – inklusive Lettisch, korrekter Seitentitel, Windows-Spracherkennung und RTL-Basis. Erst danach die Mehrsprachigkeits-Grundlage als abgeschlossen markieren.
