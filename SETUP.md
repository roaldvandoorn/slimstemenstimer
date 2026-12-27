# Installatiegids — De Slimste Mens Timer

Deze gids legt stap voor stap uit hoe je De Slimste Mens Timer instelt voor een spelletjesavond. Je hebt geen technische kennis nodig, en spelers hoeven niets te installeren.

---

## Wat heb je nodig?

| Wat | Wie |
|-----|-----|
| Eén Windows-pc (laptop of desktop) als **server** | De gastheer/gastvrouw |
| Eén telefoon met camera en browser per speler (Android of iPhone) | Elke speler |
| Allemaal verbonden met **hetzelfde wifi-netwerk** | — |

Tip: zet het scorebord op een groot scherm of tv, zodat iedereen de scores ziet.

---

## Stap 1 — Server installeren (eenmalig, op de pc van de gastheer)

1. Ga naar de [GitHub Releases-pagina](../../releases/latest) van dit project.
2. Download het bestand **`SlimsteMensTimerServer-vX.X.X-Setup.exe`**.
3. Dubbelklik op het installatiebestand en klik op **Volgende** / **Installeren**.
4. De server wordt automatisch gestart als Windows-service en start voortaan ook automatisch mee op bij het opstarten van de pc.

> **Klaar!** Je hoeft de server nooit meer handmatig te starten.
> Via het Startmenu onder *Slimste Mens Timer Server* vind je snelkoppelingen om de lobby te openen en de server te starten of stoppen.

---

## Stap 2 — Spel starten

### Op de pc (gastheer)

1. Open een browser en ga naar:
   **`http://localhost:5000`**
   (of gebruik de snelkoppeling *Open Lobby* in het Startmenu)
2. Klik op **Nieuwe Sessie**.
3. Er verschijnt een QR-code en een sessiecode (bijv. `HJKM3P`).

### Op elke telefoon (spelers)

1. Scan de QR-code op het scherm van de gastheer met de camera van je telefoon.
2. Open de link die verschijnt.
3. Vul je naam in en tik op **Meedoen**.

### Vragen: fysieke kaartjes of interne vragenlijst

In de lobby kies je onder **Vragen** hoe je speelt (vóór je op Start drukt; de keuze geldt voor het hele spel):

- **Fysieke kaartjes** — zoals je gewend bent: de quizmaster leest de vragen van de kaartjes.
- **Interne vragenlijst** — de server stelt zelf de vragen. De quizmaster ziet de antwoorden op zijn telefoon; het scorebord toont de vraag en onthult elk antwoord zodra het goed is gemarkeerd.

De server onthoudt welke vragen al zijn gesteld, ook als je hem herstart, zodat je niet steeds dezelfde vragen krijgt. Raakt een ronde bijna door de nieuwe vragen heen, dan staat er een melding onder de keuze (bijvoorbeeld *Open Deur: nog 3 nieuwe vragen — daarna herhalingen*). Wil je opnieuw beginnen, klik dan op de pc van de gastheer op **Gebruikte vragen wissen**. Dat kan alleen vanaf de server-pc zelf.

#### Eigen vragen toevoegen of vragen uitzetten

Klik in de lobby onderaan op **Vragenbeheer**, of open op de server-pc `http://localhost:5000/admin/questions.html` (op de Mac: poort 5001). Deze pagina werkt alleen op de server-pc zelf, zodat de antwoorden nooit bij de spelers terechtkomen.

