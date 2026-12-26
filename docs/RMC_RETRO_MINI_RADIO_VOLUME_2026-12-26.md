# RMC – Retro-Musik-/Radio-Mini und Lautstärke (26.12.2026)

- [x] Gerätetest: Mini-Zeitlinie war reine ProgressBar, Pegel nur bei bereits verfügbarer Analyse und 1-s-Refresh. Radio fehlte ein eigener Lautstärkeregler.
- [x] Musik-Mini: größerer nativer, per Maus/Touch und Tastatur bedienbarer Zeit-Slider mit 250-ms-Entprellung. Zielzeit wird angezeigt; Songgeneration verhindert Spulen in einen inzwischen gewechselten Titel. Gemeinsame, vorhandene Seek-Funktion für Native und PCM; Pause-/Play-Absicht erhalten.
- [x] Beide Mini-Player teilen den Retro-LCD-Look, dunklen Rahmen, Pegel, Lautstärke, Schlaf-Timer, Favoriten/Playlisten. Musik mit Cover und Zeit/Sprung; Radio mit passendem Senderlogo, ohne Spulregler. Größere Startfenster, weiterhin Scrollbereiche.
- [x] Mini fordert bei Sichtbarkeit unabhängig von Cockpit/EQ die bestehende neutrale PCM-Route an. Analysebesitz zwischen Mini und Cockpit geteilt; jeweils nur tatsächliche RMS-Werte aus dem internen Decoder, 100-ms-Anzeige nur sichtbar/spielend, bei fehlendem Signal neutral. Keine Mikrofon-/Loopback-Aufnahme, keine künstliche Animation, keine Änderung des Equalizer-Profils. Bei nicht unterstützter Quelle native Rückfallroute.
- [x] Radio-Lautstärke als eigene App-Lautstärke in Hauptplayer, Cockpit und Radio-Mini synchronisiert, bleibt beim Sender-/Routenwechsel erhalten. Native MediaPlayer.Volume sowie MediaSourceAudioInputNode.OutgoingGain (offiziell: https://learn.microsoft.com/en-us/uwp/api/windows.media.audio.mediasourceaudioinputnode?view=winrt-26100). Lautstärke 0–100 %, getrennt von Musik und System. Keine neue dauerhafte Datenablage.
- [x] Radio-Tablet-Paneel erhält mehr Höhe für den zusätzlichen Regler. Bestehende Bounds-Tests angepasst; zwei neue Prüffälle für Seek und Sichtbarkeit erstellt.
- [ ] Automatische CI der vier Setups und Release.
- [ ] Reale Gerätetests: MP3 spulen beim Spielen/pausiert; Mini-Pegel und Schließen/Minimieren bei parallelem Cockpit; Radio-Lautstärke 0/50/100, Logo, native/Graph/Fallback, Senderwechsel, kein Doppelton; schwaches Tablet.

Basis Windows #147 (fd78b61786e42ed96e8d6629901a7593ed79165f), 544 + 91 automatisch bestandene Tests. Ausschließlich Development.

- [x] #148: die drei anderen Build-Jobs grün, x64-Regressionsprüfung stoppt am Literal-Schlüssel MusicEqSeekAction. Eigenschaftsressource in allen zehn Katalogen ist MusicEqSeekAction.Content, MRT-Zugriff über MusicEqSeekAction/Content korrigiert; keine Tests entfernt.
- [ ] Folge-CI/Release prüfen.
