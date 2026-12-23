# Youth Intake Live for Football Manager 27

[Collaudo 2026–2036](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/COLLAUDO-095-2026-2036.md) · [Ten-season results](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/TEST-095-2026-2036.md)

**What's new in 0.16.1.** With Italian Youth Revolution V.0.95.0, the contract review reads the three U18 Serie A and B groups. When a U23 side reaches Serie B, its parent club still fields a single U18 side. The reader checks parent clubs and home and away fixtures. It accepts 36 to 40 U18 teams depending on the number of second teams. The four U18 Serie C groups are outside the contract review. Senior Serie C sides remain in scope.

If a squad changes during the review, YIL compares the same save with the live squads again, up to three comparisons in total. It sends requests only after two consecutive readings agree and only for players eligible in every check. If the squads keep changing, YIL waits for the next regular FM save.

Close FM and replace both the DLL and the reader if you use contract reviews. Start a new career for the new FMF. For a plugin-only update on an existing registered copy, keep the profile and receipts.

**Novità della 0.16.1.** Con Italian Youth Revolution V.0.95.0, il controllo dei contratti legge i tre gironi Under 18 Serie A e B. Se una Under 23 sale in B, il suo club continua ad avere una sola Under 18. Il lettore verifica le società madri e le gare di andata e ritorno. Accetta da 36 a 40 U18 in base alle seconde squadre presenti. I quattro gironi U18 di Serie C restano fuori dal controllo dei contratti. Le prime squadre di Serie C restano incluse.

Se durante il controllo cambia una rosa, YIL confronta di nuovo i dati dello stesso salvataggio con le rose in gioco. Effettua al massimo tre confronti. Invia richieste solo dopo due letture consecutive uguali e solo per i giocatori idonei in tutte le verifiche. Se le rose continuano a cambiare, attende il prossimo salvataggio ordinario di FM.

A gioco chiuso sostituisci insieme DLL e lettore se usi la funzione contratti. Per passare al nuovo FMF crea una nuova carriera. Per il solo aggiornamento del plugin su una copia già registrata conserva il profilo e le ricevute.

[Italiano](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Note di rilascio](NOTE_RILASCIO.md)

**Youth Intake Live 0.16.1** is an optional Windows plugin for [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution). The editor file defines the competitions and the teams. The plugin handles three seasonal changes and fixes the **First Team** tab on club profiles.


## Version and Fix numbering

Youth Intake Live has its own Fix sequence, independent of Italian Youth Revolution: **0.1 = Fix1**, **0.2 = Fix2**, and so on. In a three-part version such as **0.14.1**, **0.14** identifies Fix14 and the final **.1** is patch 1 of that Fix.

## Numerazione versione e Fix

Youth Intake Live ha una numerazione Fix propria, indipendente da Italian Youth Revolution: **0.1 = Fix1**, **0.2 = Fix2**, e così via. In una versione a tre componenti, come **0.14.1**, **0.14** identifica Fix14 e l’ultimo **.1** indica la revisione 1 di quel Fix.

When you search for a youth club, **First Team** opens the parent club’s senior squad. **Registration** in your own squad menu still follows the team you manage.

| When | What changes | Clubs |
|---|---|---|
| March | New intake players join the U18s. | AI-managed Inter, Milan, Atalanta and Juventus. The club you manage is excluded. |
| First usable save from 1 June | With `YILReview.exe`, review inactivity and apply additional division-specific CA/PA checks to overage first-team players and goalkeepers. | AI teams in Serie A–D, Primavera 1–2 and U18 Serie A and B. Keep at least three senior goalkeepers. Protect loanees and your entire club. |
| 2 July | Players who outgrow the U18s move to the U20s if eligible. Players who outgrow the U20s move to the U23s where available or the first team at the other 33 clubs. | All 37 academies, including yours. |

The March change temporarily prevents the affected U20s from calling up U18 players, usually between 4 and 26 March. It can extend into early April. After the July move FM can reassign players. Squad changes with an unemployed manager are experimental. Keep an independent backup.

