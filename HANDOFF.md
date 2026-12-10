# NEBULA Windows – Handoff & Projektstatus

> Verbindliches Arbeitsgedächtnis. Jeder abgeschlossene Arbeitsschritt und jede Prüfung werden hier protokolliert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 10.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Letzter bestätigter Code-Commit vor diesem Arbeitsblock:** `4d6ba80b1a352011df501735e9527bbf12aa3eac` – persistente Sprachwahl.  
**Letzter bestätigter CI-Lauf:** Run #20 erfolgreich für x86, x64 und ARM64.  
**Aktueller Arbeitsblock:** Automatisierte Lokalisierungsprüfung; CI für den neuen Prüfjob ist nach dem Commit abzuwarten.

## 1. Verbindliche Regeln
- Ausschließlich auf `development` entwickeln. `main` bleibt unangetastet, außer bei ausdrücklicher Anweisung „Bitte Main überschreiben“.
- Vor Dateiänderungen Branch-HEAD, aktuellen Dateiinhalt und SHA abrufen.
- Keine Builds oder Tests als erfolgreich melden, ohne CI/Logs oder tatsächliche Prüfung.
- Änderungen bündeln; nach Commit Actions-Link nennen.
- Jeden sinnvollen Arbeits- und Prüfschritt in diesem Handoff protokollieren.
- Windows 10/11, nicht 8/8.1; x86, x64, ARM64.
- Ressourcenschonend entwickeln, besonders für schwächere Windows-Tablets.
- Android-Projekt bleibt getrennt; Application-ID `de.firetvstick2k2.nebulastream` nicht ändern.

## 2. Technische Basis
C# / .NET 10, WinUI 3 / Windows App SDK 1.8.250907003, Mindestziel Windows 10 Build 19041. CI: `.github/workflows/windows-build.yml`.

## 3. Multilanguage-Vorgabe
Verbindliche Android-Sprachliste: Deutsch (`de`), Englisch (`en`), Arabisch (`ar`), Französisch (`fr`), Türkisch (`tr`), Amharisch (`am`), Russisch (`ru`), Tschetschenisch (`ce`), Persisch (`fa`), Lettisch (`lv`). Ressourcenordner: `de-DE`, `en-US`, `ar`, `fr`, `tr`, `am`, `ru`, `ce`, `fa`, `lv`. Deutsch (`de-DE`) ist Fallback. Windows-Sprache automatisch berücksichtigen; eigene persistente Sprachauswahl ist implementiert. Arabisch/Persisch benötigen vollständige RTL-Unterstützung. Sichtbare UI-Texte ausschließlich über lokalisierte Ressourcen.

## 4. Umgesetzt
- [x] WinUI-Grundgerüst und Navigation.
- [x] CI-Matrix x86/x64/ARM64; Run #4 wurde vom Nutzer als grün bestätigt.
- [x] Ressourcenordner für alle zehn Sprachen vorhanden.
- [x] Startdashboard mit `x:Uid`-Ressourcen.
- [x] Seitentitel-Element korrekt verdrahtet; fehlerhafter `FindName`-Aufruf entfernt.
- [x] Erste RTL-Flussrichtung für arabische und persische Sprache ergänzt (visuelle Abnahme steht aus).
- [x] Einstellungsseite und lokalisierter Menüpunkt.
- [x] Sprachwahl-ComboBox mit zehn Sprachen und lokalisierten Namen.
- [x] Sprachwahl wird unter LocalAppData gespeichert; gespeicherte Auswahl wird beim App-Start vor dem Laden der UI-Ressourcen als PrimaryLanguageOverride gesetzt.
- [x] RTL-Flussrichtung wird anhand der ausgewählten Sprache gesetzt.
- [x] Run #17, #18 und #20 erfolgreich: alle drei Architektur-Jobs grün. Run #19 wurde durch einen nachfolgenden Commit abgebrochen.
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.

