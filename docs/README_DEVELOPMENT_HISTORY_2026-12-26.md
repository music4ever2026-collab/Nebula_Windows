# Historische Entwicklungs-README bis Windows #158

Diese Datei bewahrt die bisherige Arbeits- und Startdiagnose-Dokumentation unverändert auf. Sie beschreibt frühere Entwicklungsstände, nicht den aktuellen Release-Status.

# Rocky Media Center – Windows

Ehemals **NEBULA Windows**. Eigenständiges Windows-Mediacenter für Windows 10 (ab Build 19041) und Windows 11, im gemeinsamen Stil der Android-App. Weil bereits andere Medien-Apps Nebula heißen, erhält das gemeinsame Projekt den Namen **Rocky Media Center**.

## Funktionsumfang

- Live-TV, M3U-Dateien und URL-Listen mit Umbenennen, Senderkategorien und TV-Zeitung.
- Internetradio, Musikbibliothek, Playlists, Equalizer/Bass-Lab, Radio-Wecker, Sleep-Timer, Mini-Player.
- Originale Skins einschließlich Viking (Full HD) und Skull; drei eigene Retro-Visualisierungen: RETRO LCD, ANALOG RMS und CRT SCOPE.
- DivX mit nativer Wiedergabe/Codecübersicht, Vollbild, Bild-im-Bild, Filmregale mit Cover/Weiterschauen ohne Kopie der Originalvideos.
- Commander mit zwei Fenstern, F-Tastenleiste, sicheren Dateioperationen und Archivfunktionen (ZIP, AES-ZIP, 7z, unverschlüsseltes RAR entpacken).
- eBook-Regal für PDF und EPUB, Discovery, Browser mit DOM-/verfügbarer Original-HTML-Ansicht und TXT-Export.
- F12 für echtes App-Vollbild (sichtbare Touch-Rückkehr), kompakte Einstellungen, zehn Sprachkataloge.
- Separate Personal-Version mit eigenem geschütztem App-Ordner, lokalen internen Viewern, privater M3U-Verwaltung und weiteren Personal-Funktionen. Kein Personal-Code oder Personal-Ressourcen in den drei Standard-Builds. DJane bleibt ausschließlich Android; Viking ist in allen Windows-Versionen enthalten.

## Entwicklungsbuilds

Version 1.2.0; native Windows-App ohne MSIX. Die automatische Build-Matrix erzeugt:

| Ausgabe | Actions-Artefakt | Ausführbare Datei im entpackten Ordner |
| --- | --- | --- |
| Standard x86 | `rocky-media-center-win-x86` | `Nebula.Windows.exe` |
| Standard x64 | `rocky-media-center-win-x64` | `Nebula.Windows.exe` |
| Standard ARM64 | `rocky-media-center-win-arm64` | `Nebula.Windows.exe` |
| Personal x64 | `rocky-media-center-personal-win-x64` | `Nebula.Windows.Personal.exe` |

