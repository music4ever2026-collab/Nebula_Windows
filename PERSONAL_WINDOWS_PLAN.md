# NEBULA Windows – geplante separate Personal-Edition

Stand: 25.12.2026 | Status: **geplant, nicht implementiert**

## Nutzerentscheidung

- [x] Nach der normalen öffentlichen Portierung zusätzlich Personal-x64 für Windows; die regulären drei Windows-Varianten x86, x64 und ARM64 enthalten weder Code noch Ressourcen des Privatbereichs.
- [x] Bewusst schlanker Sichtschutz und Privatsphäre, kein Hochsicherheitstresor. Keine große Container-Datei, kein Komprimieren/Umpacken des gesamten Bestandes bei jeder Änderung. Die öffentlichen Funktionen bleiben unverändert.
- [x] Vorhandene Personal-Funktionen später Windows-nativ und im soweit technisch möglichen Funktionsumfang der Android-Version übernehmen. Android bis dahin reine Lesereferenz; keine Änderung an Lizenzierung, TSL1, Main oder bestehender Android-Implementierung.

## Konzept (spätere Umsetzung nach öffentlicher Portierung)

- [ ] Getrennter Build/Projektkonfiguration mit schlankem Personal-x64-Quellbereich. Build-Ausgaben und Artefakte klar getrennt, automatischer Nachweis, dass die normalen drei Builds keinen Personal-Code, keine Ressourcen und keine entsprechenden Einstiegspunkte enthalten.
- [ ] Passwort/PIN-geschützter eigener Bereich in der NEBULA-Oberfläche, beim Verlassen sperren. Lokale Dateien einzeln in einem anwendungseigenen, ausgeblendeten AppData-Ordner verwalten; normale Ordnerstruktur innerhalb der Anwendung. Keine riesige Container-Datei und keine Kompression beim Import. Leser/Viewer und Wiedergabe intern; keine Weitergabe privater Dateinamen oder Inhalte an Shell, externe Player und normale Anwendungsverläufe. Keine Speicherung eines Verlaufs als Voreinstellung.
- [ ] Vermeiden eigener Recent-Items/Jump-List/Medien-Metadaten sowie normaler externer Öffnen-Aufrufe; geeignete eigene Dateiauswahl für den Privatbereich prüfen, keine Shell-Vorschaubilder für private Dateien erzeugen, Indexierung des App-Verzeichnisses soweit möglich ohne globale Änderungen behandeln. Keine automatische Löschung fremder oder gesamter Windows-Verläufe; keine Umgehung von Windows-Sicherheits-/Protokollfunktionen.
- [ ] Ausblenden/PIN dient ausschließlich beiläufigem Sichtschutz: Andere Personen mit demselben Windows-Benutzerkonto und Dateisystemkenntnis können die Dateien entdecken; Betriebssystem kann NEBULA als gestartete/installierte App, System-Caches, Backups, Swap oder Aktivitäten registrieren, absolute Spurenfreiheit ist nicht garantiert. Falls echter Inhalts-/Diebstahlschutz später gewünscht, einzelne Dateien unabhängig mit etablierter schneller authentifizierter Verschlüsselung schützen, kein Gesamtcontainer; erst Kosten/Stabilität/Importgeschwindigkeit prüfen. Keine Sicherheitsgarantien ohne Prüfung.
- [ ] Import-/Export- und Viewer-Verhalten, versehentliche Duplikate, App-Wechsel, Sperrung, Crash-/Temporärdaten, Windows Home/Pro sowie Tests der drei öffentlichen Artefakte gegen die Personal-x64-Variante überprüfen. Nur freigegebene lokale Dateien/Anwendungsdaten, keine Inhalte für Tests aus externen Quellen abrufen.

## Dokumentation und Reihenfolge

- [x] Nur Konzept dokumentiert; keine Änderungen an Quellcode, Build-Flavors/CI, Privatbereich oder Windows-Einstellungen in diesem Paket. Zuerst öffentliche Portierung abschließen, danach Personal-x64 als eigener Schritt; die gemeinsam entwickelte Videothek bleibt das Abschlusspaket für Windows und Android. Kein Main-Push ohne ausdrückliche Freigabe.
- Grundlagen: [Windows Recent Items](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shaddtorecentdocs), [Windows Search Indexing](https://support.microsoft.com/en-us/windows/experience/performance-optimization/search-indexing-in-windows), [File Explorer Privacy](https://support.microsoft.com/en-us/windows/experience/fileexplorer/file-explorer-in-windows).

## Spätere Verbesserung der privaten Video-Dateiliste (25.12.2026, 10:04)

- [ ] Erst nach der Windows-Portierung: Android-Videoverwaltung im versteckten Dateien-/Bilder-/Videos-Bereich so gestalten, dass die große Videovorschau den visuellen Schwerpunkt bildet. Markierungsfeld, gut lesbarer Dateiname und kompakte, eindeutig beschriftete bzw. zugänglich benannte Symbolaktionen (Löschen und die tatsächlich vorhandenen weiteren Aktionen nach Bestandsprüfung). Bestehende Mehrfachauswahl und Sicherheitsabfragen erhalten.
- [ ] Gleichwertige Darstellung in der separaten Personal-x64-Version vorsehen; Vorschaubilder intern und speicherschonend, keine Weitergabe an Shell/Galerie oder externe Thumbnail-/Verlaufsablage; kein neuer persistenter Verlauf. Keine Änderung in der aktuellen öffentlichen Portierung.
