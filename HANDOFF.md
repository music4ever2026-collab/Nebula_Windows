# NEBULA Windows – Handoff & Projektstatus

> Verbindliches Arbeitsgedächtnis für die Fortsetzung über mehrere Chats hinweg. Nach jedem abgeschlossenen Arbeitsschritt, jeder Änderung und jeder Prüfung wird dieses Dokument aktualisiert. Punkte werden erst abgehakt, wenn Umsetzung und Prüfung tatsächlich erfolgt sind.

**Stand:** 12.12.2026  
**Repository:** https://github.com/music4ever2026-collab/Nebula_Windows  
**Arbeitsbranch:** `development`  
**Geprüfter Code-HEAD vor dem Handoff-Dokumentationscommit:** `2097c899697dbd7f4be58fd3033f8e0d49d3677b`  
**Letzter erfolgreicher CI-Lauf:** Run #28 auf Commit `7f72324f5589e5bdee9bc98e5382c5d4b0b431fe`.  
**Aktueller Code-CI-Stand:** Run #29 auf Code-HEAD `2097c899697dbd7f4be58fd3033f8e0d49d3677b` fehlgeschlagen (Build-Fehler in allen drei Architekturen).  
**Dokumentationsänderung:** Handoff nach vollständiger Branch-Prüfung aktualisiert; keine Quelldateien geändert.

---

## 1. Verbindliche Projektregeln

- Ausschließlich auf Branch `development` entwickeln. `main` bleibt unangetastet, außer bei ausdrücklicher Anweisung „Bitte Main überschreiben“.
- Vor jeder Dateiänderung aktuellen Branch-HEAD, Dateiinhalt und Datei-SHA abrufen.
- Änderungen nachvollziehbar bündeln und mit aussagekräftigen Commit-Nachrichten versehen.
- Nach jeder Änderung GitHub Actions prüfen. Niemals einen Build als grün melden, ohne den tatsächlichen Run zu kontrollieren.
- Dieses Handoff nach jedem sinnvollen abgeschlossenen Schritt aktualisieren: erledigte Punkte abhaken, offene Punkte ergänzen, nächsten Schritt klar benennen.
- Windows 10 (Build 19041) und Windows 11 sind Zielplattformen. Windows 8/8.1 ist laut aktueller Projektentscheidung ausdrücklich kein Ziel.
- Architekturen: x86, x64 und ARM64.
- Ressourcenschonend entwickeln, besonders für schwächere Windows-Tablets.
- NEBULA Windows ist eine eigenständige Windows-Anwendung. Das Android-Projekt bleibt getrennt; dessen Package/Application-ID nicht verändern.
- Keine Funktion als fertig bezeichnen, nur weil Oberfläche oder Platzhalter vorhanden sind. Funktionalität, Fehlerbehandlung und Tests müssen nachgewiesen sein.

## 2. Verbindliche Regel: Localization First

**Mehrsprachigkeit ist eine Entwicklungsanforderung ab dem ersten Baustein – keine spätere Übersetzungsrunde.** Jede neue Funktion wird von Anfang an für alle zehn Projektsprachen angelegt.

### Unterstützte Sprachen
Deutsch (`de-DE`), Englisch (`en-US`), Arabisch (`ar`), Französisch (`fr`), Türkisch (`tr`), Amharisch (`am`), Russisch (`ru`), Tschetschenisch (`ce`), Persisch (`fa`) und Lettisch (`lv`).

### Regeln für jeden neuen Baustein
- Alle sichtbaren Texte müssen über lokalisierte Ressourcen laufen: Navigation, Überschriften, Buttons, Menüs, Tooltips, Dialoge, Bestätigungen, Hinweise, Statusmeldungen, Fehlermeldungen, Validierungstexte und Accessibility-Texte.
- Keine fest eingebauten, nutzerseitig sichtbaren Texte in XAML oder C#.
- Dynamische Meldungen verwenden lokalisierte Vorlagen mit korrekt eingesetzten Parametern; auch Pluralformen und Zahlen-/Datumsformatierung berücksichtigen.
- Jede neue Ressource muss in allen zehn Sprachdateien vorhanden sein. Der deutsche Ressourcenbestand ist die technische Schlüssel-Baseline, nicht automatisch die sprachliche Qualitätsreferenz für jede Formulierung.
- Technische Begriffe, Marken- und Produktnamen sowie Format-/Codec-Bezeichnungen (z. B. DivX, Bluetooth, USB, MP3) bleiben erhalten, wenn eine Übersetzung unüblich, missverständlich oder fachlich falsch wäre.
- Übersetzungen müssen nicht nur Schlüssel-Parität erreichen, sondern inhaltlich korrekt, natürlich und kontextgerecht sein.
- Arabisch und Persisch benötigen vollständige RTL-Unterstützung. Auch gemischte lateinische Fachbegriffe, Zahlen, Dateipfade und Mediennamen müssen lesbar bleiben.
- CI-Prüfung und sprachliche Qualitätsprüfung sind getrennte Anforderungen: Ein bestandener Validator beweist nicht automatisch eine gute Übersetzung.
- Neue Funktionen dürfen erst als lokalisierungsfertig gelten, wenn alle zehn Ressourcenstände vollständig sind und die sichtbaren Texte überprüft wurden.

## 3. Technische Basis

- C# / .NET 10
- WinUI 3 / Windows App SDK 1.8.250907003
- Mindestziel: Windows 10 Build 19041
- Projekt: `src/Nebula.Windows/Nebula.Windows.csproj`
- Solution: `Nebula.Windows.sln`
- CI: `.github/workflows/windows-build.yml`
- Ressourcen: `src/Nebula.Windows/Strings/<locale>/Resources.resw`
- Lokalisierungs-Validator: `scripts/validate-localization.ps1`
- Handoff: `HANDOFF.md`

## 4. Branch-Inventur – Stand 12.12.2026

Der rekursive Git-Tree von `development` wurde geprüft: 38 Einträge insgesamt. Der Branch enthält das Projektgerüst, XAML/C#-Startimplementierung, zehn Sprachdateien, Lokalisierungsvalidator, Workflow und dieses Handoff. Ein separates Testprojekt ist im aktuellen Tree nicht vorhanden.

### Vorhandene Dateien und Bereiche
- `README.md`, `HANDOFF.md`, `Nebula.Windows.sln`
- `.github/workflows/windows-build.yml`
- `scripts/validate-localization.ps1`
- `App.xaml`, `App.xaml.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`
- `LanguagePreferenceStore.cs`
- `Nebula.Windows.csproj`, `app.manifest`
- Zehn `Resources.resw`-Dateien unter den oben genannten Locale-Ordnern.

### Plattform / Build
- [x] Solution-Konfigurationen für x86, x64 und ARM64 vorhanden.
- [x] CI-Matrix für x86, x64 und ARM64 vorhanden.
- [x] CI führt Restore und Release-Build aus und lädt bei Erfolg je Architektur ein Artefakt hoch.
- [x] Run #28 bestätigt den vorherigen Commit `7f72324` für alle drei Architektur-Jobs.
- [ ] Aktuellen Code-HEAD nach Behebung von Run #29 erneut für alle drei Architekturen erfolgreich bauen.
- [ ] Praktische Laufzeitprüfung auf Windows 10 und Windows 11.
- Hinweis: Windows 8/8.1 wird vom aktuellen Projekt ausdrücklich nicht unterstützt.

### Navigation und Oberfläche
- [x] Grundnavigation für Start, Live TV, Radio, Musik, Browser und Einstellungen vorhanden.
- [x] Startdashboard mit lokalisierten Ressourcen vorhanden.
- [x] Einstellungsbereich mit Sprachauswahl vorhanden.
- [x] Grundflächen für Live TV, Musik und Browser vorhanden; diese sind derzeit Platzhalter.
- [ ] Visuelle Prüfung der Navigation und Layouts auf verschiedenen Fenstergrößen, Touch, Maus und Tastatur.
- [ ] Vollständige RTL-Abnahme für Arabisch und Persisch.

### Sprachsystem
- [x] Zehn Locale-Ressourcendateien vorhanden.
- [x] Jede der zehn Ressourcen-Dateien enthält derzeit 41 Schlüssel.
- [x] Schlüssel-Parität im geprüften Stand: keine fehlenden oder zusätzlichen Schlüssel zwischen den zehn Dateien.
- [x] Persistente Sprachwahl wird in `LocalAppData/NEBULA/Windows/language.txt` gespeichert.
- [x] Gespeicherte Sprache wird beim App-Start vor `InitializeComponent()` als `PrimaryLanguageOverride` gesetzt.
- [x] Systemsprachenerkennung mit Deutsch als Fallback ist implementiert.
- [x] Erste RTL-Flussrichtung für Arabisch und Persisch ist implementiert.
- [ ] Sprachqualität aller zehn Sprachen fachlich prüfen.
- [ ] Laufzeitverhalten der Ressourcenauswahl und des Neustarts praktisch prüfen.
- [ ] Fallback für nicht unterstützte Windows-Sprachen praktisch prüfen.
- [ ] RTL einschließlich gemischter Schreibrichtungen, Zahlen, URLs und Fachbegriffe visuell prüfen.

### Radio
- [x] Radio-Oberfläche in `MainWindow.xaml` ergänzt: Suche, benutzerdefinierten Sender hinzufügen, Favoritenbereich, Ergebnisliste, Wiedergabe-Element und Transport-Schaltflächen.
- [x] Radio-Oberfläche enthält bereits mehrere `x:Uid`-Verweise.
- [ ] Oberfläche ist NICHT als funktionsfähig abzunehmen: die referenzierten Event-Handler fehlen derzeit im Codebehind.
- [ ] Radio-Übersetzungsressourcen für alle zehn Sprachen ergänzen.
- [ ] Radio-Datenmodell und Service-Schicht implementieren.
- [ ] Sendersuche, Senderdetails, Favoriten speichern/entfernen, benutzerdefinierte Sender und Wiedergabe implementieren.
- [ ] Lade-, Leer-, Fehler-, Offline- und Wiedergabestatus lokalisieren und testen.
- [ ] Querformat- und Hochformat-Verhalten responsiv prüfen.

### Weitere Module
- [ ] Live TV / Playlist / Streaming implementieren; derzeit Platzhalter.
- [ ] Musikbibliothek und Player implementieren; derzeit Platzhalter.
- [ ] Browser und unterstützte Streaming-Angebote implementieren; derzeit Platzhalter.
- [ ] Gemeinsame Wiedergabesteuerung, Medienzustände, Fehlerbehandlung und Diagnose planen und implementieren.

## 5. Aktueller Lokalisierungs-Validator

Datei: `scripts/validate-localization.ps1`

Der Validator prüft derzeit:
- Vorhandensein der zehn Ressourcen-Dateien.
- Gültiges XML, doppelte Schlüssel sowie leere oder fehlende Werte.
- Schlüssel-Parität gegenüber der deutschen Baseline.
- XAML-XML und bestimmte `x:Uid`-/Ressourcen-Zuordnungen.
- Häufige hartcodierte sichtbare Texte in XAML.
- C#-Aufrufe von `ResourceLoader.GetString("...")` auf vorhandene Schlüssel.
- Häufige direkte und Objektinitialisierer-Zuweisungen sichtbarer UI-Text-Eigenschaften.
- Bestimmte Seitentitel-Ressourcenschlüssel.

### Erkannte Lücke – als Nächstes beheben
Die Prüfung verlangt nicht für jedes lokalisierte XAML-Steuerelement zuverlässig alle tatsächlich benötigten Ressourceneigenschaften. Ein Element kann ein `x:Uid` haben, ohne dass für seine sichtbare Eigenschaft (z. B. `Content`, `Text`, `PlaceholderText`) der passende Schlüssel verpflichtend geprüft wird. Außerdem ist die Erkennung über reguläre Ausdrücke kein vollständiger C#-Parser und deckt nicht jede dynamische UI-Textquelle ab.

- [ ] Validator so erweitern, dass für alle relevanten XAML-Control-Typen die tatsächlich benötigten lokalisierten Eigenschaften geprüft werden.
- [ ] Alle `x:Uid`-Verwendungen systematisch gegen Ressourcenschlüssel und Properties abgleichen.
- [ ] Weitere sichtbare UI-APIs und dynamische Textquellen in C# erfassen.
- [ ] Ausnahmen für bewusst nicht zu übersetzende Marken-/Formatnamen nachvollziehbar und eng begrenzt dokumentieren.
- [ ] Validator mit gezielten Negativtests prüfen: fehlender Schlüssel muss CI rot machen; vollständige Ressourcen müssen bestehen.
- [ ] Validator-Lauf in GitHub Actions für alle künftigen Änderungen verbindlich beibehalten.

## 6. Aktueller Fehler – Run #29

**Run #29:** https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48937583151  
**Commit:** `2097c899697dbd7f4be58fd3033f8e0d49d3677b` – `Add landscape radio module layout`  
**Ergebnis:** failure in x86, x64 und ARM64. Restore erfolgreich; Build fehlgeschlagen; Artefakt-Upload wurde übersprungen.

Die Build-Logs zeigen CS1061: `MainWindow` enthält keine Definitionen für die in `MainWindow.xaml` referenzierten Event-Handler:
- `RadioPlayButton_Click`
- `RadioAddFavoriteButton_Click`
- `RadioPlayPauseButton_Click`
- `RadioStopButton_Click`
- `RadioRemoveFavoriteButton_Click`
- `RadioSearchBox_KeyDown`
- `RadioSearchButton_Click`
- `RadioAddCustomButton_Click`

Es entstehen neun Compilerfehler, weil einige Handler mehrfach referenziert werden. Dies ist ein Codebehind-/XAML-Verbindungsfehler, kein Restore- oder Architekturproblem.

**Wichtig:** Nicht einfach leere Handler hinzufügen, nur um den Build grün zu bekommen. Die Ereignisse müssen sinnvoll und lokalisiert implementiert werden. Falls einzelne Funktionen noch nicht bereit sind, muss die Oberfläche ehrlich als noch nicht verfügbar gestaltet sein, ohne funktionsfähiges Verhalten vorzutäuschen.

## 7. Radio-Lokalisierung – fehlende Ressourcen

Zum aktuellen XAML gehören neue `x:Uid`-Verwendungen, für die die passenden Schlüssel im deutschen Ressourcenbestand und damit auch in den anderen neun Sprachen fehlen. Der aktuelle Stand hat weiterhin nur 41 Schlüssel pro Sprache.

Für die Radio-Oberfläche müssen mindestens die folgenden Ressourceneinträge ergänzt werden (jeweils passende Properties gemäß WinUI-`x:Uid`-Konvention):
- `RadioHeading`
- `RadioSubheading`
- `RadioLandscapeHint`
- `RadioSearchTitle`
- `RadioSearchBox`
- `RadioSearchButton`
- `RadioAddCustomButton`
- `RadioFavoritesTitle`
- `RadioNowPlaying`
- `RadioPlayButton`
- `RadioStopButton`
- `RadioResultsTitle`

Vor dem Ergänzen XAML und Ressourcen erneut direkt aus dem aktuellen Branch lesen und die tatsächlich benötigten Properties bestimmen. Danach alle zehn Sprachen vervollständigen und den verbesserten Validator ausführen.

## 8. CI-Verlauf

- Run #29: [failure](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48937583151) – aktueller Code-HEAD; fehlende Radio-Event-Handler.
- Run #28: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48936814608) – vorheriger Commit; x86/x64/ARM64 erfolgreich.
- Run #27: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48850368696) – lokalisierte Modul-Grundseiten.
- Run #26: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48847229200) – Erweiterung C#-Lokalisierungsprüfung.
- Run #25: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48846142093) – C#-Prüfung.
- Run #24: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48634965857) – erweiterte XAML-Lokalisierungsprüfung.
- Run #23: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48632762783).
- Run #22: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48630533995).
- Run #21: [failure](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48630453441) – PowerShell-Parserproblem; später durch Syntax-Fix behoben.
- Run #20: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48613405484).
- Run #19: [cancelled](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48613140402).
- Run #18: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48589332437).
- Run #17: [success](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/48588216048).

## 9. Nächste Schritte – verbindliche Reihenfolge

1. **Run #29 reparieren:** aktuelle XAML-Event-Handler sauber implementieren; keine bloßen leeren Platzhalter.
2. **Radio-Lokalisierung vervollständigen:** alle fehlenden Radio-Ressourcen für zehn Sprachen anlegen.
3. **Validator härten:** alle XAML-Control-Properties und dynamischen UI-Texte prüfen; Negativtests ergänzen.
4. **CI erneut ausführen:** x86, x64 und ARM64 müssen erfolgreich sein; Logs und Artefakte prüfen.
5. **Radio-Funktionalität bauen:** Datenmodell, Service, Suche, benutzerdefinierte Sender, Favoriten, Wiedergabe und vollständige lokalisierte Status-/Fehlermeldungen.
6. **Sprachqualität und RTL abnehmen:** nicht nur Schlüssel-Parität, sondern reale Darstellung und sprachliche Qualität.
7. **Weitere Module:** Live TV, Musik, Browser – jede Funktion nach Localization-First-Regel.
8. **Qualität und Release:** Laufzeittests, schwächere Geräte, Barrierefreiheit, Installer, Artefakte und Release-Dokumentation.

## 10. Letzter Arbeitsstand / Chat-Übergabe

Bei der letzten Untersuchung wurde der Branch `development` über den rekursiven Dateibaum inventarisiert und die relevanten Projektdateien, zehn Sprachdateien, Validator, Handoff, jüngste Commits sowie Actions-Runs und Fehlerlogs geprüft.

- Es wurden bei der Untersuchung keine Quelldateien verändert.
- Es wurde kein Funktionscode repariert.
- Run #29 ist weiterhin rot.
- Dieses Handoff wurde nach der Prüfung als Dokumentationsänderung aktualisiert.
- Der nächste technische Schritt ist die Reparatur von Run #29.
- `main` wurde nicht verändert.

**Fortsetzung:** Zuerst Branch-HEAD und aktuelle SHAs erneut abrufen. Dann Run #29 anhand der oben dokumentierten Fehler reparieren und parallel die Localization-First-Regeln sowie den Validator umsetzen. Nach jeder abgeschlossenen Änderung dieses Handoff aktualisieren.

## Radio-Modul – Umsetzungsschritt 1 (16.12.2026)

- [x] Fehlende Eventhandler für Suche, Senderwahl, Favoriten, Wiedergabe/Pause und Stop implementiert.
- [x] Radio-Seite in der Navigation separat sichtbar geschaltet.
- [x] Sendersuche über Radio-Browser-API mit begrenzten Treffern, Timeout und HTTP(S)-Validierung ergänzt.
- [x] Eigene HTTP(S)-Stream-URLs können als Sender hinzugefügt werden.
- [x] Favoriten werden lokal in LocalAppData/NEBULA/Windows/radio-favorites.json gespeichert und beim Start geladen.
- [x] Wiedergabe über WinUI MediaPlayer angebunden.
- [ ] Ressourcen für alle zehn Sprachen ergänzen und lokalisierungsseitig validieren.
- [ ] CI für x86, x64 und ARM64 kontrollieren; praktische Wiedergabe auf Windows testen.

Die Radio-Browser-Suche benötigt eine Internetverbindung. Die tatsächliche Erreichbarkeit und Codec-Unterstützung sind noch auf einem Windows-Gerät zu prüfen.


## Radio-Modul – Umsetzungsschritt 2: Android-kompatible Serverermittlung (16.12.2026)

**Referenz:** Android-Repository `music4ever2026-collab/Nebula2026`, Datei `RadioScreen.kt`, SHA `fae903e19e09524220a80f018960c56097c48c00`.

- [x] Radio-Browser-Endpunkte werden dynamisch über `all.api.radio-browser.info` und Reverse-DNS-Namensauflösung ermittelt.
- [x] Stabile Ausweichserver `https://de1.api.radio-browser.info` und `https://all.api.radio-browser.info` bleiben enthalten.
- [x] Jeder Server wird nacheinander versucht; bei Netzwerk- oder HTTP-Fehlern folgt der nächste Endpunkt.
- [x] Suchparameter an Android angeglichen: Name, maximal 60 Treffer, defekte Sender ausblenden, nach Klickzahl absteigend sortieren.
- [x] HTTP-Header ergänzt: User-Agent `NEBULA-Stream/1.0 (Windows)` und `Accept: application/json`.
- [x] Verbindungs-Timeout 10 Sekunden und Antwort-Timeout 15 Sekunden.
- [x] Radio-Datenmodell um Sender-UUID, Sprache, Tags und Favicon erweitert; Metadaten werden mit Favoriten serialisiert.
- [ ] Windows-CI für x86, x64 und ARM64 prüfen.
- [ ] Live-Suche und Wiedergabe auf einem Windows-Gerät praktisch testen.

**Noch offen:** Live TV, M3U-Parser/Quellenaggregation und EPG werden in getrennten Schritten übertragen. Android-Referenzquellen: `https://broadcastatlas.com/data/playlists/DE.m3u`, `https://m3uplayerpro.com/free-streams/de/playlist.m3u` und EPG `https://free-epg.de/api/epg/de.xml.gz`.


## Radio-Modul – CI-Korrektur nach Umsetzungsschritt 2 (16.12.2026)

**Run #36:** https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/49922867398  
**Commit:** `028fa5b7d59f56744b7df36b0aa533555d80eb6c`  
**Ergebnis:** x86, x64 und ARM64 fehlgeschlagen. Restore war in allen Jobs erfolgreich; der Build brach wegen fehlendem Namespace ab.

- [x] Fehlerursache anhand der Build-Logs bestätigt: `SocketException` war in `MainWindow.xaml.cs` nicht auflösbar.
- [x] Fehlenden Import `System.Net.Sockets` ergänzt.
- [ ] Korrektur committen und neuen automatisch ausgelösten CI-Lauf für alle drei Architekturen prüfen.
- [ ] Erst nach grünem CI mit Live-TV-Portierung beginnen.

Kein manueller Build oder Workflow wurde gestartet.

## Live-TV – erster Windows-Port, 23.12.2026

