# NEBULA Windows – Handoff & Projektstatus

> Verbindliches Arbeitsgedächtnis. Jeder abgeschlossene Arbeitsschritt und jede Prüfung werden hier protokolliert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 10.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Letzter Commit vor diesem Arbeitsblock:** `8355123a3d667c408d8072f5128dfb74e877c3d8`.  
**Letzter bestätigter CI-Lauf vor diesem Arbeitsblock:** Run #23 erfolgreich auf diesem HEAD.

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
- [x] Run #17, #18, #20, #22 und #23 erfolgreich: alle drei Architektur-Jobs grün. Run #19 wurde durch einen nachfolgenden Commit abgebrochen. Run #21 scheiterte am PowerShell-Parser und wurde durch den Syntax-Fix in `f72c973` behoben.
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.

## 5. Lokalisierungsprüfung – Arbeitsprotokoll
### Vorprüfung und Bestandsaufnahme (10.12.2026)
1. Aktuellen Branch `development` abgerufen. HEAD vor dem Validator-Ausbau: `8355123a3d667c408d8072f5128dfb74e877c3d8`.
2. Aktuellen Inhalt und SHA von Handoff, Build-Workflow, Validator, MainWindow-XAML, App-XAML und Projektdatei vor Änderungen abgerufen.
3. Repository-Baum geprüft: aktuell liegen zwei XAML-Dateien im Projekt (`App.xaml`, `MainWindow.xaml`).
4. Run #23 zum Handoff-Commit geprüft: `completed/success`.

### Erste Automatisierung
- [x] `scripts/validate-localization.ps1` prüft Vorhandensein aller zehn Ressourcen-Dateien, XML-Lesbarkeit, doppelte Schlüssel, leere Werte, Schlüsselparität zur deutschen Basis und XAML-`x:Uid`-Verweise.
- [x] GitHub Actions führt den Validator auf Ubuntu/PowerShell 7 aus. Die drei Windows-Builds starten erst nach erfolgreicher Lokalisierungsprüfung (`needs: validate-localization`).
- [x] Run #22: Validator-Job erfolgreich; anschließend Restore, Build und Artefakt-Upload für x86, x64 und ARM64 erfolgreich.

### Erweiterung der XAML-Abdeckung (10.12.2026)
- [x] Validator so erweitert, dass alle XAML-Dateien unter `src/Nebula.Windows` rekursiv eingelesen und als XML geprüft werden.
- [x] Für lokalisierte Steuerelemente werden konkrete Ressourceneigenschaften geprüft (unter anderem `TextBlock.Text`, `NavigationViewItem.Content` und `ComboBoxItem.Content`).
- [x] Statische sichtbare Texte in `Text`, `Content`, `Header`, `PlaceholderText`, `Title` und `ToolTip` werden auf fehlende `x:Uid`-Zuordnung geprüft; auch direkter innerer XAML-Text wird berücksichtigt.
- [x] Produktname `NEBULA` im Fenstertitel ist als unveränderlicher Markenname ausgenommen.
- [ ] Erweiterter Validator muss durch GitHub Actions ausgeführt werden. Bis dahin ist die Erweiterung implementiert, aber noch nicht CI-verifiziert.
- Hinweis: Der Validator prüft Schlüssel und XAML-Zuordnungen gegen die deutsche Basis; Key-Parität über alle zehn Ressourcen-Lokalen stellt sicher, dass dieselben Schlüssel vorhanden sind. Die sprachliche Qualität wird damit nicht automatisch bewertet.

## 6. Offene Aufgaben
- [ ] Erweiterte XAML-Prüfung durch CI bestätigen.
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
- Run #23: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48632762783 – success, Handoff-Commit auf x86/x64/ARM64.
- Run #22: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48630533995 – success, Lokalisierungsprüfung plus x86/x64/ARM64.
- Run #20: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48613405484 – success, x86/x64/ARM64.
- Run #18: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48589332437 – success, x86/x64/ARM64.
- Run #17: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48588216048 – success, x86/x64/ARM64.
- Actions: https://github.com/music4ever2026-collab/Nebula_Windows/actions

## 9. Fortsetzung
Erweiterte XAML-Lokalisierungsprüfung implementiert; CI-Abnahme steht aus. Danach Übersetzungsqualität und praktische Sprach-/RTL-Laufzeitprüfung angehen. `main` bleibt unangetastet.
