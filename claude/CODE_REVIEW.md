# Code review (2026-12-27, v0.9.0)

Onafhankelijke reviewer, alleen rapport; er is geen code gewijzigd. Gecontroleerd door lezen, scenario's niet uitgevoerd. Zelf nagelopen: 1, 2, 3 en 5 (code klopt). Paden relatief aan `SlimsteMensTimerServer/SlimsteMensTimerServer/`.

| # | Ernst | Bevinding | Voorstel | Werk / risico |
|---|---|---|---|---|
| 1 | hoog | Scorebord en lobby melden zich na herverbinden niet opnieuw aan (`scoreboard.js:594`, `lobby.js:307`); telefoon meldt zich wel aan (`player.js:833`) maar haalt de stand niet op; na ± 40 s geen nieuwe poging | Bij herverbinden en `visibilitychange` aanmelden en sessie ophalen; blijven proberen | klein–middel / laag |
| 2 | hoog | Overgeslagen regels in een eigen vragenbestand verdwijnen bij de volgende bewerking (`QuestionSource.cs:276-283`, `RowsOf`/`WriteUserFile`); o.a. na opslaan in Excel met `;` | Niet herschrijven of eerst `.bak`; melden in beheerscherm | klein / laag |
| 3 | hoog | Dubbele tik op ✓/✗ telt twee keer (`player.js:557-601`); 3-6-9-✗ stuurt geen `forTurn()` en de server controleert die daar niet | Zelfde tikslot als de kandidaatknop, `forTurn()` en controle ook in 3-6-9 | klein / laag |
| 4 | middel | Speler kan na sluiten tabblad niet terug (naam bezet); nieuwe naam na start staat niet in `PlayerOrder` maar telt mee | Stale naam laten terugclaimen; keuze: namen na start weigeren | middel / middel |
| 5 | middel | CORS staat elke origin toe (`Program.cs:47-54`): een website in de browser van de host kan host-only acties aanroepen | CORS weg, `Origin` controleren | klein / laag |
| 6 | middel | Ongebruikte hubmethoden `BroadcastRoundChanged`, `TileMarked`, `QuestionAdvanced`, `TurnAdvanced` (`GameHub.cs:88-115`); `PUT score` niet begrensd op 0–1000 | Verwijderen, begrenzen | klein / zeer laag |
| 7 | middel | Niet alle mutaties onder de sessielock; aanmelden niet atomair; `StartRound` accepteert elke ronde nogmaals | Eén lock; verkeerde ronde weigeren | klein–middel / laag |
| 8 | middel | Speleinde op vier plekken, verschillend; verlopen sessies blijven in het geheugen (`HeartbeatMonitor.cs:72-80`) | Eén `EndGameAsync` | klein / laag |
| 9 | middel | Geen tests voor `HeartbeatMonitor`, `GameHub`, controllers via HTTP, aanmelden, JavaScript | `WebApplicationFactory`-tests (NuGet-pakket, eerst vragen) | middel / geen |
| 10 | laag | Kennis over rondes (label, tegels, punten) op ± 10 plekken | Eén rondedefinitie op de server | middel / middel |
| 11 | laag | Schermen bijwerken via `RoundChanged` én losse deel-events | Altijd `RoundChanged` (let op timerlogica telefoon) | middel / middel |
| 12 | laag | `CsvQuestionSource` (820 regels) doet te veel; dubbele parse-/schrijfcode; `IsAvailable` zonder lock | Splitsen | middel / middel |
| 13 | laag | Fouten alleen in de console (start spel, vragenbeheer) | Melding op het scherm | klein / laag |
| 14 | laag | Dubbele clientcode in `player.js` en `scoreboard.js` | Gedeelde `common.js`, samen met 1 | klein–middel / laag |
| 15 | laag | Dode code en verouderd commentaar (`nextquestion`, doorgeefmethoden, Delphi-verwijzingen) | Opruimen (Postman nalopen) | klein / zeer laag |

Goed: spellogica los van HTTP en goed getest, scores als delta's, markeren idempotent, open antwoorden niet in de publieke payload, invoer veilig getoond, atomair schrijven, commentaar legt het waarom uit.

Niet bekeken: CSS, HTML van lobby/index/admin, grootste deel van de testbestanden, CI en installer (kort), macOS/Linux-scripts, Postman, niets uitgevoerd in een browser.

GitHub-issues (Fase 16): 1 = #10, 2 = #9, 3 = #8, 5 = #7, 6 = #6.

## Advies

Vóór v1.0.0: 1, 2, 3, 6 en 5 (klein, laag risico, merkbaar op een spelavond of bij je eigen vragen). Daarna: 7, 8, 13 en 4. De rest (10–12, 14, 15) alleen als je daar toch aan werkt.