- Kies bovenin de ronde. Je ziet alle vragen met hun antwoorden; met het vinkje zet je een vraag uit of weer aan (een uitgezette vraag wordt niet meer gesteld). Ingebouwde vragen kun je uitzetten, niet verwijderen.
- **Onderwerpen:** een vraag kan onderwerpen hebben (bijvoorbeeld *kunst* of *sport*). Het spel kiest binnen een ronde bij voorkeur een vraag met een onderwerp dat nog niet aan bod kwam; vragen zonder onderwerp tellen neutraal mee. Onder de lijst zie je per onderwerp hoeveel vragen er zijn. Bij een import kunnen de onderwerpen in een extra kolom `topics` staan (Puzzel: `topics1,topics2,topics3`) of in een tweede bestand (`…topics.csv`): kies dan bij het importeren beide bestanden.
- **Importeren:** kies een CSV-bestand (en eventueel het bijbehorende onderwerpenbestand) of plak de inhoud, klik op **Controleren** (er wordt dan niets opgeslagen) en daarna op **Importeren**. Rijen met fouten, zoals een dubbele vraag, worden overgeslagen en in het rapport getoond; de rest wordt toegevoegd.
- **Eén vraag toevoegen of bewerken:** klik op **Nieuwe vraag** of op **Bewerk** bij een vraag. Je krijgt een formulier met de velden van die ronde (bij Ingelijst een knop *Sorteer alfabetisch*), en kunt er optioneel onderwerpen bij kiezen. De controle loopt live mee; opslaan kan pas als alles klopt. Bewerk je een ingebouwde vraag, dan wordt er een gewijzigde kopie gemaakt en het origineel uitgezet. Eigen vragen kun je verwijderen.
- **Gebruikt wissen:** met de knoppen boven de lijst zet je de *gebruikt*-markering van één ronde of van alle rondes terug, zonder eerst een lobby te starten.
- **Exporteren:** met *Exporteer CSV* haal je alle vragen van een ronde op.
- Je eigen vragen staan in de map `questions` in de datamap (`C:\ProgramData\SlimsteMensTimer` op Windows, `~/Library/Application Support/SlimsteMensTimer` op de Mac (in Finder: Ga → Ga naar map…, ⇧⌘G)) en blijven bij een update bewaard.

Hoe een vragenbestand eruit moet zien, inclusief voorbeeldprompts om met Claude of een andere AI nieuwe vragen te laten maken, staat (in het Engels) in `questions/FORMAT.md`. Laat AI-vragen altijd op feiten controleren.

### Spel starten

1. Zodra alle spelers zijn aangemeld (minimaal 3), kan de gastheer de volgorde van de spelers aanpassen door de namen te slepen. De onderste speler in de lijst krijgt het label *Quizmaster*.
2. Klik op **Start Spel**.
3. Het scorebord verschijnt automatisch in de browser en de eerste ronde (3-6-9) begint.

---

## Server op een Mac (in plaats van Windows)

Het kan ook met een Mac (macOS 12 Monterey of nieuwer). Er is geen installer; je start de server met een dubbelklik.

1. Download op de [GitHub Releases-pagina](../../releases/latest) het zip-bestand voor jouw Mac:
   - **`…-osx-arm64.zip`** voor een Mac met Apple-chip (M1 of nieuwer),
   - **`…-osx-x64.zip`** voor een oudere Mac met Intel-processor.
   (Apple-menu → *Over deze Mac* laat zien welke je hebt.)
2. Pak het zip-bestand uit en open de map **SlimsteMensTimerServer**.
3. **Rechtsklik** op `start.command` en kies **Open**. De eerste keer vraagt macOS om bevestiging omdat de app geen Apple-handtekening heeft: kies nogmaals **Open**.
4. Er opent een Terminal-venster en daarna de lobby in je browser op **`http://localhost:5001/lobby.html`**. Gebruik op de Mac dus poort **5001** (niet 5000).
5. Vraagt macOS of de server inkomende verbindingen mag accepteren? Kies **Sta toe**, anders kunnen de telefoons niet verbinden.
6. De server draait zolang het Terminal-venster openstaat. Sluit het venster om te stoppen.

Verder werkt alles hetzelfde als hierboven beschreven.

---

## Server op Linux (voor gevorderden)

