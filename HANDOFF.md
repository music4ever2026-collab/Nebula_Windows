# NEBULA Windows – Handoff & Projektstatus

> Verbindliches Arbeitsgedächtnis. Jeder abgeschlossene Arbeitsschritt und jede Prüfung werden hier protokolliert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 12.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Letzter Code-Commit:** `e8cf61727b1919ba3619c2aa86f8223fb0e96ac5` (Modul-Grundseiten).  
**Letzter bestätigter CI-Lauf:** Run #27 erfolgreich; Windows x86/x64/ARM64 einschließlich Restore, Build und Artefakt-Uploads.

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
- [x] CI-Matrix x86/x64/ARM64.
- [x] Ressourcenordner für alle zehn Sprachen vorhanden.
- [x] Startdashboard mit `x:Uid`-Ressourcen.
- [x] Einstellungsseite und lokalisierter Menüpunkt.
- [x] Sprachwahl-ComboBox mit zehn Sprachen und lokalisierten Namen.
- [x] Sprachwahl wird unter LocalAppData gespeichert; gespeicherte Auswahl wird beim App-Start vor dem Laden der UI-Ressourcen als PrimaryLanguageOverride gesetzt.
- [x] Erste RTL-Flussrichtung für arabische und persische Sprache ergänzt (visuelle Abnahme steht aus).
- [x] Run #17, #18, #20, #22, #23, #24, #25, #26 und #27 erfolgreich. Run #19 wurde durch einen nachfolgenden Commit abgebrochen. Run #21 scheiterte am PowerShell-Parser und wurde durch den Syntax-Fix in `f72c973` behoben.
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.

## 5. Lokalisierungsprüfung – Arbeitsprotokoll

### Run #26 – Validator-Erweiterung bestätigt
- [x] CI bestätigte Objektinitialisierer-Prüfung und Validierung der Seitentitel-Schlüssel.
- [x] Windows x86, x64 und ARM64: Restore, Build und Artefakt-Upload erfolgreich.
- Run #26: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48847229200.
### Ressourcen und XAML
- [x] Zehn Locale-Ressourcendateien vorhanden; XML, doppelte/leere Schlüssel und Schlüsselparität werden geprüft.
- [x] Alle XAML-Dateien unter `src/Nebula.Windows` werden rekursiv eingelesen und als XML validiert.
- [x] XAML-`x:Uid`-Verwendungen, konkrete Ressourceneigenschaften und statische sichtbare Texte werden geprüft.
- [x] Run #22 bestätigt die erste Validator-Fassung; Run #24 bestätigt die erweiterte XAML-Prüfung mit Builds und Artefakt-Uploads für alle drei Architekturen.

### C#-Abdeckung (11.12.2026)
1. Vor Änderungen wurden aktueller Branch-HEAD, Handoff, Validator sowie `App.xaml.cs`, `LanguagePreferenceStore.cs` und `MainWindow.xaml.cs` samt SHAs abgerufen.
2. Bestehende C#-Dateien enthalten ResourceLoader-Aufrufe, die künftig gegen die deutsche Ressourcenbasis geprüft werden sollen.
3. Validator erweitert um:
   - alle C#-Dateien unter dem Projekt rekursiv einzulesen (ohne `bin`/`obj`);
   - String-Schlüssel in `ResourceLoader.GetString("...")` auf Vorhandensein in den Ressourcen zu prüfen;
   - häufige direkte Zuweisungen von String-Literalen an sichtbare UI-Eigenschaften (`Text`, `Content`, `Header`, `PlaceholderText`, `Title`, `ToolTip`) als Lokalisierungsfehler zu melden.
