# NEBULA Windows – Handoff & Projektstatus

> Dieses Dokument ist das verbindliche Arbeitsgedächtnis für die Fortsetzung des Projekts. Bei jeder abgeschlossenen Arbeit wird es aktualisiert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 10.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Aktueller Branch-HEAD:** `af9f55046cfcf84af3c7a6490ee25ef34d825d95` (vor diesem Änderungspaket)  
**CI:** Run #16 (`48587532301`) lief für den vorherigen Stand; der nächste Commit wird ihn voraussichtlich durch den neuen Lauf ersetzen. Run #15 wurde abgebrochen.

---

## 1. Verbindliche Projektregeln

- Ausschließlich auf `development` entwickeln und committen.
- `main` bleibt vollständig unangetastet, außer der Nutzer sagt ausdrücklich: **„Bitte Main überschreiben“**.
- Vor jeder Dateiänderung den aktuellen Branch-Stand sowie Dateiinhalt und SHA abrufen. Updates mit dem aktuellen SHA durchführen.
- Keine Build-, Test- oder Funktions-Erfolge behaupten, die nicht durch CI, Logs oder einen tatsächlichen Test belegt sind.
- Nach jedem Commit den direkten Actions-Link mitteilen: https://github.com/music4ever2026-collab/Nebula_Windows/actions
- Zusammengehörige Änderungen bündeln, damit nicht unnötig viele CI-Läufe ausgelöst werden.
- Windows 10/11, nicht Windows 8/8.1; Zielarchitekturen x86, x64 und ARM64.
- Ressourcenschonend entwickeln, besonders für schwächere Windows-Tablets.
- Android-Projekt bleibt getrennt: https://github.com/music4ever2026-collab/Nebula2026
- Android-Paketname/Application-ID unverändert: `de.firetvstick2k2.nebulastream`.

## 2. Technische Basis

- C# / .NET 10, WinUI 3 / Windows App SDK 1.8.250907003.
- Mindestziel Windows 10 Build 19041.
- Projekt: `src/Nebula.Windows/Nebula.Windows.csproj`.
- CI: `.github/workflows/windows-build.yml`, Matrix für x86, x64, ARM64.

## 3. Multilanguage – verbindliche Vorgabe

Dieselbe Sprachliste wie Android, sichtbar lokalisierte UI-Texte ausschließlich über Ressourcen:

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

Deutsch ist Fallback. Windows-Sprache soll automatisch berücksichtigt werden; eine eigene, persistente Sprachauswahl folgt. Arabisch und Persisch benötigen vollständige RTL-Unterstützung. Alle künftigen Seiten, Dialoge, Einstellungen, Status- und Fehlermeldungen müssen Ressourcen verwenden.

Ressourcenordner: `src/Nebula.Windows/Strings/<locale>/Resources.resw`. Vor diesem Änderungspaket waren neun Sprachen vorhanden; Lettisch fehlte.

## 4. Umgesetzt

### Fundament und CI
- [x] WinUI-3-Grundgerüst mit Start, Live TV, Radio, Musik und Browser.
- [x] CI-Matrix x86/x64/ARM64 und Artefaktpfade.
- [x] Run #4 wurde vom Nutzer als grün bestätigt.

### Lokalisierung – weiterhin in Arbeit
- [x] Android-Sprachliste ausgelesen.
- [x] Erste Ressourcen für neun Sprachen.
- [x] Startdashboard und Navigation auf `x:Uid`-Ressourcen umgestellt.
- [ ] Vollständige Lokalisierung und technische Abnahme.

## 5. Offene Punkte

