# NEBULA Windows – Portierungsübersicht (25.12.2026)

Basis: Windows `development` aa1a538a5f2cd8c1a869d69a0d9c530e23d89cf9 (#48 grün); Android `development` 90205c72a2deb60cd4195913c57ed4507ac7ce77 ausschließlich Lesereferenz. Ziel: öffentliche Funktionalität möglichst 1:1, Windows-native Bedienung und Stabilität. **Privatbereich bleibt aus der öffentlichen Portierung und allen drei normalen Windows-Builds ausgeschlossen. Separates Personal-x64-Paket später ausdrücklich vereinbart (25.12. 09:57). Keine Lizenz-/TSL1-Änderungen, Android weiterhin Lesereferenz, Main bleibt unangetastet.** Nur automatisch durch Push ausgelöste CI.

| Paket | Windows-Code vorhanden | Noch offen / Einschränkung |
|---|---|---|
| Radio | [x] Suche, eigene Sender, Favoriten, MediaPlayer, Android-Endpunkte | Gerätewiedergabe, Android-Visualizer/Skins, Widgets/Windows-Alternativen, Bedienungsabgleich |
| Live TV / M3U / EPG | [x] Android-Quellen, Import, Playlists, Sprache/Medienfilter, Logos, TV-Zeitung und EPG-Fallback | Gerätewiedergabe/Codec/Fallback, vollständige Android-Galerie/weitere UI-Parität |
| Musik | [x] lokale Bibliothek, Suche, Gruppen, Playlists/Favoriten und Export, Transport | Albumcover, Equalizer, Skins/Visualisierung, Laufzeittest |
| Browser | [x] WebView2, Suche/Navigation/Favoriten, Medienübersicht, Vollbild | native Medienwiedergabe/Browser-UI-Parität, reale Tests; keine Zertifikatsprüfung eigenmächtig lockern |
| Einschlaftimer | [x] #48 CI grün | Reale Wiedergabe-/Standby-Prüfung |
| DivX | [x] Paket 1: lokale Dateien/Ordner, Liste, native Wiedergabe/Resume, Queue, Vollfenster, Sleep Stop | #50: 48 Regressionen, x86/x64/ARM64 und Artefakte grün; echtes Gerät offen; echte Windows-Codecs, LibVLC-Alternative, Codec-Inventar und Android-Gesten/PiP; Videothek-Regale erst Planung im Android-Handoff |
| Commander Explorer | [x] Paket 1: zwei unabhängige Fenster, Quelle/Ziel, direkter Speicher, Laufwerks-/Ordnerwahl, `..`, Suche/Sortierung/Mehrfachauswahl, Öffnen/Info, Navigation unten, F1/F3/F10 |  #52: 62 Regressionen, alle drei Builds/Artefakte grün. Paket 2A: #53 76 Regressionen und drei Builds grün. Paket 2B: #54 87 Regressionen und drei Builds grün, Papierkorb-Gerätetest offen (lokale Festplatte, Shell-Recycle mit Veto). Paket 3A: #56 108 Regressionen und drei Builds grün. Paket 3B: #57 118 Regressionen und drei Builds grün (AES-Passwort-ZIP). Paket 3C: 7z (Packen LZMA2, Entpacken begrenzter Standardarchive; Passwort nur beim Lesen bei prüfbaren Daten) und RAR4/RAR5 (Entpacken unverschlüsselt) implementiert;  #59: 127 Regressionen und drei Builds/Artefakte grün. Sonderformate, verschlüsselte Header, Mehrteilarchive, RAR-Erstellung und Geräte-Interoperabilität offen; kein SAF/iADB/Vault |
| E-Book | [x] Paket 1: lokales Holzregal, PDF/EPUB-Import und eigene Kopien, Cover, Buchverwaltung, nativer PDF-Reader und Seitenposition | Paket 1 #61: 137 Tests und drei Builds/Artefakte grün. Paket 2 nativer EPUB-Reader (Spine/Kapitel, Text, lokale PNG/JPEG, eingebettetes Cover, Aa-Einstellungen und Kapitelposition); Paket 2 #62: 154 Tests, drei Builds/Artefakte grün. Paket 3: MobileRead-Freie-Bibliothek mit Suche, Genre/Sortierung, ausgewähltem Originalbeitrag und Rechtebestätigung, streaming EPUB-Import und optionalem Cover; Folge-CI offen. Komplexe Web-CSS/SVG/DRM nicht unterstützt; echter Geräte-/Live-Katalogtest offen |
| Wecker | [ ] | vereinbarte Funktionen, Windows-native Zeitplanung (Standby/geschlossene App unterscheiden) |
| Discovery | [ ] | Anforderungen und Datenquellen gegen Android-Quelle prüfen, keine neue Telemetrie |
| Startseite/Skins/Widgets | [ ] | vorhandene Android-Handoff-Features Windows-gerecht prüfen, keine nicht unterstützte Android-Widget-Funktion vortäuschen |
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
