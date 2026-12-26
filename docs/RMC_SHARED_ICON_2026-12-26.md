# Gemeinsames Rocky Media Center-Icon (26.12.2026)

- [x] Eigenständiges blaues R mit integriertem Play-Dreieck und cyanfarbener Kontur auf dunklem Hintergrund. SVG-Master und identischer 256-px-PNG wie Android #1492. ICO 16/24/32/48/64/128 (32-bit) plus 256 (PNG); Geometrie in 256 und 48 px visuell geprüft.
- [x] Windows bestehende technische Pfade Assets/Brand/NEBULA.png und NEBULA.ico enthalten neues Motiv. Automatisch für EXE (ApplicationIcon), Haupt-/Mini-Fenster (AppBrand), Setup-Icon und Setup-Seitengrafik. Historische NEBULA-source.webp bleibt als nicht ausgelieferte Referenz erhalten. Keine Änderung an App-Identität, Setup-AppID, Architektur, Datenpfaden, Signatur oder Originalgrafiken (Viking/Skull usw.).
- [x] Beide Workflow-Prüfungen auf die exakten neuen Git-Blobs aktualisiert, keine Prüfung abgeschwächt:
  - PNG a85464f3c586bcb369a258f8ae4ad4a42a006748 (66137 Bytes)
  - ICO cd706c653f0e0b726be7c7813385c63bcb5151d5 (168287 Bytes)
- [ ] Automatische CI aller vier Builds, Runtime-Brand und Setup-Release verifizieren.
- [ ] Echte Windows Explorer-/Taskleisten-/Setup-Anzeige (ggf. Windows Icon-Cache) und Android S22 Launcher/Widget testen.

Android #1492 mit gleichem PNG Blob a85464f3c586bcb369a258f8ae4ad4a42a006748, signiert & veröffentlicht; Windows Basis #151, a1659df36c94bf60b455df0cd7354aa58572f720. Ausschließlich Development.
