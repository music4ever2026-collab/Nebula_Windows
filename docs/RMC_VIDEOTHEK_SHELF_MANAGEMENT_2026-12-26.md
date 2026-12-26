# Videothek – Regalwahl und Ordnerimport (26.12.2026)

- [x] Reales Gerät: Ordnerimport zeigte Filme unter „Alle Filme“, neues Regal Test nicht sichtbar, Umbenennen ohne sichtbare Wirkung. Quellcode: Ordnerimport legte bisher keine Regalzuordnung an; Umbenennen ohne benanntes Regal war ein stummer No-op. Musik-Playlisten und Filmregale getrennte Datenspeicher (music.json vs movies/library.json), keine Datenverschiebung festgestellt.
- [x] ComboBox erhält reine Textbezeichnungen mit expliziter Index→Regal-ID-Liste; neue benannte Regale werden unmittelbar ausgewählt, Namensregale durch › unterscheidbar. Umbenennen/Entfernen nur für ein benanntes Regal, sichtbare Statusmeldung.
- [x] Ordnerimport in aktuell ausgewähltes Regal, oder bei Alle/Weiterschauen Namensdialog mit vorgeschlagenem Ordnernamen. Gleicher Name verwendet existierendes Regal; neues Regal und Filmmembership werden gemeinsam atomar gespeichert. Auch bereits registrierte Filme werden dem gewünschten Regal zugeordnet. Leerer/abgebrochener Import hinterlässt kein neues Phantomregal. Originalfilme bleiben am Ort, keinerlei Audio-/Videodaten kopiert oder verändert.
- [x] Filmdatei-Import übernimmt ebenfalls aktuell gewähltes benanntes Regal. Neue Namensdialogüberschrift in zehn Sprachkatalogen.
- [x] Musik: „Bibliothek verwalten“ direkt oberhalb der Titelliste statt darunter; Playlist-Löschen bleibt reine Metadaten-Operation. Kein Eingriff in bestehende Nutzer-Playlisten.
- [x] Neun neue Prüfungen zu Import, Mitgliedschaft, Wiederverwendung, Umbenennen, Abbruch, Auswahl/Datentrennung und Position der Verwaltung.
- [ ] Automatische CI und vier Setups.
- [ ] Reale Prüfung: Testregal erstellen, wählen, umbenennen, Ordner mit bestehenden/neuen Filmen hinzufügen, anderes Regal wählen, Abbruch, Playlist-Verwaltung oben. Bestehende Musik-Playlist „Test“ nur auf Wunsch durch Andre löschen.

Basis #150 (ad939ce69947f8b6468e5f5cde3c551273459749), 549 + 91 automatisch bestandene Tests; ausschließlich Development.