- [x] Run #37 (49925673362) für 5a221e8 erfolgreich. Referenz Nebula2026/development 3ab3e288, MainActivity.kt, M3uParserTest.kt und Epg.kt. Private Sector ausgespart.
- [x] Live-TV-Seite mit beiden Android-Quellen, M3U-Metadaten, HTTPS- und Radio-Filter, Quellenauswahl, Suche nach Name/Gruppe, lokalem Cache und WinUI-Player angebunden. Ein vollständiger Cache wird bei Teilausfall nicht überschrieben.
- [x] Programm auf Abruf für den gewählten Sender, laufende und folgende Sendungen bis 24 Stunden, Ortszeit, XMLTV mit/ohne gzip. Zuordnung über ID, ID ohne Qualitätszusatz oder eindeutigen Anzeigenamen.
- [x] Sieben lokale Prüfungen mit .NET 10 über dotnet run --project tests/LiveCatalog bestanden. Optional drei lokale Dateipfade übergeben (erste M3U, zweite M3U, XMLTV). Stichprobe: 1982 TV-Einträge, 17296 Sendungen, 63 Einträge mit Programm, darunter ZDF und Das Erste. Keine Garantie für Streamverfügbarkeit. XML und Schlüsselgleichheit für zehn Sprachen geprüft (78 Schlüssel).
- [ ] Windows-Build zum Commit kontrollieren. Auf Windows Wiedergabe, Quellenwechsel, Cache bei Netzausfall und RTL-Layout prüfen. Offene Android-Parität: Sprachgruppen, Logos, Import eigener Dateien/URLs, mehrere Playlists, EPG-Zeitraster und weitere Module. Frühere Statuslisten sind historisch.

## Eigene TV-Playlists – 23.12.2026

- [x] Run #38 für f9ca31d erfolgreich auf x86, x64 und ARM64. Referenz MainActivity.kt in Nebula2026/development 3ab3e28.
- [x] M3U/M3U8 aus dem Windows-Dateidialog oder einer HTTP(S)-Adresse, mehrere Listen, Gruppenfilter und Suche. Neue Liste aktivieren, Auswahl speichern, Löschen nach Bestätigung mit Rückfall auf die erste verbleibende Liste oder NEBULA Live TV. Originaldateien bleiben erhalten.
- [x] Lokale JSON-Datei unter LocalAppData/NEBULA/Windows/playlists.json enthält die importierten Streamadressen einschließlich möglicher URL-Parameter. Keine Speicherung der Importadresse als eigenes Feld. Bei defekter Bibliothek keine automatische Überschreibung.
- [x] 13 lokale .NET-Prüfungen bestanden, darunter Persistenz, ungültige Eingaben und Löschen. XML-Schlüsselgleichheit geprüft (86 Schlüssel in zehn Sprachen).
- [ ] Windows-CI zum aktuellen Commit und praktische Prüfung von Dateiauswahl, URL-Import und Wiedergabe. Weiter offen: Logos, Sprachgruppen, EPG-Raster, übrige Module. Private Sector bleibt ausgenommen.

## Medienfilter und Sprachgruppen – 23.12.2026

- [x] Run #39 für 614c1e7 erfolgreich auf x86, x64 und ARM64. Referenz MainActivity.kt (isRadioStream, liveTvLanguage, liveMediaFilter).
- [x] Öffentliches Verzeichnis mit Alle Sender, Fernsehen und Radio. Radio und TV bleiben auch bei gleicher ID getrennt. TV-Sprachgruppen nach Android-Heuristik, Radiogruppen und eigene M3U-Gruppen bleiben erhalten. Die Erkennung ist eine Schätzung anhand der Metadaten.
- [x] 16 lokale .NET-Prüfungen erfolgreich. Referenzlisten mit 3836 zusammengeführten Einträgen inkl. Radio. 100 Schlüssel je Sprache, XML und Schlüsselgleichheit geprüft.
- [ ] Windows-CI zum aktuellen Commit prüfen. Danach Senderlogos (Android-Submodul vendor/tvlogos), EPG-Raster und weitere Module. Windows-Gerätetest ausstehend.

## TV-Logos und EPG-Raster – 23.12.2026

- [x] Run #40 (109cd83) erfolgreich auf x86, x64, ARM64. Referenz Nebula2026/development 3ab3e28, Epg.kt und TvLogoAssets.kt. Kein Private Sector.
- [x] Sechs Stunden ab voller Stunde, Sender und Sendungen durchsuchen, zehn Sender je Seite, Zeitblöcke und Detaildialog mit Kategorie und Beschreibung. Aktiver Sender zuerst, soweit zugeordnet. Programmcache in LocalAppData/NEBULA/Windows, nach einer Stunde beim Öffnen neu laden. Manuelle Aktualisierung möglich.
- [x] Logokatalog mit 188 Dateinamen von cytec/tvlogos, Stand des Android-Submoduls 1efbd36968705eeee28b8a2b317b0322adcf4617. PNG-Abruf bei Bedarf über HTTPS, keine beliebigen Bildadressen aus Playlists. Logo am Player oder Sender im Raster anklicken, Auswahl mit Vorschau lokal speichern oder Automatik wiederherstellen.
- [x] 20 lokale .NET-Prüfungen grün inkl. realem XMLTV-Import als zusätzlicher Stichprobe, XML-Schlüsselgleichheit in zehn Sprachen (104). Abruf ZDF und Das Erste als PNG geprüft.
- [ ] Windows-Build und praktische Bedienung prüfen. Offene Abweichungen: Android hat eine lokale Bildergalerie, individuelle Senderreihenfolge und Sendungsbilder. Weitere Module ausstehend.

### EPG-Buildkorrektur

Run #41 auf f8c0c23 brach in allen drei Jobs im XamlCompiler ab (MSB3073 ohne Detaildiagnose). Neue SymbolIcon-Werte des EPG und des Logo-Platzhalters durch explizite WinUI-FontIcon-Glyphen ersetzt. Folge-Run prüfen.

## EPG-Senderauswahl und Bilder

- [x] Run #42 auf 89d749f erfolgreich auf allen drei Windows-Plattformen. Referenz Epg.kt.
- [x] Suche, Auswahl, Alle/Leeren und Reihenfolge über Sender im EPG-Raster. Speichern in guide-order.json, Abbrechen ohne Änderung. Ohne Auswahl bleibt das bisherige Raster verfügbar.
- [x] XMLTV-Sendungsbilder per HTTPS im Detaildialog, sofern vorhanden. 23 lokale Tests inklusive synthetischer Bilddaten und Positionsgrenzen bestanden, XML und 113 Schlüssel je Sprache geprüft.
- [ ] CI und Windows-Praxistest. Danach Musikbibliothek, Player und weitere Android-Funktionen außer Private Sector.

## TV-Zeitung – stündliche Aktualisierung und Lückenfüllung

- [x] #43 erfolgreich auf x86, x64, ARM64. Android-Ausnahme für TV-Zeitung in Nebula2026/development 45033ac. FreeEPG DE bleibt Hauptquelle. Bei Lücken im Sechs-Stunden-Fenster FreeEPG AT für 575368 → PULS24.at, danach Broadcast Atlas XMLTV per exakter ID oder .de mit Qualitätszusatz. Kein Mischen unterschiedlicher Sprachfassungen. Zusatzeinträge übernehmen keine belegten Zeiträume.
- [x] Quellennachweis im Detaildialog, lokaler Feed-Cache, stündliche Aktualisierung bei geöffnetem Raster und sichtbare Zeilen ohne Vorschau. Quellen: https://free-epg.de/ und https://broadcastatlas.com/about#sources (u. a. Wanwei EPG und © TVmaze, CC BY-SA 4.0).
- [x] Lokale Tests inklusive echter FreeEPG-AT-Datei für PULS 24 und synthetischer Kollisionen bestanden. Keine Garantie für volle Abdeckung. CI zum neuen Commit prüfen. Danach Musik fortsetzen.

## Musikbibliothek und Player

- [x] #44 mit EPG-Ergänzungen für alle drei Architekturen grün. Musik-Referenz NebulaMusicLibraryScreen.kt, NebulaMusicPlayerScreen.kt (3ab3e28).
- [x] Lokale Musiksammlung aus gewählten Ordnern, rekursiver Scan ohne Verzeichnislinks, Metadaten über Windows.Storage, Suchbegriffe, Album/Interpret/Ordner, Favoriten und Playlistverwaltung. Mehrfachauswahl und Android-JSON-Export nebula-playlists v1. Löschen nur aus Listen.
- [x] MediaPlayer mit Transportsteuerung, nächster/vorheriger Titel, Zufall und Wiederholung. Trennung von Musik, Radio und TV bei Wiedergabe. 30 lokale .NET-Tests grün, zehn Sprachen mit 132 Schlüsseln.
- [ ] CI, echte Windows-Dateiauswahl und Wiedergabe, Albumcover, Equalizer, Sleep Timer, Skins und weitere Module prüfen. Nächster Abschnitt Browser.

## Browser-Grundfunktionen und CI-Stand

- [x] #45 Musik erfolgreich auf x86, x64, ARM64. Android-Ausnahme abgeschlossen, Nebula2026 #1474 erfolgreich veröffentlicht. Android ab jetzt wieder reine Referenz.
- [x] NebulaBrowserScreen.kt – WebView2 bei Bedarf, HTTP(S), Google-Suche, Vor/Zurück/Neu laden, Startseite, maximal zehn lokale Favoriten, Löschen nach Bestätigung, Browserdaten separat leeren. Keine Lockerung der Zertifikatsprüfung. Beim Modulwechsel WebView schließen.
- [x] 34 lokale .NET-Tests grün. Ressourcengleichheit für 143 Schlüssel in zehn Sprachen geprüft.
- [ ] Windows-CI und Gerätetest mit WebView2. Offene Punkte: Vollbild, Medienerkennung, unterstützte Streaming-Angebote, weitere Android-Module. Private Sector ausgeschlossen.

## Browser – Medien und Vollbild

- [x] #46 erfolgreich für alle drei Plattformen. WebView2-Vollbild, DOM-Medienübersicht für Audio- und Videoelemente mit Metadaten und bis zu zwölf Treffern. HLS/DASH ohne Download. Direkte Audio-/Videodateien über Windows-Speicherdialog ohne Weitergabe von Anmeldecookies. Keine Auswertung von DRM-Inhalten.
- [x] 37 .NET-Tests grün, 150 Schlüssel je Sprache geprüft.
- [ ] CI, echte Webseiten, Vollbild und Dateispeicherung prüfen. Danach Einschlaftimer und weitere Module.

## Einschlaftimer

- [x] #47 erfolgreich auf x86, x64, ARM64. Referenz NebulaSleepTimer.kt. Timer in Fußzeile, Voreinstellungen 15/30/45/60/90 Minuten, bis 12:55 in Fünf-Minuten-Schritten, Pause/Fortsetzen/Abbrechen. Zustand in sleep.json. Bei Ablauf Radio, Musik, TV und WebView beenden, auf Wunsch App schließen. Bei bereits abgelaufenem Termin nach Neustart kein automatisches Schließen.
- [x] 40 lokale Funktionstests grün, 156 Schlüssel in zehn Sprachen.
- [ ] Windows-CI, Tastaturbedienung und Ablauf mit echter Wiedergabe testen. Windows-Hintergrundverhalten bei Systemstandby ist nicht identisch mit Android AlarmManager.

## DivX – Paket 1: lokaler Windows-Videoplayer (25.12.2026)

