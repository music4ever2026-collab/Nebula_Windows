# RMC – Tablet-Layout und Scrollbarkeit (26.12.2026)

- [x] Home, Radio, Musik und Einstellungen: vorhandene vertikale Scrollbereiche und endliche Listen beibehalten (#137–142).
- [x] Live-TV und DivX: scrollbare, endlich hohe Layouts auf kleinen Fenstern. Zwei Spalten ab 720 DIP verfügbarer Inhaltsbreite, darunter Player oben und Auswahl darunter. Keine UI-Elemente werden zur Laufzeit umgehängt. Live-Senderklick führt bei schmalem Layout zur Wiedergabe zurück. TV-Zeitungsnavigation horizontal scrollbar.
- [x] Video-Vollbild/Kompaktmodus: Scroll deaktiviert, Layout auf tatsächliche Viewport-Höhe begrenzt, nur Video sichtbar; der vorhandene F12-/Touch-Ausgang bleibt. Filmregal weiterhin eigenständiges Overlay, keine zweite Playerinstanz.
- [x] Commander: bei schmalem Fenster (<580 DIP) zwei gleichwertige, gestapelte Dateibereiche mit endlicher Höhe, ansonsten zwei gleich breite Spalten. Horizontal scrollbare F-Tastenleiste bleibt außerhalb der Dateipaneele erreichbar.
- [x] Statische Prüfung der geänderten XAML-Struktur und sieben zusätzliche Layout-Regressionsprüfungen erstellt.
- [ ] Automatische CI der vier Varianten / Release.
- [ ] Echtes Tablet: Live-TV-Quellen, DivX, F12 und native Kompaktansicht, Filmregal, Commander beidseitige Listen & F-Tasten, auch RTL und hohe Textskalierung.
- [ ] Weitere Prüfung: dynamische Dialoge, Browser, Reader/Filmregal, Privatbereich bei kleiner Fensterhöhe. Keine Nutzerdaten oder Medien geändert.

Basis: Windows #144, 531 + 91 automatisch bestandene Tests, Commit 9c2a5b3676ebcfdb614ff055b0e6229132897f45. Ausschließlich Development.
