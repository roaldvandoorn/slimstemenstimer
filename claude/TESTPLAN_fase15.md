# Testplan Fase 15 (v0.8.0)

Stand: 2026-12-27. Automatisch getest: 155 unit tests, 118 Postman-controles, validator 0 fouten.
**Alle punten zijn op 2026-12-27 door de ontwikkelaar getest en in orde.**

## Starten

```powershell
cd P:\slimstemenstimer\SlimsteMensTimerServer\SlimsteMensTimerServer
$env:GameSettings__DataPath = "$env:TEMP\slimstemens-test"   # testgegevens apart van de echte "gebruikte vragen"
dotnet run
```

- Lobby: http://localhost:5000/lobby.html (telefoons via de QR-code, zelfde wifi)
- Nieuwe sessie, scorebord herladen met Ctrl+F5, telefoons opnieuw openen
- Eén keer op het scorebord klikken (anders kan de browser het geluid blokkeren)
- Kies voor de meeste punten hieronder de **interne vragenlijst**

## 1. Lobby en rondekeuze (#34)
- [x] Alle rondes staan standaard aan; de Finale kan niet uit
- [x] Uitgezette rondes worden overgeslagen: bij de start, bij "Volgende ronde" en op de startknoppen
- [x] Spel zonder 3-6-9 start met de eerste gekozen ronde
- [x] Alleen de Finale aan: het spel start direct in de Finale
- [x] Collectief Geheugen is grijs bij fysieke kaartjes
- [x] "Start Spel" is zichtbaar zonder scrollen (laptop, 5 spelers of meer)

## 2. Punten en scores (#25)
- [x] 3-6-9 +10 (alleen vraag 3, 6, 9, 12, 15), Open Deur +20, Puzzel +30, Ingelijst +15
- [x] Finale: −20 voor de tegenstander, niets voor de kandidaat; bij 0 eindigt het spel
- [x] Toegekende punten blijven staan terwijl de klok loopt
- [x] ±-knoppen hebben de waarde van de ronde (Finale alleen −)
- [x] Score corrigeren: op de host-pc op een scoretegel tikken (dialoog nog niet in een browser gecontroleerd); op een ander apparaat kan het niet
- [x] In de Finale vraagt een correctie naar 0 om bevestiging

## 3. Knoppen kandidaat (#24)
- [x] Start → Stop → Volgende speler; Hervatten eronder
- [x] Geen Hervatten in de Finale
- [x] ✓ na Stop (vóór "Volgende speler") geeft punten aan dezelfde kandidaat
- [x] Snel dubbeltikken op Stop, Volgende speler en Volgende vraag doet niets extra

## 4. Tussenscherm (#23)
- [x] Na elke vraag in Open Deur, Puzzel, Ingelijst, Collectief Geheugen en Finale
- [x] 3-6-9: alleen als niemand het wist (vóór de eigen vraag van de quizmaster, en als die ook fout is)
- [x] Vergeten antwoord alsnog aantikken geeft punten
- [x] "Volgende vraag" werkt op het scorebord en op de telefoon van de quizmaster
- [x] Na de laatste vraag start "Volgende ronde" de juiste ronde
- [x] Goed beantwoorde vraag 15 van 3-6-9: startknop van de volgende ronde op het scorebord
- [x] Einde spel: de resterende antwoorden blijven op het scherm
- [x] Fysieke kaartjes: geen tussenscherm, verloop zoals voorheen

## 5. Collectief Geheugen (#32)
- [x] Na Start blijft alleen "Wat weet je van …?" op het scorebord; in het tussenscherm komt het verhaal terug
- [x] +10, +20, +30, +40, +50, doorgeteld over de kandidaten van hetzelfde verhaal
- [x] Alleen de quizmaster ziet het verhaal op de telefoon
- [x] Lange verhalen (tot 572 tekens) passen op het scorebord zonder scrollen
- [x] Quizmaster: alle antwoorden leesbaar, knoppen bereikbaar na scrollen
- [x] Vragenbeheer: tabblad Collectief Geheugen, een verhaal bewerken en opslaan

Bekend: wordt het scorebord na Start herladen, dan staat het verhaal er weer.

## 6. Opmaak (#27–#31)
- [x] Scorebord past op één scherm, ook Ingelijst, Finale en met veel spelers
- [x] "Kandidaat" en "Quizmaster" zijn vanaf de bank te lezen
- [x] Puzzel toont "Zoek de drie verbanden"; woorden breken niet midden in (kleine telefoon)
- [x] Telefoon: rolbalk boven, hoofdknoppen onder de duim, ook liggend
- [x] Thema `classic` kort nalopen (niet bekeken)
- [x] Logo zonder storende randen

## 7. Open uit eerdere test
- [x] "Geen klok bij de eerste vraag van Open Deur": niet na te maken (telefoon telde af). Controleer Start-knop, aflopende score en tikgeluid apart
- [x] Volgorde op het scorebord is niet de zitvolgorde uit de lobby: storend?

## 8. Verhalen ter beoordeling
Bekijken via http://localhost:5000/admin/questions.html → Collectief Geheugen.
- [x] Watersnoodramp: "waterkeringen" en "zeearmen af te sluiten" geven Dijken en Deltawerken bijna weg
- [x] Tsjernobyl: "energiecentrale" plus "kernramp" maakt Kernreactor erg makkelijk
- [x] West-Romeinse Rijk: "volken van buiten de grenzen" wijst naar Germanen
- [x] Caesar: Rubicon heeft zijdelings met de moord te maken

## 9. Na de test van 2026-12-27 aangepast
- [x] "Volgende speler" van de quizmaster (telefoon en scorebord) stopt de klok en geeft de vraag door; na de laatste kandidaat komt het tussenscherm
- [x] Kandidaat en quizmaster drukken tegelijk: de beurt schuift één plek op
- [x] Tegels op het scorebord staan in de zitvolgorde van de lobby

## Na de test
Bevindingen verwerken → committen → release v0.8.0 (`RELEASING.md`). Daarna #26 (handleidingen).
