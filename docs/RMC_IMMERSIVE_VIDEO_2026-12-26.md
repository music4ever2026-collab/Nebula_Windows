# Windows – echtes Videovollbild und Playerleiste (26.12.2026)

- [x] Reale Live-TV-Fotos: grauer linker App-Rand, dauerhafter Fenster/F12-Knopf oben und sparse native Transportleiste. Gewünscht: ganzer Bildschirm fürs Video, Bedienelemente unten einblendbar, Bildformat 4:3 / 16:9 / Stretch usw.
- [x] Live-TV und DivX benutzen im fokussierten Vollbild (auch Kompaktmodus) eine schwarze Root-Overlay-Fläche über der gesamten App, außerhalb der NavigationView-Innenränder. Ein vorhandener MediaPlayer wird vom normalen View gelöst und an einen neuen, fokussierten View gebunden; beim Verlassen wieder an den ursprünglichen View. Kein zweiter Decoder/Source, kein Visual-Tree-Reparent; bei Fehler Rückfall zur ursprünglichen Anzeige.
- [x] Untere Leiste: Wiedergabe/Pause, Stopp, Lautstärke, Seek bei tatsächlich seekbaren Medien, DivX vorher/nachher, Bildformat, separater Fenster/F12-Knopf. Nach 4 Sekunden ohne Eingabe beim Spielen ausblenden; Maus/Touch blendet ein, bei Pause, Hover oder Seek bleibt sichtbar. F12/Esc bleiben am Root verfügbar. Globaler Button wird nur bei erfolgreicher fokussierter Videooberfläche verborgen, App-Vollbild und Videothek ohne laufenden Player bleiben unverändert.
- [x] Auto/Fit mit Originalverhältnis, Stretch, Zoom/Beschneiden, festes 4:3 und 16:9. Auch normaler Live-TV- und DivX-Player verfügen über Formatwahl. Schwarze Balken bei originalem Fremdformat sind normal; keine App-Ränder bei erfolgreicher Root-Overlay-Anbindung.
- [x] Live-Stationswechsel behält Video-Lautstärke in dieser Sitzung. Timer nur während fokussiertem Video, View wird bei Rückkehr/Freigabe/Schließen entfernt.
- [x] Vier neue Layout-/Aspect-/Auto-Hide-/Single-View-Prüffälle und bestehender Aspect-Zyklus erweitert.
- [ ] Automatische Windows-CI und Veröffentlichung.
- [ ] Reales Gerät: Live/DivX, Pause, Maus/Touch/ESC/F12, Seek bei Film bzw. unterstütztem Stream, Stretch/4:3/16:9, Quelle-/Titelwechsel, Kompaktmodus, ursprüngliche Fenstergröße und Anzeige.
- [ ] Browser-/Personal-Fokus separat weiter prüfen, danach übrige Tablet-Dialoge und Musikcover.

Basis Windows #152 (b258fe987bb8c06181256345c7018645d0fd6361), 558+91 Tests und vier Setups erfolgreich. Nur Development.