**Normal manual saves and autosaves both work.** Contract checks add no holiday stop. Read the [contract rules and backup policy](SETUP-EN.md#contract-review-from-1-june) before enabling the reader.

## Download for Windows x64

[BepInEx 6 · Unity IL2CPP · Windows x64 · 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Youth Intake Live 0.16.1 ZIP](https://github.com/Matt7046/fm27-youth-intake-live/releases/download/v0.16.1/Youth-Intake-Live-0.16.1-Windows-x64.zip) · [V.0.95.0](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/V.0.95.0)

[Step-by-step installation in English](SETUP-EN.md) · [Installazione passo per passo in italiano](GUIDA-LOCALE.md)

## Installation

1. Get the editor data from the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) or the [mod releases](https://github.com/Matt7046/fm27-italian-youth-revolution/releases). Install [BepInEx 6 IL2CPP x64](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) following the [FM27 setup guide](SETUP-EN.md), then install the separate plugin ZIP.
2. Start a career with the FMF enabled and save it locally. **Exit Football Manager completely** and wait for Steam to show **Play** again.
3. Run `PreparaCarriera.bat` once on your original save. Wait for **Copia verificata**.
4. Restart FM from Steam. Use **Load Game** to open the registered `YIL - ` save first. Before going on holiday, check the BepInEx log for `CAREER ready` and `schools=37`.

**When continuing with 0.16.1**, use Load Game to open the registered file or its local `(v02)` or `(v03)` copy. FM manages the rotation. Check the in-game date and confirm `CAREER ready` in the log. The original remains outside the plugin. Run the BAT only once per career.

For a holiday choose a specific return date within ten years of departure, subject to the dates allowed by FM. FM can show the next intermediate stop. Allow the plugin to resume automatically. If you interrupt the trip, select a new return date when you leave again.

## Uso in italiano

Usa l’FMF di [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/) e installa il plugin separatamente. Crea la carriera e salva in locale. **Chiudi completamente Football Manager** con **Esci dal gioco** e attendi che Steam mostri **Gioca**. A gioco chiuso, apri `PreparaCarriera.bat` e seleziona l’originale.

Dopo «Copia verificata», riapri FM27 e scegli subito la copia `YIL - ` da **Carica partita**, senza aprire prima altre carriere. Prima di andare in vacanza, controlla che il log di BepInEx riporti `CAREER ready` e `schools=37`. Con la 0.16.1 puoi caricare anche le copie locali `(v02)` e `(v03)` della stessa carriera.

Ogni vacanza con **Rientro in data** può durare fino a dieci anni, nei limiti del calendario di FM. Le soste intermedie servono a gestire la leva e i passaggi tra le rose. Il gioco può mostrare la prossima sosta al posto della data finale. Attendi la ripartenza automatica.

Durante la leva l’U20 delle quattro società gestite dal plugin per la CPU perde temporaneamente il comando per prelevare giocatori dall’U18. A luglio i passaggi riguardano anche la squadra che alleni. Le successive decisioni di FM possono cambiare di nuovo le rose. Consulta la [guida completa](GUIDA-LOCALE.md) prima di iniziare.

**Dal 1° giugno vale il primo salvataggio utile**, anche automatico. `YILReview.exe` può svincolare i giocatori delle società CPU dopo una stagione intera senza presenze ufficiali in nessuna squadra. Il controllo riguarda Serie A, B, C e D, Primavera 1 e 2 e Under 18 Serie A e B. In prima squadra sono possibili anche svincoli di fuori età con sole presenze giovanili e portieri inattivi, con soglie CA e PA per categoria. Restano almeno tre portieri nelle rose interessate. Prestiti e tutto il club allenato da te sono protetti. Leggi le [regole e le istruzioni sulle copie di sicurezza](GUIDA-LOCALE.md#contratti-dal-1-giugno).

## Building the plugin

The supported test environment is FM27 `27.2.1+2536568` with BepInEx 6 IL2CPP x64 build 785. Use the .NET 8 SDK. The plugin targets .NET 6. Launch the matching game once with BepInEx installed to generate its local interop assemblies. Pass your BepInEx folder with `-p:Lib` if you use a custom Steam library.

```powershell
python -m pip install -r tools/requirements-build.txt
python -m PyInstaller --clean --noconfirm --onefile --name YILReview --add-data "Graduation.cs:." --collect-data fmsave --copy-metadata fmsave --exclude-module tkinter --exclude-module pandas --exclude-module polars tools/roster_review.py
$sha = (Get-FileHash .\dist\YILReview.exe).Hash
dotnet build YouthIntakeLive.csproj -c Release "-p:ReviewSHA=$sha" "-p:Lib=C:\Games\Football Manager 27\BepInEx"
python -B tests/test_june.py
python -B tests/test_squads.py
dotnet run --project tests -c Release
.\tests\PreparaCarriera.Tests.ps1
```

Use a clean Python 3.12 x64 build environment for the reader. Ship the exact EXE alongside the DLL. If it is absent or its SHA-256 differs, the June check stays off. End users do not need Python.

The test project uses synthetic fixtures. It covers the season calendar, two five-year holidays and a single ten-year itinerary, age cutoffs, squad lists, recovery and career selection. The preparation tests use temporary files. Actual in-game results depend on the enabled database and the career.

ZstdSharp.Port 0.8.8 is distributed under the [MIT license](ZstdSharp-LICENSE.txt).