4. Diese Prüfung ist bewusst eine gezielte statische Erkennung häufiger Muster, kein vollständiger C#-Parser. Dynamisch zusammengesetzte Schlüssel und andere UI-APIs benötigen ggf. spätere Ergänzungen.
5. [x] Run #25 bestätigt die C#-Prüfung sowie Restore, Build und Artefakt-Upload für x86, x64 und ARM64. Run #25: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48846142093.
6. [x] Erweiterte Prüfung für C#-Objektinitialisierer und Seitentitel-Ressourcenschlüssel implementiert; Run #26 bestätigt die Prüfung und alle drei Build-Architekturen.

## 6. Navigation und Modul-Grundseiten (11.–12.12.2026)
- [x] Bisherige Navigation zeigte bei Live TV, Radio, Musik und Browser irrtümlich weiterhin das Startdashboard; nur der Seitentitel änderte sich.
- [x] Eigene Modulfläche ergänzt, die bei Auswahl der vier Module angezeigt wird; Startdashboard und Einstellungen bleiben getrennte Ansichten.
- [x] Vier beschreibende Modultexte in allen zehn Ressourcen-Lokalen ergänzt.
- [x] Run #27 bestätigt die Modul-Grundseiten: Restore, Build und Artefakt-Upload für x86, x64 und ARM64 erfolgreich. Run #27: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48850368696.
- [ ] Visuelle Laufzeitprüfung der Navigation und der zehn Sprachvarianten auf Windows 10/11.
- [ ] Echte Funktionen in den Modulflächen aufbauen; die neuen Flächen sind derzeit Platzhalter ohne Wiedergabefunktionen.

## 7. Offene Aufgaben
- [x] C#-Lokalisierungsprüfung durch CI bestätigen (Run #25).
- [x] Erweiterte C#-Prüfung für Objektinitialisierer und Seitentitel-Ressourcenschlüssel durch CI bestätigen (Run #26).
- [ ] Sprachliche Qualität und Vollständigkeit jeder Übersetzung fachlich prüfen; Key-Parität allein garantiert keine korrekte Übersetzung.
- [ ] Laufzeitverhalten der Sprachressourcen und Persistenz auf Windows 10/11 praktisch prüfen.
- [ ] RTL visuell für Arabisch/Persisch prüfen, einschließlich Navigation und Textfluss.
- [ ] Verhalten bei nicht unterstützter Windows-Systemsprache und Deutsch-Fallback verifizieren.
- [ ] Responsive Layout/Touch/Maus/Tastatur prüfen.
- [ ] Radio, Live-TV/Playlist, Musikplayer und Browser/Streaming implementieren.
- [ ] Android-Funktionsumfang abgleichen; Diagnose, Stabilität und Release-Prozess ergänzen.

## 8. Fahrplan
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

## 9. CI-Stand und Links
- Run #27: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48850368696 – success; Restore, Build und Artefakt-Upload für x86, x64 und ARM64.
- Run #26: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48847229200 – success; C#-Validator-Erweiterung sowie x86/x64/ARM64 inklusive Restore, Build und Artefakt-Uploads.
- Run #25: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48846142093 – success; C#-Prüfung und Windows x86/x64/ARM64 inklusive Restore, Build und Artefakt-Uploads.
- Run #24: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48634965857 – success, Lokalisierungsprüfung sowie x86/x64/ARM64.
- Run #23: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48632762783 – success.
- Run #22: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48630533995 – success.
- Run #20: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48613405484 – success.
- Run #18: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48589332437 – success.
- Run #17: https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48588216048 – success.
- Actions: https://github.com/music4ever2026-collab/Nebula_Windows/actions

## 10. Fortsetzung
Run #27 bestätigt die lokalisierten Modul-Grundseiten für Live TV, Radio, Musik und Browser auf x86, x64 und ARM64. Die vier Seiten sind noch Platzhalter ohne Wiedergabefunktionen. Nächster Schritt: die Modulflächen einzeln mit echter Funktionalität ausbauen, beginnend mit der priorisierten Android-Parität. Sprach-/RTL-Laufzeitprüfung bleibt offen. `main` bleibt unangetastet.
