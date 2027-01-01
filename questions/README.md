# Vragenbank — stijlgids

> Formaat per ronde, duplicatenregels en voorbeeldprompts voor AI-modellen (Engels): [`FORMAT.md`](FORMAT.md).

Regels voor alle vragen in `questions/seed/*.csv`. De server leest deze bestanden rechtstreeks; ze worden met de installatie meegeleverd.

## Algemeen
- **Eigen, originele vragen** in de stijl van het bordspel De Slimste Mens. Nooit vragen of antwoorden overnemen van de fysieke kaartjes of van andere quizzen.
- **Algemene kennis in de breedste zin**: geschiedenis, aardrijkskunde, natuur, wetenschap, techniek, taal, sport, muziek, film/tv, literatuur, kunst, religie/mythologie, eten en drinken, cultuur, Nederland en België, wereld.
- **Gelijke spreiding**: per ronde komt elk onderwerp ongeveer even vaak voor. Een vraag mag onder meerdere onderwerpen vallen (bijv. "Rembrandt" = kunst + Nederland) en telt dan mee voor elk van die onderwerpen. Leg per vraag de onderwerpen vast in een tag-overzicht (niet in de CSV — zie de importindeling). **Bij Puzzel** worden de onderwerpen per groep toegekend (3 groepen per puzzel) en telt de spreiding op groepsniveau.
- **Niet tijdgebonden**: geen vragen waarvan het antwoord kan veranderen (huidige ministers, recordhouders, "de nieuwste…", bevolkingsranglijsten met kleine verschillen). Grote historische gebeurtenissen zijn prima.
- **Uitzonderingen expliciet in de vraag**: als iets bewust niet meetelt, staat dat in de vraagtekst. Voorbeeld: "(Australië en Antarctica gelden als continent en tellen niet mee.)"
- **Feitencontrole**: elk feit dat niet evident is, wordt met een zoekopdracht gecontroleerd. Bij twijfel herformuleren of vervangen, niet gokken.
- **Moeilijkheid**: zoals de proefbatch — een mix van makkelijk en lastig, oplosbaar voor een goed geïnformeerde huiskamerspeler.
- **Taal**: Nederlands, correcte spelling (Groene Boekje). UTF-8.

## Onderwerpen (tags)

Vaste lijst van 16 onderwerpen, exact zo gespeld in de topic-overzichten (`<ronde>.topics.csv`, meerdere onderwerpen gescheiden door `;`):

| Onderwerp | Valt hieronder |
|---|---|
| geschiedenis | gebeurtenissen, personen, tijdperken, oorlogen, ontdekkingsreizen |
| aardrijkskunde | ligging, topografie, natuurkundige geografie (rivieren, bergen, eilanden, hoofdsteden, grenzen) |
| natuur | planten, dieren, ecosystemen, weer, klimaat, de aarde |
| wetenschap | natuurkunde, scheikunde, biologie (mens), wiskunde, sterrenkunde, geneeskunde |
| techniek | machines, voertuigen, computers, uitvindingen, bouwkunde, energie, internet |
| taal | woorden, spreekwoorden, herkomst, grammatica, vertalingen, talen, woordspel |
| sport | sporten, regels, toernooien, sporters (tijdloos) |
| muziek | componisten, bands, instrumenten, genres, notenleer |
| film/tv | films, series, regisseurs, acteurs, animatie, klassieke tv-programma's |
| literatuur | boeken, schrijvers, dichters, sprookjes, personages, toneel |
| kunst | schilder-, beeld- en bouwkunst, stromingen, musea, fotografie, design |
| religie/mythologie | godsdiensten, bijbel, mythen en goden, religieuze feestdagen |
| eten en drinken | gerechten, ingrediënten, dranken, keukens, kooktermen |
| cultuur | gebruiken en tradities, theater en dans, erfgoed, cultuur van volken en tijdperken (geen losse kunst-, muziek- of literatuurvraag) |
| Nederland en België | alles specifiek Nederlands of Belgisch: mensen, plaatsen, gebruiken, politiek, dialect |
| wereld | landen, volken, steden, gebruiken, vlaggen en feesten buiten Nederland en België |

Een vraag heeft 1 of 2 onderwerpen (zelden 3). Tag alleen wat echt kernonderwerp van de vraag is.

Topic-overzicht per ronde: `questionText,topics`; bij Puzzel `questionText,group,topics` (3 regels per puzzel, `group` = het verbindende trefwoord). De drie groepen van één puzzel hebben verschillende onderwerpen.

## Antwoordnotatie
- Gangbare alternatieven in hetzelfde antwoordveld, gescheiden door ` / `. Voorbeeld: `Muggen / Luizen`, `Boor / Borium`, `Nova Scotia / Nieuw-Schotland`.
- Korte antwoorden: trefwoorden, geen zinnen.
- Alle velden tussen dubbele aanhalingstekens.

## Per ronde

| Ronde | Bestand | Structuur | Stijl |
|---|---|---|---|
| 3-6-9 | `round369.csv` | `questionText,correctAnswer` | Korte vraag, één eenduidig antwoord. Af en toe een rekenvraag of een vraag naar een vertaling. |
| Open Deur | `opendeur.csv` | `questionText,answer1..answer4` | Open vraag ("Wat weet je over…?", "Welke vier…?") met precies 4 antwoorden. |
| Puzzel | `puzzel.csv` | `questionText,answer1,concept1-1..1-4,answer2,…,answer3,…` | `questionText` = `Puzzel N` (doorlopend genummerd, **nooit een hint**). 3 verbindende trefwoorden met elk 4 begrippen. Ruime associaties en woordspel mogen; begrippen die op het verkeerde spoor zetten (passen schijnbaar bij een andere groep) zijn gewenst, maar elk begrip hoort eenduidig bij één groep. |
| Ingelijst | `ingelijst.csv` | `questionText,answer1..answer10` | Lijstvraag met **precies 10** juiste antwoorden, **alfabetisch** gesorteerd. Alleen lijsten die vastliggen. De vraag somt nooit precies evenveel elementen op als er antwoorden zijn (dus geen "Welk X hoort bij a, b, …, j?"). |
| Finale | `finale.csv` | `questionText,answer1..answer5` | Meestal "Wat weet je over…?" of "In welke context ken je het woord '…'?", met 5 trefwoorden. |

## Collectief Geheugen (`collectiefgeheugen.csv`)

`questionText,answer1..answer5`: `questionText` is een verhaaltje van 4 tot 6 zinnen over een grote historische gebeurtenis, om voor te lezen, gevolgd door de slotvraag "Wat weet je van …?" die het onderwerp noemt; de antwoorden zijn 5 trefwoorden (het onderwerp zelf is dus geen trefwoord). Na de eerste Start blijft alleen de slotvraag op het scorebord. **Geen trefwoord (ook geen alternatief) komt letterlijk in het verhaal voor.** De gelijke spreiding over onderwerpen geldt niet voor deze ronde.

## Aantallen in de bank

| Ronde | Totaal |
|---|---|
| 3-6-9 | 217 |
| Open Deur | 78 |
| Puzzel | 55 (Puzzel 1 t/m 55) |
| Ingelijst | 55 |
| Finale | 108 |
| Collectief Geheugen | 60 |