## 5. Lokalisierungsprüfung – Arbeitsprotokoll
### Vorprüfung und Bestandsaufnahme (10.12.2026)
1. Aktuellen Branch `development` abgerufen. HEAD vor diesem Arbeitsblock: `4d6ba80b1a352011df501735e9527bbf12aa3eac`; Basis-Tree: `5f8ada171ea2b676d502358be38a2375bbd8ca05`.
2. Aktuellen Inhalt und SHA der Handoff-Datei, Build-Workflow, MainWindow-XAML sowie aller zehn `Resources.resw`-Dateien abgerufen, bevor Änderungen vorgenommen wurden.
3. Zehn Ressourcen-Dateien gegen Deutsch (`de-DE`) verglichen: alle zehn enthalten aktuell 37 Schlüssel. Keine fehlenden oder zusätzlichen Schlüssel, keine doppelten Schlüssel und keine leeren Werte festgestellt.
4. Alle 30 `x:Uid`-Verwendungen in `MainWindow.xaml` gegen die deutschen Ressourcen geprüft; für jeden Uid existiert ein passender Schlüssel (`.Text`, `.Content` oder exakter Schlüssel).
5. Die Bestandsprüfung ist eine Momentaufnahme. Sie ersetzt keine laufende CI-Prüfung und bewertet nicht die sprachliche Qualität der Übersetzungen.

### Automatisierung (Korrektur nach statischer Nachprüfung)
- [x] Nach dem ersten Push wurde der PowerShell-Quelltext nochmals auf Parser-Risiken geprüft. Die Interpolation des Variablennamens direkt vor einem Doppelpunkt wurde explizit geklammert (\`${baselineLocale}\`), bevor der maßgebliche CI-Lauf startet.
- [ ] `scripts/validate-localization.ps1` hinzugefügt: prüft Vorhandensein aller zehn Ressourcen-Dateien, XML-Lesbarkeit, doppelte Schlüssel, leere Werte, Schlüsselparität zur deutschen Basis und alle `x:Uid`-Verweise in `MainWindow.xaml`.
- [ ] GitHub Actions um einen einmal pro Workflow ausgeführten Job `validate-localization` auf Ubuntu/PowerShell 7 ergänzt. Die drei Windows-Builds starten erst nach erfolgreicher Lokalisierungsprüfung (`needs: validate-localization`).
- [ ] CI-Ergebnis und Logs nach Commit prüfen; erst danach Automatisierung als CI-bestätigt markieren.

## 6. Offene Aufgaben
- [ ] Lokalisierungsvalidator lokal/CI ausführen und Ergebnis verifizieren.
- [ ] Sprachliche Qualität und Vollständigkeit jeder Übersetzung fachlich prüfen; Key-Parität allein garantiert keine korrekte Übersetzung.
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.
- [ ] RTL visuell für Arabisch/Persisch prüfen, einschließlich Navigation und Textfluss.
- [ ] Verhalten bei nicht unterstützter Windows-Systemsprache und Deutsch-Fallback verifizieren.
- [ ] Responsive Layout/Touch/Maus/Tastatur prüfen.
- [ ] Radio, Live-TV/Playlist, Musikplayer und Browser/Streaming implementieren.
- [ ] Android-Funktionsumfang abgleichen; Diagnose, Stabilität und Release-Prozess ergänzen.

## 7. Fahrplan
### Phase A – Fundament
- [x] Projekt-Skelett und Grundnavigation
- [x] CI-Grundlage x86/x64/ARM64
- [x] Erste persistente Sprachpräferenz und zehn Ressourcen-Lokalen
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

## 8. CI-Stand und Links
- Run #20: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48613405484 – success, x86/x64/ARM64.
- Run #18: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48589332437 – success, x86/x64/ARM64.
- Run #17: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48588216048 – success, x86/x64/ARM64.
- Actions: https://github.com/music4ever2026-collab/Nebula_Windows/actions

## 9. Fortsetzung
Nach dem neuen CI-Lauf zuerst den Job `Validate localization resources` samt Ausgabe kontrollieren. Bei Erfolg alle drei Build-Jobs prüfen. Bei Fehlern Ursache beheben und einen gebündelten Korrektur-Commit erstellen. Anschließend Lokalisierungsabdeckung erweitern und Übersetzungsqualität sowie Laufzeitverhalten getrennt prüfen.
