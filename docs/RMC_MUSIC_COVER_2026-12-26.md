# Rocky Media Center — Musik-Cover (26.12.2026)

Andre möchte beim fehlenden Cover direkt auf den Platzhalter klicken, Bilder im Musikordner auswählen und eingebettete Cover aus MP3-Dateien automatisch sehen.

## Umsetzung
- [x] Cover-Fläche als direkt anklickbarer, tastaturbedienbarer Button mit lokalisiertem Tooltipp. Geöffnet wird die Auswahl für den beim Klick aktuellen Titel; ein zwischenzeitlicher Titelwechsel kann kein fremdes Cover überschreiben.
- [x] Automatische Priorität: eigener gespeicherter Coverwunsch, eingebettetes ID3v2.2 PIC bzw. ID3v2.3/v2.4 APIC (bevorzugt Frontcover), lokales Windows-Thumbnail, bekannte Dateinamen wie cover.jpg/folder.png im selben Musikordner. Kein externer Dienst; keine verlinkten ID3-Bilder. Tags bis 16 MiB, Bilddaten bis 8 MiB, nur Metadaten gelesen, normale Frames werden übersprungen.
- [x] Auswahl aus lokalen JPG/JPEG/PNG-Dateien im Ordner des Titels; zusätzlich Windows-Dateiauswahl für andere Bilder. Keine Verzeichnistraversierung über Unterordner oder Reparse Points, höchstens 128 passende Einträge; der native Picker bleibt als Alternative verfügbar.
- [x] Manuell gewähltes Bild wird validiert, auf höchstens 320 Pixel skaliert, als app-eigene PNG-Kopie atomar unter dem Pfad-Hash des Titels gespeichert (1 MiB pro Bild, insgesamt 128 MiB / 2048 Bilder). Gleichnamige Dateien in anderen Ordnern bleiben getrennt. Rücksetzen entfernt ausschließlich die selbst gespeicherte Zuordnung; danach wieder automatische Auswahl. Musikdateien und bestehende Ordnerbilder werden nie verändert.
- [x] Nur ein automatischer Cover-Ladevorgang gleichzeitig, Versionsprüfung wie bisher, Mini-Player nutzt dieselbe gewählte Artwork-Quelle. Zehn UI-Sprachkataloge.
- [x] Zehn neue synthetische Regressionprüfungen, ohne Musikinhalt: ID3-Varianten/Frontcover/Unicode/Unsynchronisation, Grenzwerte und verlinkte Bilder, lokaler Pfad, Auswahl, isolierte atomare Zuordnung und Rücksetzen, Klick-Button.
- [ ] Automatische CI der vier Setup-EXE.
- [ ] Gerätetest mit tatsächlich vorhandenen MP3-Covern, folder/cover-Dateien und manuellem JPG/PNG: nach Neustart, Titelwechsel, Mini-Player und Rücksetzen. Lokale Daten bleiben beim Update erhalten.

## Technische Referenzen
- ID3: https://id3.org/id3v2.3.0, https://id3.org/id3v2-00, https://id3.org/id3v2.4.0-structure und https://id3.org/id3v2.4.0-frames
- Windows Imaging: https://learn.microsoft.com/en-us/uwp/api/windows.graphics.imaging.bitmapdecoder.getpixeldataasync
- Für den Musikordner wird die lokale Dateiliste angezeigt; der klassische Windows-Dateipicker für andere Ordner bleibt kompatibel. Kein Verlass auf neuere SuggestedStartFolder-APIs.

Main, Android, App-ID, Signierung, bestehende Playlists und private Daten unverändert. Development only.
