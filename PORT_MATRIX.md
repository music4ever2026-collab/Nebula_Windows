# NEBULA Windows – Portierungsübersicht (25.12.2026)

Basis: Windows `development` aa1a538a5f2cd8c1a869d69a0d9c530e23d89cf9 (#48 grün); Android `development` 90205c72a2deb60cd4195913c57ed4507ac7ce77 ausschließlich Lesereferenz. Ziel: öffentliche Funktionalität möglichst 1:1, Windows-native Bedienung und Stabilität. **Privatbereich bleibt aus der öffentlichen Portierung und allen drei normalen Windows-Builds ausgeschlossen. Separates Personal-x64-Paket später ausdrücklich vereinbart (25.12. 09:57). Keine Lizenz-/TSL1-Änderungen, Android weiterhin Lesereferenz, Main bleibt unangetastet.** Nur automatisch durch Push ausgelöste CI.

| Paket | Windows-Code vorhanden | Noch offen / Einschränkung |
|---|---|---|
| Radio | [x] Suche, eigene Sender, Favoriten, MediaPlayer, Android-Endpunkte | Gerätewiedergabe, tatsächlicher Bedienungsabgleich; öffentliche Skins #78/#79/#80 und Mini-Fenster #81 kompiliert |
| Live TV / M3U / EPG | [x] Android-Quellen, Import, Playlists, Sprache/Medienfilter, Logos, TV-Zeitung und EPG-Fallback | Gerätewiedergabe/Codec/Fallback; Android-Logo-Galerie als Windows-Kachelauswahl portiert (Folge-CI offen), weitere UI-Parität |
| Musik | [x] lokale Bibliothek, Suche, Gruppen, Playlists/Favoriten, Export und Import, Transport, lokale Albumcover (Bedarf, nur aktueller Titel), begrenzter Scan | Paket 1 #68: 212 Tests und drei Builds/Artefakte grün. Paket 2 #69: 224 Tests und drei Builds grün. Paket 3a #70: 235 Tests und drei Builds grün. Paket 3b #71: 242 Tests, drei Builds grün. Paket 3c #72: 245 Tests und drei Builds grün; DSP-Player, EQ-Regler und Profil. Paket 4a echter optionaler PCM-Spektralkern (noch ohne sichtbare Anbindung); Folge-CI offen. Skins/Visualisierung und echte Laufzeittests verbleiben |
| Browser | [x] WebView2, Suche/Navigation/Favoriten, Medienübersicht, Vollbild | native Medienwiedergabe/Browser-UI-Parität, reale Tests; keine Zertifikatsprüfung eigenmächtig lockern |
| Einschlaftimer | [x] #48 CI grün | Reale Wiedergabe-/Standby-Prüfung |
| DivX | [x] Paket 1: lokale Dateien/Ordner, Liste, native Wiedergabe/Resume, Queue, Vollfenster, Sleep Stop | #50: 48 Regressionen, x86/x64/ARM64 und Artefakte grün; echtes Gerät offen; native Gerätecodec-Übersicht #82 (Windows CodecQuery, 288 Tests und drei Builds grün), konkrete Windows-Dateiformate, optionale Codec-Engine und Android-Gesten/PiP; Videothek-Regale erst Planung im Android-Handoff |
| Commander Explorer | [x] Paket 1: zwei unabhängige Fenster, Quelle/Ziel, direkter Speicher, Laufwerks-/Ordnerwahl, `..`, Suche/Sortierung/Mehrfachauswahl, Öffnen/Info, Navigation unten, F1/F3/F10 |  #52: 62 Regressionen, alle drei Builds/Artefakte grün. Paket 2A: #53 76 Regressionen und drei Builds grün. Paket 2B: #54 87 Regressionen und drei Builds grün, Papierkorb-Gerätetest offen (lokale Festplatte, Shell-Recycle mit Veto). Paket 3A: #56 108 Regressionen und drei Builds grün. Paket 3B: #57 118 Regressionen und drei Builds grün (AES-Passwort-ZIP). Paket 3C: 7z (Packen LZMA2, Entpacken begrenzter Standardarchive; Passwort nur beim Lesen bei prüfbaren Daten) und RAR4/RAR5 (Entpacken unverschlüsselt) implementiert;  #59: 127 Regressionen und drei Builds/Artefakte grün. Sonderformate, verschlüsselte Header, Mehrteilarchive, RAR-Erstellung und Geräte-Interoperabilität offen; kein SAF/iADB/Vault |
| E-Book | [x] Paket 1: lokales Holzregal, PDF/EPUB-Import und eigene Kopien, Cover, Buchverwaltung, nativer PDF-Reader und Seitenposition | Paket 1 #61: 137 Tests und drei Builds/Artefakte grün. Paket 2 nativer EPUB-Reader (Spine/Kapitel, Text, lokale PNG/JPEG, eingebettetes Cover, Aa-Einstellungen und Kapitelposition); Paket 2 #62: 154 Tests, drei Builds/Artefakte grün. Paket 3: MobileRead-Freie-Bibliothek mit Suche, Genre/Sortierung, ausgewähltem Originalbeitrag und Rechtebestätigung, streaming EPUB-Import und optionalem Cover; Paket 3 #64: 175 Tests, drei Builds/Artefakte grün. Komplexe Web-CSS/SVG/DRM nicht unterstützt; echter Geräte-/Live-Katalogtest offen |
| Wecker | [x] Radio-Wecker in Einstellungen: einmalig/Wochentage, Favorit, lokaler Ersatzton oder Standard-Signal, Stop-Banner, persistente Weckzeiten |  #66: 190 Tests und drei Builds/Artefakte grün; ausschließlich laufende App und waches Gerät, kein Windows-Aufwecken/Autostart/Alarm bei geschlossener App; echte Audio-/Tablet- und Standbytests offen |
| Discovery | [x] öffentlich verfügbare deutsche Doku-Suche (MediathekViewWeb + DOKsite); Themen/20-Minuten-Filter, Merkliste und Originalseiten im Browser | #67: 202 Tests und drei Builds/Artefakte grün; echte App-/Originalplayer-Tests offen; keine direkten Streamprüfungen/TV-Playlist-URLs ohne konkrete Anbieterfreigabe nach Android-Quellen-Audit; keine Video-Downloads |
| Startseite/Skins/Widgets | [x] Paket 4a öffentliche 5er-Allowlist, 3 Original-PNGs im automatischen Offline-Build hashgeprüft, realer 24-Band-PCM-Kern und Skin-Envelopes (keine visuelle Anbindung) |  #74: 255 Tests und alle drei Builds/Originalgrafiken grün. Paket 4b #75: 255 Tests und drei Builds grün, Cockpit mit fünf Skins und Music-EQ-PCM. Paket 4c1 #77: 261 Tests und drei Builds grün. Paket 4c2 #79: 267 Tests und drei Builds grün, tatsächlicher optionaler Radio-Graph und Spectrum. DAB-Senderlogo #80: 277 Tests und drei Builds grün, begrenztes gewähltes Favicon und Platzhalter. Echte Radio-Stream-/Logo-/Codec- und Device-Tests offen, Windows-native Radio-/Musik-Mini-Fenster stattdessen implementiert (shared Player, Favoriten/Playlists, Progress, getrennte Timer, AlwaysTop optional);  #81: 283 Tests und drei Builds/Artefakte grün; tatsächlicher Fenster-/Audio-/Timer-Test offen. Keine Personal-Skins oder vorgetäuschter FFT |
| Videothek | geplant: gemeinsames Abschlusspaket Windows + Android | [Android-Plan](https://github.com/music4ever2026-collab/Nebula2026/blob/development/handoffs/VIDEOTHEK_PLAN.md); Regale/Cover/Resume, keine Originaldateien löschen; erst nach öffentlicher Windows-Portierung und den Stabilitätsprüfungen |
| Privatbereich | nach öffentlicher Portierung geplant | Separate Personal-Version nur x64; drei normale Builds ohne privaten Code. [Konzept](PERSONAL_WINDOWS_PLAN.md), keine Implementierung in diesem Paket |

## Arbeitsschritte

- [x] Bestandsaufnahme Repo-Bäume, öffentliche Moduldateien und bestehende Windows-Handoffs; Nutzerwunsch und Ausschluss dokumentiert.
- [x] DivX-Paket 1 umgesetzt; #49 alle 48 Regressionen grün, Kompilierung rot; Vollbild-API korrigiert.
- [x] #50 DivX-Folgebuild auf 06ede6f grün; Commander Paket 1 umgesetzt; #52 62 Regressionen und drei Builds grün; Commander Paket 2A #53 grün, Paket 2B #54 grün; ZIP-Paket 3A implementiert; #55 x64-Regressionsabbruch korrigiert, Folge-CI offen. Android-Korrektur #1476 abgeschlossen; Windows-Portierung auf ausdrücklichen Nutzerwunsch 09:53 fortgesetzt.
- [ ] Weitere Module **nacheinander**; vor jedem Paket aktuelle Android-Referenz/Windows-HEAD/Datei-SHAs abgleichen. Bereits implementierte Funktionen nicht doppeln. Kein manueller Build/Tests, nur Auto-CI und verifizierte Ergebnisse.
- [ ] Geräteabnahme mit Windows-Tablet und Nutzer: UI, Medienformate, schwache Hardware, RTL, Netzwerk-/Dateizugriff. Fehlende Hardwaretests transparent.

## Nutzerwünsche 25.12.2026 (11 Uhr)

- [x] App-weites echtes Vollbild (F12, Kodi-Stil) implementiert; #63 161 Tests und drei Builds/Artefakte grün; echte Tablet-/Browser-Tastaturtests offen: normales Windows-Fenster mit Minimieren/Maximieren/Wiederherstellen/Schließen erhalten; im Vollbild ohne Titelleiste und Taskleiste alle NEBULA-Bereiche bedienbar, sichtbarer kompakter Touch-/Maus-Knopf zum Verlassen und F12, ggf. Escape. Kompatibilität mit DivX/Browser-Vollbild, Commander und Tablet, sicherer Rückweg; nicht als Kiosk sperren.
- [ ] Nach vollständiger Portierung (inklusive getrenntem Personal-x64 und Videothek, falls umgesetzt) besonderer Optimierungs-/Stabilitätsdurchgang für schwache Windows-PCs/Tablets (Lenovo Windows 10 x64 als Nutzer-Testgerät): RAM, Startzeit, native Hardwaredekodierung soweit verfügbar, lazy loading, Bitmap-/Cover- und Logo-Caches, Hintergrundarbeiter, Stop/Dispose, Netzwerk-/Datei-I/O, UI-Reaktionszeit; Messprotokoll und echte Nutzertests statt pauschaler Leistungsversprechen. Zehn Sprachkataloge weiterhin bei jedem Paket, abschließender vollständiger Sprach-/RTL-/Layoutabgleich.

- [ ] Viking-Videoskin (Nutzer 11:53–11:54): Android-Asset `app/src/main/assets/skins/NEBULA_VIKING_SKIN_LOOP_43s.mp4`, 20.211.013 Byte, Git-Blob `02b89575dfac0ac4c2e59568e6170684e7fbf573`, Referenzcommit `ff3798bf9970ed236ce3d80d8561c8537d32d56b`, öffentliches Android-Repo. Kein weiterer Upload des Nutzers und kein zusätzliches Repo. Android schaltet Viking und DJane nur in Personal frei; Nutzer hat 25.12.2026 13:43 ausdrücklich Viking für alle Windows-Builds freigegeben. DJane bleibt ausschließlich Personal. Viking als sechster öffentlicher Radio-/Musik-Skin inkl. stummem lokalem Loop und Viking-Holzpanel implementiert; #78 262 Tests und alle drei Builds inkl. unverändertem Originalvideo verifiziert. Echter PC-Test offen. Beim Viking-Paket im zentralen automatischen Windows-Build nur dieses vorhandene autorisierte Asset am festen Ref lesen, Git-Blob-Hash und Länge vor dem Kopieren prüfen und als Offline-Datei in jedes Build-Artefakt aufnehmen. Keine Laufzeit-Netzwerkanforderung, Android unverändert. Direkter großer Binärtransfer via GitHub-Connector nicht verfügbar; Build-Checkout statt manueller Übertragung, tatsächliche Einbettung/Offline-/Performance-Prüfung offen.


## Weiterer öffentlicher Paritätsabgleich (25.12., nach #81)

- [x] #81 283 Tests und drei Builds grün, zwei unabhängige Mini-Player; realer PC-Test offen.
- [x] DivX: installierte Audio-/Videodecoder auf Klick abfragen, statt Codec-Kompatibilität aus Dateiendungen zu erraten (#82 288 Tests, drei Builds grün; Gerätetest offen).
- [ ] Öffentliche TV-Logo-Galerie, native öffentliche Datensicherung, Diagnose und Android-UI-Abgleich anhand echter Referenzdateien; Dateicodec-/Gesten-Abgleich. Browser-HTML-Viewer ist auch Android-seitig noch geplant; nicht als implementiert zählen.
- [ ] Low-End-Optimierung: TV-Player erst bei Nutzung, Timer und Cache-Lebenszyklen, echte Tablet-Messungen und RTL abschließend prüfen.


- [x] Low-End-TV-Lebenszyklus: leerer Player-Host bis zur Senderwahl, Single-Owner-Player/View/Source, Freigabe und veraltete Callback-Invalidierung, EPG-Timer nur sichtbare Ansicht. Sieben zusätzliche Lebenszyklus-Assertions; #83 295 Tests, drei Builds grün. Keine gemessenen Startzeit-/RAM-Werte vor Nutzertest.

- [x] TV-Logo-Galerie: vorhandene 188 Pin-Logos, neun Kacheln je Seite, Suche, ausgewählte Zuordnung bestätigen oder automatisch zurücksetzen, kein Hintergrund-Massendownload; #84 303 Tests und drei Builds grün.

- [x] Öffentliche Datensicherung Paket 1: Windows-eigenes Schema, fünf explizite öffentliche Store-Dateien, Validierung/Größenlimit, Export und vorgemerkte Wiederherstellung mit Sicherung; #85: 322 Tests und drei Builds grün. Paket 2 UI/Startintegration mit expliziter Voransicht, Bestätigung und separatem vorherigem Backup umgesetzt; Mehrinstanz-Sperre und Recovery-Schutz, sieben weitere Tests, Folge-CI offen. Android-Schema-Kompatibilität nicht behaupten; echte Windows-Picker/Neustarttests offen.

- [x] #86 Backup-Oberfläche und geschützte Neustart-Wiederherstellung: 329 Tests und drei Builds grün, echte PC-Prüfung offen.
- [x] Diagnose Paket 1: opt-in Core, öffentliche feste Modul-/Ereigniscodes, zwei begrenzte Logdateien, 128er-Queue, lokaler Export und gezieltes Löschen (#87 343 Tests und drei Builds grün). Paket 2 Einstellungen, Filter, Vorschau/Export/Löschen und feste öffentliche Ereignisse integriert; standardmäßig aus. #88 344 Tests und drei Builds grün, 469 Schlüssel; echte Windows-Abnahme offen. Keine privaten Logs, keine Rohdaten.

- [x] DivX-Bedienabgleich: native Fit/Fill/Zoom, sichtbare ±10s Seek-Schaltflächen mit Begrenzung, native Geschwindigkeit und app-interne Lautstärke, feste Vollbild-Rückkehr. Acht zusätzliche Tests, 476 Schlüssel, Folge-CI offen; Codec-Abgleich und reale PC-Tests noch offen.

- #89: 352 Funktionstests erfolgreich, Kompilierung rot durch zwei UWP-Vollfenster-Eigenschaften; gezielt entfernt, Folge-CI offen.

- [x] #90 DivX 352 Tests und drei Builds grün. Bild-im-Bild: gleicher nativer Player im System-Kompaktfenster, vorherige Vollbildzustände/Grenzen bleiben erhalten, sieben zusätzliche Zustandstests, 479 Schlüssel; Folge-CI und echte Geräteprüfung offen.

- [x] Codec-Abgleich: Windows-native Standardroute beibehalten, offizielles LibVLC-WinUI/Architekturpaket recherchiert; umfangreiche zusätzliche Engine erst nach konkreten Gerätetests oder Nutzerwunsch. Optionaler expliziter Windows-App-Auswahldialog für fehlgeschlagene öffentliche lokale Videodatei und technische Fehlerkategorie implementiert. Drei neue Identitätstests, 483 Schlüssel, #92 362 Tests, drei Builds grün.

- [x] Originales Android-App-Symbol (als Windows ICO/PNG, genaue Herkunft und Hashes), native Fenster-/EXE-Kennung und Über-Dialog mit tatsächlicher Windows-Version, Architektur und öffentlichen Credits. 493 Schlüssel, Folge-CI offen; echte Darstellung und About-Test am PC ausstehend.

- #93: 362 Funktionstests grün, PRI-Doppeleintrag des ICO; expliziten ICO-Content-Eintrag entfernt, EXE-Icon und nachgelagerte Kopie/Hashprüfung erhalten. Folge-CI offen.

- #94: 362 Tests grün, PRI-Duplikat verschoben auf PNG. Beide Brand-Assets nur noch nach Build kopieren; EXE-Icon und exakte Hashprüfung bleiben. Folge-CI offen.

- [x] #95 Originalsymbol + Über 362 Tests und drei Builds grün.
- [x] Low-End-Paket 1: Commander-Panes, Discovery-Merkliste, Browserfavoriten und TV-Guide-Vorgaben erst bei Nutzung; begrenzte Konfigurationsdateien, ungültige Vorgaben nicht überschreiben. Neun Tests, Folge-CI offen. Echte Messungen auf Lenovo noch ausstehend.

- [x] #96 Low-End-Startpfad: 371 Tests und drei Builds grün.
- [ ] Gemeinsame Umbenennung zu **Rocky Media Center** (Android und Windows) am Entwicklungsende. README-Hinweise dokumentiert; bestehende App-Identitäten, Signaturen und Datenpfade beibehalten, echtes Update prüfen.

- [x] Low-End-Paket 2: native Radio-, Musik- und DivX-Ansichten erst bei tatsächlichem Bedarf; View-Freigabe bei Stop/Fehler/Routenwechsel, Musik-Trackwechsel wiederverwendet bestehende View. Native Player- und Generation-Logik erhalten; Folge-CI und reale Windows-Ressourcen-/Player-Tests offen.

- [x] #97 native Player-Ansichten bei Bedarf; 371 Tests und drei Builds grün.
- [x] Low-End-Paket 3: Radio-Suche seriell/abbrechbar, begrenzte Mirrors, HTTP-Body und 60 Treffer, nur aktuellste Ergebnisse; Favoriten-Dateigrenze, vollständige Validierung und atomare Speicherung vor UI-Änderung. 15 synthetische Tests, Folge-CI offen. Echte Netz-/PC-Prüfung ausstehend.

- [x] #98 Radiosuche/Favoriten 386 Tests und drei Builds grün.
- [x] Low-End-Paket 4: TV/M3U/EPG-Download in begrenzte Tempdatei statt vollständiger Byte-/Textpuffer, zeilenweiser M3U-Parser, Gzip-EPG direkt aus Datei, validierte Cache-Promotion und sequenzielles Cache-JSON. 12 neue synthetische Tests inklusive 3005 Kanälen; Folge-CI und echte Geräte-/Netzprüfung offen.

- [x] #99 TV/M3U/EPG-Streaming 398 Tests und drei Builds grün.
- [x] Low-End-Paket 5: adaptive native Navigation, schmalere Außenabstände, Home- und Radio-Panes 3/2/1 Spalten, scrollbare endliche Radio-Panes/Favoriten-Virtualisierung, responsive Musik- und TV-Steuerleisten; Commander- und Vollbildregeln bewahrt. Neun synthetische Layout-Regeltests; Folge-CI und reale Tablet-/RTL-Prüfung offen.
- [x] Windows TSL1 bewusst nicht integrieren (Andre, 25.12.2026 18:10 MEZ). Android-Lizenzsystem unverändert.

- [x] #100 adaptive Tablet-Regeln 407 Tests und drei Builds grün.
- [x] Browser-Quellcode Windows Paket 1: explizite DOM-Ansicht (nicht HTTP-Originaltext), 512 Ki Zeichen / seitenweise Vorschau, vollständige erfasste Kopie und UTF-8-TXT-Dateiauswahl, Navigation invalidiert Ausgabe. 13 Schlüssel in zehn Katalogen, neun Tests, Folge-CI offen.
- [ ] Windows Original-HTTP-Dokument optional bei tatsächlich verfügbarer Antwort, separat gekennzeichnet und bei erneutem GET nur ausdrücklich auf Nutzerwunsch. Android eigener DOM/Quellcode-Viewer und TXT-SAF-Export am Ende ebenfalls ausdrücklich gewünscht. Keine Umgehung serverseitiger Zugangsschranken, kein Hintergrundtracking. Reale Browser-/Gerätetests offen.

- #101 rot: CS0136 Testnamenkonflikt und CS1061 WinUI-Script-Aufruf. Beide Compile-Ursachen gezielt korrigiert, keine Tests entfernt; Folge-CI offen.

- [x] #102 DOM-Quellcode-Viewer mit TXT/Kopie: 416 Tests und drei Builds grün.
- [x] Windows Original-HTML als dekodierter HTTP-Text der ausdrücklich erneut per GET geöffneten Seite. Temporärer WebView2-Antworthandler nur aktuelle Hauptdokument-Navigation, Original/DOM klar getrennt, Körper-/Zeichengrenze, keine Zugriffsschutz-Umgehung/POST-Replay/automatische Erfassung. 12 neue Tests; Folge-CI und echte Geräteprüfung offen. Android-Viewer folgt separat.

- [x] #103 Windows Original-HTML/DOM und TXT: 428 Tests und drei Builds grün.
- [x] Öffentlicher Sprach-/RTL-Abgleich: alle zehn 510-Schlüssel-Kataloge, 165 x:Uid (2 fehlende .Text-Bindungen verbessert), 263+ literale UI-Aufrufe und ausgewählte dynamische Schlüssel; kanonische gespeicherte Sprache, RTL-Dialoge und technische Felder LTR. 11 zusätzliche Tests und [Abnahmeliste](WINDOWS_ABNAHME.md); Folge-CI und reale Gerätetests offen.

- [x] #104 öffentliche Portierung Code/Build: 439 Tests, alle drei Builds/Artefakte und zehn 510-Schlüssel-Sprachkataloge geprüft. Echte Geräteabnahme offen.
- [x] Personal-x64 Paket 1: physisch getrennte Source-/Resource-/Buildkonfiguration, eigene Assembly, CI-Markerprüfung der drei öffentlichen Varianten und separater Personal-Validierungsjob (keine öffentliche Personal-Ausgabe bis Verteilungsentscheidung). Schlanker isolierter PIN-/Dateikern ohne TSL1 und ohne Container-Umpackung, 23 eigene synthetische Tests; Folge-CI, echte UI und Personal-only Inhalte/Assets offen.

- [x] #105 separate Personal-x64-Kompilierung: 439 öffentliche und 23 Personal-Tests, alle vier Builds grün, drei Normal-DLLs ohne Personal-Kern.
- [x] Personal-Paket 2: eigener öffentlicher Personal-x64-Artefaktpfad nach Nutzerauswahl, diskreter sechs-Tap Commander-Einstieg nur in Personal, PIN-/Passwortgate, Sperrung/Abbruch-Generation und interne Kategorienliste, 19 Personal-Texte je 10 Sprachen. 5 neue Personal-Tests; Folge-CI/echte UI-Prüfung offen. Dateiaktionen/Viewer folgen.

- [x] #106 Personal-Gate/Commander-Einstieg 439 öffentliche + 28 Personal-Funktionstests, vier Builds und fünf Artefakte grün.
- [x] Personal Paket 3: interne Multi-Auswahl, Copy-Import mit Kopiesuffix, expliziter SHA256-geprüfter Export ohne Überschreiben, Rename, bestätigte permanente Löschung, Abbruch/Sperrlease. 33 Personal-only Texte je Sprache und 5 weitere synthetische Tests; Folge-CI/echte UI- und Dateitest offen. Größere Vorschau/Viewer folgen.

- [x] #107: 33 Personal-Funktionstests und drei öffentliche Windows-Builds erfolgreich; Personal-WinUI-Kompilierung blockiert durch Namensraumauflösung `Nebula.Windows.Storage` an zwei Picker-Typen. Beide auf `global::Windows.Storage` qualifiziert; keine Funktionsänderung oder Testabschwächung. [ ] Folge-CI und echter Gerätetest.

- [x] #108: Korrektur der beiden Picker-Namensräume bestätigt. 439 öffentliche und 33 Personal-Funktionstests; alle vier Builds, fünf Artefakte und Editionstrennung mit Originalgrafik-Prüfungen grün.
- [x] Personal Paket 4: große interne Vorschau neben der Mehrfach-Auswahlliste (bei kleinen Fenstern darunter), automatisch für eine markierte lokale Bild-/Videodatei, maximal eine native Vorschau gleichzeitig, 250 ms Verzögerung und 15 s Abbruchanforderung, keine persistente Thumbnail-Datei, kein Shell-Thumbnail oder externer Öffnen-Aufruf. Statische Rasterbilder mit überprüfter Größe (64 MiB/24 MP, längste Kante höchstens 960 px), echtes Video-Vorschaubild über native MediaComposition, einzelne ausgewählte Audio-/Videodatei explizit über internen Stream-Player mit lokalen Play/Pause/Stop/±10s-Steuerungen. Kein Autoplay, keine Veröffentlichung von Medienmetadaten über SMTC, keine Playlists/URLs; Sperren, Navigation, andere Auswahl sowie Transfers räumen Vorschau/Player/Streams auf, laufende Ergebnisse werden bei veralteter Generation verworfen. Windows selbst kann Spuren hinterlassen. 8 zusätzliche synthetische Policy-Tests, 41 Personal-only Texte je zehn Sprachen, keine normale UI-Ressource geändert.
- [ ] Folge-CI erwartete 439+41 Tests, alle vier Builds; tatsächliche Bild-/Video-Codecs, Speicherdimensionen, Touch, Abbruch, keine Anzeige nach Sperre und lokale Wiedergabe am Windows-PC prüfen. Nächste Personal-Pakete: explizite Sicherung/Wiederherstellung, DJane nur Personal, weitere Funktionsabgleiche. Main bleibt unberührt.

- [x] #109 verifiziert: 439 normale + 41 Personal-Funktionstests, vier Builds, fünf Artefakte, Originalgrafiken/Editionstrennung grün. Windows-Vorschau-/Codec-/Sperrungstest am Gerät offen.
- [x] Personal Paket 5: manuelles .NFC-Backup der app-eigenen Dateien (Android-Struktur aus VaultAccessActivity: Bilder/Videos/Dateien, UTF-8 ZIP mit WinZip AES-256 und 12-Zeichen Backup-Passwort, Dateinamen des ZIP bleiben sichtbar). Keine tägliche Container-Neuschreibung; kein PIN-/Zugangsdatenexport. Vorbehalt echter Android↔Windows-Übertragungsprobe; Windows internes Format und bestehende private Dateien unverändert. Backup nur ausdrücklich gewählter Zielordner außerhalb des Personal-Speichers, unverwechselbarer Dateiname, temporäres Archiv, vollständiger HMAC-/SHA256-Readback und atomare Veröffentlichung ohne Überschreiben. Wiederherstellung nur einmalig ausdrücklich nach vollständiger Prüfung (malformed ZIP/AES MAC, Größen-/Anzahllimits, nur flache gültige Android-Kategorien, keine Links, keine unverschlüsselten Dateien), offener schreibgeschützter Archivhandle zwischen Prüfung/Bestätigung, Vorschau Anzahl/Größe. Vorhandene Dateien bleiben; gleichnamige Dateien erhalten Kopiezusatz. Direkte 128-KiB-Streams in eigenen Tempdateien, SHA256 vor atomarem Move, keine extrahierte separate Klartextstaging-Sammlung. Abbruch/Sperrlease stoppt weitere Dateien; bereits vollständig hinzugefügte Kopien bleiben, Originale nie verändert. Fehler-/Erfolgzählung; 6 neue Personal-only Texte (47 je Sprache), 14 zusätzliche synthetische Tests, gemeinsame AES-Roh-HMAC-Funktion lediglich intern wiederverwendbar gemacht, vorhandene Commander-Tests unverändert.
- [ ] Folge-CI erwartete 439+55 Tests und vier Builds. Reale Geräteprüfung: Android↔Windows .NFC hin/zurück mit entbehrlichen Bildern/Videos, Passwortfehler und Speichergrenzen, Abbruch/Sperrung, vollständige Dateinamenprüfung. Nächste Personal-Pakete wie dokumentiert. Keine Main-Änderung.

- [x] #110 drei öffentliche Builds grün; Personal-Testprojekt stoppte vor Ausführung (fehlende Referenz auf vorhandenes `BoundedPreferences` in CommanderLibrary). Vorhandene Quelle auch im Testprojekt eingebunden; keine Änderung an Sicherung oder Sicherheitsprüfungen. [ ] Folge-CI/echter Geräteübertragungsversuch.
