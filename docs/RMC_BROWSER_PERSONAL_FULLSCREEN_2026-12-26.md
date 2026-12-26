# Rocky Media Center — Browser und private Vorschau im Vollbild (26.12.2026)

## Ziele
Andre möchte bei allen Playern den echten Vollbildmodus, ohne den dauerhaft oben eingeblendeten Fensterknopf. Live-TV/DivX wurden in #153 bereits auf eine eigene schwarze Vollbildfläche mit ausblendbarer Leiste umgestellt.

## Umsetzung
- [x] Browser: eigene schwarze Root-Ebene außerhalb NavigationView, aber dieselbe bestehende WebView2-Instanz; keine neue Sitzung, kein zweiter Player. Erst bei bestätigtem nativen Vollbild wird das bestehende Visual ausdrücklich aus der alten Child-Collection entfernt und in die Root-Ebene eingesetzt. Beim Verlassen/Schließen Rückgabe bzw. Freigabe. Bei fehlerhafter visueller Übergabe normaler Shell-Rückweg.
- [x] Eigener kleiner, unten erreichbarer Fensterknopf für Touch oder Maus; F12/Esc bleiben erhalten. Webseiten behalten ihre eigenen Player-Bedienelemente, keine zusätzlichen Skripte oder Änderungen an deren Medien.
- [x] Personal-Vorschau bleibt in ihrer vorhandenen privaten Medienansicht, ohne Übertragung in allgemeine Wiedergabe. Schwarze Oberfläche; obere Shell-/Managementleiste im erweiterten Zustand ausgeblendet. Fester Vollbild-Ausgang und Sperrknopf neben der horizontal scrollbaren Bedienleiste, schmale Displays stapeln beide. Kein generalisierter Lautstärkezugriff.
- [x] Personal-Vorschau zusätzlich 4:3 und 16:9 über dieselbe Formatberechnung, neben Original, Stretch und Zoom. Bestehende dreistufige Audiofreigabe, Stummschaltung, Sitzungsprüfung, Sperren bei Deaktivierung und Freigabe der privaten Quellen unverändert.
- [x] Drei statische Regressionchecks zu Browser-Root, einmaliger Instanz und privater Sperr-/Audiofreigabe.
- [ ] CI: allgemeine/Personal-Tests, vier Setup-EXE.
- [ ] Windows-Gerätetest: Browser-Vollbild per Webseite und F12, Maus/Touch unten zurück, Seitenwiedergabe und Navigation bleiben erhalten; Personal-Vorschau, Sperre und Audiofreigabe auch im kleinen Fenster. Browser-Vollbild nutzt die dokumentierte Single-UI-Thread-Integration (https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/webview2), tatsächliches Reparent-Verhalten am Gerät überprüfen.

Nur Development. Main, private Dateien, Sitzungs-/Datenpfade und Editionen bleiben unangetastet.

### CI-Korrektur #155
- [x] Personal-x64-Kompilierung meldete CS0234 an der neuen schwarzen Vorschaufläche: WinUI verwendet `Microsoft.UI.Colors.Black`, nicht `Windows.UI.Colors.Black`. Richtigen Namespace verwendet; keine Funktionsänderung.
- [ ] Erneute automatische Windows-CI nach Korrektur.