**Direkter Setup-Download:** Unter [Releases](https://github.com/music4ever2026-collab/Rocky-Media-Center-Windows/releases) die passende Setup-EXE des aktuellen Entwicklungs-Prerelease herunterladen, ohne ZIP. Alternativ unter Actions das passende `rocky-media-center-setup-win-x86/x64/arm64` bzw. `rocky-media-center-personal-setup-win-x64`-Artefakt herunterladen, ZIP öffnen/entpacken und die enthaltene Setup-EXE starten. `nebula-public-radio-artwork` ist nur ein internes Build-Artefakt, nicht benötigt. Der Assistent installiert offline und erhält die AppData-Einstellungen. Die Setups selbst sind nicht code-signiert; die mitgelieferte SHA256SUMS.txt ermöglicht die Dateiprüfung.

Die vollständigen ZIP-Artefakte unter [Actions](https://github.com/music4ever2026-collab/Rocky-Media-Center-Windows/actions) herunterladen, in einen neuen Ordner entpacken und die passende EXE daraus starten. Die ZIPs enthalten .NET 10 und Windows App SDK app-lokal; keine separate Installation dieser Laufzeiten ist vorgesehen. Browser und einzelne Medienfunktionen können weiterhin systemseitige Komponenten (WebView2, Codecs) benötigen. Nicht nur die EXE einzeln herauskopieren. Für Personal ist ausschließlich der x64-Build vorgesehen.

**Kompatibilität:** Die bestehenden internen Assembly-/EXE-Namen, Manifest-Identität, Datenpfade `%LOCALAPPDATA%/NEBULA/Windows` und `%LOCALAPPDATA%/NEBULA/PersonalWindows` sowie Sicherungsformate und Einstellungen bleiben absichtlich unverändert. Neue sichtbare Produktnamen und Dateiversionsinformationen sind davon getrennt. Bestehende Originalgrafiken/Icons und Viking-Video bleiben unverändert; die Auswahl verwendet weiterhin die alten stabilen Skin-Schlüssel. Kein Windows-TSL1-System. Reale Geräteabnahme sowie Laufzeit-, Speicher-, Codec- und Update-Tests am PC/Tablet folgen gemeinsam; CI ersetzt sie nicht.

## Entwicklung

- C# und .NET 10, WinUI 3 / Windows App SDK, Visual Studio 2026 mit .NET-Desktopentwicklung.
- Technische Projektdateien `Nebula.Windows.sln` und `src/Nebula.Windows/Nebula.Windows.csproj` bleiben aus Kompatibilitätsgründen bestehen.
- Ausschließlich Branch `development`. `main` bleibt unangetastet, solange Andre nicht ausdrücklich „Please Main überschreiben“ sagt. Keine manuell ausgelösten Builds oder Hardwaretests durch den Assistenten.
- Automatischer Build und Prüfungen aller vier Editionen; [Geräteabnahme](WINDOWS_ABNAHME.md) und [Übergabe](HANDOFF.md) dokumentieren tatsächliche Prüfungen und offene Punkte.

Android: [Rocky Media Center 1.2](https://github.com/music4ever2026-collab/Nebula2026/releases). Android-Paket-ID und Signaturkonfiguration wurden bei der Umbenennung beibehalten; dieselbe Edition ohne Deinstallation aktualisieren.

Entwickelt gemeinsam von Andre Schlüter und Robo-Rocky. 🤝


### M3U-Export (26.12.2026)
- [x] Gespeicherte TV-/Radio-M3U-Playlisten als portable UTF-8-M3U-Datei direkt aus der lokalen Bibliothek exportieren, auch ohne ursprüngliche Import-URL. Die Liste bleibt unverändert; mehrere gespeicherte Quellen werden als einzelne Einträge ausgegeben; Namen, Gruppen, Logo, TVG-ID/-Typ und Stream-Adressen werden übernommen (Steuerzeichen und Anführungszeichen in Metadaten normalisiert).
- [x] Ziel durch System-Dateidialog wählen; Hinweis auf möglicherweise enthaltene Zugangsdaten. Kein erneuter Netzwerkabruf; kein automatischer Upload; private Playlist-Verwaltung bleibt getrennt.
- [x] Begrenzte, dateibasierte Ausgabe und synthetische Export-/Import-Tests ergänzt.
- [ ] Automatische CI und echter Export-/Reimport-Test am Gerät prüfen. Es können nur bereits gespeicherte Stream-Adressen exportiert werden, nicht verloren gegangene ursprüngliche Listen-URLs oder nicht gespeicherte Zusatzheader. Abgelaufene Links werden durch Export nicht erneuert.


### Erststart / portable Windows-Veröffentlichung (26.12.2026)
- [x] #124 war auf CI-Ebene grün. Erster realer Start bei Andre fehlgeschlagen, zunächst .NET-Installationsaufforderung (erledigt), danach kurzer Defender-Hinweis und kein Fenster. Genaue zweite Ursache noch offen; Defender bleibt aktiv.
- [x] Festgestellte Paketierungslücke: bisher frameworkabhängige Build-Ausgabe statt vollständiger .NET-/Windows-App-SDK-Laufzeiten. Alle vier Editionen jetzt als unverpackter, nicht getrimmter Self-contained-Publish-Ordner; vollständiges ZIP neu entpacken. Keine Paket-/Assembly- oder Datenpfadänderung.
- [x] Verifikation der tatsächlichen veröffentlichten Laufzeitdateien, .NET-Runtimekonfiguration, nativen PE-Architektur und vorhandenen PRI-Ressourcen in bestehende automatische CI integriert. Bestehende Funktions-, Grafik- und Editionsprüfungen bleiben.
- [x] Minimales lokales Startfehlerprotokoll in `%LOCALAPPDATA%/NEBULA/Windows/startup-error.txt` bzw. `PersonalWindows/startup-error.txt` für verwaltete Ausnahmen während App-Initialisierung oder Fenstereinrichtung. Nur Zeit, Phase, Ausnahmetyp, HRESULT; kein Nutzerinhalt.
- [ ] Automatische CI und echter Start auf Windows-PC/Tablet prüfen. WebView2 Runtime für Browser und unterstützte Windows-Media-Codecs bleiben mögliche funktionsabhängige Systemvoraussetzungen; CI-Dateiprüfung ersetzt keinen Gerätetest.
Quelle: [Microsoft – Self-contained Windows App SDK](https://learn.microsoft.com/en-gb/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps).


### Offline-Setup (26.12.2026)
- [x] #125: 482 + 91 Funktionstests, alle vier Selbstenthaltungs-Ausgaben und die richtigen nativen Laufzeiten tatsächlich in CI bestätigt. Der Erststart am Gerät bleibt separat zu bestätigen.
- [x] Andre wünscht ein schönes Setup im Rocky-Media-Center-Stil und Installation ohne Internet. Vier separate Installationsprogramme (Standard x86/x64/ARM64 und Personal x64). Dunkler Assistent mit blauem Akzent, exakt vorhandenem Logo/Icon, klarer Editions-/Architekturkennung und Deutsch/Englisch als Setup-Sprachen; App weiterhin zehn Sprachen.
- [x] Der komplette geprüfte Publish-Ordner inklusive .NET 10 und Windows App SDK, Grafik-/Videoassets sowie Drittanbieterhinweisen steckt lokal in Setup. Kein Runtime-Download bei Installation; Browser/Codecs bleiben funktionsabhängig. Per-user ohne Adminpflicht, eigener fester Programmordner je Edition und Architektur, Startmenü und optionaler Desktop-Eintrag, Deinstallation nur installierter Programmdateien. Bestehende AppData-Daten und Playlists bleiben unberührt.
- [x] Inno Setup 6.7.4 (nichtkommerzielles Projekt) aus gepinnter offizieller Release-Datei, SHA256 und Herausgeber-Signatur auf dem CI-Runner geprüft. Setup selbst ist nicht code-signiert; Defender/SmartScreen nicht deaktivieren. Checksumme je Setup wird mitgeliefert.
- [ ] Automatische Setup-Kompilierung, vier Artefakte und realer Installations-/Start-/Deinstallationstest (auch offline am Lenovo) prüfen.

### Startdiagnose und Setup-Korrektur (26.12.2026)
- [x] Andre testete #125 Personal x64: Fenster startet nicht. Lokales Protokoll 06:30:58 UTC: App.LaunchWindow, System.IO.FileNotFoundException, 0x80070002. Screenshot der entpackten Dateien zeigt keine App-PRI. #126 Setup-Kompilierprotokoll bestätigt fehlenden eigenen Index: nur Microsoft.UI.pri, Microsoft.UI.Xaml.Controls.pri und Microsoft.WindowsAppRuntime.pri. Bekannte WinAppSDK-Publish-Lücke ([#6720](https://github.com/microsoft/WindowsAppSDK/issues/6720)) und Standarddateinamen-Problem bei 1.8 ([#5832](https://github.com/microsoft/WindowsAppSDK/issues/5832)).
- [x] Den tatsächlichen erzeugten Projektindex beim Publish explizit als resources.pri und AssemblyName.pri mitliefern, vorhandene kompilierte XAML-Dateien erhalten. Harte CI-Prüfung beider identischer Dateien und MakePRI-Dump tatsächlicher App-Strings mit mehreren Sprachkandidaten; kein bloßer SDK-PRI-Existenztest mehr. Ausdrücklicher Ressourcenpfad im App-Code. Startdiagnose mit detaillierteren festen Phasen und maximal acht Methodennamen ohne private Inhalt-/Pfadangaben.
- [x] #126: alle vier Setup-Kompilierungen erfolgreich, aber PE-Metadaten-/Größenprüfung danach rot. Metadaten direkt über FileVersionInfo statt PowerShell-Erweiterung lesen, NUL-/Randzeichen normalisieren, tatsächlichen Produktnamen/Größe ausgeben; exakte Produkt- und Mindestgrößenprüfung bleiben.
- [ ] Neue automatische CI und Windows-Start mit Setup verifizieren. Defender unverändert aktiv.


### #127 Korrektur (26.12.2026)
- [x] Der tatsächliche eigene App-Index wurde nachweislich in die Publish-Ausgabe kopiert, Standard- und Personal-x64-Kompilierungen erfolgreich. Nachgelagerte PowerShell-Prüfung scheiterte am versehentlich verdoppelten Skriptblock im regulären Ausdruck (ParserError). Nur diesen Block bereinigt; die strenge App-PRI-Inhaltsprüfung und Architekturprüfungen bleiben unverändert.
- [ ] #128 CI, Setup und echten Start prüfen.

### Startdiagnose #128 / XAML (26.12.2026)
- [x] #128 vollständig grün: 482 + 91 Funktionstests, vier portable Pakete und vier Offline-Setups (ca. 72–76 MB), tatsächliche App-PRI und 10 Sprachkandidaten je geprüfter Ressource in allen Ausgaben. User hat Personal auf PC getestet; neues Protokoll 06:44:38 UTC: MainWindow.InitializeComponent, Microsoft.UI.Xaml.Markup.XamlParseException, 0x802B000A, App PRI present=True. Damit erfolgte ein weiterer Startschritt nach Korrektur des Dateifehlers, aber Fenster noch nicht sichtbar.
- [x] In App.xaml fehlte die standardmäßige WinUI-Controls-Ressourcensammlung. Vor eigene Theme-Ressourcen eingefügt wie Microsofts [WinUI-Beispiel](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/desktop-winui3-app-with-basic-interop); mutmaßliche Ursache der XAML-Parse-Ausnahme, echter Startnachweis steht aus.
- [x] Andre wünscht ein leicht auffindbares Startlog. Neuer frühe Modul-Initialisierung, synchroner schrittweiser Starttrace auf Desktop `RMC-Startlog-Standard.txt` oder `RMC-Startlog-Personal.txt` und AppData-Fallback. Log pro Start neu, max. 160 Einträge, Uhrzeit/OS/Architektur/Runtime/Ressourcen-Präsenz/Startphasen und bei Fehler Typ/HRESULT/Methoden; nur bei statischem XAML-Parser tatsächlicher Fehlermeldungstext mit lokalen Pfaden redigiert. Keine Medien-/Playlist-/Privatbereichsdaten, keine Netzwerkübermittlung. Ausfall der Logdatei blockiert die App nicht.
- [ ] Neue automatische CI und Windows-Start mit Setup prüfen. Gleiche Edition/Architektur darüber installieren, App schließen; AppData unverändert.

### #129 Gerätetest / #130 Korrektur (26.12.2026)
- [x] #129 vollständig grün: 482 + 91 Funktionsprüfungen, vier PRI-/Sprachprüfungen, vier selbstenthaltende ZIPs und Offline-Setups. Andre testet Personal am PC; Desktop-Starttrace 06:52 UTC: .NET 10.0.16, x64, alle vier protokollierten PRI-/XBF-Dateien vorhanden; App.InitializeComponent returned, danach COMException 0x8000FFFF in Application.get_Resources durch die zusätzliche Diagnostikabfrage der MergedDictionaries.Count vor Aktivierung.
- [x] Ausschließlich die riskante native Ressourcenabfrage aus dem Starttrace entfernt, separate Phase vor der bestehenden UnhandledException-Registrierung und Rückkehr protokolliert. Standardmäßige XamlControlsResources, PRI-Korrektur, alle Funktionen und Prüfungen bleiben unverändert.
- [ ] #130 automatische CI und echter Windows-Start prüfen.

### Direkte Setup-Downloads und spätere Portable-EXE (26.12.2026)
- [x] #130 vollständige CI und vier Offline-Setups (482 + 91 Funktionsprüfungen, App-PRI-Inhalt, Editionen und Originalgrafiken geprüft). Startfehlerkorrektur am echten Gerät noch zu bestätigen.
- [x] Andre wünscht direkte Setup-EXE-Downloads ohne ZIP. Nach sämtlichen erfolgreichen Entwicklungsbuilds prüft ein separater Release-Job nochmals die vier genau benannten Setup-EXEs und ihre SHA256 aus den Build-Artefakten. Nur diese vier EXEs und gemeinsame SHA256SUMS.txt werden als öffentliches GitHub-**Prerelease** mit eindeutigem Build-/Versuchs-Tag an den tatsächlich getesteten Entwicklungscommit veröffentlicht. Kein Main-Update, keine ältere Release überschrieben, kein automatisches Stable-/Latest-Release. Download-Artefakte mit ZIP bleiben optional erhalten. Der Release-Job verwendet nur sein eigenes begrenztes contents:write-Token.
- [ ] Automatische Veröffentlichung und tatsächliche Assets samt Prüfsumme/Tag bestätigen.
- [ ] Spätere Idee nach stabilem Windows-Gerätetest: einzelne portable EXE ohne Setup (WinUI/.NET Self-contained/Self-extract, eigener separater Test, Originalgrafiken, Sprachindizes und Datenpfade prüfen). Keine sofortige Änderung am funktionalen Code und kein Versprechen einer entpackungsfreien Ein-Datei-App.

### Repository-Umbenennung (26.12.2026)
- [x] Andre hat das öffentliche Windows-Repository von Nebula_Windows zu [Rocky-Media-Center-Windows](https://github.com/music4ever2026-collab/Rocky-Media-Center-Windows) umbenannt. GitHub-Repository-ID 1488893819, Entwicklungsbranch und #131-Commit unverändert; App-ID, Assembly, Dateinamen und AppData bleiben bewusst bestehen.
- [x] Release-Guard auf die unveränderliche GitHub-Repository-ID und den ursprünglichen Eigentümer umgestellt, damit die erlaubte öffentliche Prerelease-Veröffentlichung bei dieser reinen Namensänderung nicht blockiert; alle weiteren Prüfungen und Branch-Schutz unverändert. Setup-Publisher-URL und Dokumentationslinks aktualisiert.
- [ ] Automatische CI der reinen Veröffentlichungs-/Dokumentationskorrektur verifizieren; Gerätetest von #131 läuft separat.

### Startdiagnose nach #130/#131 (26.12.2026)
- [x] #132 CI, vier Setups und direkte Release-EXEs im umbenannten Repository erfolgreich geprüft; Namenswechsel ist damit abgesichert.
- [x] Andre testete Personal x64; Desktop-Starttrace 07:11:05 UTC bestätigt App.InitializeComponent, MainWindow.InitializeComponent sowie alle Modul-Initialisierungen erfolgreich. Erst MainWindow.Home scheitert mit COMException 0x800F1000 bei UIElementCollection.Add → MovePlaylistEditorToSettings → ShowPage.
- [x] PlaylistEditorPanel ist in XAML anfangs bereits Kind von LivePlaylistHost. FrameworkElement.Parent/ReferenceEquals ist vor visueller Anbindung und bei WinRT-Projektionen keine zuverlässige Besitzprüfung; die bisherige Logik konnte das gleiche Element erneut hinzufügen.
- [x] Explizite initiale Host-Zuordnung, dadurch keine Aktion bei Home/Live-Erststart. Bei tatsächlichem Wechsel gezieltes Entfernen aus der bekannten Quell-Children-Sammlung vor Einfügen in Ziel; native Mitgliedschaft prüfen, kein doppeltes Anhängen, keine Kopie der Listen und keine Veränderung von Daten. Falls die native Anbindung abgelehnt wird, Rückkehr zur Quellsammlung und lokaler Fehlerstatus statt App-Absturz.
- [ ] Automatische CI und echten Start/Navigationswechsel Einstellungen ↔ Live-TV prüfen. Desktop-Starttrace weiterhin vorhanden.

### Windows-Gerätefeedback: Korrekturliste (26.12.2026)
- [x] #133 Personal startet auf Andres PC. Gerätetest: Radio/Live-TV und Musik sind sichtbar; tatsächliche Funktionsabnahme läuft.
- [x] DAB SPACE aus den Windows-Radio- und Musik-Skins entfernt. Alte gespeicherte Auswahl wird ohne Datenverlust auf NEON BARS normalisiert; die übrigen acht Skins inkl. Viking/Skull bleiben. DAB-Rendering und unnötige DAB-Logo-Abruflogik entfernt, Mini-Player-Logos bleiben. Originale Dateien/Hashprüfungen bewusst unverändert. Android-Skins unverändert.
- [x] Automatische F12-Accelerator-Hinweisplatzierung am Root-Grid/Browser deaktiviert. F12/Return-Button behalten Funktion. Stets sichtbaren Text „Rocky Media Center · Entwicklungsstand“ unten rechts entfernt; vorhandener Sleeptimer bleibt.
- [ ] Echtes Player-Vollbild in Live-TV, DivX, Browser, Musik-/Radio-Cockpit und vorhandenen Personal-Playern: keine grauen App-Rahmen, Rückweg jederzeit sichtbar/über F12/Escape, Seitenverhältnis respektieren.
- [ ] Windows-Musikplayer an Android ausrichten: Ordner direkt temporär abspielen statt erzwungenem Bibliotheksimport, Playlist erstellen → eindeutiger Name → Commander-artige Mehrfach-Dateiauswahl → Hinzufügen, klare Wiedergabeleiste, seltene Funktionen gruppiert, große Bestände speicherschonend. Musik-Mini zusätzlich eigener Winamp-inspirierter Retro-Stil (kompakte digitale Titel-/Zeit-Anzeige, klassische Transporttasten, Lautstärke, echte vorhandene Pegeldaten soweit verfügbar, keine fremden Originalgrafiken).
- [ ] Windows-Oberflächenfarben an Android (tiefschwarz/dunkelblau/neonblau) angleichen und neues gemeinsames RMC-Icon für Android/Windows inkl. Setup. Bestehende Updateidentitäten und AppData erhalten.
- [ ] CI und echter Gerätetest der gezielten Korrekturen.
