# Windows – Musik-Playlist mit kompletten Ordnern (26.12.2026)

Realer Gerätetest #144: Häkchen auf einem Ordner öffnete diesen stattdessen, „Alle markieren“ war deaktiviert, wenn nur Ordner angezeigt wurden.

- [x] Mehrfachauswahl trennt Ordner-Markierung von Navigation. Ordner mit › oder „Öffnen“ öffnen, einzelne Ordner und Dateien per Häkchen markieren, „Alle markieren“ umfasst sichtbare Ordner und Dateien.
- [x] Auswahl bleibt beim Wechseln von Verzeichnissen erhalten; rechts einzelne Markierungen entfernen oder alle leeren.
- [x] Erst bei „Hinzufügen“ werden markierte Ordner samt Unterordnern abseits des UI-Threads ausgelesen. Doppelte Pfade werden entfernt; geordnete Dateireferenzen, keine Kopien und kein Auslesen der Audioinhalte.
- [x] Bestehende Bibliotheks-/Playlistgrenzen, Endlichkeit (250000 Einträge, 32 Ebenen), Abbruch, keine Reparsepoints / System- / versteckten Dateien; bei überschrittener Grenze keine stillschweigend verkürzte Liste.
- [x] Hinweis in zehn Sprachkatalogen angepasst; fünf Regressionstests mit künstlichen Dateinamen ergänzt.
- [ ] Automatischer Windows-Build und Release prüfen.
- [ ] Andre-Gerätetest: Deep Dance / Dream Dance Sammelordner mit vielen Unterordnern; Markieren ohne Öffnen, Alle markieren, Hinzufügen; Überschneidungen und Abbruch prüfen.

Basis #145: 8a86ba4b8064d3f9e0a0cc1bf140ebbdec54045d. Kein Main, keine Änderung an Android oder Originalmusik.
