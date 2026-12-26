# Rocky Media Center Windows 1.2

**Erstes offizielles Windows-Release, Standardversion.**

Version 1.2 verbindet eine native Windows-Mediacenter-App mit dem gemeinsamen RMC-Design. Enthalten sind:

- Live-TV, M3U-Import und -Export, TV-Zeitung, Internetradio und Wecker.
- Neuer übersichtlicher Musikplayer mit direkter Ordnerwiedergabe, Playlists, Equalizer, Mini-Playern, automatischen Live-Skins und lokalem Cover-Management.
- DivX, echtes Player-Vollbild, 4:3/16:9/Zoom/Stretch und Videothek mit eigenen Regalreitern.
- Zwei-Fenster-Commander mit Datei- und Archivoperationen, eBook-Regal, Discovery und WebView2-Browser.
- Schwarze/neonblaue Oberfläche, RMC-Icon und Setup-Grafik, scrollbare Tablet-Menüs, Uhrzeit und optionales Wetter.

### Downloads

- **x64:** normale 64-Bit-PCs (Intel / AMD)
- **x86:** 32-Bit-Windows
- **ARM64:** Windows auf ARM

Passende Setup-EXE direkt herunterladen und starten, kein ZIP nötig. App-lokale Laufzeiten enthalten; Online-Dienste, WebView2 und Medien-Codecs können weitere Voraussetzungen haben. Update mit derselben Edition und Architektur bei geschlossener App möglich. Die Installationsprogramme sind nicht code-signiert; SHA256-Prüfsummen sind beigefügt. Defender aktiv lassen.

### Validierung

Die drei Standard-Installer sind unverändert aus Entwicklungsbuild **#158**, Commit `0cfb289f9ca2b1d5b5e29dce835af44d3398db69` (582 allgemeine Regressionstests und drei geprüfte Standard-Setups). Das Release enthält nur diese drei EXEs und ihre separate Prüfsummenliste. Main umfasst denselben Anwendungscode mit aktualisierter Dokumentation und freigegebener Release-Automation. Die echte Funktionsabnahme an verschiedenen PCs und Tablets ist separat.

**Andre Schlüter & Robo-Rocky** 🤝

### Veröffentlichungsweg

- Freigabe durch Andre am 26.12.2026: Main übernehmen und Release 1.2 ohne Personal.
- Der zuvor initiale Main-Branch wird ohne Force-Push bis zum geprüften Development-Stand und einem reinen Dokumentations-/Veröffentlichungscommit vorgerückt. Development bleibt auf dem geprüften Build-Commit; bei nächster Entwicklungsarbeit kann der Dokumentationsstand ohne Codekonflikt übernommen werden.
- Der gesonderte Main-Push-Workflow übernimmt ausschließlich die drei bereits gebauten Standard-EXEs. Er prüft die Quell-Tag-SHA, Produktinformationen, Dateigrößen, die exakten SHA256-Hashes und den unveränderten Anwendungscode, erstellt eine Standard-only SHA256SUMS.txt und veröffentlicht die Assets erst nach Prüfung des Entwurfs. Das bisherige Development-Buildverfahren und ältere Test-Releases bleiben unverändert.
