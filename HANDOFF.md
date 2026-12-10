# NEBULA Windows – Handoff & Projektstatus

> Verbindliches Arbeitsgedächtnis. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 10.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Letzter Commit:** Sprachwahl mit Speicherung und Start-Override (CI-Lauf ausstehend).  
**CI:** Run #18 erfolgreich für x86, x64 und ARM64; bestätigt den vorherigen Einstellungsseiten-Commit.

## 1. Verbindliche Regeln
- Ausschließlich auf `development` entwickeln. `main` bleibt unangetastet, außer bei ausdrücklicher Anweisung „Bitte Main überschreiben“.
- Vor Dateiänderungen Branch-HEAD, aktuellen Dateiinhalt und SHA abrufen.
- Keine Builds oder Tests als erfolgreich melden, ohne CI/Logs oder tatsächliche Prüfung.
- Änderungen bündeln; nach Commit Actions-Link nennen.
- Windows 10/11, nicht 8/8.1; x86, x64, ARM64.
- Ressourcenschonend entwickeln, besonders für schwächere Windows-Tablets.
- Android-Projekt bleibt getrennt; Application-ID `de.firetvstick2k2.nebulastream` nicht ändern.

## 2. Technische Basis
C# / .NET 10, WinUI 3 / Windows App SDK 1.8.250907003, Mindestziel Windows 10 Build 19041. CI: `.github/workflows/windows-build.yml`.

## 3. Multilanguage-Vorgabe
Verbindliche Android-Sprachliste: Deutsch (`de`), Englisch (`en`), Arabisch (`ar`), Französisch (`fr`), Türkisch (`tr`), Amharisch (`am`), Russisch (`ru`), Tschetschenisch (`ce`), Persisch (`fa`), Lettisch (`lv`). Deutsch ist Fallback. Windows-Sprache automatisch berücksichtigen; eigene persistente Sprachauswahl folgt. Arabisch/Persisch benötigen vollständige RTL-Unterstützung. Sichtbare UI-Texte ausschließlich über lokalisierte Ressourcen.

## 4. Umgesetzt
- [x] WinUI-Grundgerüst und Navigation.
- [x] CI-Matrix x86/x64/ARM64; Run #4 wurde vom Nutzer als grün bestätigt.
- [x] Ressourcenordner für alle zehn Sprachen vorhanden.
- [x] Startdashboard mit `x:Uid`-Ressourcen.
- [x] Seitentitel-Element korrekt verdrahtet; fehlerhafter `FindName`-Aufruf entfernt.
- [x] Erste RTL-Flussrichtung für arabische und persische Sprache ergänzt (visuelle Abnahme steht aus).
- [x] Run #17 und Run #18 erfolgreich: alle drei Architektur-Jobs grün.
- [x] Einstellungsseite und lokalisierter Menüpunkt.
- [x] Sprachwahl-ComboBox mit zehn Sprachen und lokalisierten Namen.
- [x] Sprachwahl wird unter LocalAppData gespeichert; gespeicherte Auswahl wird beim App-Start vor dem Laden der UI-Ressourcen als PrimaryLanguageOverride gesetzt.
- [x] RTL-Flussrichtung wird anhand der ausgewählten Sprache gesetzt.
- [ ] Neue Sprachwahl-Implementierung durch CI prüfen; Lauf noch ausstehend.

## 5. Offene Aufgaben
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.
- [ ] Key-Parität zwischen allen zehn .resw-Dateien systematisch prüfen.
- [ ] RTL visuell für Arabisch/Persisch prüfen, einschließlich Navigation und Textfluss.
- [ ] Verhalten bei nicht unterstützter Windows-Systemsprache und Deutsch-Fallback verifizieren.
- [ ] Responsive Layout/Touch/Maus/Tastatur prüfen.
- [ ] Radio, Live-TV/Playlist, Musikplayer und Browser/Streaming implementieren.
- [ ] Android-Funktionsumfang abgleichen; Diagnose, Stabilität und Release-Prozess ergänzen.

## 6. Fahrplan
### Phase A – Fundament
- [x] Projekt-Skelett und Grundnavigation
- [x] CI-Grundlage x86/x64/ARM64
- [ ] Mehrsprachigkeit vollständig und stabil integrieren
- [ ] Responsives Grundlayout
- [ ] Einheitliche Navigation/Seiten-/Einstellungsarchitektur

### Phase B – Kernfunktionen
- [x] Erste Einstellungen und persistente Sprachpräferenz
- [ ] Radio
- [ ] Live-TV/Playlist
- [ ] Musikbibliothek/Player
- [ ] Browser/Streaming
- [ ] Gemeinsame Wiedergabesteuerung, Fehlerbehandlung und Diagnose

### Phase C – Funktionsausbau
- [ ] Android-Funktionsumfang systematisch abgleichen
- [ ] Windows-taugliche Umsetzung je Funktion
- [ ] Formate/Codecs und Gerätefähigkeiten
- [ ] Lizenz-/Info-/Versionsbereiche
- [ ] Barrierefreiheit, Touch, Maus und Tastatur
- [ ] RTL- und Übersetzungsprüfung

### Phase D – Qualität und Veröffentlichung
- [ ] Windows 10/11 und x86/x64/ARM64 testen
- [ ] Leistungstest auf schwächerem Windows-Tablet
- [ ] Stabilitäts-/Regressionstests
- [ ] Installer, Artefakte, Dokumentation und Release-Hinweise
- [ ] Veröffentlichung erst nach Abnahme

## 7. Letzter CI-Stand
- Run #18: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48589332437 – success, x86/x64/ARM64.
- Run #17: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48588216048 – success, x86/x64/ARM64.
- Actions: https://github.com/music4ever2026-collab/Nebula_Windows/actions

## 8. Fortsetzung
Sprachwahl-Commit durch CI und Logs prüfen. Danach Ressourcen-Key-Parität automatisiert absichern und die Einstellungsseite responsiv ausbauen. Keine weiteren Commits, solange der aktuelle CI-Lauf läuft.
