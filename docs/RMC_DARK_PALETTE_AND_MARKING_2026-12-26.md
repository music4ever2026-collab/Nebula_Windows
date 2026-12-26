# Rocky Media Center Windows – Farbpalette und Commander-Auswahl (26.12.2026)

- [x] Reale #144/#147 Fotos: App-Oberfläche und Dialog noch grau, Commander-Paneele und Musik-Mini bereits dunkel wie Android. Commander-Einzelauswahl und Ordneröffnung funktionieren laut Andre; dunkles Häkchen schlecht zu sehen. Gewünscht: Sammelauswahl mit Farbpaket.
- [x] Schwarze Seitenfläche, dunkelblaue Paneele und Header, blaue Akzente und helle Schrift explizit als RMC-Ressourcen an Anwendung und RootLayout. Default/Dark deckungsgleich, RootLayout explizit Dark, NavigationView-Flächen/-Rahmen, Karten und Steuerelemente. HighContrast behält Systemfarben; App.Resources wird nicht im Startcode abgefragt.
- [x] Native Haupt-Titelleiste best effort dunkel wie Mini, nur bei unterstützter Windows-Version und ohne System-Hochkontrast.
- [x] Dunkle Dialogressourcen, explizite Gestaltung für Playlist- und Commander-Hauptdialoge.
- [x] Heller weißer ListView-Haken, hellblaue Umrandung, kontrastreich dunkler blauer markierter Hintergrund; native Mehrfachauswahl bleibt erhalten. Commander und Playlist-Picker behalten Öffnen-Pfeil und Einzelauswahl. Standardtemplate nicht ersetzt; Ausrichtung nur realisierter ListViewItems.
- [x] „Alle markieren“ und „Markierung aufheben“ pro Commander-Seite. Bulk enthält sichtbare normale Dateien und Ordner, keine Elternzeile oder Links; unveränderte Sicherheitsgrenze 256 pro Dateioperation bei größerer Auswahl mit Hinweis. Keine Dateioperation durch Markieren.
- [x] Tablet-Paneel erhält mehr Höhe; zwei neue Schlüssel in allen zehn Sprachkatalogen. Drei neue Regressionstests (Palette in App/root, Bulk-Filter), XAML statisch geprüft.
- [ ] Automatische CI und vier Setups prüfen.
- [ ] Echte visuelle Prüfung: dunkle Hauptfläche, Sidebar, Dialoge, sichtbare Häkchen, Commander Markieren/Aufheben, Öffnen und F5/F6 mit Testdateien; kleine Tablets und System-Hochkontrast.
- [ ] Weitere Player-Vollbild-/Videothek-Korrekturen und gemeinsames Icon folgen.

Primärquellen: Microsoft WinUI [ListViewItem-Ressourcen](https://raw.githubusercontent.com/microsoft/microsoft-ui-xaml/29d537445eaa34d47e66ab8859583ae953c62dd1/controls/dev/CommonStyles/ListViewItem_themeresources.xaml), [NavigationView-Template](https://raw.githubusercontent.com/microsoft/microsoft-ui-xaml/29d537445eaa34d47e66ab8859583ae953c62dd1/controls/dev/NavigationView/NavigationView.xaml), [ContentDialog-Ressourcen](https://raw.githubusercontent.com/microsoft/microsoft-ui-xaml/29d537445eaa34d47e66ab8859583ae953c62dd1/controls/dev/CommonStyles/ContentDialog_themeresources.xaml). Nur eigene Farbwerte/Ressourcennamen, kein kopiertes Template.
Basis #149 (31f1a05047ccc26af7d40825e8f6b95963406412), 546+91 Prüfungen und vier Setups erfolgreich. Nur Development.
