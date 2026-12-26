# Rocky Media Center — kleine Tablets und scrollbare Dialoge (26.12.2026)

Andre möchte auch auf einem kleineren Windows-Tablet alle Menüs, Untermenüs und Bedienelemente erreichen. Home/Settings, Musik, Radio, Live-TV, DivX, Commander und Videothek haben bereits adaptive Bereiche.

## Ergänzungen
- [x] Browser: Adressfeld und Navigation trennen sich bei schmaler Inhaltsbreite auf zwei Reihen. Alle Werkzeugknöpfe horizontal erreichbar; Kopfbereich separat vertikal scrollbar, begrenzt auf 42 % der verfügbaren Höhe (64–240 DIP). WebView/Favoriten bleiben im eigenen endlichen Inhaltsbereich. Im Browser-Vollbild verschwindet der gesamte Kopfbereich, bestehender Rückweg bleibt.
- [x] Discovery: Suche und Aktionen können sich auf zwei Reihen verteilen. Filter, Hinweise und Status separat scrollbar, Ergebnisliste bleibt begrenzt/virtualisierbar.
- [x] eBook: Bibliotheks-/Katalogaktionen weiter horizontal scrollbar, Katalogkopf zusätzlich vertikal begrenzt. Reader-Kopf, Aa und Status/Fußzeile reagieren auf schmale Breite; die PDF/EPUB-Leseansicht bleibt separat scrollbar und begrenzt, vorher/nachher und zurück bleiben sichtbar.
- [x] Lange Dialoge erhalten eine an die tatsächliche Fensterhöhe angepasste Inhalts-Scrollfläche (55 %, 100–420 DIP). Überarbeitet: EPUB-Schrifteinstellungen, Kataloghinweis, About, Wecker, Backup, Browser-Quelltext/Medien, Diagnosen, Programmführer, Commander, Equalizer, Codec-Übersicht, Videothek, Musik-/Senderlisten-Formulare und Personal-Backup/Bestätigungsformulare. Vorhandene horizontale EQ-/Listenfunktion, native Dialogaktionen und Bestätigungsregeln bleiben unverändert. Keine zusätzliche äußere Scrollfläche um virtualisierte Ergebnislisten.
- [x] Sechs Regressionchecks zu Breiten, Höhen, ungemessener Ansicht und getrennten Kopf-/Inhaltsbereichen.
- [ ] Automatische CI der vier Setups; Gerätetest bei kleinen Fenstergrößen und 125–150 % Windows-Skalierung, Tastatur und Touch, zehn Sprachrichtungen einschließlich RTL.
- [ ] Test langer Dialoge: alle Inhalte erreichbar, Schließen/Bestätigen immer im nativen Dialogfuß; Personal-Sperre und Audiofreigabe unverändert.

Keine Änderung an Medien, privaten Nutzerdaten oder App-Identitäten; nur Development.