- [ ] Neuen CI-Lauf für das aktuelle Änderungspaket vollständig abwarten und alle drei Architektur-Jobs prüfen.
- [ ] Prüfen, ob die .resw-Dateien in WinUI 3 korrekt kompiliert und zur Laufzeit geladen werden.
- [ ] Ressourcen-Keys und `x:Uid`-Namen vollständig abgleichen.
- [ ] RTL für Arabisch/Persisch auf Navigation, Layout und Textfluss testen; die neue Code-Grundlage ist noch kein visueller RTL-Test.
- [ ] Windows-Spracherkennung und Deutsch-Fallback verifizieren.
- [ ] Persistente Sprachauswahl in den Einstellungen implementieren.
- [ ] Alle sichtbaren UI-Texte aus XAML/C# in Ressourcen auslagern und Übersetzungen vervollständigen.
- [ ] Responsives, ressourcenschonendes Layout auf Tablet, Maus/Tastatur und Touch prüfen.

## 6. Fahrplan

### Phase A – Fundament
- [x] Projekt-Skelett und Grundnavigation
- [x] CI-Grundlage x86/x64/ARM64
- [ ] Mehrsprachigkeit vollständig und stabil integrieren
- [ ] Responsives, ressourcenschonendes Grundlayout
- [ ] Einheitliche Navigation, Seiten- und Einstellungsarchitektur

### Phase B – Kernfunktionen
- [ ] Einstellungen und persistente Benutzeroptionen
- [ ] Radio-Modul
- [ ] Live-TV-/Playlist-Modul
- [ ] Musikbibliothek und Player
- [ ] Browser-/Streaming-Modul
- [ ] Gemeinsame Wiedergabesteuerung und Medienstatus
- [ ] Fehlerbehandlung, Diagnose und Protokollierung

### Phase C – Funktionsausbau und Android-Abgleich
- [ ] Android-Funktionsumfang systematisch abgleichen
- [ ] Windows-taugliche Umsetzung je Funktion festlegen
- [ ] Formate/Codecs und Gerätefähigkeiten erkennen
- [ ] Lizenz-, Info- und Versionsbereiche
- [ ] Barrierefreiheit, Touch, Maus und Tastatur
- [ ] RTL- und Übersetzungsprüfung über alle Seiten

### Phase D – Qualität und Veröffentlichung
- [ ] Windows-10-/11-Tests
- [ ] x86/x64/ARM64-Tests
- [ ] Leistungstest auf schwächerem Windows-Tablet
- [ ] Stabilitäts- und Regressionstests
- [ ] Installer-/Release-Konzept und Artefakte
- [ ] Dokumentation und Release-Hinweise
- [ ] Veröffentlichung erst nach Abnahme

## 7. Letzter bekannter Git-/CI-Stand

- Vorheriger HEAD: `af9f55046cfcf84af3c7a6490ee25ef34d825d95`.
- Run #15: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48587321296 – abgebrochen, bevor Builds abgeschlossen wurden.
- Run #16: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48587532301 – lief beim letzten Check; x86 im Build, x64/ARM64 im Restore. Wird durch den nächsten Commit voraussichtlich abgelöst.
- Actions: https://github.com/music4ever2026-collab/Nebula_Windows/actions

Frühere Historie: Run #4 wurde vom Nutzer als grün bestätigt. Run #2 scheiterte an NETSDK1134; Run #3 baute alle drei Architekturen, scheiterte aber am Artefaktpfad. Beides wurde danach korrigiert.

## 8. Fortsetzungsroutine

1. Handoff lesen, Branch-HEAD und Actions neu prüfen.
2. Aktuelle Datei-Inhalte und SHAs vor jeder Änderung abrufen.
3. Zusammengehörige Änderung umsetzen und als einen Commit bündeln.
4. CI und relevante Logs prüfen; keine unbestätigten Erfolge abhaken.
5. Handoff mit SHAs, Run-Status, erledigten und offenen Punkten aktualisieren.
6. Nutzer mit Commit- und Actions-Link informieren.

**Nächster Schritt:** CI des aktuellen Pakets abwarten, anschließend Ressourcenauflösung und RTL-Verhalten verifizieren. Danach die persistente Sprachauswahl und weitere UI-Grundlagen umsetzen.
