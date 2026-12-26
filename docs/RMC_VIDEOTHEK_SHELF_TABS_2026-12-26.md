# Rocky Media Center — sichtbare Videothek-Regale (26.12.2026)

## Gerätetest und Ziel
Andre bestätigte, dass die zwei Filmseiten tatsächlich unterschiedliche Staffeln derselben Serie zeigen; die Seitennavigation bleibt unverändert. Neu angelegte Regale („Test“, „Testen“) waren dagegen über die bisherige Auswahl nicht klar erkennbar. Umbenennen/Entfernen waren in „Alle Filme“ erwartungsgemäß deaktiviert, aber das aktive Regal war nicht eindeutig.

## Umsetzung
- [x] Eigene Regalzeile mit großen, horizontal scrollbar angeordneten Reitern: Alle Filme, Weiterschauen und jedes benannte Regal.
- [x] Aktives Regal mit Häkchen, gedrücktem Reiter und separater Überschrift; Auswahl erfolgt über die stabile Regal-ID, auch bei identischen Filmnamen.
- [x] Neu angelegtes bzw. bereits namensgleich vorhandenes Regal wird direkt ausgewählt und sichtbar gescrollt. Namensdialog hat Speichern als Standard (Enter), Leertext deaktiviert Speichern; ungültige/doppelte Namen melden einen sichtbaren Status.
- [x] Umbenennen/Entfernen nur für ein benanntes Regal; Filmtitel-Suche und Sortierung separat; Filterbereich ist auf kleinen Fenstern scrollbar.
- [x] Zehn Sprachkataloge, keine Änderung an Filmdateien, Bibliotheksmodell, Pagination, Importdaten oder Musik-Playlists.
- [x] Vorheriger CI-Lauf #153: 562 allgemeine und 91 Personal-Tests, vier Setup-EXE einschließlich geprüfter Release-Prüfsummen erfolgreich.
- [ ] Neue automatisierte CI-Prüfung: Regal-Reiter, Auswahlstatus, Namensdialog; vier Setup-EXE.
- [ ] Gerätetest: vorhandenes Test/Testen auswählen, neues Regal mit Enter speichern, umbenennen, leeres Regal entfernen; Filmseiten und Altbestand prüfen; auch kleines Tablet.

Nur `development`; Main und lokale Bibliotheksdaten bleiben unverändert.
