# NEBULA Windows – Portierungsübersicht (25.12.2026)

Basis: Windows `development` aa1a538a5f2cd8c1a869d69a0d9c530e23d89cf9 (#48 grün); Android `development` 90205c72a2deb60cd4195913c57ed4507ac7ce77 ausschließlich Lesereferenz. Ziel: öffentliche Funktionalität möglichst 1:1, Windows-native Bedienung und Stabilität. **Privatbereich/Vault/Private Sector vollständig ausgeschlossen. Keine Lizenz-/TSL1-Änderungen, keine Android- oder Main-Commits.** Nur automatisch durch Push ausgelöste CI.

| Paket | Windows-Code vorhanden | Noch offen / Einschränkung |
|---|---|---|
| Radio | [x] Suche, eigene Sender, Favoriten, MediaPlayer, Android-Endpunkte | Gerätewiedergabe, Android-Visualizer/Skins, Widgets/Windows-Alternativen, Bedienungsabgleich |
| Live TV / M3U / EPG | [x] Android-Quellen, Import, Playlists, Sprache/Medienfilter, Logos, TV-Zeitung und EPG-Fallback | Gerätewiedergabe/Codec/Fallback, vollständige Android-Galerie/weitere UI-Parität |
| Musik | [x] lokale Bibliothek, Suche, Gruppen, Playlists/Favoriten und Export, Transport | Albumcover, Equalizer, Skins/Visualisierung, Laufzeittest |
| Browser | [x] WebView2, Suche/Navigation/Favoriten, Medienübersicht, Vollbild | native Medienwiedergabe/Browser-UI-Parität, reale Tests; keine Zertifikatsprüfung eigenmächtig lockern |
| Einschlaftimer | [x] #48 CI grün | Reale Wiedergabe-/Standby-Prüfung |
| DivX | [x] Paket 1: lokale Dateien/Ordner, Liste, native Wiedergabe/Resume, Queue, Vollfenster, Sleep Stop | #49: 48 Regressionen grün, Build rot (UWP-Vollbild-API); gezielt auf Desktop-AppWindow und sichtbaren Exit korrigiert, Folge-CI offen; echte Windows-Codecs, LibVLC-Alternative, Codec-Inventar und Android-Gesten/PiP; Videothek-Regale erst Planung im Android-Handoff |
| Commander Explorer | [ ] | Zwei Spalten, lokale Dateibedienung (Kopieren/Verschieben/Umbenennen/Löschen bestätigt), Archive; kein SAF/IADB-Android-spezifischer Port, kein Vault |
| E-Book | [ ] | lokales Regal und Reader: Formate und Abhängigkeiten anhand Android-Quelle prüfen |
| Wecker | [ ] | vereinbarte Funktionen, Windows-native Zeitplanung (Standby/geschlossene App unterscheiden) |
| Discovery | [ ] | Anforderungen und Datenquellen gegen Android-Quelle prüfen, keine neue Telemetrie |
| Startseite/Skins/Widgets | [ ] | vorhandene Android-Handoff-Features Windows-gerecht prüfen, keine nicht unterstützte Android-Widget-Funktion vortäuschen |
| Privatbereich | ausgeschlossen | keine Implementierung oder Portierung |

## Arbeitsschritte

- [x] Bestandsaufnahme Repo-Bäume, öffentliche Moduldateien und bestehende Windows-Handoffs; Nutzerwunsch und Ausschluss dokumentiert.
- [x] DivX-Paket 1 umgesetzt; #49 alle 48 Regressionen grün, Kompilierung rot; Vollbild-API korrigiert.
- [ ] Nach grünem DivX-Folgebuild weitere Module **nacheinander**; vor jedem Paket aktuelle Android-Referenz/Windows-HEAD/Datei-SHAs abgleichen. Bereits implementierte Funktionen nicht doppeln. Kein manueller Build/Tests, nur Auto-CI und verifizierte Ergebnisse.
- [ ] Geräteabnahme mit Windows-Tablet und Nutzer: UI, Medienformate, schwache Hardware, RTL, Netzwerk-/Dateizugriff. Fehlende Hardwaretests transparent.