Download bij de release **`…-linux-x64.tar.gz`** (gewone pc/laptop) of **`…-linux-arm64.tar.gz`** (bijvoorbeeld een Raspberry Pi met 64-bit besturingssysteem). Pak uit met `tar -xzf <bestand>` en start met `./SlimsteMensTimerServer/start.sh`. De lobby staat op **`http://localhost:5000/lobby.html`** (poort 5000). Laat poort 5000 toe in de firewall zodat de telefoons kunnen verbinden. Je eigen vragen en de gebruikt-markeringen staan in `~/.local/share/SlimsteMensTimer`. Deze versie is in CI getest maar nog niet op echte Linux-hardware.

---

## Tijdens het spel

Op elk scherm opent de knop **?** de handleiding van dat scherm; alles bij elkaar staat in [docs/HANDLEIDING.md](docs/HANDLEIDING.md).

Op je telefoon zie je je eigen score en de scores van de anderen. Welke knoppen actief zijn, hangt af van je rol in de ronde:

| Knop | Wat doet het? | Wanneer? |
|------|---------------|----------|
| **Start → Stop** | Je klok laten lopen en stilzetten | Als je kandidaat bent |
| **Volgende speler** | Je beurt is voorbij | Na Stop |
| **Hervatten** | De klok weer laten lopen | Na Stop (niet in de Finale) |
| **✓ Goed / ✗ Fout** | Antwoord van de kandidaat goed- of afkeuren | Als je quizmaster bent |
| **Antwoordtegels / fototegels** | Goede antwoorden aanvinken | Als je quizmaster bent |
| **Volgende speler** | De vraag doorgeven, ook als de klok nog loopt | Quizmaster in Open Deur, Puzzel, Ingelijst en Collectief Geheugen |
| **Volgende vraag / Volgende ronde** | Verder na het bekijken van de antwoorden (in 3-6-9 alleen als niemand het wist) | Quizmaster (of op het scorebord), bij ingebouwde vragen |
| **+ / −** | Score handmatig corrigeren | Altijd |

**Punten gaan automatisch** zodra de quizmaster een antwoord goed markeert: 3-6-9 +10 (vraag 3, 6, 9, 12 en 15), Open Deur +20, Puzzel +30, Ingelijst +15, Finale 20 eraf bij de tegenstander. Tel die dus niet zelf bij. Klopt een score niet, dan klikt de gastheer op de **hostcomputer** op de scoretegel op het scorebord en vult de juiste score in.

Je rol (**KANDIDAAT** of **QUIZMASTER**) staat bovenaan je scherm. De gastheer start elke volgende ronde vanaf het scorebord.

---

## Spel beëindigen

Klik op **Beëindig spel** op het scorebord. Er verschijnt een **Nieuw Spel**-knop om opnieuw te beginnen.

---

## Problemen?

### Een telefoon kan de server niet bereiken
- Zorg dat de pc en alle telefoons verbonden zijn met **hetzelfde wifi-netwerk** (dus niet op mobiele data, en niet op een gastnetwerk).
- Controleer of de **server actief is**: open `http://localhost:5000/status.html` in de browser op de pc.
- Als de pc een **VPN** gebruikt, schakel die dan uit vóór je de server start — een VPN kan het lokale netwerkadres verbergen.

### De server reageert niet
- Open het Startmenu → *Slimste Mens Timer Server* → **Start Server** (vereist administratorrechten).

### Een speler valt eruit tijdens het spel
- Na het verversen van de pagina of het ontgrendelen van de telefoon kom je meestal vanzelf terug in het spel, met je score.
- Lukt dat niet (bijvoorbeeld omdat het tabblad is gesloten)? Scan dan de QR-code opnieuw en meld je opnieuw aan.

---

## Server stoppen (optioneel)

De server draait als Windows-service en verbruikt nauwelijks bronnen. Je hoeft hem niet te stoppen.
Wil je hem toch stoppen? Ga naar Startmenu → *Slimste Mens Timer Server* → **Stop Server**.