- [x] #48 ([Run 51400455403](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51400455403)) zum Sleep-Timer-Commit `aa1a538a5f2cd8c1a869d69a0d9c530e23d89cf9` erfolgreich (Gesamtstatus). Android-Referenz `Nebula2026/development` `90205c72a2deb60cd4195913c57ed4507ac7ce77`, `NebulaDivxScreen.kt`, Quelle nur gelesen. Nutzer beauftragte 25.12. 08:31 die weitere 1:1-Portierung in zusammenhängenden Paketen, **ohne Privatbereich**.
- [x] `VideoLibrary.cs`: nur bewusst ausgewählte Ordner und Dateien; rekursiver Scan lokal im Hintergrund, unterstützte Video-Dateiendungen als Suchfilter, maximal 20.000 Einträge, doppelte Pfade unter überlappenden Roots entfernt, Reparse Points/Hidden/System bei Scan ausgelassen, Abbruch beim Modulwechsel. Liste mit Ordnerfilter/Suche, direkte Mehrfachdateiauswahl, Queue mit Vorherige/Nächste ohne Wrap; Originaldateien bleiben unverändert.
- [x] `MainWindow.Divx.cs` und XAML: eigene DivX-Seite, Windows.MediaPlayer und WinUI MediaPlayerElement mit nativen Transportsteuerungen (Positionsregler, Lautstärke, Wiedergaberate/Zoom nach Plattformfähigkeit). Erst beim Öffnen eines Videos Player/MediaSource, bei Exit/Stop freigeben, verspätete Callback-/Picker-Resultate per Generation/Seitenprüfung abweisen. Gegenseitiger Stop zwischen DivX, Musik, Radio, Live-TV; Einschlaftimer beendet nun auch DivX. Keine Android-Abhängigkeiten, keine neuen externen Pakete. [Microsoft MediaPlayer](https://learn.microsoft.com/en-us/windows/apps/develop/media-playback/play-audio-and-video-with-mediaplayer), [MediaPlayerElement](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.mediaplayerelement), [Picker](https://learn.microsoft.com/en-us/windows/apps/develop/files/using-file-folder-pickers).
- [x] `video.json` in LocalAppData/NEBULA/Windows, ausgewählte Roots und maximal 512 Laufzeitpositionen, Dateiidentität Länge/Änderungszeit gegen falsches Resume, Wiedereinstieg ab >5 s und vor letzten 10 s wie Android; bei Ende entfernen, Positionsupdate alle 15 s und beim Stop. Fehlerhafte Datei nicht überschreiben, keine Cloud/Telemetrie. Lokalisierung aller neuen Texte in zehn Sprachen, unveränderte private/TSL1-/Lizenzbereiche.
- [x] Automatische Push-CI um platformneutrale Tests (x64 einmal je Run) ergänzt, vorhandene Tests beibehalten, neue Testfälle für Dateifilter, Dedup, Queue, Resume-Identität/Dauer, JSON-Roundtrip und korrupte Datei. Keine lokale manuelle Ausführung. Statische XML-Schlüsselparität geprüft.
- [x] #49, Run [51748782389](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51748782389): alle 48 plattformneutralen Regressionstests (inkl. acht Video-Tests) auf x64 bestanden; alle drei Windows-Kompilierungen rot: CS1061, `IsFullWindowButtonVisible` / `IsFullWindowEnabled` fehlen in WinUI 3, anders als UWP. Keine Artefakte. Keine Tests entfernt.
- [x] Korrektur: echter Desktop-Vollbildmodus über bereits beim Browser genutzten `AppWindow.SetPresenter`, DivX-Liste und Navigation im Vollbild ausblenden, sichtbare Vollbild-/Exit-Schaltfläche (zehn Sprachen), normale Pane-/Seitenansicht beim Stop/Verlassen wiederherstellen. Keine neuen Abhängigkeiten. [WinUI 3 MediaTransportControls](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.mediatransportcontrols) / [AppWindowPresenterKind](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindowpresenterkind).
- [ ] Folge-CI für alle drei Architekturen prüfen. Tatsächlicher Windows-Test für Dateiauswahl, Medienformate, Desktop-Vollbild und sichtbaren Exit, Resume, Tastatur/RTL, Wiedergabe/Stop aus Einschlummertimer, Abbruch und Ressourcenfreigabe. WinUI benutzt installierte Windows-Codecs, insbesondere DivX/AVI/MKV je nach Gerät; keine behauptete LibVLC-Codecparität. Androids VLC-Wechsel, Codec-Inventar, Touch-Gesten, PiP und Videothek-Regale (Android selbst erst geplant) noch offen.
- [ ] Folgepakete in [PORT_MATRIX.md](PORT_MATRIX.md): Explorer, eBook-Regal/Reader, Wecker und weitere öffentliche Funktionen; Windows-Plattformalternativen zu Android-spezifischen Widgets. Main und Android unverändert.

## Commander Explorer – Paket 1: Zwei-Fenster-Navigation (25.12.2026)

- [x] #50 ([Run 51749798186](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51749798186), Commit `06ede6f75053612dbf14402d619f04b16d479d6f`): alle 48 plattformneutralen Regressionen auf x64 bestanden, Builds und Artefakte x86/x64/ARM64 erfolgreich. DivX-Vollbildkorrektur kompiliert; Laufzeit/Codecs nicht am Gerät geprüft.
- [x] Android-Lesereferenz `Nebula2026/development` `90205c72a2deb60cd4195913c57ed4507ac7ce77`, `NebulaExplorerScreen.kt`, `handoffs/COMMANDER_EXPLORER_HANDOFF.md`. Keine Änderung am Android-Repo. Wunsch 25.12. 08:53: Smartphone-Querformat / Norton- und Total-Commander-Stil, Navigation **unten**, 08:55 zusätzlich F-Tastenleiste.
- [x] Neues `CommanderLibrary.cs`: ein Verzeichnis je Fenster, keine rekursive Auflistung; Dateiname, Ordner, Größe, Änderungsdatum, Typ, Sortierung (Name/Größe/Datum/Typ) mit Ordnern zuerst, `..` außerhalb der Sortierung, Suche ohne Beachtung der Großschreibung. Reparse Points als Verknüpfungen erkennbar, nicht verfolgen, normale Windows-Zugriffsgrenzen respektieren; Grenze 10.000 Einträge pro Liste und sichtbare Fehler/Teilhinweise. Start beider Fenster im Benutzerprofil, jeweils letztes erfolgreich gelesenes Verzeichnis lokal in `commander.json` gespeichert; kaputten Index nicht überschreiben.
- [x] `MainWindow.Commander.cs` und XAML: zwei gleich große unabhängige Fenster im Android-Farbschema Schwarz/Nachtblau/Neonblau, Quelle/Ziel durch Rahmen + explizite Beschriftung, Auswahl nur im aktiven Fenster, unabhängige Ordner-/Laufwerkswahl, Suche, Sortierung, aktualisieren, Elternordner, Dateiinformation. Explizites Öffnen per Windows-Dateizuordnung (kein eigener Shell-Befehl, keine Android-Zugriffsmechanismen); keine schreibenden Dateifunktionen in diesem Paket. Ladeaufgaben asynchron, pro Fenster maximal ein Auftrag, seitengebundener Abbruch/Schutz vor verspäteten Picker-Ergebnissen. Commander blendet normale Seitennavigation aus, Modul-Navigation bleibt am unteren Fensterrand erreichbar, bei Verlassen Wiederherstellung. F-Tastenleiste: F1 Hilfe, F3 Öffnen, F10 zurück, außerdem Info; echte WinUI-KeyboardAccelerators auf Commander begrenzt. [Launcher](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-the-default-app-for-a-file), [KeyboardAccelerators](https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-accelerators).
- [x] Neue Texte in zehn Sprachen; statischer Schlüsselvergleich. Plattformneutrale Tests für nichtrekursive Liste, Elternordner inkl. Laufwerksgrenze, Suche, Sortierung, Auflistungsgrenze, Datei-Revalidierung, Abbruch, fehlende Ordner und unabhängige Einstellungen; bestehende Tests unverändert, Ausführung nur automatische Push-CI.
- [ ] Folge-CI und echte Geräteprüfung (Maus, Touch, Tastatur/F-Tasten, Ordnerwechsel, Speicherentzug/Zugriffsfehler, RTL, Skalierung/kleines Fenster, Dateiöffnen), nicht als getestet behaupten.
- [ ] Paket 2: F2 Umbenennen, F5 Kopieren, F6 Verschieben (erst nach vollständiger Zielkopie Quellen entfernen), F7 neuer Ordner, F8 Löschen mit klarer Bestätigung und möglichst Papierkorb. Sichere Einzel-Namen, keine Überschreibung ohne bewusste Auswahl, Schutz vor Selbst-/Unterordnerkopie und Links, Abbruch und Rücknahme ausschließlich neu angelegter Teilziele, Quelle/Ziel während Operation festhalten. Danach Archivfunktionen lizenzsicher nach Android-Vorlage. Keine SAF/iADB-/Privatbereich-/Lizenzänderung.
- [ ] Nutzer 25.12. 08:57 ausdrücklich: Videothek ganz am Ende **in beiden Systemen**, Android bis dahin reine Lesereferenz. Vorhandener [Android-Plan](https://github.com/music4ever2026-collab/Nebula2026/blob/development/handoffs/VIDEOTHEK_PLAN.md) geprüft (Blob `5dee7556f5cc19a7972d9d36d2e1fd6bbffb2822`): Filmregale, Dateiauswahl/Ordner, vorhandene/manuelle Cover, Titel, Resume, Sortierung, eigene Regale, Alle Filme/Weiterschauen, nur Metadaten entfernen, Originaldateien unverändert und offline. Erst nach Portierung und Stabilitätsprüfung umsetzen, bis dahin Android nicht beschreiben.

### CI-Korrektur Commander Paket 1

- [x] #51 [Run 51751464981](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51751464981), Commit `b29dd1875e5fca19de5ad44691fd46b992dc918f`: alle 62 Regressionen auf x64 bestanden (14 neue Commander-Tests); alle drei Builds rot. Konkrete Ursache CS1503 in `BuildCommanderPane`: WinUI `Grid.SetRow` erwartet `FrameworkElement`, Hilfsparameter war `UIElement`. Ausschließlich Parametertyp korrigiert, alle Aufrufer sind FrameworkElements. Keine Tests entfernt oder abgeschwächt. Kein manuell gestarteter Build.
- [ ] Folgebuild x86/x64/ARM64 und Artefakte verifizieren, Gerätetest bleibt offen.

## Commander Explorer – Paket 2A: sichere Kopierbasis, F2/F5/F7 (25.12.2026)

- [x] #52 ([Run 51752344295](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51752344295), Commit `860111c70ea61e7fb8aad06d6ad6b64127e1d7fd`): 62 Regressionen auf x64 (14 Commander) und alle drei Windows-Kompilierungen/Artefakte erfolgreich. Reale GUI-Prüfung offen.
- [x] `CommanderFileOperations.cs`: F2 Umbenennen und F7 Ordneranlage nur im aktiven Fenster, keine Überschreibung; Windows-Namen (auch DOS-Sondernamen, Pfadtrenner, ADS-Doppelpunkt, abschließender Punkt/Leerzeichen), Groß-/Kleinschreib-Kollisionen, absoluter direkter Pfad, erneute Prüfung der Auswahl und Reparse-Point-Schutz inkl. Vorfahren. Ordner exklusiv mit CreateDirectoryW; reine Groß-/Kleinschreibungsänderung wird derzeit als Konflikt behandelt.
- [x] F5 Kopieren: eingefrorene Quelldateien/-ordner und Zielpfad; ausdrücklicher Dialog mit Quelle/Ziel/Anzahl und Auswahl. Begrenzte rekursive Vorprüfung (256 Wurzeln, 20.000 Einträge, 64 Ebenen; keine Links/Reparse Points, kein Kopieren in sich/Unterordner, kein Zielkonflikt/Überschreiben; echte Windows-Volume-GUID-Pfade per Verzeichnishandle gegen Laufwerksalias/kurze Pfade, Netzwerkprovider ohne verlässliche lokale Volume-ID werden abgewiesen). Ausgewählte Wurzeln zunächst vollständig in exklusiven temporären Zielordner kopieren, via OS File.Copy und SHA-256 der regulären Dateiinhalte verifizieren; Quellmanifest nochmals prüfen, erst danach konfliktfrei per Move im Ziel veröffentlichen. Originale bleiben stets unberührt. Bei Fehler/Abbruch gezielt nur bekannte Teilziele im temporären Ordner entfernen, niemals fertige Zielkopien oder vorher vorhandene Ziele anfassen. Teilabschluss und ggf. verbliebener temporärer Pfad werden gemeldet. Keine Garantie für kopierte ACLs/Spezialmetadaten oder Schutz vor gleichzeitigen externen Dateisystemänderungen; recheck vor Veröffentlichung. Dateikopie selbst kann unter Windows erst am Ende der laufenden Datei abgebrochen werden; Prüfschleifen brechen blockweise ab.
- [x] `MainWindow.CommanderActions.cs`, F2/F5/F7 als anklickbare Schaltflächen und echte auf den Commander begrenzte KeyboardAccelerators. Dialoge standardmäßig Abbrechen; keine parallelen Benutzeraktionen während Dateiarbeit, Abbruchknopf, beide Fenster anschließend aktualisieren; AppWindow-Schließen während Auftrag versucht kontrollierten Abbruch. Alle neuen UI-Texte in zehn Sprachen, statischer Schlüsselvergleich.
- [x] Automatische Regressionen für ungültige Namen, Kollision, Umbenennen, Selbstkopie, Reparse-Auswahl, Vorprüfung, Abbruch/Staging-Rollback, vollständige verschachtelte Kopie und veränderte Quelle/Ziel. Nur synthetische temporäre Testdateien; keine manuell gestarteten Tests.
- [ ] Folge-CI verifizieren. Danach Paket 2B: auf geprüfter Kopierbasis F6 Verschieben (erst nach vollständiger Zielkopie und erneuter Quell-/Zielprüfung Quellen entfernen; keine Löschung bei Teilkopie), F8 Papierkorb (Bestätigung, kein stilles permanentes Löschen). Löschpfade bewusst noch nicht implementiert.
- [ ] Realer Windows-Gerätetest inkl. Maus/Tastatur/Touch, Abbruch bei großen Dateien, USB, fehlende Berechtigungen, konkurrierende Änderungen. Danach Archive. Android bleibt Lesereferenz, Privatbereich ausgeschlossen. Videothek bleibt gemeinsames letztes Paket.

## Commander Explorer – Paket 2B: F6 Verschieben und F8 Papierkorb (25.12.2026)

- [x] #53 ([Run 51753787255](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51753787255), Commit `b514522c67500f382b795ffcd1eada7c9080429d`): 76 Regressionen (14 neue Dateifunktionsprüfungen), drei Builds/Artefakte erfolgreich. F2/F5/F7 kompiliert. Keine GUI-/Gerätefreigabe.
- [x] F6/F8 in klassischer anklickbarer, auf Commander begrenzter F-Tastenleiste. Beide zeigen genaue Quelle, bei F6 Ziel, Auswahl und Hinweis auf Papierkorb/Abbruch; Standardaktion Abbrechen. Keine Operation auf `..`, Verknüpfungen, Reparse Points oder geänderte Auswahl. Quelle bei Papierkorboperation zunächst auf lokale feste Datenträger begrenzt; auf anderen Quellen F5 möglich, F6/F8 werden ohne Löschung abgewiesen. Kein stiller permanenter Fallback. Wenn Windows trotzdem endgültiges Löschen anbietet, Nutzer im ersten Dialog ausdrücklich zum Abbrechen aufgefordert.
- [x] F6: Auswahlsnapshot vor Kopieren, vorhandene sichere Kopierbasis, dann sämtliche veröffentlichten Zielkopien erneut vollständig gegen Quellmanifest/Dateigröße/SHA-256 prüfen. Erst nach vollständigem Erfolg und erneutem Quellsnapshot darf Shell-Callback Originale in Papierkorb verschieben. Vor jedem vom Shell-Vorgang gemeldeten Item neuer Vergleich von exaktem Pfad, Auswahl, Manifest und für F6 zugehörigem Zielinhalt. Fehler/Abbruch vor Shell nie eine Quelllöschung; bereits veröffentlichte Zielkopien niemals entfernen. Teilabschluss / nicht bestätigter Zustand sichtbar.
- [x] `CommanderRecycle.cs`: Windows Shell `IFileOperation` auf eigenem STA-Thread, Owner-HWND, FOF_ALLOWUNDO, FOF_NO_CONNECTED_ELEMENTS, FOF_WANTNUKEWARNING, FOFX_RECYCLEONDELETE und FOFX_ADDUNDORECORD. Kein Bestätigungs-/Fehlerdialog unterdrückt, kein Elevation-Flag, kein direkter File.Delete/Directory.Delete für Nutzerquellen. COM-Sink verlangt TSF_DELETE_RECYCLE_IF_POSSIBLE, exakt erwartetes Item (keine unerwarteten Unterobjekte) und unveränderte Auswahl; Veto bei Abbruch/Fehler/nicht bestätigtem Recycling. PostDeleteItem bestätigt nur bei Erfolg und von Shell geliefertem Papierkorbobjekt; nach Operation tatsächlichen Quellbestand prüfen, bestätigte Papierkorbobjekte, entfernte Pfade und verbleibende/unklare Quellen getrennt zählen. Kein Versprechen der Shell-Recycle-Laufzeit vor Gerätetest. ABI geprüft gegen [Windows SDK IDL](https://github.com/microsoft/win32metadata/blob/main/generation/WinSDK/RecompiledIdlHeaders/um/ShObjIdl_core.idl), [IFileOperation](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ifileoperation), [Flags](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifileoperation-setoperationflags), [PreDeleteItem](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifileoperationprogresssink-predeleteitem).
- [x] Neue synthetische Regressionen: Snapshot/ungültige Auswahl, fehlendes/beschädigtes Ziel, erfolgreiche Verifikation vor simuliertem Rückruf, keine Löschung bei Cancel/Stale, Veto-Regel & unvollständige Statuswerte. Kein tatsächlicher Shell-Löschtest; vorhandene CI-Tests unverändert.
- [ ] Folge-CI, realer Windows-Gerätetest mit bewusst angelegten Testdateien/Ordnern, Papierkorb und Wiederherstellung, vollständige/partielle Verschiebung, Abbruch, keine Bin-Unterstützung; keine Root-/Netzwerk-/USB-Quelllöschung. Danach Archiv-Paket. Android weiterhin Lesereferenz, Privatbereich ausgeschlossen. Videothek bleibt gemeinsames letztes Paket.

## Commander Explorer – Paket 3A: ZIP-Archivierung (25.12.2026)

- [x] #54 ([Run 51755425683](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51755425683), Commit `83ad33fcc3b932fe6225383635bca900c33b4048`): 87 Regressionen (11 neue Guard-/Simulationsfälle) und Builds/Artefakte x86/x64/ARM64 erfolgreich. Echter Shell-Papierkorb-/Wiederherstellungstest noch offen; nicht als durchgeführt behauptet.
- [x] Android `Nebula2026/development` `90205c72a2deb60cd4195913c57ed4507ac7ce77`, `NebulaExplorerArchive.kt` und öffentliche Archiv-UI gelesen: ZIP/ZIP4J (auch AES-256), 7z/LZMA2 (Erstellung unverschlüsselt, Entpacken mit Passwort) sowie RAR-Entpacken. Android nur Referenz. Paket 3A absichtlich zuerst Windows-eigenes unverschlüsseltes ZIP (store/deflate) ohne Abhängigkeit; weitere Formate nicht vortäuschen.
- [x] `CommanderZip.cs`: zentrale ZIP-/ZIP64-Endstruktur vor ZipArchive-Eintragstabelle prüfen, einzige Disk, tatsächlicher Header-/Eintragsabgleich, max. 20.000 Einträge/Verzeichnispfade, 64 Ebenen, max. 64 MiB Zentraltabelle, 8 GiB entpackte Summe, zusätzlicher Expansionswächter bei sehr stark komprimierten großen Einträgen, freie Zielkapazität mit 128 MiB Reserve. Verschlüsselung, nicht unterstützte ZIP-Methoden, mehrteilige ZIPs und unklare Strukturen vor Ausgabe ablehnen.
- [x] Alle Pfade Windows-sicher: keine absoluten Pfade/Traversal/ADS/Gerätenamen/ungültigen Namen, keine Reparse-/Link-/Spezialdatei-Metadaten, keine Fallfaltungs- oder Datei-/Ordnerkollisionen (inkl. impliziter Eltern). Nur reguläre Daten je Eintrag mit exakter Längen-/CRC32-Kontrolle in begrenzten Blöcken schreiben, keine Ausführung extrahierter Dateien. Entpacken zuerst in exklusiven temporären Zielordner, dann konfliktfrei unter bewusst gewähltem neuem Ordnernamen veröffentlichen, nie in vorhandene Ordner mischen.
- [x] Packen: direkte Auswahl und Verzeichnisbaum aus Commander-Snapshot erneut prüfen, no reparse links, nicht innerhalb des gewählten Quellordners packen. Staging-ZIP exklusiv, Stufen 0–9 pragmatisch auf vier .NET-Kompressionslevel abgebildet; leere Dateien/Ordner erhalten. Fertiges ZIP durch erneutes Öffnen, Anzahl, Größe und CRC32 aller Einträge gegenprüfen; erst dann veröffentlichen (kein Überschreiben). Abbruch blockweise und nur eigene temporäre Pfade löschen; verbleibende Temp-Pfade melden; Originale immer unverändert. Kein Anspruch auf ACL-/Spezialmetadaten-Parität.
- [x] `MainWindow.CommanderArchive.cs`: Alt+F5 Packen und Alt+F9 Entpacken (Maus und scoped KeyboardAccelerators), Quelle/Ziel/Auswahl/Name/Kompression im Bestätigungsdialog, Standard Abbrechen, Fortschritt, Stop, Fensterrefresh. Entpacken nur eine ZIP-Datei, Ziel eigener neuer Ordner. Zehn UI-Sprachen, 236 Schlüssel je Sprache statisch abgeglichen. Zusätzliche synthetische ZIP-Roundtrip-, ZIP64-, Pfad-, Konflikt-, CRC-, Count-/Expansions- und Abbruchfälle in bestehender CI-Regression. Keine manuelle Ausführung.
- [ ] Folge-CI, echter Gerätetest mit Android/Windows ZIPs, größeren Dateien, Stufen, Maus/Touch und Abbruch. Paket 3B: AES-ZIP und 7z/RAR nach geprüften MIT/lizenzkompatiblen Bibliotheken, aktuelle Version und ARM64-Build prüfen; mögliche Kandidaten [SharpZipLib](https://github.com/icsharpcode/SharpZipLib) und [SharpCompress](https://github.com/adamhathcock/sharpcompress/blob/master/docs/FORMATS.md). Noch keine Abhängigkeit hinzugefügt; nicht als umgesetzt kennzeichnen. Formatwächter für verschlüsselte/weitere Archive vorab prüfen, keine Passwörter speichern, keine unerwünschte Dateiextraktion. Danach weitere öffentliche Module.

### CI-Korrektur Paket 3A (#55)

- [x] #55 [Run 51757038580](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51757038580), Commit `e9ecc5614470c3e882f66b5d48d93b41c1da638f`: x86/ARM64 kompiliert erfolgreich. x64-Pflichtregression abgebrochen, bevor ZIP-Tests erreicht wurden. Vorheriger Commander-Kopiertest stoppte in `SelectedPath` mit „Selection changed; refresh“ am synthetischen Ordner `Album`. Kein behaupteter ZIP-Testerfolg. Windows-Auflistung kann Zeitstempel vorab cachen; [Microsoft-Dokumentation](https://learn.microsoft.com/dotnet/api/system.io.filesysteminfo.lastwritetimeutc) empfiehlt `Refresh()`. Commander-Verzeichnisliste aktualisiert Metadaten deshalb ausdrücklich; echte Auswahl-/Manifestprüfung bleibt streng unverändert. Synthetische Kopier-, Verschiebe- und ZIP-Fixtures setzen nach dem Erstellen der Testdateien deterministische Zeitstempel. Neuer Negativtest verändert einen Ordnerzeitstempel und erwartet weiterhin Ablehnung. Keine Tests entfernt/abgeschwächt.
- [ ] Folge-CI vollständig verifizieren. Nutzer 25.12. 09:48 bat darum, danach die Windows-Portierung kurz anzuhalten, um eine kleine Korrektur an Nebula2026 vorzunehmen; Details werden separat geklärt. Bis dahin Android nicht beschreiben, Main und Privatbereich unverändert.

## Commander Explorer – Paket 3B: AES-Passwort-ZIP (25.12.2026)

- [x] #56 ([Run 51757998994](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51757998994), Commit `2854c47d863a5d069a8ba6871cc155a61fb1675d`): alle 108 Regressionen, einschließlich 20 ZIP-Prüfungen und Metadatenänderungs-Negativtest, x86/x64/ARM64 und Artefakte erfolgreich. Realer Windows-Gerätetest offen. Android-Scrollkorrektur separat erledigt (#1476, Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`, Personal/Share erstellt; Nutzer 10:02 Gerätetest der Scrollkorrektur erfolgreich bestätigt); Nutzer 09:53 bittet ausdrücklich um Fortsetzen des Windows-Portings. Android wieder Lesereferenz.
- [x] SharpZipLib genau Version 1.4.2 (MIT) aus [NuGet](https://www.nuget.org/packages/SharpZipLib/1.4.2), verwalteter .NET-6-Build ohne zusätzliche Laufzeit-Abhängigkeiten für .NET 10; Original-Lizenz in THIRD_PARTY_NOTICES und Build-Ausgabe aufnehmen. Keine Änderung der NEBULA-Lizenz oder der Lizenzierung. [Upstream](https://github.com/icsharpcode/SharpZipLib/tree/v1.4.2).
- [x] `CommanderAesZip.cs`: optionales ZIP-Passwort, AES-256 beim Schreiben aller regulären Dateien (auch leere Dateien); AES-128/192/256 AE-1/AE-2 lesen. Keine stille unverschlüsselte Ausgabe bei Passwort; nur unverschlüsselte Verzeichniseinträge, Dateinamen im ZIP sichtbar. Passwort nur im laufenden Dialog/Auftrag, kein Speichern oder Logging; beim Packen Passwortwiederholung prüfen. Keine Garantie für Zurücksetzen jeder verwalteten Passwort-String-Kopie im Speicher.
- [x] Wiederverwendete Sicherheitsgrenzen aus Paket 3A, mit strengem AES-Extra-Header- und zentral/lokal-Abgleich (Method 99, Version/Stärke/Store/Deflate); keine ZipCrypto-/Split-/Spezialmethoden. Vor Ausgabe sämtliche AES-Einträge entsprechend [WinZip AES-Spezifikation](https://www.winzip.com/en/support/aes-encryption/) über authentifizierte verschlüsselte Bytes prüfen: PBKDF2/HMAC-SHA1 standardkonform, fester Zeitvergleich, temporäres Schlüsselmaterial nullen. Verschlüsselung/Entschlüsselung selbst verbleibt vollständig in SharpZipLib. AE-1 CRC verpflichtend, AE-2 MAC und Länge; beim eigenen Packen außerdem CRC aus Originalstream mit entpacktem Readback vergleichen. Dateinamen und ZIP-Header sind bei diesem interoperablen Format nicht verschlüsselt/authentifiziert; kein Hochsicherheitstresor. Passworteingabe leer nutzt weiterhin die unveränderte unverschlüsselte ZIP-Funktion; falsch/nicht vorhanden/ungültig verschlüsselt Ausgabe vorzeitig ablehnen. Staging, Sicherheitsgrenzen, Abbruch, keine Überschreibung oder Löschung von Originalen.
- [x] Zehn weitere synthetische AES-Checks: Unicode-Passwort/Roundtrip, AES-256 für alle bisherigen Dateien, falsches/fehlendes Passwort, manipuliertes MAC, Zielkollision, Abbruch beim Packen und Entpacken, Klartextarchiv nicht als AES behandeln. Automatische CI muss noch laufen. 240 Ressourcenschlüssel je Sprache, statisch abgeglichen.
- [ ] Folge-CI und reale Android/Windows-Interoperabilität mit ZIP4J prüfen. 7z/LZMA2 und RAR-Entpacken im nächsten Archivpaket mit lizenzgeprüfter Bibliothek oder nachgewiesener Plattformunterstützung, danach weitere öffentliche Module.
- [x] Neuer Nutzerwunsch 25.12. 09:57: später eigene Windows-Personal-Version nur für x64, drei normale Windows-Builds bleiben ohne Privatbereich; bewusst schneller ausgeblendeter App-Ordner mit PIN und internen Viewern, keine eigenen privaten Verlaufseinträge, keine absolute Spurenfreiheits-/Verschlüsselungsgarantie, kein Komplettcontainer/Repacking. Als separates späteres Konzept in [PERSONAL_WINDOWS_PLAN.md](PERSONAL_WINDOWS_PLAN.md) dokumentiert, **keine Implementierung** in diesem Paket.

## Commander Explorer – Paket 3C: 7z und RAR (25.12.2026)

- [x] #57 ([Run 51759825261](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51759825261), Commit `3d86f21c4edbcee226001bcd6813965d175e3366`): 118 Regressionen und alle drei Windows-Kompilierungen/Artefakte erfolgreich, einschließlich zehn AES-ZIP-Prüfungen. Echter Gerätetest und ZIP4J-Interoperabilität offen.
- [x] SharpCompress exakt 0.50.12, MIT-Lizenz ([NuGet](https://www.nuget.org/packages/SharpCompress/0.50.12), [Upstream](https://github.com/adamhathcock/sharpcompress/tree/0.50.12)); Original-Lizenz beigefügt und in die Build-Ausgabe übernommen. Keine Änderung der NEBULA-Lizenz. 
- [x] `CommanderSevenZipGuard.cs` prüft Signatur, Header-CRC, physische Grenzen, Metadaten-/Wörterbuchgrößen, Stream-/Coder-/Entry-Anzahl und zulässige Coders vor Bibliotheksöffnung. Komprimierte Header nur innerhalb fester Grenzen; verschlüsselte Header, externe Metadaten, BCJ2/komplexe Mehrstrom-Coders, mehrteilige/SFX-Archive und andere nicht sicher unterstützte Varianten ablehnen.
- [x] `CommanderOtherArchives.cs`: 7z-Schreiben (unverschlüsselt, LZMA2, Level 1–9 auf begrenztes Wörterbuch/Kompressionsparameter abgebildet; kein Store-Level 0). Erneutes Lesen mit Größen-/CRC-Abgleich der Originale vor Veröffentlichung. Lesen von unterstützten 7z-Archiven, Passwortdaten nur mit prüfbarem CRC; RAR4/RAR5-Entpacken unverschlüsselt, keine RAR-Erstellung. Keine Garantie für Authentizität des CRC-basierten 7z-Formats. Gemeinsame Sicherheitsgrenzen für Pfade, Dateitypen, Kollisionen, Dateianzahl, Expansion, Staging, Abbruch, keine Überschreibung, Originale unverändert; keine Ausführung entpackter Dateien. Alt+F5/Alt+F9 mit Formatauswahl; zehn Sprachkataloge statisch auf 244 Schlüssel abgeglichen.
- [x] Neun zusätzliche synthetische Regressionen: 7z Roundtrip und komprimierte Metadaten, unsichere Pfade/zu große Header, Abbruch, RAR4-Store-Fixture mit Traversal- und CRC-Negativfällen. Automatische CI und reale Windows-/Android-Archivtests noch offen. Keine vollständige Formatparität behaupten.
- [ ] Folge-CI prüfen; danach nächstes öffentliches Modul eBook/Reader anhand Android-Referenz und aktuellem Windows-HEAD.
- [x] Nutzerwunsch 25.12. 10:04: Verbesserung der Video-Dateiliste im versteckten Android-Bereich später, nach Windows-Portierung, auch für Personal-Windows vorgesehen; Details in [PERSONAL_WINDOWS_PLAN.md](PERSONAL_WINDOWS_PLAN.md). Android bleibt reine Lesereferenz. Main unverändert.

### CI-Korrektur Paket 3C (#58)

- [x] #58 [Run 51762456898](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51762456898), Commit `2e6411f8c83d6b3e8f2d04084ac255ef108041f2`: x86/ARM64 Build und Upload erfolgreich. Alle bisherigen 118 Pflichtprüfungen erfolgreich, erste 7z-Readback-Prüfung scheitert mit „Archive entry count changed“. Ursache: `progress?.Invoke(++done,...)` wertet Argumente bei fehlendem Callback nicht aus, obwohl alle Einträge gelesen wurden. Zähler deshalb unabhängig von optionalem Callback erhöhen, auch im Writer. Keine Sicherheits- oder Testabschwächung. Folge-CI offen.

## eBook – Paket 1: lokales Bücherregal und PDF (25.12.2026)

- [x] #59 [Run 51763256431](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51763256431), Commit `6d214eb5221a1a3ec82e0af223b774911a57db44`: 127 Pflichtregressionen inkl. aller neun 7z/RAR-Tests, x86/x64/ARM64 Build und Artefakte grün. Reale Geräte-/Archiv-Interoperabilität offen.
- [x] Android-Referenz `Nebula2026/development` `ff3798bf9970ed236ce3d80d8561c8537d32d56b`; `NebulaEbookReaderScreen.kt`, `NebulaEbookCatalogScreen.kt` gelesen. Original: Holzregal mit Cover/PDF/EPUB, interne Kopien, Verwaltung, freie Bibliothek, PDF-Seiten und Zoom, EPUB-Spine und Leser-Einstellungen. Android unverändert. 
- [x] `EbookLibrary.cs`: eigene lokale Kopien und JSON-Index unter AppData/NEBULA/Windows/ebooks, GUID-Dateinamen, maximal 200 Bücher, 512 MiB pro Buch, 8 MiB je Cover; Import nur PDF-Signatur oder EPUB-Mimetype/Container und begrenzte ZIP-Zentrale, keine EPUB-Ausführung. SHA256-Duplikatprüfung, atomarer Index, Originale niemals löschen oder überschreiben, Löschbestätigung gilt nur für interne Kopie. Metadaten-/Reparse-Prüfung, kaputter Index wird nicht überschrieben; keine neue Netzwerkabfrage, keine Lizenzänderung. Bei Fehler nach Indexspeicherung können interne verwaiste Dateien verbleiben; keine pauschale Bereinigung. 
- [x] `MainWindow.Ebook.cs` und XAML: adaptives Holzregal für Windows, Auswahl und Lesen per Maus/Tastatur, Mehrfachimport, eigenes PNG/JPEG-Cover (4096 Pixel/Dimension und Größenlimit), Buch entfernen mit Bestätigung und Navigation auch aus Commander. Windows-PDF-Renderer mit einer Seite pro Aufruf, begrenzte Bitmap bis 1600×2200, Scroll-/Zoom 1–4, Zurück-/Vor, gespeicherte Seitenposition, Lebenszyklus-/Anfrageprüfung gegen verspätete Ergebnisse bei Navigation; keine externe PDF-App. [Windows.Data.Pdf](https://learn.microsoft.com/en-us/uwp/api/windows.data.pdf.pdfpage.rendertostreamasync). Keine unverschlüsselten Passwörter und kein DRM-Umgehen; geschützte PDFs derzeit nicht unterstützt. 260 Ressourcen je Sprache, zehn Sprachkataloge. 
- [x] Zehn neue synthetische Tests: interne Kopie, Duplikat, Position und Reopen, ungültiges PDF, Abbruch, EPUB-Signatur, Coverwechsel/-entfernung, Buchentfernung mit Originalschutz, manipulierter Index. Fixtures prüfen Speicherlogik und Signaturen, keine echte PDF-/Bilddekodierung. Folge-CI offen.
- [ ] Paket 2: EPUB-Spine/Metadaten und interner abgesicherter Reader mit Text/Formatierung, Bilder und eingebettete Cover soweit sicher, persistierte Schriftgröße/Schriftart/Zeilenabstand/Rand/Themes; klare Einschränkungen bei nicht unterstützten EPUB/DRM. Paket 3: freie Bibliothek aus Android-Referenz, sichere Downloads nur rechtmäßig verfügbarer Bücher auf ausdrückliche Auswahl, keine automatischen Downloads. PDF-Render, Zoom, Covers, schmale Fenster und RTL Gerätetest offen. Danach Wecker.

### CI-Korrektur eBook Paket 1 (#60)

- [x] #60 [Run 51764736473](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51764736473), Commit `d916425d0974a85029b466f420e421a28e89cd76`: alle 137 Pflichtregressionen (zehn neue Bücherregal-Prüfungen) grün. Windows-Kompilierungen scheiterten bei PRI-Ressourcenpaket: EbookRemove und EbookRemove.Content kollidieren als Resource/Scope. Dialogschlüssel in allen zehn Sprachkatalogen und den beiden C#-Zugriffen auf EbookRemoveDialogTitle umbenannt; UI-Content unverändert. Gesamte Ressourcenschlüssel statisch auf Scope-Kollisionen geprüft. Folge-CI offen.

## eBook – Paket 2: EPUB und Leseeinstellungen (25.12.2026)

- [x] #61 [Run 51765543180](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51765543180), Commit `2877961b26a481411776706254fa477f3a04579a`: 137 Pflichtregressionen, x86/x64/ARM64 und Artefakte grün. PDF-Geräteprüfung offen.
- [x] `EpubReader.cs`: EPUB2/3 lokale XML-Paket-/Spine-Auflösung und Kapitelfolge, dekodierte Pfade nur innerhalb virtuellem ZIP-Wurzelraum, keine Dateiextraktion. ZIP-Zentrale, maximal 4096 Einträge, 512 MiB Gesamtentpackgröße; jeder genutzte Eintrag CRC- und Längenprüfung, keine Reparse-/Spezialeinträge, Duplikate oder Case-Konflikte. Paket-XML DTD verboten; XHTML DTD wird ignoriert, externe Resolver deaktiviert, keine expandierten externen Entities, 2 MiB XML, begrenzte Komplexität/Tiefe. DRM/obfuskierte Ressourcen abgelehnt. Keine Remote-Requests, kein WebView, kein JavaScript. Native Textabsätze, Titel/Überschriften, fett/kursiv, Listenpunkte und lokale PNG/JPEG-Bilder, kein beliebiges CSS/HTML/SVG/Tabellenlayout, externe Bilder nur Alttext. Begrenzung pro Kapitel auf 800 Blöcke/8000 Spans/250000 Zeichen, 8 Bilder mit maximal 4 MiB/Bild und 12 MiB insgesamt; native Darstellung begrenzt Bildgröße und Dekodierung. Größere/nicht unterstützte Kapitel klar ablehnen.
- [x] `EbookLibrary.cs`: Titel und eingebettetes Cover aus gültigem Manifest, separates internes Cover gegenüber manuellem Cover, Rückfall auf eingebettetes nach Entfernen des manuellen; atomarer Index und Originalschutz bleiben, Reader-Einstellungen getrennt gespeichert. `MainWindow.Epub.cs`: kapitelweises bedarfsgerechtes Laden (kein Gesamtextrakt), Kapitelposition speichern, previous/next, Aa Schriftgröße 14–30, Serif/Sans/Monospace, Zeilenabstand 1.2–2.2, Ränder 3–14%, Hell/Dunkel/Sepia. Lesersitzung bei Navigation beenden, veraltete Async-Ergebnisse ignorieren; keine Änderungen an PDF-Renderer, Browser oder MediaPlayer. 275 Schlüssel in allen zehn Sprachkatalogen, statisch abgeglichen. 
- [x] 17 neue synthetische Tests: Metadaten/Spine, Textstile und Überschriften, lokale Bilder vs. externe und Skripte, Kapitelwechsel, Cover/Auto-Cover, gespeicherte/geklammerte Einstellungen, Pfad-/Kodierungs-/ZIP-Traversal-/Case-Konflikt-/DRM-/DTD-/XXE-/Bytegrenzen, Abbruch, Originalschutz. Keine realen Bücher abgerufen, keine Hardware-/Native-UI-Prüfung; folgende automatische CI offen.
- [ ] Weitere öffentliche Arbeit: Nutzer 10:57 ausdrücklich app-weiten F12-Kodi-Vollbildmodus für Windows/Tablet mit sichtbarem Rückkehrknopf gewünscht, als nächstes separates Paket vor freier eBook-Bibliothek. Gewöhnliche Fensterknöpfe erhalten, vorhandene DivX-/Browser-Vollbildzustände sauber koordinieren, Commander Navigation/F12 im gesamten Programm, Escape/Rückkehr, vorherigen Fensterzustand wiederherstellen, kein Kiosk/Sperrmodus. Danach freie EPUB-Bibliothek laut Android-Referenz und übrige Module.
- [ ] Nutzer 10:59 explizit finale Speicher-/Leistungsprüfung für schwache Windows-PCs und Tablets, besonders Lenovo Windows 10 x64, nach Portierung. Native Ausführung statt Nox ist voraussichtlich sparsamer, aber keine tatsächliche Geräte-Leistung behaupten. RAM/CPU/Start-/Umschaltzeiten, Hintergrund-/Lifecycle-Verhalten, Caches, Video-Hardwarebeschleunigung, CPU/RAM im Leerlauf unter realer Last messen; schmale Tablets, Touch, alle drei Architekturen, zehn Sprachen/RTL abschließend prüfen. Optimierungen vor Funktionsausbau, keine Funktion ungefragt entfernen. 

## App-weites Windows-Vollbild (25.12.2026)

- [x] #62 [Run 51767296801](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51767296801), Commit `6f39662de5eba1ca354128a7560fbfbb890d4d42`: 154 Pflichtregressionen inkl. aller 17 EPUB-Tests und x86/x64/ARM64 Build/Artefakte grün. Realer Reader-/Tablet-Test ausstehend.
- [x] Nutzerwunsch 10:57–10:58: app-weites echtes Vollbild wie Kodi, alle Module und Navigation bedienbar, kompakter Rückkehrknopf für Touch. Standard-Windows-Fenster (Minimieren/Maximieren/Wiederherstellen/Schließen, verstellbare Größe) unangetastet. `MainWindow.Fullscreen.cs` + `WindowPresentationState.cs`: ein gemeinsamer AppWindow-FullScreen-Presenter, getrennte Anforderung von App, DivX- und Browser-Medienmodus; bestehende Medien-Chrome bleibt eigenständig, Ende des Medienmodus oder Modulwechsel deaktiviert nicht den zuvor gewählten App-Modus. F12 und unabhängiger kompakter, tastatur-/touch-bedienbarer Button außerhalb von WebView2 in jeder Ansicht, daher kein verdeckter Rückweg. Globaler Ausstieg verlässt Medienfokus (Browser zusätzlich feste DOM-exitFullscreen-Anfrage) und App-Vollbild; Escape nur im reinen App-Modus außerhalb von Dialogen/Popups. Standard-Presenter, vorheriger Maximierungszustand und sicher wiederherstellbare Normalfenstergrenzen (auch sekundäre Monitore) gespeichert; bei Fehler Fallback auf normalen Presenter; keine Kiosk-/Systemrichtlinienänderungen. [Microsoft AppWindow](https://learn.microsoft.com/windows/apps/develop/ui/manage-app-windows). F12 in eingebettetem WebView2 zusätzlich als scoped Accelerator, echter Tastatur-Fokus-Test erforderlich; unabhängiger Rückkehrknopf bleibt erreichbar.
- [x] Drei neue Texte je Sprache (278 Schlüssel, zehn gleiche Kataloge, keine Präfix-/Doppelkonflikte); sieben synthetische Tests für App-/Medien-Modusübergänge und sichere Fenstergrenzen, automatische Folge-CI offen. Keine Aussage über echte native Fenster-/Tablet-Wiedergabe bis Nutzertest. Keine Änderung der laufenden Medienlogik, des Privatbereichs, Android, Main oder Lizenzierung.
- [ ] Gerätetest: Window/Maximiert/F12/Touch/Escape (Dialoge dürfen Escape selbst behandeln), Commander- und PDF/EPUB-Ansichten, Browserspieler/DivX Medienvollbild aus/in App-Vollbild, Browser-Fokus, Taskleiste, Mehrmonitor mit geänderter Auflösung, Windows10 x64 Lenovo, Rotation. Dann freie eBook-Bibliothek und restliche öffentliche Module; abschließende Low-End-Optimierung und alle zehn Sprachen/RTL wie im PORT_MATRIX dokumentiert.

## eBook – Paket 3: Freie Bibliothek (25.12.2026)

- [x] #63 [Run 51768529809](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51768529809), Commit `5baad0af6362848ee0cab96251ddd29b86d3945d`: 161 Pflichtregressionen inkl. sieben Vollbild-/Fenstergrenzenchecks, x86/x64/ARM64 und Artefakte grün. Native Fenster-/Tablet-/WebView2-Fokustests offen.
- [x] Android-Lesereferenz `NebulaEbookCatalogScreen.kt`, `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: identische [deutschsprachige MobileRead-Wikitabelle](https://wiki.mobileread.com/wiki/Free_eBooks-de/de), Genre/Autor/Titel-Sortierung, Forum-Thread, EPUB-Anhang, optionales Cover und internes Regal. Aktuelle offene Katalog-/Beitragsstruktur und [MobileRead-Policy](https://wiki.mobileread.com/wiki/Policy) geprüft, nur öffentliche Metadaten gelesen, keine realen EPUB-Dateien heruntergeladen. MobileRead beschreibt Life+70 bzw. Erlaubnis, tatsächlich rechtmäßiger Download im jeweiligen Land muss geprüft werden.
- [x] `MobileReadCatalog.cs`: HtmlAgilityPack exakt [1.13.2](https://www.nuget.org/packages/HtmlAgilityPack/1.13.2) (MIT, Originaldatei aus [v1.13.2](https://github.com/zzzprojects/html-agility-pack/tree/v1.13.2), Lizenz in THIRD_PARTY_NOTICES und Ausgabe). HTML nur als Daten geparst, max 8 MiB und 10000 Katalogtitel, begrenzte Schachtelung, keine Skriptausführung. Ausschließlich feste HTTPS-Wikiquelle und explizite MobileRead-Forumhost-/Pfad-/ID-Allowlist, alte HTTP-Links nur zu HTTPS normalisieren, keine fremden URL/Ports/Credentials, max vier gleiche Ressourcen-Weiterleitungen, keine Cookies oder Anmeldung. Titel-/Autor-/Genre-Suche/Sortierung; Listen-/Katalogdaten nur bei Bedarf, keine tausenden Hintergrund-Coverrequests (Tablet-Schonung). 
- [x] Nur erster Originalbeitrag, nicht Antworten/Seitenfooter: Rechtehinweis und EPUB-Anhang erforderlich. Keine Feststellung allein durch Schlagwort als Garantie; vor Download Originalbeitrag verlinkt, explizite Bestätigung der Berechtigung am Buch und optionalem Cover im eigenen Land. Nur ausgewählter Titel. Keine Umgehung Login/DRM. Download gestreamt, max 128 MiB, Länge und Inhaltsformat geprüft, anschließend lokale EPUB-Paket-/Spine-Prüfung (Inspect) vor atomarem Regalimport. Eindeutige app-eigene temporäre Datei, löscht ausschließlich diese nach Import; Abbruch/Fehler bereinigen eigene Datei. Kein Überschreiben des Originals, SHA256-Deduplikation. Eingebettetes Cover bevorzugt, ausgewähltes Forum-PNG/JPEG nur optional (4 MiB/4096 Pixel Dimension, gleiche Attachment-Allowlist und Signaturprüfung), Fehler rollen Buch nicht zurück. 
- [x] UI `MainWindow.Catalog.cs`, XAML: adaptives Bücherregal mit Platzhalter-Buchrücken statt N+1 Cover-Downloads, Suche mit kurzer Verzögerung, Genre/Sortierung, Aktualisieren, Auswahl/Download-Dialog, Rückkehr zum Regal und Abbruch bei Navigation. Alle zehn Sprachkataloge 294 Schlüssel statisch auf Parität, Duplikat und Scope-Konflikt geprüft. 
- [x] 14 neue synthetische Prüfungen (Katalog/Filter, URL-Authentizität, Ressource/Redirect-Scope, Rechte nur erster Beitrag/Negativhinweis, Attachment, Abbruch, begrenztes Streaming/Trunkierung, Temp-Eigentümerschaft). Folge-CI und echter Online-Katalogtest noch offen; keine tatsächlichen Bücher als Test heruntergeladen. 
- [ ] Danach Wecker, Discovery, restliche Musik-/Cover-/EQ-/Skin-Funktionen und Windows-Alternativen für Widgets, verbleibende öffentliche Parität anhand Android. Abschließende Tablet-/Low-End-Performance- und Sprach-/RTL-Prüfung, danach wie vereinbart separate Personal-x64-Version und Videothek als gemeinsames Abschlusspaket. Android reine Lesereferenz, Main bleibt unangetastet.

## Radio-Wecker – Windows-Port (25.12.2026)

- [x] #64 [Run 51770183960](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51770183960), Commit `1efc1a2749793af8cf43fff07667acc6e24e80b4`: 175 Pflichtregressionen inkl. aller 14 MobileRead-Tests, x86/x64/ARM64 und Artefakte grün. Live-Katalog/Download im echten Windows offen.
- [x] Android-Lesereferenz `NebulaAlarm.kt` und `NebulaAlarmActivity.kt` in `Nebula2026/development` `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Radio-Favorit, einmalig/ausgewählte Wochentage, ein-/ausschalten, bearbeiten/löschen, Android-Ersatzklingelton und 20-Sekunden-Streamstart-Timeout, sichtbarer Stopp. Android mit AlarmManager/BootReceiver/ForegroundService – **nicht** als Windows-Standby-/Wake-/Autostart-Unterstützung behaupten.
- [x] `RadioAlarmClock.cs`: höchstens 64 lokale Alarme, atomare begrenzte JSON-Datei unter AppData/NEBULA/Windows, echte UTC-Weckzeit pro Alarm, lokale Uhrzeit/Wochentage und Zeitzonenwechsel, ungültige DST-Wanduhrzeit auf nächste gültige Minute, doppelte Herbststunde einmal (earlier occurrence). Einmalige Alarme vor Wiedergabe verbrauchen, wiederkehrende auf nächste Zukunftszeit, maximal zwei Minuten Nachholgrenze, danach als verpasst statt überraschend später klingeln. Timer nur bei aktivierten Alarmen (5 Sekunden Prüfung, Zeitzone einmal/min aktualisiert). Keine Systemaufgabe, kein Dienst, kein Autostart und kein Bildschirm-/Standby-Wakelock. App muss geöffnet, Gerät wach sein; diese Einschränkung explizit in UI, Schlaf-Timer darf App nicht schließen; reale Hardwaretests offen.
- [x] `MainWindow.Alarm.cs` und XAML: Einstellungsbereich mit Radio-Favorit, Uhrzeit, Wiederholung, Aktiv/Deaktiviert, Bearbeiten/Löschen und lokal gewählter Audiodatei oder eigenem nichtmusikalischem PCM-Impuls-Signal. Eigener nativer MediaPlayer ausschließlich während des Weckrufs, bei Stream-Fehler/mehr als 20 Sekunden Start- bzw. Pufferwartezeit Ersatzton, bei Datei-/Decoderfehler Standardimpuls bzw. abschließend Windows-Systemsignal. Stopp-Banner in allen Ansichten einschließlich F12, minimiertes laufendes Fenster soweit möglich wieder anzeigen. Gleichzeitige Weckrufe zusammenfassen (ein Player, Anzahl sichtbar), alarmgesteuert andere NEBULA-Medien stoppen und gegebenenfalls laufenden Einschlaftimer abbrechen; expliziter neuer Radio-, Musik-, Live-TV- oder DivX-Start beendet Weckruf, Sleep-Ende stoppt ihn ebenfalls. Browser-DOM-Medien nur soweit erreichbar pausieren, keine Garantie über andere Apps. Keine Veränderung der Systemlautstärke, kein externes Musikstück integriert. Fenster- und Audioverhalten am Gerät noch offen. 324 Textschlüssel je zehn Sprachen, Wochentagsnamen via gewählter Windows-Kultur.
- [x] 15 synthetische Fake-Clock-/Speicher-/Signaltests: heute/morgen, Wochentage, kein zu frühes/mehrfaches Klingeln, wiederkehrend, verspätete Alarme, Zeitzonen-/Sommerzeit, Favoriten-Validierung, JSON-Originalschutz, PCM-Format. Keine echten Alarme oder Audio abgespielt; automatische Folge-CI offen.
- [ ] Nach verifizierter CI nächste öffentliche Module Discovery, Musik-Cover/EQ/Skins, übrige Module und Windows-geeignete Widget-Alternativen, dann abschließender Leistungs-/Sprachabgleich (schwache Windows-Tablets) und vereinbarte getrennte Personal-x64-Version / Videothek. Android und Main bleiben unangetastet.

### CI-Korrektur Radio-Wecker (#65)

- [x] #65 [Run 51771826632](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51771826632), Commit `a42f4121bdf0d750c489bda39066637c71e16e2c`: x86/ARM64 kompiliert und hochgeladen; x64 Pflichtregressionen 187 erfolgreiche Checks (alle 175 bisherigen, 12 neue Weckerchecks inklusive DST/Zeitzone). Speicherrundlauf scheiterte mit „Invalid alarms“, da einmalige und wöchentlich wiederholte Testvorlage durch with-Ausdruck dieselbe ID hatten. Eindeutige ID für zweite Vorlage vergeben; separate Duplicate-ID-Negativprüfung unverändert. Kein Eingriff in Scheduler oder Speicherprüfungen. Folge-CI offen.

## Discovery – Doku-Katalog und Originalseiten (25.12.2026)

- [x] #66 [Run 51772728294](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51772728294), Commit `eae52b28971c7b47dac0eda60c241492fa79da32`: 190 Pflichtregressionen inkl. aller 15 Radio-Wecker-Tests, x86/x64/ARM64 und Artefakte grün. Radio-Wecker realer Audio-/Gerätetest offen, App muss geöffnet und Gerät wach bleiben.
- [x] Android-Lesereferenz `DiscoveryScreen.kt`, `handoffs/nebula-discovery.md` von `ff3798bf9970ed236ce3d80d8561c8537d32d56b`. [MediathekViewWeb](https://github.com/mediathekview/mediathekviewweb) und [DOKsite API](https://doksite.de/de/api/) offiziell geprüft; tatsächliche kleine **Metadaten**-Abfragen HTTP 200: MVW POST `result.results`, Felder `title/topic/description/channel/duration/timestamp/url_website`. DOKsite GET `result` Array, `error.id=0`, `guid` string, `href.url` Originalanbieter, `duration.sec` Zahl als String, `sender.name`, `mediathek.name`. Detail-Endpunkt `mediainfo.json?id=...` HTTP 200 bestätigt. Keine Video-/Audio-/Streamdateien abgerufen. DOKsite-Quellenpflicht (DOKsite / Haus des Dokumentarfilms, Link zum spezifischen offiziellen Datensatz; Kataloglink zusätzlich), max 1 Abfrage/min und Cache.
- [x] `DiscoveryCatalog.cs`: identische Suchfelder, 40 MVW/100 DOKsite Maximalergebnisse, Titel/Thema/Kanal/Beschreibung, bekannte Dauer mindestens 1200 Sekunden, unbekannte Laufzeit klar markiert; ARTE.FR ausgeschlossen, keine erfundene Sprachprüfung. DOKsite nested-schema tatsächlich gemappt, Quellattribution bleibt bei Dubletten. Maximal 4 MiB JSON, Tiefe24 und feste HTTPS-Endpunkte, begrenzte Zeit/Abbruch, keine Redirect-/Cookie-/Login-/Telemetrie, keine Hintergrundanfragen. DOKsite 15-Minuten RAM-Cache mit max 12 Suchbegriffen, persistenter kleiner Rate-Timestamp (keine Suchhistorie), exklusiver Schreibzugriff auch bei Neustart, Detailklick gleiche Minute-Grenze. 
- [x] UI mit Originalseite im vorhandenen NEBULA-Browser, deutschsprachige Themenchips als platzsparender Themenwähler (Alle, Wissenschaft, Weltraum, UFO, Mystery, geheime Orte, Geschichte, Natur, Technik, Reportagen, True Crime), Suchbox, Reset/Abbruch, Sender-/Thema-/Dauer-/Quelleninformation; Einstieg links und Startseite sowie Commander unten. Dedizierte Merkliste (Titel/Originalseitenlink/Attribution, keine Videos oder Beschreibung im Speicherindex), bis 200 Einträge, atomare Speicherung. Auf Basis Android-Quellen-Audit bewusst keine neue direkte native Stream-Wiedergabe, automatischen Range-/Streamtests oder IPTV-Playlist-Links für nicht eindeutig zulässige Anbieter; immer offizieller Originalseiten-Player, keine DRM-/Login-/Geo-/Bezahlschranken umgehen. Kein Video-Download. 362 Schlüssel je zehn Sprachkataloge, exakte Parität und Scope-/Duplikatkontrolle.
- [x] 12 synthetische Prüfungen für Suchparameter, tatsächliches nested-schema, Mindestdauer/FR-Filter, unbekannte Dauer, Attribution-Dublette, sichere Originalseiten, API-Fehler, Merkliste, Rate über Instanzen/Neustart/Cache/Uhr-Rücksprung. Folge-CI sowie echte App-Interaktion/Originalseitenwiedergabe offen. 
- [x] Nutzer 11:53–11:54 fragt Viking-Skin: autorisierte bestehende MP4 bereits im öffentlichen Android-Repo (20.211.013 Byte, Blob `02b89575dfac0ac4c2e59568e6170684e7fbf573`, exakter Pfad und Ref im PORT_MATRIX), direkter Github-Connector großer Binärtransfer nicht möglich. Kein manueller Neu-Upload/zusätzliches Repo erforderlich: später Skin-Paket mit automatischem Build-Checkout ausschließlich gepinnter vorhandener Datei und Git-Blob-Hash/Größenprüfung, in Windows-Artefakte kopieren (offline; keine Runtime-Downloads, keine neue Musik/Videoerstellung). Bis dahin nur dokumentiert. Android bleibt Lesereferenz.
- [ ] Nächstes Paket Musik-Cover/Bibliotheks-/Player-Parität anhand Android; EQ/Skins/Visualisierung und Widget-Alternativen danach; Viking-Asset als kohärentes Skin-Paket wie vereinbart, finale Tablet-/Speicher- und Sprach-/RTL-Prüfung. Keine Main-/Personal-/Lizenzänderung.

## Musik – Albumcover und Playlist-Import (25.12.2026)

- [x] #67 [Run 51774748482](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51774748482), Commit `044f6bd2b5adc5ed4c74537a39cc021e2152d720`: 202 Pflichtregressionen inkl. zwölf Discovery-Checks, x86/x64/ARM64 und Artefakte grün. Metadatenquellen live geprüft, Originalplayer und Geräte-UI noch offen.
- [x] Android-Lesereferenz `NebulaMusicLibraryScreen.kt`, `NebulaMusicPlayerScreen.kt`, `NebulaMusicService.kt`, `NebulaMusicController.kt` und EQ-Screen am Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`. Windows besitzt bereits native Tags via GetMusicProperties, Gruppen/Favoriten/Playlists/Export, Shuffle/Repeat, Wiedergabe. Fehlend Playlist-Backup-Import, Cover, Queue-/Positionswiederherstellung, Player-Funktionen und EQ/Skins.
- [x] `MusicPlaylistImport.cs`: identisches Android-Backup `nebula-playlists` V1, nur lokal ausgewählte JSON-Datei bis 8 MiB, relative Pfade und Dateinamen ausschließlich mit bereits indizierten Songs vergleichen (keine Pfadauflösung/Downloads), eindeutige Treffer bevorzugen, mehrdeutige/fehlende überspringen, nicht passende nichtleere Listen nicht ersetzen. Bestätigungsdialog mit Treffer-/Fehl-/Skip-/Ersetz-Zahl; gleichnamige Listen aktualisieren, Originaldateien unverändert. `MusicLibrary.cs`: Max 20.000 Titel / 64 Wurzeln / 200 Listen / 50.000 Listenreferenzen / 32 MiB Index, Scan-Tiefe 32 und 250.000 besuchte Einträge, Reparse-/hidden-/system auslassen, Cancellation auch bei Nicht-Audio-Einträgen, Tags begrenzen, atomarer eindeutiger Temp-Index. Laden der Bibliothek erst bei Öffnen der Musikansicht; Scan beim Verlassen abbrechen, kein Teilindex. 
- [x] `MainWindow.MusicArtwork.cs`: lokales aktuelles Albumcover über Windows [MusicView-Thumbnail](https://learn.microsoft.com/en-us/uwp/api/windows.storage.storagefile.getthumbnailasync) (nur Image, kein Standard-Dateiicon), alternativ konventionelle cover/folder/album/front PNG/JPEG aus demselben lokalen Albumordner; keine eigenen externen Coverabfragen, keine Audio-/Bilddateien aus dem Internet. Keine Audio-/Bilddateiänderung. Reparse- und UNC-Pfade für Cover ausschließen, 8 MiB und 4096 Pixel/Dimension vor Decoder, höchstens 320 Pixel Dekodiermaß, höchstens eine aktive plus eine neueste ausstehende Coveranfrage, alte Ergebnisse verworfen; beim Modulwechsel und Stopp Bild freigeben. Platzhalter im Player, kein Artwork pro Trackliste, Tablet-Schonung. 374 Textschlüssel je zehn Sprachen, Paritäts-/Scope-Prüfung. 
- [x] Zehn neue synthetische Tests: einzigartige relative Zuordnung und eindeutiger Filename-Fallback, Mehrdeutigkeit/fehlende Listen schützen, ungültige Pfade/Format, bestätigter Ersatz und Roundtrip, lokale Cover-Namenspriorität/Größe/Ordnergrenze, Bibliotheksduplikat, Scan-Cancellation. Keine tatsächliche Native-Cover-/Audio-Dekodierung oder Gerätetest. Folge-CI offen.
- [ ] Nächstes Musikpaket: gespeicherte Queue/Position (pausiert wiederherstellen, kein Autoplay), Queue-Ansicht und aktueller Favorit, weitere Android-Player-Optionen insbesondere Lautstärke als App-Lautstärke ohne globale Systemlautstärke zu ändern. Danach EQ/Visualisierung und Viking-Skin; Pin-/Hash-binärer Asset-Build-Plan in PORT_MATRIX vorhanden, Nutzer kein zusätzlicher Upload. Reale Geräte-/Tablet- und finale Sprachprüfung weiter offen.

## Musik – Queue und Wiedergabezustand (25.12.2026)

- [x] #68 [Run 51776371543](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51776371543), Commit `6e2ee6124ebd95e92d4e1bc11618888444e064ef`: 212 Pflichtregressionen inkl. aller zehn Musik-Import-/Coverchecks, x86/x64/ARM64 und Artefakte grün. Native Cover- und Audio-Gerätetests offen.
- [x] Android-Lesereferenz `NebulaMusicService.kt` restore/persistPlaybackState und `NebulaMusicPlayerScreen.kt`: Originalqueue, Index, Position, Repeat/Shuffle, Wiederherstellung ohne Autoplay, Queue-Auswahl, aktueller Favorit, Lautstärke. 
- [x] `MusicPlaybackStore.cs`, `MusicQueue`: getrennte lokale atomare Dateien für begrenzte strukturelle Queue (bis 20k vorhandene Bibliothek-IDs, Permutation und Session-GUID) und kleines Positions-/Optionen-Checkpoint. Kein Vollindex-Schreiben pro Tick; Queue nur bei Start/Shuffle, kleiner Checkpoint während Wiedergabe alle 15 Sekunden bei Positionsänderung, Pausieren/Sprung/Lautstärke debounced, Stopp/Schließen. Alte oder ungültige Session-/Index-Daten können keine fremden Medien-URLs öffnen; Zuordnung ausschließlich zur vorhandenen Bibliothek, tatsächlich fehlende/nicht lokale Dateien bei Wiederherstellung überspringen, fehlender aktueller Titel auf nächsten verfügbaren in vorheriger Reihenfolge mit Position 0. Checkpoint nur bei gleicher Session-GUID und Datei. Keine Autoplay-Wiedergabe, auch nicht wenn vorher Radio/TV geöffnet wurde; alter Checkpoint bleibt bis Musik-Queue aufgelöst. 
- [x] `MainWindow.MusicSession.cs`: nur für aktuellen Titel nativen MediaPlayer erzeugen, alte Instanz/Quelle freigeben, jede asynchrone MediaOpened/Ended/Failed/Seek/...-Rückmeldung an aktuelle Generation und Player binden, Resume-Seek nach tatsächlichem MediaOpened/Duration und vorsichtigem Checkpoint bei pending seek. Wiederherstellung pausiert, expliziter Wiedergabestart beendet andere NEBULA-Medien/Wecker wie bisher, Stopp für anderen Bereich speichert Position. Queue-Auswahl, aktueller Favoritenknopf, Fortsetzen und App-Lautstärke 0–100% (keine Änderung der Windows-Systemlautstärke, kein Boost), vorhandene Cover und Transportsteuerung bleiben. Keine Audio-/Musikdateien abgerufen oder erzeugt, lokale Quellen erst auf ausdrückliche Wiedergabeauswahl. 382 Schlüssel je zehn Sprachen, statisch auf Parität/Scope geprüft.
- [x] Zwölf neue synthetische Tests: Queue/Permutation/Shuffle, Restore mit/ohne aktuelle Datei oder veraltetem Checkpoint, ungültige Queue, keine fremden Titel, Position/Optionen-Grenzen, separate Session-/Checkpoint-Dateien, ursprünglichen Index bei ungültiger Speicherung erhalten. Keine echte Wiedergabe, Seek, Geräte- oder Windows-Codecprüfung; Folge-CI offen. 
- [ ] Danach EQ/Visualisierung/Skins, insbesondere Viking vorhandenes MP4-Asset wie in PORT_MATRIX dokumentiert. Lizenz/Codec/DSP und Low-End-Ressourcen vor Integration prüfen; keine behauptete Funktionsparität ohne tatsächliche Unterstützung. Android reine Lesereferenz, Main bleibt unberührt.

## Musik – Equalizer Paket 3a: echter PCM-DSP-Kern (25.12.2026)

- [x] #69 [Run 51777947817](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51777947817), Commit `077c44eb4b369706b9cae6071802a5bceec3f246`: 224 Pflichtregressionen inkl. zwölf Queue-/Checkpoints, x86/x64/ARM64 und Artefakte grün. Echte Audio-/Seek- und Tablet-Prüfung offen.
- [x] Android-Lesereferenz `NebulaParametricEqProcessor.kt`, `NebulaMusicEqualizerScreen.kt`, `NebulaMusicService.kt` unter `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: sechs einstellbare Peaking-Bänder (25,80,250,1000,4000,10000 Hz), Bass Lab 32/72/115 Hz, Gain/Q, Auto/Manual/Off Preamp, Auto/On/Off Limiter, 0–200% Boost. Vor EQ gemessenes Bass-RMS. 
- [x] `ParametricEq.cs` portiert mathematischen RBJ-Peaking-Biquad-Kern für Float-PCM, 8–192 kHz, 1–8 Kanäle. Bass-/EQ-Filter getrennt nach Einstellungen, protokollierter kombinierter logarithmischer Frequenzgang für Auto-Headroom, Preamp, Bass Lab, EQ, Booster, kanalgekoppelter Peak-Limiter mit Release, finite Clamps/PCM-Grenzen, vor-EQ-Tiefpass-RMS. Atomarer Austausch vorkonstruierter Filterzustände (keine Allokationen pro Audio-Block, kein UI-Lock/Datei-I/O im PCM-Callback), Flush/Reset, kleines atomar persistierbares EQ-Profil. **DSP mathematisch vorhanden; im Windows-Player noch nicht verbunden. Keine Scheinregler, keine Aussage zum tatsächlich hörbaren Windows-EQ.** 
- [x] Elf synthetische Prüfungen mit isolierten Zahlen-/PCM-Grundsignalen (keine Musik bzw. tatsächliches Audio abgespielt): Default-Bänder, Bypass, Frequenzgang, Auto-Headroom, Stereo-Limiter, Kanalzustände, Reset, Normalisierung, Bass-RMS, atomarer Profilwechsel, Profil-Roundtrip. Folge-CI offen.
- [ ] Paket 3b echte Windows-Audioausgabe anbinden. WinUI3-App ist unpackaged; klassisches `MediaPlayer.AddAudioEffect` verlangt aktivierbare WinRT-Audioklasse, die derzeit nicht registriert ist. Windows AudioGraph unterstützt eingebaute Effekte, aber erst sichere unabhängige Verarbeitung/Pipeline für die sechs + drei parametrischen Bänder mit kontrolliertem PCM-DSP prüfen; alternativ managed WASAPI/Media Foundation mit geprüfter stabiler MIT-Lizenz/Architekturen und optionalem EQ-Pfad. Keine ungeprüfte oder dekorative UI, regulärer Native-MediaPlayer muss als Bypass stabil bleiben. Echte Geräte-/Audioformatprüfung ausstehend.
- [x] Viking-Asset: aktueller Android-Code `RadioScreen.kt` filtert `NEBULA_VIKING` und `DJANE` ausdrücklich auf Personal. Nutzer wurde nach Anweisung gefragt, ob Viking in allen normalen Windows-Builds oder nur Personal-x64 landen soll. Bis ausdrücklicher Antwort keine Personal-Skins in öffentliche Artefakte aufnehmen. Asset-Transfer wie zuvor geplant technisch ohne erneuten Upload möglich. Andere öffentliche Skins/Audio-DSP können unabhängig weiterlaufen.


## Musik – Equalizer Paket 3b: optionaler nativer PCM-Audioadapter (25.12.2026)

- [x] #70 [Run 51779282736](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51779282736), Commit `1136a81642dfe57a0b876fb51feb5e946cadac41`: alle 235 Tests inkl. DSP-Kern, alle drei Windows-Architekturen und Artefakte grün; echte Audioausgabe weiterhin nicht getestet.
- [x] Offizielle [NAudio.Wasapi 3.4.0](https://www.nuget.org/packages/NAudio.Wasapi/3.4.0) und [NAudio.Core 3.4.0](https://www.nuget.org/packages/NAudio.Core/3.4.0) fest gepinnt. .NET 9-Kompatibilität für .NET 10; keine ASIO/WinForms/DMO-Abhängigkeiten angefordert. MIT-Lizenz wörtlich aus [Upstream v3.4.0](https://github.com/naudio/NAudio/blob/v3.4.0/LICENSE) in Drittanbieterhinweisen und Ausgabe. Tatsächliche x86/x64/ARM64-Kompilierung in Folge-CI offen. [Upstream-WASAPI-Doku](https://github.com/naudio/NAudio/blob/v3.4.0/Docs/WasapiPlayer.md), geprüfte Span-Read-Schnittstellen.
- [x] `EqWaveProvider.cs` verarbeitet den tatsächlich von Media Foundation gelesenen Float-PCM-Block unmittelbar im WASAPI-Puffer (ganze Frames, Formatwechsel, EOF, Länge validiert), vor EQ Bass-RMS, echte DSP-Filter und nach DSP ausschließlich eigene PCM-Lautstärke. Kein globaler Windows-Volume-Zugriff, keine neuen Blockallokationen durch unseren Adapter. Keine Netzquelle.
- [x] `EqLocalPlayback.cs` kapselt optional genau einen vorhandenen lokalen Track, Media Foundation Float-Decoder und aktuellen WASAPI Shared-Mode-Ausgang mit moderater 200ms-Latenz und explizitem Play. Kein automatischer Start, Ende/Fehler-Rückmeldung, Position aus gerenderter Audio-Clock plus Startoffset, Pause, Profil-/Lautstärke-Wechsel, Stop/Dispose. Seek über vollständig freigegebene vorherige Instanz und neue Instanz mit Startposition. Nicht unterstützte Codecs/PCM und Gerätefehler dürfen später den nativen Player-Fallback auslösen. Keine geöffnete Audiowiedergabe im Test.
- [x] Sieben zusätzliche automatische speicherbasierte Schnittstellentests (vollständige Frames, untouched Buffer-Rest, kurzes Lesen/EOF, DSP-Profilwechsel, gültige Lautstärke, ungültiges PCM/Formatwechsel). Folge-CI offen.
- [ ] Paket 3c: Adapter verbindlich in bestehende Musik-Queue, aktuellem Player-Track, Generation/Ende/Fehler, Checkpoints, asynchroner Gerätefreigabe und explizitem Toggle einbinden. Nur ein Wiedergabepfad gleichzeitig; native Wiedergabe als Default und ehrlicher Fallback. Echte UI-Transportsteuerung, Seek, alle EQ-Parameter, Persistenz und zehn Sprachkataloge folgen. Noch keine sichtbaren oder behauptet funktionierenden EQ-Regler. Echte Audio-/Codec-/Tablet- und Ressourcenabnahme offen.


## Musik – Equalizer Paket 3c: Player und Bedienoberfläche (25.12.2026)

- [x] #71 [Run 51780323296](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51780323296) auf `ec0d5d73db8a2079b39db8d3da5e126ba07ef498`: 242 Tests, x86/x64/ARM64 und Artefakte grün. Keine echte Audioausgabe geprüft.
- [x] `MainWindow.MusicEq.cs` und Musik-Session: optionaler **tatsächlicher** DSP-Pfad für lokale, unterstützte Musikdateien. Separater, standardmäßig deaktivierter Schalter und persistiertes Profil. Queue, Repeat/Shuffle, vorheriger/nächster Titel, Fortsetzen, Cover, App-Lautstärke, 15s-Checkpoint und Stop für Radio/TV/DivX/Wecker/Schließen bleiben gemeinsam. Wiederherstellung im EQ-Modus ohne Öffnen des Audioendpunkts und ohne Autoplay. Alte Wiedergabeinstanz wird vor neuer freigegeben, alte End-/Fehlerereignisse durch Generation/Instanz geprüft. Bei nicht unterstütztem PCM/Codec/Audioendpunkt nativer MediaPlayer mit sichtbarem Hinweis; kein vermeintlich aktiver EQ. Native Wiedergabe standardmäßig unverändert. Lokale Decoderinitialisierung und synchrones Freigeben nur bei expliziter Wiedergabe/Sprung; tatsächliche Reaktionszeit auf schwachen PCs prüfen.
- [x] Dialog mit 6 parametrischen Hz/dB/Q-Bändern, einzelnen Schaltern, Bass Lab mit 3 festen Frequenzen, separaten Band-/Bass-Schaltern, Auto/Manuell/Aus Vorverstärkung, Auto/Ein/Aus Limiter, 0–200% Boost. Übernehmen aktualisiert aktive DSP-Konfiguration atomar, Umschalten des Audio-Pfads behält Position und vorherigen Play/Pause-Zustand; Abbrechen ändert nichts. Wiedergabe/Pause, gerenderte Position/Dauer und bewusster Sprung (Slider + Sprung-Knopf, vermeidet Decoder-Neustarts beim Ziehen), UI-Timer nur sichtbare Musikseite. Kein Netzabruf von Musik, keine Systemlautstärkeänderung.
- [x] Drei weitere reine Konfigurations-Regressionsprüfungen (native Route default, Profil/Route speichern, Bypass behält Profil). 399 Schlüssel in zehn Sprachkatalogen, statischer Schlüssel-/Scope-Abgleich. Folge-CI offen. Echte WASAPI-/Codec-/Pause-/Seek-/Fokus-/Fallback-/Lautstärkeprüfungen auf PC/Tablet offen; noch keine Aussagen zur tatsächlichen Audioqualität.
- [ ] Nächste Pakete: Radio-/Musik-Skins und echte Visualisierung, vorhandene öffentliche Android-Referenzen. Viking-Freigabe weiterhin offen; keine Personal-Assets in normalen Windows-Artefakten ohne Antwort.


## Öffentliche Radio-/Musik-Skins Paket 4a: Bildmaterial und echter Frequenzkern (25.12.2026)

- [x] #72 [Run 51781500568](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51781500568), Commit `e7dfb656db08385ec1f45b4c98e29f31268e2c7f`: alle 245 Tests, x86/x64/ARM64 und Artefakte grün; EQ-Dialog mit tatsächlichem optionalem Audio-DSP kompiliert. Geräte-/Klangprüfungen stehen aus.
- [x] Android-Lesereferenz `ff3798bf9970ed236ce3d80d8561c8537d32d56b`, `RadioScreen.kt`, `RadioVisualizerSkins.kt`, `NebulaSkullBassSkin.kt`: DAB SPACE (Original-Hintergrund und Logo-Platzhalter), NEON BARS (24 segmentierte blaue Balken und Peaks), NEBULA MUSIC (3 pulsierende Ringe), NEBULA PULSE (festes spiegelbildliches Frequenzbild und Transienten), NEBULA SKULL BASS (Foto und Bass-Envelope). Auswahl im regulären Windows-Build strikt nur diese 5. Viking/DJane weiterhin nicht enthalten, ausstehende Nutzerentscheidung.
- [x] `Spectrum24.cs`: direkte, allocation-freie PCM-FFT nach einmaliger Initialisierung, Hann-Fenster, 4096/8192 Samples, 24 logarithmische Gruppen 30 Hz bis 12 kHz (Nyquist-begrenzt) aus tatsächlichem PCM, versionierte begrenzte Array-Kopie. Keine erzeugten Fake-Signale, kein System-/Mikrofon-/Loopback-Capture, kein externer Zugriff durch diesen Kern. `SkinSpectrumFrame`: Android-nahe schnelle Attack/leiser Release, Peak-Ablauf, feste spiegelbildliche Pulse-Transienten und Reset. `EqWaveProvider` und `EqLocalPlayback` stellen optionale live PCM-Bandschnittstelle bereit; standardmäßig deaktiviert und noch nicht visuell angebunden.
- [x] `RadioSkinCatalog.cs`: fünf feste öffentliche Namen, atomic lokale Auswahl, Default DAB SPACE, unbekannter/Personal-Name fällt auf Default zurück. Zehn zusätzliche rein numerische/Settings-Regressionen (kein echter Audio-Stream abgespielt).
- [x] Automatisch ausgelöste Windows-CI lädt nur die drei ausdrücklich zu öffentlichen Skins gehörenden PNG-Dateien am festen Android-Ref als autorisiertes bestehendes Bildmaterial: DAB-Hintergrund 1.642.229 Byte / `c47de4967f7066a5bb0026ab19ff516879025a99`, Radio-Platzhalter 2.106.442 Byte / `346368e9a48307f63cc52a9bf4733029e033afc8`, Skull 2.066.911 Byte / `e9f2fdf86680e030bfd88f652ab7f41a08da7f4f`. Länge und Git-Blob-SHA vor Build, kopierte Dateien nach Build erneut geprüft, Offline-Artefakt, keinerlei Personal-Dateien/Video, Android unverändert. Ohne CI-Asset-Vorbereitung sind lokale Builds weiterhin möglich, UI erhält später neutralen Fallback. CI-Folgeprüfung offen.
- [ ] Paket 4b: echte Radio-Cockpit-Ansicht im Querformat, Play/Stop/Skin-Auswahl/Rückkehr, Uhr und Zugriff auf vorhandenen Timer/Wecker, Originalbilder lokal bedarfsgerecht laden/loslassen; numerische Skins nur mit echter PCM-Quelle, sonst neutral und klar gekennzeichnet. Musik-EQ-PCM-Anbindung für sichtbaren gemeinsamen Visualizer; keine Hintergrundanalyse. 
- [ ] Radio-Stream-Visualisierung: Windows MediaPlayer bietet keinen offenen PCM-Read, AddAudioEffect benötigt aktivierbare WinRT-Klasse. [Microsoft AudioGraph](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/audio-graphs) unterstützt `MediaSourceAudioInputNode` für Netzwerkquellen und `AudioFrameOutputNode` für eigene Frames: optionalen einen Stream-Pfad mit native MediaPlayer-Fallback, keine System-/Mikrofon-Erfassung, keine zusätzliche Streamkopie, tatsächliches Gerät/Codec/Capture-Lifecycle testen. Keine Ankündigung funktionsfähigen Radiospektrums vor dieser Anbindung.


### Skin-Paket 4a – CDN-Korrektur

- [x] #73 [Run 51782844871](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51782844871), Commit `3b6e664e69193f2bf0df7ecb7d8c00cebb812f70`: x64 255 Tests (inkl. tatsächlicher numerischer 24-Band-FFT und Skin-Einstellungen), x64-/ARM64-Builds und je drei unveränderte Offline-Original-PNGs erfolgreich. x86 scheiterte ausschließlich beim Abruf des dritten PNG am GitHub-CDN mit HTTP 503 „Backend.max_conn reached“, noch vor Kompilierung.
- [x] Ausschließlich Download-Wiederholungen (maximal vier Versuche, 60s Timeout pro HTTP-Anfrage, ansteigender Warteabstand mit Jitter, angebrochene Datei entfernen) eingebaut. Git-Blob-SHA, Länge und erneute Hashprüfung der Ausgabedateien weiter zwingend. Alle drei Original-Assets/Architekturen bleiben Pflicht. Keine C#-Änderung, keine manuell ausgelösten Builds. Folge-CI offen.


## Öffentliche Radio-/Musik-Skins Paket 4b: Querformat-Cockpit (25.12.2026)

- [x] #74 [Run 51783868964](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51783868964), Commit `1bdb4d000c2b21fd5464238b26b4bd83eb290ecc`: 255 Tests, alle drei Architekturen und je drei Offline-Original-PNGs exakt nach Hash vor/nach Build geprüft, alle Artefakte grün.
- [x] `MainWindow.Cockpit.cs` + `CockpitSkinView.cs`: eigene große Querformat-Cockpit-Ansicht im Radio und Musikplayer (in normalem Fenster und Kodi-Vollbild, Maus-/Touch-/Tastatur-Navigation, sichtbarer Zurück-Knopf). Standardansicht wird ausgeblendet und unverändert wieder gezeigt, normale Senderwahl/Bibliothek/Navigation weiterhin verfügbar. Bestehende Play/Pause/Stop-/Queue-Handler, Uhr, Titel/Metadaten, Skins-Auswahl, pro Bereich atomare lokale Skin-Auswahl, vorhandenes Timer-Flyout und Wecker-Einstellungen. Keine zusätzlichen Player oder Stream-Downloads im Skin. Originalbild-Stil von DAB SPACE (Hintergrund, Logo-Platzhalter; Musik kann lokales Albumcover anzeigen), NEON BARS (24 segmentierte blaue Balken und Peaks), NEBULA MUSIC (3 Ringe), NEBULA PULSE (feste spiegelbildliche Transient-Kurve), NEBULA SKULL BASS (Originalgrafik und Bass-Lift/Ringe). Kein Personal-Skin.
- [x] Echte Music-PCM-Auswertung aus optionalem aktivem EQ-Wiedergabepfad (`EqLocalPlayback.EnableSpectrum/TryCopySpectrum`), nur bei sichtbar geöffnetem Nicht-DAB-Skin und laufendem Track. 80ms Update, 24 fixe Pufferwerte, Shape-Wiederverwendung, keine zweite Audiodekodierung und keine Aufnahme. Stop/Pause/Wechsel/Schließen deaktiviert FFT/Timer, Bildquellen nur bei ausgewähltem Skin geladen, Decode-Größen begrenzt, alte asynchrone Bilder verworfen; bei fehlendem Audio ausschließlich neutrale Anzeige mit Hinweis „Live-Spektrum nicht verfügbar“, keine Zeit-/Zufalls-Fakepeaks. Der Radio-Native-Pfad liefert aktuell noch kein PCM; nur statischer/neutraler Skin bis nächstes Paket. Kein behauptetes echtes Radio-Audiospektrum.
- [x] 408 Schlüssel je zehn Sprachkataloge, statischer Schlüssel-/Scope-Abgleich. Vorhandene 255 Pflichtregressionen unverändert, Folge-CI offen. Echte UI-/Fenster-/Klang-/Tablet-Prüfung bleibt offen. Radio-Favicon im Cockpit derzeit offline Platzhalter (Android liefert URL; begrenzter sicherer lokaler Logo-Loader noch offen).
- [ ] Paket 4c: optionaler Radio-AudioGraph-Pfad mit MediaSourceAudioInputNode + AudioFrameOutputNode + DeviceOutput; echter eigener PCM-Abgriff ohne Mikrofon/Loopback, niemals zusammen mit Native-MediaPlayer. Geräte-/Netz-Codec-Fallback natürlich, Fehler-/Lifecycle und Timer/Wecker/Wechsel sicher. Der funktionierende Radio-Native-Pfad bleibt als Standard/Fallback bestehen. Anschließend Logo-Loader und öffentliche Port-Parität/Low-End/RTL.


## Radio-Spektrum Paket 4c1: eigener AudioGraph-Adapter (25.12.2026)

- [x] #75 [Run 51785303960](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51785303960), Commit `bb33bca19f0e3cbc49dff1d196912b0efb0faa8a`: 255 Funktionstests, alle drei Architekturen und drei öffentliche Originalgrafiken je Artefakt grün. Radio-/Musik-Cockpit kompiliert. Echte UI-/Audio-Geräteprüfung offen. Referenzvergleich im Cockpit (CS0252) explizit mit ReferenceEquals korrigiert, vorhandene unabhängige Playlist-Warnung bleibt unverändert.
- [x] Offizielle [AudioGraph-API](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/audio-graphs), [MediaSourceAudioInputNode](https://learn.microsoft.com/en-us/uwp/api/windows.media.audio.audiograph.createmediasourceaudioinputnodeasync), [FrameOutput.GetFrame](https://learn.microsoft.com/en-us/uwp/api/windows.media.audio.audioframeoutputnode.getframe), [CsWinRT MemoryBufferReference Interop](https://github.com/microsoft/CsWinRT/pull/1673) geprüft. `RadioGraphPlayback.cs` ist **optionaler, noch nicht in Radio-UI eingebundener** Windows-AudioGraph-Adapter: genau eine ausgewählte HTTP(S)-Quelle, DeviceOutput zur normalen Wiedergabe und interner FrameOutput vom selben Input. Kein zweiter Netzwerkstream, keine Mikrofon-/System-Loopback-Aufnahme, keine Datei-/Audioaufzeichnung. Öffnen gestoppt (15s Timeout und Cancellation), explizit Play/Pause, Release aller Graph/Node/Source-Ressourcen, End-/Fehler-Ereignis für Dispatcher-gebundenen Fallback. Native Radio-Wiedergabe ist noch unverändert.
- [x] Eigene interne 32-bit-Float-PCM-Ausgabe mit Rate/Kanälen/Subtyp geprüft, `QuantumStarted` leert den FrameOutput regelmäßig (auch bei deaktivierter Analyse), `WindowsRuntimeMarshal.TryGetDataUnsafe` und tatsächliches `AudioBuffer.Length` gegen Kapazität/vollständige Frames/eine Sekunde validiert. Gültigkeitsbereich ausschließlich innerhalb der gehaltenen Buffer-Referenz, kein Speichern oder Weiterreichen des Pointers, keine Graph-Änderung im Audio-Callback. `RadioPcmAnalysis.cs`: vorhandene tatsächliche 24-Band-FFT plus eigener 150-Hz-Bass-RMS, volatile Snapshots, bei Pause/Stop/framelosem Zustand keine alten oder erdachten Daten, bei Restart frischer Analysezustand. 
- [x] Sechs zusätzliche reine Puffer-/PCM-Regressionsprüfungen (Länge/Kapazität/Format, kein Signal ohne Frame, numerischer Bass und FFT, Pause/Invalidierung). Kein Netzwerk-Audiostream im Test, keine echte Ausgabe oder Codec-Verifikation. Folge-CI offen.
- [ ] Paket 4c2: explicit Radio-Spektrum-Schalter im Cockpit; Native-MediaPlayer vor Graph-Öffnung stoppen und lösen, Graph bei Ende/Fehler/Stop/anderem Medienbereich/Schließen sicher freigeben, höchstens ein Stream, bei Fehler einmal sichtbar Native-Fallback nur wenn vorher Spielabsicht und Generation noch aktuell. Keine automatische Wiedergabe beim bloßen Anzeigen oder Wiederherstellen; Pause beibehalten, Graph-Nutzung auf Cockpit beschränken (bei Verlassen gegebenenfalls Wechsel zur bisherigen Native-Ausgabe ohne zweiten Stream), echte 24-Band-/Bass-Anbindung und zehn Sprachen. Geräte-/Netz-Codec-/Fokus-/Wecker-/Timer-Tests offen; keine Aussage über tatsächlich hörbaren Stream vor Nutzerprüfung.


### Radio-AudioGraph #76 – unabhängiger Asset-CDN-Ausfall und Viking-Entscheidung

- [x] #76 [Run 51786629945](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51786629945), Commit `1fdb3f79b8ef936630e8c5503baffd353f85da72`: AudioGraph-Adapter x86 und ARM64 kompiliert erfolgreich. Die x64-Matrix scheiterte ausschließlich beim CDN-Abruf von Skull-PNG nach vier HTTP-503-Versuchen, **vor** den x64-Tests; daher keine erfolgreiche 261-Test-Ausführung behauptet. 
- [x] `build/public-radio-assets.json` und `build/RadioAssets.ps1`: exakte öffentliche Asset-Allowlist mit festem Android-Ref, Länge und Blob-SHA zentralisiert. Die automatische CI lädt Originale einmal in einem getrennten vorbereitenden Job (manifestgebundener Cache; auch Cache-Inhalt stets neu validiert), alternativ zum Raw-CDN der offizielle [GitHub Git-Blob-Raw-Endpunkt](https://docs.github.com/en/rest/git/blobs) für exakt dieselbe SHA. Begrenzte Versuche, keine zusätzlichen Dateien, kein gelockertes Hash- oder Größenkriterium. Geprüfte Dateien via [Workflow-Artefakt](https://docs.github.com/en/actions/concepts/workflows-and-actions/workflow-artifacts) statt drei unabhängigen Downloads verteilt, jedes Matrix-Build prüft vor Kompilierung und nach Kopie in seine Ausgabe erneut alle Namen/Längen/Hashes. Folge-CI offen. 
- [x] Nutzer am 25.12.2026 13:43 MEZ ausdrücklich entschieden: **Viking in allen Windows-Builds** (x86, x64, ARM64 und später Personal-x64). DJane bleibt Personal; sonstiger Privatbereich bleibt vollständig ausgeschlossen. Bestehendes Android-Original am unveränderten Ref `ff3798bf9970ed236ce3d80d8561c8537d32d56b`, `app/src/main/assets/skins/NEBULA_VIKING_SKIN_LOOP_43s.mp4`, 20.211.013 Byte, Git-Blob `02b89575dfac0ac4c2e59568e6170684e7fbf573`. Nutzer braucht keinen Upload und kein Zusatzrepo. Noch kein Viking-Video in diesem Build: nach verifizierter Asset-Workflow-Korrektur eigener Paket-Schritt mit Originaldatei, stummem Offline-Loop (Radio/Musik separat), Fit, 3s ausblendbarer linker Holz-Bedienleiste wie Android, Touch/Maus-Rückkehr, Decoder-Freigabe bei Skinwechsel/Navigation, keine Personal-DJane-Dateien.


## Viking für sämtliche Windows-Builds – eigenes Paket (25.12.2026)

- [x] #77 [Run 51787190928](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51787190928), Commit `e4cd6a07b25e4fe6c360e284c78d93e33aebb35f`: zentraler Asset-Job, alle 261 Tests inkl. sechs echte numerische Radio-PCM-Prüfungen, alle drei Architekturen und Original-PNGs vor/nach Build hashgeprüft, Artefakte grün.
- [x] Nutzer ausdrücklich 13:43 MEZ Viking in allen Windows-Builds genehmigt. Android-Referenz `ff3798bf9970ed236ce3d80d8561c8537d32d56b`, `RadioScreen.kt`, `RadioVisualizerSkins.kt`, [Viking-Handoff](https://github.com/music4ever2026-collab/Nebula2026/blob/ff3798bf9970ed236ce3d80d8561c8537d32d56b/handoffs/NEBULA_VIKING_LEFT_CONTROL_PANEL_HANDOFF_2026-12-05.md) ausschließlich gelesen. Das Android-Originalvideo `NEBULA_VIKING_SKIN_LOOP_43s.mp4` (20.211.013 Byte, Blob `02b89575dfac0ac4c2e59568e6170684e7fbf573`) wurde exakt am gepinnten Ref bestätigt; jetzt als vierter, einziger freigegebener Video-Eintrag im zentralen öffentlichen Manifest. Automatisches CI-Offline-Artefakt, Prüfungen unverändert verpflichtend; keine weiteren Personal-Dateien/Skins, kein neuer Upload oder zusätzliches Repo.
- [x] Sechster öffentlicher Skin `NEBULA VIKING` in Radio- und Musik-Cockpit; eigener ausschließlich stummer lokaler `VikingLoopView` mit nativer MediaPlayer-Ausgabe, `IsLoopingEnabled`, `IsMuted`, Volume 0, deaktiviertem System-/Medientransport und Fit. Nur sichtbar/geladen startet er; asynchrone Open-/Fehler-Ereignisse an aktuelle Generation und Instanz gebunden, fehlende/inkonsistente Datei oder Decoderfehler zeigen lokalisierte Meldung. Skinwechsel, Rückkehr, Unload und Schließen räumen Video, Player und Source auf. Kein externes Video/Musik-/Runtime-Downloading, kein Eingriff in eigentliche Radio-/Musikwiedergabe und keine unnötige FFT beim Video.
- [x] `VikingControlPanel.cs`: links schmale dunkle Holzoptik, goldene Zierlinie, metallfarbene Knöpfe, blauer sichtbarer Runengriff, Slide-In/-Out (180 ms), Bedienung per Berührung/Maus/Klick/Keyboard. Reihenfolge Play/Pause, Stop, Skins, Timer, Wecker; im Musik-Cockpit zusätzlich Vor/Zurück. Dieselben tatsächlichen Cockpit-Callbacks und selben Zustände für Timer/Wecker, keine zweite Audio-Instanz. Panel blendet nach drei Sekunden ohne Eingabe aus; Dropdown und Timer-Flyout halten geöffnet, bei Ende startet Zeit neu. Griff und Berührung der Videofläche öffnen wieder; Rückkehr/Uhr oben bleiben erreichbar, untere Leiste und Metadaten nur im Viking-Skin ausgeblendet. Wecker öffnet bestehende Einstellungen (dabei wird Cockpit bewusst verlassen und Video freigegeben). Alle anderen Skins behalten normale Bedienung.
- [x] Dreierprüfung der Einstellungen aktualisiert und ein zusätzlicher Test für Viking-Persistenz und keine PCM-Analyse; DJane/Unbekannt bleibt verboten. 411 Schlüssel in zehn Sprachkatalogen, statischer Schlüssel-/Scope-Abgleich. Automatische Folge-CI offen. Echte Windows-Videoausgabe/Loop, Stummheit, Touch/Animation, Codec, Ressourcennutzung und Verhalten beim Wechsel stehen als Gerätetest aus.
- [ ] Danach Radio-AudioGraph ausdrücklich optional in vorhandene Wiedergabe und echtes Live-Spektrum integrieren (kein zweiter Stream), übrige öffentliche Paritäts-/Tablet-/Sprachprüfungen. Android und Main bleiben unverändert.


## Radio-Spektrum Paket 4c2: tatsächliche Einbindung in Cockpit und Radio-Wiedergabe (25.12.2026)

- [x] #78 [Run 51788698722](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51788698722), Commit `dd1e8383aa43d661737b951ed9f00bb17217ccbb`: alle 262 Tests, zentraler Asset-Job und alle drei Windows-Builds grün. Viking-Video exakt `02b89575dfac0ac4c2e59568e6170684e7fbf573`, vier Offline-Originale vor/nach jedem Build geprüft, Artefakte ~38,4 MB. Echte UI-/Videoloop-Prüfung bleibt offen. Nullability-Warnung bei Viking-Flyout-Ereignissen im Folgepaket korrigiert.
- [x] `MainWindow.RadioPlayback.cs` und `RadioRouteState.cs`: der normale native Radio-MediaPlayer bleibt Default, jetzt pro aktuell gewählter Quelle erzeugt und bei Wechsel mit Source freigegeben; native MediaOpened/Failed-Rückmeldungen an die jeweilige Instanz gebunden. In den vier echten Spectrum-Skins gibt es einen ausdrücklichen Live-Spektrum-Schalter für den angewählten Sender. Bei Aktivierung wird die bisherige Native-Quelle vor Öffnen des einen AudioGraph-Streams gelöst. Beim Wechsel zurück oder Verlassen des Cockpits wird zuerst der Graph beendet/freigegeben, dann bei bestehender Spielabsicht die Native-Ausgabe desselben Senders wieder geöffnet. Angrenzende Player (Musik/DivX/Live TV), Schlaf-Timer, Alarm, Stop, Senderwechsel und Fensterschließen nutzen weiterhin die gemeinsame Stop-Routine, jetzt auch mit Graph-Freigabe/Cancel. Generation + Cancellation + Abwarten des alten asynchronen Öffnens verhindern veraltete Quellen, parallele Radio-Decoder und spätes Autoplay. Pausiert bleibt pausiert; Graph-Auswahl bei Pause öffnet keine Quelle, Play erst ausdrücklich.
- [x] Fehler/Codec/Endpoint/Stream-Reaktion des Graphs auf Dispatcher gebunden, einmaliger sichtbar gekennzeichneter Native-Fallback ausschließlich bei noch gültiger Spielabsicht, kein Replay nach Stop. Sichere Freigabe und geordneter Cleanup auch bei Interop-/Eventfehlern. 
- [x] Cockpit liest tatsächlich gemessene 24-Band-Float-PCM und Bass-RMS aus dem aktuell laufenden Radio-Graph (80ms Timer, nur aktives sichtbares Spectrum). Kein Mikrofon-/System-Loopback, keine zweite Stream-Kopie und keine Aufzeichnung. Keine Fake-Balken, klare Anzeige wenn noch keine PCM-Daten/Start/Fehler/Fallback; DAB Space und Viking brauchen keinen PCM-Pfad, behalten Native-Player. Music-EQ-Spektrum bleibt separat unverändert. 
- [x] Fünf neue reine Zustandsprüfungen (native Default, pausierte Wahl, expliziter Start, veralteter Graph nach Native-Wechsel, Stop invalidiert alte Starts), 415 Schlüssel in zehn Sprachkatalogen statisch auf Parität/prefix geprüft. Keine echten Streams geöffnet, kein Geräte-, HLS-/Codec- oder Klangtest, Folge-CI offen.
- [ ] Echter Radio-Graph-Test am Windows-PC/Tablet mit verschiedenen freigegebenen Sendern: Start/Stop/Pause/Skin-/Bereichswechsel/Alarm, Network-Ausfall/Fallback, Ressourcen. Danach Radio-Logo-Favicon begrenzt aus tatsächlich gewähltem Sender-Metadata, Windows-Widget-Ersatz, öffentlicher Funktions-/Sprach-/Low-End-Audit. Main und Android weiterhin unverändert.


## DAB SPACE – Senderlogo und sichere Bildgrenzen (25.12.2026)

- [x] #79 [Run 51790315496](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51790315496), Commit `d80caf7abf0f7abbd4744d9b57c4efb1c35aa3dc`: 267 Tests, alle drei Architekturen und vier Original-Assets je Build vor/nach Kopie geprüft, Artefakte grün. Radio-Live-PCM-Pfad optional und kompiliert (echte Streams, Codec, Geräte weiterhin offen). Viking unverändert.
- [x] `RadioLogoClient.cs` + `MainWindow.RadioArtwork.cs`: DAB SPACE lädt nur das vorhandene Favicon des tatsächlich ausgewählten Radiosenders, ausschließlich bei sichtbarem DAB-Cockpit. Kein allgemeiner Logo-Suchdienst, keine Abrufe der ganzen Senderliste, keine neue Quelle für Audio. Originaler Offline-Platzhalter bleibt bei fehlendem/nicht unterstütztem Bild sichtbar. Ein Bild im Speicher, pro Wahl nur ein Versuch, alte Jobs mit Generation/Cancel verworfen und vor neuer Anforderung abgewartet; bei Skinwechsel/Back/Navigation/Schließen freigegeben. Keine Bilddateien persistiert. Der lokale Cover-Pfad im Musik-DAB bleibt separat.
- [x] Netzwerkgrenzen: nur HTTP/HTTPS-Standardport, keine Zugangsdaten, keine lokalen/privaten/reservierten IPs, DNS-Ergebnisse einschließlich gemischter öffentlicher/privater Antworten geprüft, TCP direkt auf geprüfte öffentliche Adresse (kein zweiter DNS-Lookup), keine Proxy-/Cookie-/Zertifikatsumgehung, HTTP/1.1 damit `ConnectCallback` gilt. Maximal zwei einzeln erneut validierte Redirects, nie HTTPS→HTTP, 7s Gesamtdeadline, Header-/Inhaltslängenbegrenzung und harter 512-KiB-Stream-Cap, bekannte binäre Raster-Signaturen (kein SVG/HTML). Decode-Header begrenzt auf 4096 je Seite/4 MiPixel, Ausgabe max. 360 Pixel; Fehler nur Platzhalter, niemals Radio-Playback-Fehler. Offizielle [.NET ConnectCallback](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler.connectcallback) und [DNS-API](https://learn.microsoft.com/en-us/dotnet/api/system.net.dns.gethostaddressesasync?view=net-10.0) geprüft. 
- [x] Zehn neue synthetische Sicherheits-/I/O-Grenztests (keine tatsächlichen externen Logo-Fetches oder Audio im CI). Vorhandene 415 Sprachschlüssel unverändert, keine neuen sichtbaren Texte nötig. Folge-CI offen. Echte Logo-/Netz-Timeout-/Bitmap-/Radio- und Tablet-Tests stehen aus.
- [ ] Weiter: native Windows-Alternative zu Android-Radio-/Musik-Widgets, öffentliche Ui-/Funktionalitätsparität, Schwachsystem-/RTL-/Stabilitätsabnahme und dokumentierte Restlücken. Main und Android weiterhin unverändert.


## Native Windows-Mini-Player als Widget-Alternative (25.12.2026)

- [x] #80 [Run 51791602200](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51791602200), Commit `08f0f15712cd8c17b8d197b461149149cd02607f`: 277 Tests inkl. zehn Logo-Sicherheits-/I/O-Grenztests, zentrale Artwork-Vorbereitung und alle drei Builds/Artefakte samt vier Original-Assets grün. Echtgerät/Logo-Abruf noch offen.
- [x] Android-Lesereferenz `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: NebulaMp3Widget.kt, NebulaRadioWidget.kt, NebulaWidgetSleepTimer.kt, [Widget-Handoff](https://github.com/music4ever2026-collab/Nebula2026/blob/ff3798bf9970ed236ce3d80d8561c8537d32d56b/handoffs/NEBULA_ANDROID_HOMESCREEN_WIDGETS_HANDOFF_2026-12-06.md). Android-Launcher-/MediaSession-Widgets lassen sich nicht unverändert in ungepackte WinUI-App übertragen. Als Windows-native Alternative auf derselben UI-Thread/Player-Instanz gemäß [Microsoft WinUI Mehrfenster](https://learn.microsoft.com/en-us/windows/apps/develop/ui/multiple-windows) und [OverlappedPresenter 1.8](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.overlappedpresenter?view=windows-app-sdk-1.8).
- [x] `MiniPlayerWindow.cs`, `MainWindow.MiniPlayers.cs`: **zwei getrennte kleine verschiebbare, skalierbare native Fenster** auf Wunsch geöffnet über Startseite und Radio/Musik-Ansicht. Je ein Radio- und Musik-Mini (mehrfaches Öffnen aktiviert das vorhandene Fenster), dunkler NEBULA-Stil, tatsächlicher Sender-/Titel-/Interpret, lokales Albumcover bzw. sicher begrenztes gewähltes Senderlogo (ein vorhandener gemeinsamer Artwork-Cache/Loader, Platzhalter). Radio Play/Pause/Stop und vorhandene Favoriten, Musik Play/Pause/Stop, Vor-/Zurück, Positions-/Daueranzeige und vorhandene lokal indexierte Playlist-Auswahl. Auswahl startet erst mit explizitem Play, Bibliothek bei Bedarf lesend initialisiert, keine ungefragte Wiedergabe. Option Immer-im-Vordergrund standardmäßig aus. Native Titelleiste/Fenstersteuerung, unabhängig platzierbar. Main/minimiert kann geöffnet bleiben; Mini-Fenster besitzen keinen Player, dieselben bestehenden Stop-/Play-/Queue-Handler, keine Doppelwiedergabe. Main-Schließen beendet Fenster, Wiedergabe und Mini-Timer; kein Android-Launcher-/Windows-Widgetboard-Versprechen.
- [x] `MiniPlayerTimers.cs`: getrennte Mini-Einschlaftimer Radio/Musik wie Android (1–720 Minuten, Countdown, +15/+30, Abbrechen; jeweils nur entsprechende Wiedergabe stoppt), bestehender globaler Einschlaftimer und Wecker bleiben unverändert. Timer nur laufende App/waches Gerät, kein OS-Wake/Autostart oder geplanter Neustart bei geschlossener App. Öffnen/Schließen des Mini-Fensters erzeugt keinen Audio-Player; gemeinsamer 1s-UI-Tick nur bei sichtbarem Mini oder aktivem Mini-Timer, bei Minimize/Restore über Fensterereignisse. Keine Hintergrundbildladungen, keine neue persistente Historie. Gemeinsame Musik-Cover-Anzeige bei sichtbarem Haupt-/Mini-Fenster, Radio-Artwork nur DAB/Radio-Mini sichtbar; alte Ergebnisse weiterhin generation- und cancel-gebunden.
- [x] 6 neue synthetische Timer-Regressionsprüfungen (inaktiv, unabhängig, nur einmalige passende Auslösung, Verlängern, Abbruch, Dauergrenze). 424 Schlüssel in zehn Sprachkatalogen auf Identität/Scope geprüft. Folge-CI offen. Echte Mehrfenster-/minimierte Wiedergabe-/DPI-/Fokus-/AlwaysTop-/Timer-/Tablet-Prüfung bleibt offen, keine native Launcher- oder Hintergrunddienstregistrierung.
- [ ] Danach Abschluss-Audit öffentliche Android/Windows-Portierung samt schwacher Windows-10-Tablets, vollständige Sprach-/RTL-/Layout-Prüfung, tatsächliche Testmatrix und dokumentierte Restlücken. Separate Personal-x64-Version und Videothek erst danach gemäß Nutzerauftrag. Main/Android unverändert.


## #81 bestätigt / öffentlicher Funktionsabgleich (25.12.2026)

- [x] #81 ([CI 51793433322](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51793433322), Commit `62f54f1c7dd3b385be35f6a36a9f314159a8c5d1`): alle 283 Funktionstests im x64-Job erfolgreich; Originalgrafik-Vorbereitung einschließlich Viking und alle drei Architektur-Builds/Artefakte erfolgreich, vier Original-Asset-Hashes vor und nach jedem Build geprüft. Zwei eigenständige native Mini-Fenster; tatsächlicher Fenster-/Touch-/Audio-/Timer-Test offen.
- [x] Erneuter Bestand gegenüber Android-Lesereferenz `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Android `NebulaCodecInventory.kt` und DivX-Codec-Dialog, öffentliche Home/UI-Handoffs, TV-Logo-Galerie, Browser-HTML-Viewer-Plan, Player-Zoom, Diagnose und öffentliche Backup-Funktion als Abgleichspunkte identifiziert. HTML-Viewer ist in Android noch als Plan dokumentiert, daher nicht als bereits vorhandene Funktion behaupten; keine neuen Anbieter oder Zugriffsumgehungen.
- [x] DivX-Gerätecodec-Info implementiert: `CodecInventory.cs` (begrenzte, sortierte Darstellung) und `MainWindow.DivxCodecs.cs`. Nur bei Nutzerklick native Windows-Media-Core-`CodecQuery.FindAllAsync` für Video- und Audiodecoder, getrennte Fehler-/Leerzustände, Scrollansicht, keine Audio-/Video- oder Netzwerkprobe, keinerlei Änderungen am vorhandenen Player. Keine erfundene Hardware-/Softwareklassifizierung. Microsoft [CodecQuery](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/codec-query) ab Windows 10 15063; Sollziel 19041. Keine Garantie für konkrete Dateien/Container oder Hardwarebeschleunigung. 5 neue reine Darstellungstests, 430 Schlüssel in zehn Sprachkatalogen statisch abgeglichen; Folge-CI offen.
- [ ] Noch zu vergleichen/portieren: aktuelle öffentliche TV-Logo-Galerie über bestehende autorisierte Assets, DivX-Format-/Player-Abgleich (lokale native Decoder, Zoom/Fit und ausstehende optionale kompatible Codec-Engine, kein ungeprüftes großes Paket), native öffentliche Backup-/Diagnosefunktionen und Android-UI-Parität; Browser-Quelltext/Live-DOM bleibt geplanter, getrennt zu bewertender Block. Danach Ressourcen- und RTL-Abnahme, keine Hardwareleistung ohne Messung behaupten.
- [ ] Low-End-Inventur: `MainWindow.Live.cs` erstellt aktuell einen TV-MediaPlayer bereits beim Start; nach der Codec-Info die Erzeugung auf erste tatsächliche Wiedergabe verlagern und Player beim Stop freigeben, sofern separat abgeglichen. WebView2, Musikscan, DivX-Scan und Reader bereits bedarfsbezogen; weitere Timer, Bibliotheksspeicherung, Bild-/Logo-Caches und UI-Größen prüfen. Windows 10 x64 Lenovo, Touch/Maus/Tastatur, reale Arbeitsspeicher-/CPU-/Startzeitmessungen mit identischem Szenario, keine Vorab-Geschwindigkeitsgarantie.
- [ ] Separate Personal-x64-Version erst nach öffentlicher Portierung; Videothek gemeinsamer letzter Featureblock. Android bis dahin unveränderte Lesereferenz, Main bleibt unangetastet.


## #82 bestätigt / Low-End-Paket TV-Lebenszyklus (25.12.2026)

- [x] #82 ([CI 51794763670](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51794763670), `18e1bdc7020169d57f59c363acddbbe9c1c32345`): 288 Tests, Grafiken-/Viking-Hashes vor/nach Paketierung und alle drei Builds/Artefakte bestätigt. Tatsächlicher Codec-Dialog am PC noch offen.
- [x] Eager-TV-MediaPlayer aus Startpfad entfernt. `LiveVideoHost` bleibt ein leeres Grid bis zur expliziten Sender-/Quellenauswahl; erst dann native Ansicht, Player und MediaSource erstellen. Neue `LivePlaybackSlot<T>` hält maximal eine UI-Thread-eigene Lease. Vor nächster Quelle, Stop, Navigation, Sleep/Alarm, Wechsel zu Musik/Radio/DivX, Fehler oder Fensterschluss Lease zuerst invalidieren, dann unabhängige Pause/Source=null/View-Detach/Dispose und Host leeren; veraltete MediaFailed-Callbacks werden ignoriert. Quelle bleibt nach Fehler zur Auswahl eines anderen Anbieters verfügbar. Kein automatischer zusätzlicher Stream, keine geänderten Playlist-Adressen.
- [x] EPG-Minutenaktualisierung läuft nur noch, wenn die EPG-Ansicht geladen und sichtbar ist; bei Ausblenden/Unload/Close stoppen. Die explizite Guide-Aktualisierung bleibt bestehen.
- [x] Sieben zusätzliche reine Lebenszyklus-Assertions (inkl. Invalidierung innerhalb Dispose, Single-Owner, mehrfacher Stop und alter Callback); 430 vorhandene Lokalisierungsschlüssel unverändert. Folge-CI offen. Reale native Medienfreigabe, Senderwechsel, EPG-Timer und Startzeit-/RAM-Messung am Lenovo müssen noch geprüft werden.
- [ ] Nächster Abgleich: TV-Logo-Auswahl/Galerie und gebundene Bildressourcen, öffentliche Backup-/Diagnosefunktionen und weitere Player-/Layout-Parität; weitere Low-End-Kandidaten nach Lastprofil. Main/Android unverändert.


## #83 bestätigt / TV-Logo-Galerie (25.12.2026)

- [x] #83 ([CI 51795890241](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51795890241), `8f21c9f470e41cee3d2809afd16a0abc05224001`): 295 Tests; Vorbereitung und drei Builds/Artefakte sowie vier Original-Asset-Hashes vor/nach Paketierung geprüft. Echte Medienfreigabe und RAM-Messung am Tablet noch offen.
- [x] Vergleich mit Android-`TvLogoGallery.kt` und `TvLogoAssets.kt` am Lesereferenz-Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Android zeigt suchbare Kacheln, markiert manuelle Auswahl und bietet automatische Zuordnung/Abbruch. Windows ersetzt reine Dropdown-Liste durch `TvLogoGalleryDialog.cs`: neun auswählbare Kacheln pro Seite, Suche mit Seitenwechsel, markierte Auswahl bleibt auch beim Filtern erhalten, nur explizite Auswahl/Bestätigung oder Auto-Reset speichert; weiterhin die bestehende Zuordnung nach ID/Name. Aktuell manuell gewähltes Logo öffnet auf seiner Seite. Keine neuen Provider oder Stream-Adressen.
- [x] Galerie bleibt speicherschonend: bestehende 188 Logo-Dateinamen/Pin-Allowlist, nur gewählte Seite wird nach 150 ms geladen; eine serielle Worker-Kette, kein Massen-Download, 15 s je Seite, max. 512 KiB pro geprüfter Rasterdatei, Dimensionen max. 4 MP/4096, Anzeige 144 px, keine Redirects (bestehende Radio-Logo-Funktion unverändert), bei Such-/Seitenwechsel oder Schließen Cancel und Bildreferenzen freigeben. Namen bleiben ohne Bild auswählbar. Kein zusätzliches Disk-Cache, keine Änderungen an den bestehenden EPG-Logo-URLs außerhalb der Galerie. Keine Live-Netzwerkanfrage im Test.
- [x] Acht neue reine Such-/Seiten-/Auswahl-/Allowlist-Tests, 433 Textschlüssel in zehn Sprachkatalogen statisch abgeglichen; Folge-CI offen. Echte Galerie, Bild-Timeout, Touch und kleine Fenster am PC testen.
- [ ] Weitere öffentliche Parität: öffentliche Datensicherung, Diagnose, DivX-Fit/Zoom und kompakte/responsive Oberfläche; anschließend Ressourcen- und RTL-Abnahme. Personal-x64 getrennt nach öffentlicher Portierung; Android weiterhin nur lesend.


## #84 bestätigt / Öffentliche Datensicherung, Paket 1 (25.12.2026)

- [x] #84 ([CI 51797182887](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51797182887), `e4ce260cd930c50bb5001c626554657d4a387f96`): 303 Tests, Originalgrafiken/Viking vor und nach jedem der drei Builds und Artefakte geprüft. Reale Kacheln-/Touch-Abnahme offen.
- [x] Android `NebulaBackup.kt` am Lesereferenz-Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: öffentliches v1-JSON für TV-Playlists, Cache, Guide-Reihenfolge, Radio- und Browserfavoriten. Windows führt eigenes, ausdrücklich nicht binärgleiches Format `NEBULA_WINDOWS_PUBLIC_BACKUP` v1 ein. `PublicBackupStore.cs` erfasst ausschließlich fünf reglementierte öffentliche Store-Dateien (TV-Playlists mit aktiver Liste, Guide-Senderreihenfolge, manuelle TV-Logos, Radio- und Browserfavoriten). Keine automatisch erneuerbaren Netzwerk-Caches, Mediendateien, Lizenz, Cookies, Webseitenverlauf, private Module, Windows-Verlaufsfunktionen oder rekursiver Export aus AppData. Gespeicherte erlaubte HTTP(S)/RTSP-URLs bleiben Teil des lokal gewählten Backups; eingebettete Userinfo-Zugangsdaten werden abgelehnt. Keine Live-Netzwerkoperation.
- [x] Begrenzte 20-MiB-Dateien, Prüfung von Format/Version, Pflichtfeldern, Listen-/Kanal-/Textgrenzen, eindeutigen IDs/Reihenfolge, unterstützten URL-Protokollen und Logo-Allowlist; Ausgabe atomar mit zufälliger temporärer Datei, Ziel nicht innerhalb App-Store. Wiederherstellung ist als explizit geplante Transaktion für den nächsten Start vorgesehen: gültiges Pending-Journal, Aufnahme bisheriger Daten und alter Sicherung vor erster Ersetzung, fünf vorbereitete Ausgaben, atomarer Austausch je Datei, Wiederanlauf nach Unterbrechung bzw. versuchte Rücksetzung bei Fehler; keine Änderung vorhandener Daten beim Planen. Keine absolute Multi-Datei-Atomarität bei Stromausfall behaupten.
- [x] 19 neue synthetische Regressionen in isoliertem Temp-Ordner (keine Nutzerdateien): Export/Roundtrip, Ausschluss fremder Dateien und Zielschutz, vorgemerkte/angewandte Wiederherstellung, alter Backup, ungültige Daten und Größenlimit. Folge-CI offen.
- [ ] Paket 2: Einstellungen-Schaltflächen, Dateiauswahl, Voransicht der betroffenen Daten/Zahlen, explicit Bestätigung und Hinweis, alle NEBULA-Fenster vor Neustart schließen; Pending-Verarbeitung vor MainWindow-Initialisierung, verständlicher Erfolg/Fehler und vorhandenes Backup sichtbar. Mehrinstanz-Schutz für ausstehende Wiederherstellung prüfen. Android-Import/-Export nicht behauptet; für echte Interoperabilität getrennte Schema-Zuordnung erforderlich. Geräte-Test offen.


## #85 bestätigt / Öffentliche Datensicherung, Paket 2 (25.12.2026)

- [x] #85 ([CI 51798670836](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51798670836), `dab68029313dd03e73095c0a203a545bded3e747`): 322 Tests; vier Original-Asset-Hashes vor/nach Paketierung, alle drei Builds/Artefakte bestätigt.
- [x] Datensicherung jetzt in Einstellungen als Windows-eigenes JSON mit Dateiauswahldialog, fünf Datenbereichen, Anzeige der Mengen und expliziter Bestätigung für den nächsten Start. Sicherung/Prüfung/Vormerken off UI thread, kein automatisches Wiedergeben, kein erzwungener Neustart. Vorherige Sicherung kann erneut ausgewählt werden. Noch nicht begonnene, valide Wiederherstellung ist ausdrücklich abbrechbar; ein begonnenes Recovery-Journal darf nicht gelöscht werden. Dateiinhalte/URLs nur lokal; keine privaten Bereiche, Medien oder Lizenzdaten, keine automatische Übertragung.
- [x] `PublicBackupStartupScope.cs`: pro Windows-App-Instanz geteiltes Read-Handle, exklusiver Lock während Restore vor MainWindow-Initialisierung, benannter kurzer Gate für Start/Handover, separate Queue/Cancel-Synchronisierung und nicht überschreibende Pending-Datei. Weitere Instanz verschiebt Restore, nachdem alle Fenster geschlossen wurden wird er bei Neustart angewandt. Bei nicht abgeschlossenem Recovery bleibt die normale App-Oberfläche zum Schutz der Einstellungen geschlossen, vorherige Sicherung und Journal bleiben erhalten. Nur neue Versionen mit diesem Guard koordinieren sich; ältere NEBULA-Versionen während Wiederherstellung schließen. Keine allgemeine Garantie gegen externe Prozesse oder Stromausfälle.
- [x] Sieben zusätzliche synthetische Temp-Ordner-Tests: Normalstart, Cancel, zweites Handle verhindert Restore, unveränderte Daten im Deferred-Fall, exklusiver Neustart, Verbot von laufendem Journal-Abbruch, Rollback-Fortsetzung. 452 Lokalisierungsschlüssel in zehn Katalogen statisch abgeglichen; Folge-CI offen. Echte Datei-Picker/Windows-Neustart/Mehrinstanz-Abnahme folgt am Nutzer-PC.
- [ ] Android-Datenaustausch ist nicht implementiert (anderes Format); ggf. später gezielter Import nach Quellschema. Weitere öffentliche Diagnose-/Player-/Layout-Parität und Low-End-/RTL-Abnahme fortsetzen; Main/Android unverändert.


## #86 bestätigt / Öffentliche Diagnose, Paket 1 (25.12.2026)

- [x] #86 ([CI 51800302168](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51800302168), `d5d43bbae827fe7f125a1f6dbf4b4dde336444d0`): 329 Tests, alle drei Builds/Artefakte und vier Original-Asset-Hashes vor/nach Paketierung geprüft. Echte Datei-Picker/Neustart-/Recovery-Abnahme offen.
- [x] Android `NebulaDiagnosticLogger.kt` am Lesereferenz-Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Android-Schalter und Modulauswahl, dort standardmäßig aktiv, Logrotation und expliziter Export. Für Windows bewusst datensparsam standardmäßig aus, nur nach Nutzeraktivierung. `PublicDiagnosticLog.cs` und `PublicDiagnosticService.cs`: ausschließlich öffentliche Modulcodes und feste Ereignis-Enums mit UTC, keine frei übergebenen Texte, Exception-Nachrichten/Stacks, Dateien/URLs, Sender-/Medientitel, Suchanfragen, Anmeldedaten oder private Module. Nur lokal, keine Telemetrie oder automatische Übertragung.
- [x] Begrenzte zwei Logdateien à max. 1 MiB, Rotation, Vorschau letzte 200 gültige Zeilen, Export nur explizites Ziel außerhalb App-Datenspeicher und nur gültige feste Logzeilen, Löschung nur zwei feste Logs. Vor Opt-in kein Schreibvorgang oder Worker, bei aktivem Filter ein serieller Worker mit 128 Ereignissen, bei Überlast älteste verwerfen, Modulfilter und Abbruch bei Ausschalten, Mutex für Mehrinstanz-Dateizugriffe. Best-effort, keine Garantie für vollständiges Crash-Log und keine Unterdrückung von Exceptions.
- [x] 14 neue isolierte synthetische Assertions (Opt-in, Filter, keine freie Datenform, Rotation/Größe, Export/Dateigrenze und Löschumfang). Folge-CI offen. Noch **keine aktive UI-Anbindung oder Ereignisverdrahtung**; Paket 2 stellt diese her, inklusive aktivierbarer Schalter, Vorschau, Dateiauswahl, ausdrückliche Löschbestätigung und öffentliche Player-/Datei-/Browser-/Sicherungsereignisse. Main/Android unverändert.


## #87 bestätigt / Öffentliche Diagnose, Paket 2 (25.12.2026)

- [x] #87 ([CI 51801728610](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51801728610), `bf5f4b2c87ba18359f26e376d213689628d95575`): 343 Tests, drei Builds/Artefakte und Originalgrafiken/Viking vor/nach Paketierung geprüft.
- [x] Diagnose-Einstellungen implementiert: Opt-in standardmäßig aus, zehn öffentliche Modulfilter, lokale Vorschau der letzten 200 gültigen Ereignisse, TXT-Dateiauswahl, ausdrückliche Bestätigung beim Löschen der zwei Protokolle. Datei-I/O im Hintergrund, Schalter und Aktionen während Verarbeitung gesperrt. Kein Hintergrundtimer, keine Telemetrie. Vor jeder App-Ereignisspeicherung zusätzlich persistierte Opt-in-/Modulprüfung unter Dateigate, damit Deaktivierung durch andere Instanz tatsächlich keine weiteren Zeilen zulässt.
- [x] App-Start/Schließen, best-effort UnhandledException (nicht unterdrücken, keine Exceptiondaten), Radio-Suche/Playback/Fallback/Fehler/Stop, TV-Quelle/Fehler/Stop, Musik-Anforderung/Fallback/Fehler/Stop, DivX-Start/Ready/Fehler/Stop, Browser-Aufruf/Fehler, Commander-Operationen/Abbruch/Fehler, eBook-Öffnen/Readerfehler, Discovery-Suche/Fehler und Backup-Ereignisse angebunden. Ausschließlich feste Codes; keine URL, Pfade, Namen, Titel, Suchbegriffe, Inhalte, Passwörter, Rohdaten oder privaten Module. Kein Audio-/Video- oder Dateierfassungspfad geändert. Ereigniscodes Started/Opened sind ausgewählte Bedien-/Playeranforderungen, kein Nachweis echter Wiedergabe; Ready nur vorhandene MediaOpened/Graph-Ereignisse.
- [x] Ein weiterer synthetischer Test zur instanzübergreifenden persistenten Opt-in-Prüfung; 469 Textschlüssel in zehn Katalogen statisch abgeglichen. Folge-CI offen. Echte UI-/Export-/Lösch- und Abnahmetests offen. Kein Anspruch auf vollständiges Crash-Log.
- [ ] Weitere öffentliche Abgleiche: DivX Fit/Zoom/Gesten, optionale native Codecwege nur nach reeller Architektur-/Lizenzprüfung; kleine Fenster/Tablet-Layout, RAM/CPU/Start-/RTL-Abnahme. Personal-x64 erst danach; Android nur lesend.


## #88 bestätigt / Android-DivX-Bedienabgleich (25.12.2026)

- [x] #88 ([CI 51803157377](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51803157377), `bbf29ca0b78c1215ae3e2ec3dd6a88b541f45876`): 344 Tests; drei Builds/Artefakte sowie vier Original-Asset-Hashes vor/nach Paketierung geprüft. Echte Diagnose-/Export-/Löschprüfung offen.
- [x] Tatsächliche Android-Referenz `NebulaDivxScreen.kt` am Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Fit/Fill/Zoom, ±10s Doppeltap, Geschwindigkeits- und Lautstärkesteuerung. Windows nutzt native `MediaPlayerElement.Stretch` nach [Microsoft-Dokumentation](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.mediaplayerelement.stretch): Anpassen (Uniform, vollständiges unverzerrtes Bild einschließlich Hochkantvideo), Füllen (Fill, bewusste Streckung) und Zoom (UniformToFill, bewusster Beschnitt). Jeder neue Film beginnt in Anpassen; Moduswahl wirkt nur auf Darstellung desselben Players. Nativer Zoom-Doppelknopf ausgeblendet, eigene Vollbild-Rückkehr bleibt auch bei schmalem Fenster fest sichtbar.
- [x] Sichtbare Touch-/Maus-/Tastatur-Schaltflächen −/+10 s ohne Abfangen von Transportgesten, Sprung mit tatsächlichem `PlaybackSession.CanSeek` und `NaturalDuration` begrenzt, Buttons erst bei verfügbarem Seek; aktuelle Session-/Generation bei Duration-/Ranges-Events geprüft, kein neuer Timer. Lautstärke bleibt pro DivX-Player (für folgenden Titel derselben Sitzung übernommen), native Geschwindigkeits- und Lautstärkesteuerung erhalten; keine Änderung der Systemlautstärke/Helligkeit. Kein zweiter Decoder, kein Codecwechsel.
- [x] Acht neue Tests für Moduswechsel, Lautstärkebegrenzung, Seek-Schritte und Rand-/Overflow-Fälle; 476 Textschlüssel in zehn Katalogen statisch abgeglichen. Folge-CI offen. Echte Hochkant-/Querformat-, Ton-, Seek- und Touch-/Tastaturtests offen.
- [ ] Android-Picture-in-Picture (native Windows-Kompaktfenster-Alternative separat prüfen), optionaler Codec-Engine-Abgleich, kompakte Tablet-Ansicht und Low-End-/RTL-Abnahme. Androids globale Gesten für Displayhelligkeit/Systemlautstärke werden nicht ungefragt auf Windows übertragen; Windows-Touch-Alternative statt Android-Gesten. Main/Android unverändert.


## #89 Buildkorrektur (25.12.2026)

- [x] #89 Run 51804595952, Commit `3d5a83236f07198bd454f69c8cbbea144d3fe231`: x64 alle 352 reinen Funktionstests erfolgreich; drei Builds rot ausschließlich CS1061 an `IsFullWindowButtonVisible` und `IsFullWindowEnabled` (UWP, nicht Teil der WinUI 3 1.8-API). Keine drei Artefakte. Entfernt ausschließlich beide nicht vorhandenen Eigenschaften; native Zoom- und Lautstärke-/Geschwindigkeitssteuerung, sichtbarer eigener Vollbildknopf, Bildmodi und Seek unverändert. Folge-CI offen. User über tatsächlichen Fehler informiert.


## #90 bestätigt / DivX-Bild-im-Bild (25.12.2026)

- [x] #90 ([CI 51805767883](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51805767883), `6d0b30ba3830b60e4603e1d7131c58c4c5d629f3`): alle 352 Tests, drei Builds/Artefakte und vier Original-Asset-Hashes vor/nach Paketierung geprüft; #89 korrigiert. Echte Video-/Touch-Abnahme offen.
- [x] Androids DivX-PiP erhält ein Windows-natives Pendant mit `CompactOverlayPresenter` (Windows App SDK 1.8, [Microsoft Windowing](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/windowing/windowing-overview), [CompactOverlayPresenter](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.compactoverlaypresenter)). Explizit nur bei geöffnetem DivX-Video, dasselbe Hauptfenster und derselbe MediaPlayer; keine zweite Dekodierung, kein Autoplay oder Hintergrunddienst. Kleine Systemfensterposition/Größe durch Windows, andere Desktop-Apps benutzbar. Die große Video-Toolbar/Überschrift wird im kleinen Fenster ausgeblendet; native Transportsteuerung bleibt, gut erreichbarer globaler Rückkehrknopf, F12/Escape.
- [x] Zustandsmodell trennt App-/Browser-/Video-Vollbild und exklusiven Kompaktmodus; beim Wechsel Vollbild↔Kompakt wird der zuvor gespeicherte normale Presenter nicht überschrieben; wiederhergestellte Fenstergrenzen/Maximierung erhalten, vorheriger Video-Fokus und eigener Kodi-Modus beim Verlassen erhalten. Stop/Navigation beendet kompakte Darstellung und respektiert unabhängiges App-Vollbild. System-Presenterwechsel beobachtet, Fehlerfall versucht vorherigen/normalen Presenter, Rückkehrknopf bleibt erreichbar. Keine Änderungen an MediaSource, Codec, Audio oder Resume-Pfad.
- [x] Sieben neue reine Zustands-Tests, 479 Textschlüssel in zehn Ressourcen statisch abgeglichen; Folge-CI offen. Echte native Kompaktfenstergröße/-platzierung, Alt-Tab, F12/Escape, Pause/Stop/Navigation bei Windows 10/11 noch gemeinsam prüfen. Nicht mit Android-Launcher-/Hintergrund-PiP gleichsetzen.
- [ ] Öffentlichen Port abschließend auf echte verbleibende Funktions- und UI-Lücken abgleichen (Codec-Verfügbarkeit, kompakte Tablet-Ansicht und Ressourcennutzung); anschließend Low-End/RTL/Messplan und separate Personal-x64-Version. Main/Android unverändert.


## #91 bestätigt / DivX-Codec-Strategie und expliziter Ausweichweg (25.12.2026)

- [x] #91 ([CI 51807104652](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51807104652), `7779693e1e24acdd1ac9b9ed1a612c49ab6cea45`): 359 Tests, alle drei Builds/Artefakte und Originalgrafiken/Viking vor und nach Paketierung geprüft. Echte PiP-/Fenster-/Videoabnahme am PC ausstehend.
- [x] Androids tatsächlicher DivX-Decoder nutzt LibVLC. Windows nutzt bisher die installierten nativen Windows-Decoder (#82) für den schlanken Standardpfad. Konkrete Dateiformate und Hardwarebeschleunigung sind daher nicht automatisch identisch. Recherche: offizielles [LibVLCSharp.WinUI 3.10.2](https://www.nuget.org/packages/LibVLCSharp.WinUI/3.10.2) unterstützt .NET 10/WinUI 3, LGPL-2.1-or-later; [VideoLAN.LibVLC.Windows 3.0.24](https://www.nuget.org/packages/VideoLAN.LibVLC.Windows/) ist ein rund 138,5 MB großes Mehrarchitektur-NuGet-Paket (nicht pro fertiger Architekturdatei). Der [Upstream-Changelog](https://github.com/videolan/libvlcsharp/blob/3.x/NEWS) bestätigt ARM64-Native-Laden ab passender 3.0.23.1-Native-Version. Offizielle WinUI-View ist vorhanden. Vor möglicher Auslieferung LGPL-Quellen-/Notices, Plugin-Lizenzen und tatsächlichen architekturspezifischen Inhalt verifizieren. Aufgrund Nutzerwunsch nach schlanken Tablets und fehlender realer Formatmessungen **aktuell keine zusätzliche Codec-Bibliothek gebündelt**. Native Wiedergabe zunächst mit tatsächlichen Nutzerdateien prüfen; optional integrierte LibVLC-Route separat bei Bedarf, native Standardroute bleibt. Kein Anspruch auf identische Codecs.
- [x] Wenn der native Player scheitert, zeigt DivX nun den technischen Windows-Fehlercode (MediaPlayerError/HRESULT, keine rohen Exceptiontexte) und bietet einen klar beschrifteten optionalen externen Player-Weg über [Windows LaunchFileAsync](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-the-default-app-for-a-file) mit System-App-Auswahl. Nur explicit Nutzerklick, dieselbe zuvor geprüfte unveränderte lokale Videodatei, weitere Identitätsprüfung vor Launcher, alte Vorgänge nach Navigation ignorieren, UNC/relativ abgelehnt; keine automatische App-Installation/Netzanfrage/zweite Dekodierung. Hinweis: Der externe Player hat eigene Verlaufseinstellungen, ausschließlich öffentlicher DivX-Bereich; nicht als Privatplayer verwenden. Drei weitere synthetische Dateitests, 483 Schlüssel in zehn Katalogen; Folge-CI offen. Echte Windows-App-Auswahl und Dateiformate noch testen.
- [ ] Abschlussabgleich für öffentliche Oberfläche, Low-End-Optimierungen und Sprach-/RTL-/Gerätetestplan fortsetzen. Optionaler integrierter Codecwechsel erst nach realem Bedarf oder ausdrücklichem Wunsch, keine ungetestete große Abhängigkeit ungefragt in Standardpakete. Main/Android unverändert.


## #92 bestätigt / Originale Produktkennung und Über-Dialog (25.12.2026)

- [x] #92 ([CI 51808595265](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51808595265), `5064dd9ffb3ec65e37f731f86803c67ac613db7f`): 362 Tests; drei Builds/Artefakte plus vier Original-Asset-Hashes vor/nach Paketierung geprüft. Realer Codec-/Externe-App-Test offen.
- [x] Android öffentliche Über-Ansicht `NebulaMenu.kt` am Commit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`: Entwickler Andre Schlüter, Version, Edition und Dank an genutzte Bibliotheken. Windows eigener Über-Dialog in Einstellungen mit originalem Symbol, tatsächlich aus Assembly gelesener Version (nicht Android 1.1 oder erfundener Release), laufender Prozessarchitektur, Entwicklungsstand, öffentlichem Entwicklercredit und tatsächlich vorhandenen Windows-Bibliotheken/THIRD_PARTY_NOTICES. Kein Zugriff/Änderung an Lizenzsystem oder Privatbereich.
- [x] Android-Originalsymbol `app/src/main/res/mipmap-nodpi/ic_launcher.webp`, Git-Blob `344913f4f8c781bf6b8a5a04725e523b9ad34e82`, 4922 Byte, 128×128 RGB aus autorisiertem Nutzer-Repo gelesen und SHA tatsächlich geprüft. Bildformatkonvertierung allein: identische Pixel in PNG (Git-Blob `73cd63e92785445f3c99d3d4363e72e006fab6fe`, 37034 Byte) und Windows-ICO mit 7 Größen 16/24/32/48/64/96/128 (Git-Blob `8ef53f4bc42eeaaafb13df282aa4ba2659012dd7`, 135822 Byte). Original-WebP zum Nachvollziehen im Quellbaum, nicht im Build kopiert. Kein neues Artwork, keine grafische Neugestaltung. Pillow-Konvertierung auf eigenem Cloud-Rechner nur Assetformat, kein manueller Software-Build.
- [x] `ApplicationIcon` im Projekt, `AppBrand.TryApply` für Haupt- und Mini-Fenster nach [Microsoft AppWindow.SetIcon](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.seticon?view=windows-app-sdk-1.8), Fehler der Dekoration verhindern keinen Start. About-PNG nur bei Dialogklick laden. CI verifiziert beide Brand-Asset-Hashwerte im fertigen Output jeder Architektur zusätzlich zu Originalgrafiken. 493 Textschlüssel in zehn Ressourcen statisch abgeglichen. Weiterhin 362 vorhandene Tests, Folge-CI offen. Echte Darstellung im Explorer/Taskleiste/Titelleiste/Über-Dialog am Nutzer-PC prüfen.
- [ ] Öffentliche Low-End-/Layout-/Sprachparität und Nutzertestmatrix; Main und Android unverändert.


## #93 Buildkorrektur (25.12.2026)

- [x] #93 Run 51810178881, `ac0eaa316d57c58a4e037480abdea0d59fccb841`: 362 Funktionstests erfolgreich; C#-DLL erstellt, danach alle drei Builds rot durch WinAppSDK PRI175/PRI277 doppelte Resource `Files/Assets/Brand/NEBULA.ico`. `ApplicationIcon` und expliziter Content-Eintrag führten zur Doppelerfassung. Entfernt nur den expliziten ICO-Content-Eintrag; integriertes EXE-Symbol bleibt, freistehendes identisches Icon für AppWindow.SetIcon wird nach Build per MSBuild Copy in `Assets/Brand` ausgegeben, ohne erneuten PRI-Content-Eintrag. PNG und CI-Hashprüfung bleiben unverändert. Folge-CI offen. User über tatsächlichen Fehler informiert.


## #94 Ressourcenindex-Korrektur fortgesetzt (25.12.2026)

- [x] #94 Run 51811344620, `177e49f8e6438e655ee0329f56ef7e7971d1f099`: 362 Funktionstests erfolgreich; PRI175/PRI277 nun für `Files/Assets/Brand/NEBULA.png`, nicht mehr für ICO. Keine drei Artefakte. Das belegt doppelte Brand-Asset-Einträge durch WinUI-Standardaufnahme plus expliziten Content. Beide Brand-Dateien vom expliziten Content/None entfernt, da die App über absolute Dateipfade zugreift; `ApplicationIcon` als Compilerressource bleibt. Nach Build beide unveränderten Dateien per Copy ausgeben. CI prüft beide exakten Hashes weiterhin; keine Deaktivierung von PRI oder sonstigen Prüfungen. Folge-CI offen.


## #95 bestätigt / Low-End-Optimierung 1: Startpfad (25.12.2026)

- [x] #95 ([CI 51812463926](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51812463926), `647b43858ea3d2811bf2f3b23164e3998a0dd127`): 362 Tests und alle drei Builds/Artefakte grün; vier Radio-Originale vor/nach Paketierung, beide Brand-Assets genau geprüft. ICO/PNG als separate Kopie nach Build, EXE-Icon erhalten, keine PRI-Abschaltung. Reale Darstellung am Windows-PC offen.
- [x] Startpfad überprüft: Commander erzeugte zwei vollständige Listenansichten/Steuerungen, Discovery lud Merkliste/Katalogkonfiguration und Browser Favoriten bereits vor jeder Nutzung; TV-Guide las manuelle Logos/Reihenfolge beim Start. Neu: `DeferredSetup` UI-Thread-Einmalinitialisierung beim tatsächlichen ersten Öffnen der jeweiligen Ansicht, schützt vor reentranten XAML-Ereignissen und erlaubt Wiederholung bei Fehler. Commander zunächst nur Shortcut-Scope (auch F-Info) und Close-Handler; bei erster Nutzung genau zwei vollständige Panes, uninitialisierte Aktion abgesichert. Discovery-Repo/Merkliste/Filter, Browserfavoriten und TV-Guide-Logo-/Reihenfolgedaten erst bei tatsächlicher Nutzung, keine neu gestarteten Hintergrund-/Netzwerkaufgaben. Radiofavoriten bleiben für Wecker/Mini-Player beim Start verfügbar, vorhandener lazy Musikscan unverändert.
- [x] `BoundedPreferences` begrenzt kleine JSON-Dateien vor Deserialisierung: Commander und Browser je max. 256 KiB, TV-Logo-/Guide-Reihenfolge je 4 MiB. Fehlerhaft/zu groß/reparse wird nicht still überschrieben; Browser- und TV-Guide-Schreibvorgänge für nicht ladbare Vorgaben gesperrt, Commander bestehender CanSave-Schutz bleibt. Discovery-Merkliste war bereits auf 1 MiB begrenzt. Neun neue synthetische Tests zu Einmal-/Wiederholungs-/Reentranzlogik, begrenztem JSON und Dateierhalt; 493 Schlüssel unverändert, Folge-CI offen. Reales Startzeit-/RAM-/UI-Vergleichsprotokoll noch zu messen, keine pauschalen Einsparzahlen.
- [ ] Weitere Low-End-Schritte: tatsächlich vorhandene Player-Views und Idle-Timer prüfen, Bibliotheken und Netzantworten begrenzen, kleinere Lenovo-Fenster und Touch-Layout, Lokalisierung/RTL, benutzerseitige Testmatrix. Produktname und Package-ID bleiben unverändert; möglicher späterer Marken-/Namensabgleich und Umbenennung nur nach ausdrücklicher Entscheidung, getrennt von dieser Optimierung. Main und Android unangetastet.


## Namensentscheidung (25.12.2026)

- [x] #96 Lauf 51814108205: 371 Funktionstests, alle drei Windows-Builds und Artefakte sowie Originalgrafik-/Brand-Hashprüfungen erfolgreich. Reale Leistungs-/Gerätetests offen.
- [x] Andre hat den neuen gemeinsamen Produktnamen **Rocky Media Center** für Android und Windows gewählt, da bereits gleichnamige Medien-Apps existieren. README-Hinweise in beiden Entwicklungsbranches dokumentieren die Entscheidung.
- [ ] Sichtbare Umbenennung erst am Ende der laufenden Portierung und gemeinsamen Arbeiten: App-Titel, Texte, Logos, Dokumentation und Artefaktnamen. Android-Paket-IDs und bestehende Signaturschlüssel pro Edition unverändert; monoton erhöhte Versionsnummer für Update. Bestehende Windows-App-Identität und Datenpfade beibehalten, keine pauschale Veränderung interner Kennungen. Bestehende Installation und Daten per echtem Update prüfen. Repository-Namen bleiben bis zu gesonderter Entscheidung unverändert. Kein Code-/Assetwechsel durch diesen Dokumentationsschritt.


## Low-End-Optimierung 2: native Player-Ansichten (25.12.2026)

- [x] Statische Prüfung: XAML erzeugte RadioMediaElement, MusicPlayerView und DivxPlayer beim Fensteraufbau, vor tatsächlicher Mediennutzung. Music.InitializeMusic griff zusätzlich sofort auf TransportControls zu. Jetzt nur drei leichte Grid-Hosts; native MediaPlayerElement/TransportControls erst beim Öffnen einer nativen Medienquelle (Musik auch beim bisherigen Wiederherstellen der pausierten Wiedergabeliste auf der Musikseite). Keine neue Audio-Engine, kein zusätzlicher Decoder, keine neue automatische Wiedergabe. Radio-Graph und Musik-EQ benötigen keine native Player-Ansicht.
- [x] MediaViews koppelt die View an genau den bestehenden MediaPlayer und trennt sie bei Stop, Wechsel zur Graph-/EQ-Route, Fehler und Fensterschluss. Musik darf die Ansicht zwischen unmittelbar aufeinanderfolgenden nativen Tracks behalten; bei EQ und echtem Stop wird sie entfernt. Die Player/MediaSource-Freigabe, Generation-/Anfrageprüfungen, Radio-Pause, Mini-Player, Positionsspeicherung, DivX-Aspect und Kompakt-/Vollbild bleiben in den bestehenden Routen. DivX-Aspect aktualisiert die Beschriftung auch ohne View; native Transporttasten werden beim Öffnen mit den bisherigen Eigenschaften konfiguriert.
- [ ] Folge-CI/371 vorhandene Tests und alle Architektur-Builds; keine neue UI-Laufzeitprüfung in headless CI. Am Windows-Gerät Cold-Start, Radio native/Graph, Musik native/EQ (inkl. pausiertes Wiederherstellen sowie Trackwechsel), DivX Fit/Fill/Zoom/PiP, Stop und erneutes Öffnen, Fehlerpfad und Mini-Player prüfen. RAM/Startzeit erst dort messen. Offizielle WinUI-API: https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.mediaplayerelement.transportcontrols und https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.mediaplayerelement.setmediaplayer .

## #97 bestätigt / Low-End-Optimierung 3: Radio-Netz und Favoriten (25.12.2026)

- [x] #97 ([CI 51815618594](https://github.com/music4ever2026-collab/Nebula_Windows/actions/runs/51815618594), `1318ef7222423258e721cb461d23e2764171629d`): 371 Funktionstests, alle drei Builds/Artefakte, Originalgrafiken/Logo-Paket-Prüfungen erfolgreich. Reale Windows-Media-/RAM-Messung offen.
- [x] Sendersuche überprüft: früher konnten mehrere parallele Abfragen dieselbe Ergebnisliste befüllen, DNS-Rückwärtssuche und HTTP-Antworten waren nicht mengenbegrenzt. Neu: eine serielle Such-Lease, neuer Auftrag bricht alten ab, beim Verlassen/Schließen Abbruch, ausschließlich aktueller Auftrag darf vollständige Treffer übernehmen. Keine Änderung der Radio-Browser-Abfrage (limit=60, hidebroken, clickcount) oder der bekannten Fallback-Hosts. Max. 6 DNS-Adressen / 4 s, zwei zufällig gewählte erkannte Mirrors plus de1/all-Fallback, 6 s pro Abruf / 30 s Gesamtbudget, 2 MiB tatsächliche Body-Größe auch ohne Content-Length, max. 60 Server-Ergebnisse, begrenzte Metadaten, System-TLS bleibt unverändert. Kein neuer Senderdienst/Netztest.
- [x] Radiofavoriten mit 20 MiB / 10.000 Einträgen passend zur vorhandenen Backup-Grenze; UTF8-JSON mit Eintragsgrenze vor zusätzlicher Objektallokation, ungültige oder teilweise defekte Originaldatei wird keinesfalls automatisch überschrieben oder still verkürzt. Hinzufügen/Entfernen persistiert die vollständige gültige Liste zuerst in temporäre Datei und ersetzt erst danach, UI meldet Erfolg nur nach Speicherung; bei Fehler bleibt bisherige Liste erhalten. Vorhandene gültige lokale/custom HTTP(S)-Sender weiterhin erlaubt, Wecker und Miniplayer verwenden bestehende Favoriten wie zuvor. Keine Löschung oder Änderung von Nutzerdaten durch Entwicklung.
- [ ] Folge-CI erwartete 386 Funktionstests (+15 reine synthetische HTTP-Inhalte und temporäre Favoritendateien; keine externe Live-Abfrage), 493 Schlüssel unverändert. Echte Nutzerprüfung: schnelle Suchwechsel/Verlassen, langsames Netz, reale Sender, Favoriten/Wecker/Miniplayer. Offizielle DNS-Cancellation-API https://learn.microsoft.com/en-us/dotnet/api/system.net.dns.gethostentryasync?view=net-10.0 .
