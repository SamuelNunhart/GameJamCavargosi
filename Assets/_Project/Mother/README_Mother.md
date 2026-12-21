# Mother: Cutscene 01 „Night“ (demo Kiko)

Všetko, čo patrí k matke, je v tomto priečinku. Mení sa iba scéna `Demo Kiko`. Iné scény ani zdieľané skripty sa nemenia.

## Spustenie

1. Otvor projekt v Unity 2022.3.47f1 a počkaj na import (skripty, zvuky, dialógy).
2. V menu zvoľ `Tools > The Visitor > Mother > Build night scene in Demo Kiko` a potvrď.
   Otvorí sa `Demo Kiko`, postaví sa objekt `MOTHER_NIGHT` a scéna sa uloží. Príkaz môžeš kedykoľvek zopakovať, starý `MOTHER_NIGHT` sa nahradí.
3. Stlač Play.

## Čo setup urobí v `Demo Kiko`

- Vypne Arthurove sekvencie rovnako ako `Demo Burzon` (FamilyMinigame, WindowSequence, PuzzleSystem, StartGhostDialogue a ďalšie).
- Na hráča pridá `StoryPlayerRig` (story = Mother) a `PlayerControlLocker` a na `PlayerLook` zapne `externalCursorOwner`.
- Postaví `MOTHER_NIGHT`: gauč so spiacim otcom (model `man.fbx`), rozbitý mobil, fľašu, zásuvku s obálkami RENT / FOOD / SCHOOL / SINK / LOAN, kvapkajúci drez, nástenné hodiny, mesačné svetlo, chodbu za dverami, Mariu (model `woman.fbx`), ducha (sprite z Arthurovej scény) a 7 kamier.

## Checkpointy (aby si nemusel hrať stále od začiatku)

V menu **Tools → The Visitor → Mother**:
- **Play from: Night (full)**: celý príbeh od začiatku.
- **Play from: Morning**: od prebudenia za stolom.
- **Play from: Shop**: rovno smena v obchode (stres 66, hotovosť € 12.40, nezaplatené SCHOOL a SINK).
- **Play from: Shopping**: nákup po smene (stres 58, hotovosť € 52.40, v obálke FOOD € 30).
- **Play from: Way home**: cesta domov (nakúpené dobre, aj čokoláda).
- **Play from: Dinner**: večera pri stole.

Položka uloží voľbu do scény a sama spustí Play. Voľba platí, kým nevyberieš inú (v Inspectore je to pole **Start From** na `MOTHER_NIGHT/Systems`, komponent Mother Night Director). Pred prezentáciou nezabudni dať **Play from: Night (full)**.

## Priebeh

1. Titulok „MARIA“ a tmavý byt. Ozýva sa tikanie, kvapkanie a chrápanie. Dvere sa pomaly otvoria a zvonku vojde Maria s kabelkou v ruke.
2. Hra z pohľadu Marie: prejdi potichu okolo spiaceho Roberta k zásuvke. CTRL = zakrádanie, E = interakcia. Pri hluku sa otec pohne a niečo zamrmle.
   Voliteľne sa dá pozrieť na mobil, fľašu a drez (krátke myšlienky).
3. Zásuvka: E schová bloček, E vráti mince. Tep srdca a hodiny sú „too loud“.
4. „Tomorrow it turns around.“ → „Third time this week. I counted.“ → svetlá zablikajú a pohľad sa otočí k duchovi.
5. Rozhovor pri stole (strih medzi Mariou a duchom) presne podľa scenára. Na konci si Maria položí hlavu na ruky.
6. **Ráno (Day 1):** budík na mobile → prvá notifikácia z automatov („LUCKY SPINS“) → Maria vstane → pri zásuvke rozdelí peniaze do obálok
   (W/S výber, A/D −/+ 5 €, Enter potvrdiť; na všetko nikdy nestačí, nezaplatené obálky zvýšia stres) → duch pri dverách → „E - Leave for work“.
   Vpravo hore je odteraz STRESS a hotovosť. Hodnoty sa ukladajú do `MotherDayState` pre ďalšiu kapitolu (obchod).
7. **Obchod (smena):** pohľad spoza pokladne, 6 zákazníkov. Napíš výdavok (čísla, bodka alebo čiarka, Backspace) a potvrď Enterom.
   - Čím vyšší stres, tým ťažšie príklady (viac položiek, centy, kusy, pri 80+ nečitateľný TOTAL a zákazník dorovná centy), kratší časovač a čísla na bloku „plávajú“.
   - **Q** otvorí mobil s automatmi LUCKY SPINS (3 free spiny, potom kredit, dobitie 10 € z hotovosti). Spin hneď zníži stres, každý ďalší menej (tolerancia) a o pár sekúnd sa stres vráti silnejší. Časovač zákazníka beží ďalej.
   - **Mobil sa ozve sám:** pred 2., 4. a 6. zákazníkom vyskočí mobil s automatmi a Q ho nezavrie, kým Mária neodtočí 3 / 2 / 2 spiny (keď už nemá free spiny ani kredit, dobíja 10 € z hotovosti). Počty sa menia v `forcedSpinsBeforeCustomer` na `MotherShopDirector`. Aj počas obsluhy zákazníka prvá notifikácia mobil sama otvorí (1 spin, pri strese nad 60 dva spiny), Q ho nezavrie a časovač zákazníka medzitým stojí (`forcedSpinsDuringSale`). Mobil otvorený dobrovoľne cez Q časovač nezastaví.
   - Pri strese 80+ je celková suma skrytá (`€ ##.##`), ale bloček ukazuje súčet za každú položku vpravo (jednotková cena je pri názve), takže sa dá zrátať. Prvýkrát sa dole ukáže vysvetlenie; vľavo hore je stále rada, ako znížiť stres.
   - Výsledok smeny (výplata, chyby, spiny, peniaze v aplikácii) sa ukáže bielym textom v dolnej časti obrazovky.
   - Automaty vyzerajú ako skutočné ovocné automaty: 3 valce s ovocím (7, čerešne, citrón, pomaranč, slivka, hrozno, melón, zvonček), rozmazanie pri točení, zastavenie s odrazom, červená výherná čiara a blikanie pri výhre. Obrázky sú v `Mother/Resources/MotherSlots` (generuje ich `slot_symbols.py`).
   - Zvuk obchodu (šum chladničiek) je vypnutý. Pri počítaní kasy je celková suma skrytá ako `€ ##.##`.
   - **Podržaný SPACE** = nádych: −10 stresu, zadarmo, ale chvíľu trvá a má cooldown.
   - Chyby: −3 € z výplaty, stres stúpa, šéf reaguje. Po 5 chybách ide Mária domov s polovičnou výplatou.
   - Na konci uzávierka (spočítať kasu), výplata, súhrn spinov a krátka scéna s duchom.
