# Archief — Android-app (Delphi / FireMonkey)

De Android-app is op 2026-08-30 gestopt ten gunste van de browserclient (`player.html`).
Deze map bewaart de broncode ter referentie. Niets hierin wordt nog gebouwd of uitgerold.

| Pad | Inhoud |
|-----|--------|
| `SlimsteMensTimer.dpr` / `.dproj` / `.deployproj` / `.res` | Delphi-projectbestanden |
| `SlimsteMensTimerGroup.groupproj` | Project group (app + tests) |
| `AndroidManifest.template.xml`, `res/` | Android-manifest en network security config |
| `src/` | `MainFrm`, `ScoreManager`, `ServerClient`, `ScannerFrm` |
| `tests/` | DUnitX-tests voor `TScoreManager` |
| `SlimsteMensTimer.Artwork/` | Android-iconen en launch-artwork |
| `workflows/deploy-android.yml` | Voormalige GitHub Action voor upload naar Google Play |

Openen in Delphi kan nog: open `SlimsteMensTimerGroup.groupproj` vanuit deze map.
Let op: ZXing.Delphi moet dan op het library path staan.

De Google Play-app (internal test track) is niet meer gekoppeld aan de server: het endpoint
`/api/appqr` en het download-blok in de lobby zijn verwijderd.
