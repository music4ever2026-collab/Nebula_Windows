# Commander – Navigation und Dateiauswahl (26.12.2026)

- [x] Gerätetest #144: einfacher Klick und Doppelklick markieren nur; F3 war vorhanden, F5/F6 bei identischen oder noch nicht geladenen Zielpfaden deaktiviert.
- [x] Doppelklick auf tatsächliche Listenzeile öffnet genau diesen Ordner bzw. diese Datei, unabhängig von Mehrfachmarkierung; Checkboxbereich und Schaltflächen bleiben unberührt.
- [x] Separater ›-Knopf für Ordner und Elternordner auf Touch, Links bleiben gesperrt. F3/Enter weiterhin für eine markierte Zeile.
- [x] Sichtbarer Hinweis in zehn Sprachkatalogen, wenn markierte Dateien vorhanden sind, aber ein anderer gültiger Zielordner fehlt. Copy/Move-Grenzen, vorhandene Bestätigung, Pfad-/Linkprüfungen, Originalschutz unverändert.
- [x] Ordner-/Elternordner-/Datei-/Link-Regressionsprüfung ergänzt, statische XAML-Struktur geprüft.
- [ ] Automatische CI und Setups.
- [ ] Echte PC- und Touch-Tests: Doppelklick/F3/›, beide Paneele auf verschiedene Ordner setzen, Quelle markieren, F5/F6 mit Testdatei, Abbruch, keine Überschreibung.
Basis #146 (ebcf80cb64b621451c806187089a0ee79b7c7099); nur Development.