8. **Nákup (14:30):** ten istý obchod, Mária je zákazníčka a chodí po obchode sama (WASD, myš, E).
   - Vľavo je nákupný zoznam: chlieb, zelenina, mlieko, vajcia, mäso a niečo pre Arthura. Pri regáli s nápisom E → **1** lacné, **2** dobré, **3** nechať tak.
   - Platí najprv obálka FOOD, potom peniaze v peňaženke (to pridá stres). Na čo nemá, to sa vybrať nedá. Viac peňazí = lepšia večera.
   - Pri pokladni č. 2 (sedí tam kolegyňa) E = zaplatiť a ísť domov. Mobil (Q) a dýchanie (SPACE) fungujú aj tu.
9. **Cesta domov (17:40):** ulica s panelákmi a domčekmi, na konci náš dom. **Drž W** = ide, myš = pozerá sa.
   - Trikrát ju potiahne mobil, zakaždým silnejšie (a pri vyššom strese ešte silnejšie). Dolu sa plní „THE PHONE PULLS“, **ťukaním W** ho zatláčaš. Keď sa naplní, zastaví sa na chodníku a točí (spiny podľa stresu) a stráca minúty.
   - Vydržať stojí trochu stresu. Mobil sa dá otvoriť aj sám cez Q, aj to stojí čas.
10. **Večera:** ak meškala menej ako 30 minút, sedí pri stole (pohľad z jej stoličky): Robert, Arthur, jedlo podľa nákupu, prípadne čokoláda.
    Mobil sa rozsvieti aj pri stole (Q = pozrieť sa, alebo nechať tak). Potom voľba **1** povedať Robertovi o automatoch / **2** nepovedať nič.
    Ak meškala, vojde dverami, rodina už je po večeri a jej tanier je prikrytý.
    Na konci duch pri prázdnom stole a koncová karta „END OF DAY ONE“ so súhrnom: R = znova, Enter = MainMenu.

Obchod (`MOTHER_SHOP`) aj ulica (`MOTHER_STREET`) sú postavené v tej istej scéne vysoko nad domom, takže netreba novú scénu ani Build Settings.
Obchod aj ulica používajú textúry z domu (`Assets/Textures`: dlažba `floor_basement.png`, drevo `wood.png`) a tlmené teplé farby, aby vyzerali v rovnakom štýle ako byt.
Nastavenia smeny (počet zákazníkov, mzda, tolerancia, rebound, časovače) sú v komponente **Mother Shop Director** na `MOTHER_NIGHT/Systems`.

F7 (debug nástroj projektu) preskočí aktuálny rozhovor.

## Ľudia v obchode
- Zákazníci sú postavy z balíka CityPeople (`ThirdParty/DenysAlmaral/CityPeople/Prefabs`), nie rodina: žena v kabáte, staršia pani, policajtka, robotník, lekár, dievča. Poradie sa pri každej smene náhodne zamieša, nikto nepríde dvakrát.
- `woman.fbx` = Mária, `man.fbx` = Robert, `boy.fbx` = Arthur, preto ich v obchode nepoužívame.
- Šéf (Mr. Novak) je `casual_Male_G` s podložkou v ruke (`MotherShopBoss`): kontroluje pokladňu, chladničky a dopĺňa regál. Pri 2./3./4. chybe príde ku pokladni, na konci smeny príde povedať záverečné slová.
- Trasu šéfa upravíš posunutím objektov `Boss route - …` v `MOTHER_SHOP`.

## Úpravy

- Texty: `Dialogue/*.asset` (DialogueData). Do `voiceClip` sa dajú pridať nahrané hlasy, rovnako ako pri Arthurovi.
- Texty na obrazovke, časovanie a kamery: komponent `MotherNightDirector` na `MOTHER_NIGHT/Systems`.
- Kamery `Cam ...` a body `Ghost ... point` a `Maria seat` sa dajú po builde ručne posunúť v scéne. Pozor, ďalší Build ich znova prepočíta.
- Svetlo: `MotherNightLighting` (ambient), `Moonlight`, `Range hood light`.

## Súbory

- `Scripts/`: runtime (režisér, zásuvka, póza postáv, duch, zvuk, hluk, hodiny, drez).
- `Editor/MotherDemoSetup.cs`: tlačidlo v menu Tools.
- `Audio/`: vlastné zvuky (tep, hodiny, kvapka, mince, zásuvka, bloček, chrápanie, duch). Okrem nich sa používa aj `door-opening.mp3`, nočná ambienca a Dreamcore hudba z projektu.
- `Dialogue/`: rozhovory zo scenára.
