# Youth Intake Live for Football Manager 27

[Italiano](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Note di rilascio](NOTE_RILASCIO.md)

**Youth Intake Live 0.14.1** is an optional Windows plugin for [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution). The editor file defines the competitions and the teams. The plugin handles two seasonal changes and fixes the **First Team** tab on club profiles.

## Version and Fix numbering

Youth Intake Live has its own Fix sequence, independent of Italian Youth Revolution: **0.1 = Fix1**, **0.2 = Fix2**, and so on. In a three-part version such as **0.14.1**, **0.14** identifies Fix14 and the final **.1** is patch 1 of that Fix.

## Numerazione versione e Fix

Youth Intake Live ha una numerazione Fix propria, indipendente da Italian Youth Revolution: **0.1 = Fix1**, **0.2 = Fix2**, e così via. In una versione a tre componenti, come **0.14.1**, **0.14** identifica Fix14 e l’ultimo **.1** indica la revisione 1 di quel Fix.

When you search for a youth club, **First Team** opens the parent club’s senior squad. **Registration** in your own squad menu still follows the team you manage.

| When | What changes | Clubs |
|---|---|---|
| March | New intake players join the U18s. | AI-managed Inter, Milan, Atalanta and Juventus. The club you manage is excluded. |
| 2 July | Players who outgrow the U18s move to the U20s if eligible. Players who outgrow the U20s move to the U23s where available or the first team at the other 33 clubs. | All 37 academies, including yours. |

The March change temporarily prevents the affected U20s from calling up U18 players, usually between 4 and 26 March. It can extend into early April. After the July move FM can reassign players. Squad changes with an unemployed manager are experimental. Keep an independent backup.

## Download for Windows x64

[BepInEx 6 · Unity IL2CPP · Windows x64 · 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Youth Intake Live 0.14.1 ZIP](https://github.com/Matt7046/fm27-youth-intake-live/releases/download/v0.14.1/Youth-Intake-Live-0.14.1-Windows-x64.zip) · [Fix92](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/Fix92)

[Step-by-step installation in English](SETUP-EN.md) · [Installazione passo per passo in italiano](GUIDA-LOCALE.md)

## Installation

1. Get the editor data from the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) or the [mod releases](https://github.com/Matt7046/fm27-italian-youth-revolution/releases). Install [BepInEx 6 IL2CPP x64](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) following the [FM27 setup guide](SETUP-EN.md), then install the separate plugin ZIP.
2. Start a career with the FMF enabled, save locally, then exit FM completely.
3. Run `PreparaCarriera.bat` once on your original save. Wait for **Copia verificata**.
4. Restart FM from Steam. Use **Load Game** to open the registered file starting with `YIL - `. Look for `CAREER ready` and `schools=37` in the BepInEx log.

**When continuing**, load the same registered filename. Loading the original or the rotated `(v02)` or `(v03)` copies leaves the plugin inactive. Running the BAT again on the original can replace your progressed copy.

For a holiday choose a specific return date up to five years from departure. FM can show the next intermediate stop. Allow the plugin to resume automatically. If you interrupt the trip, select a new return date when you leave again.

## Uso in italiano

Usa l’FMF di [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/) e installa il plugin separatamente. Crea la carriera, salva in locale e chiudi il gioco. Apri `PreparaCarriera.bat` sull’originale. Riapri FM27 e scegli da **Carica partita** la copia registrata con il prefisso `YIL - `. Per proseguire usa sempre lo stesso nome, senza suffisso di rotazione.

Ogni vacanza con **Rientro in data** può durare fino a cinque anni. Le soste intermedie servono a gestire la leva e i passaggi tra le rose. Il gioco può mostrare la prossima sosta al posto della data finale. Attendi la ripartenza automatica.

Durante la leva l’U20 delle quattro società gestite dal plugin per la CPU perde temporaneamente il comando per prelevare giocatori dall’U18. A luglio i passaggi riguardano anche la squadra che alleni. Le successive decisioni di FM possono cambiare di nuovo le rose. Consulta la [guida completa](GUIDA-LOCALE.md) prima di iniziare.

## Building the plugin

The supported test environment is FM27 `27.2.1+2536568` with BepInEx 6 IL2CPP x64 build 785. Use the .NET 8 SDK. The plugin targets .NET 6. Launch the matching game once with BepInEx installed to generate its local interop assemblies. Pass your BepInEx folder with `-p:Lib` if you use a custom Steam library.

```powershell
dotnet build YouthIntakeLive.csproj -c Release "-p:Lib=C:\Games\Football Manager 27\BepInEx"
dotnet run --project tests -c Release
.\tests\PreparaCarriera.Tests.ps1
```

The test project uses synthetic fixtures. It covers the season calendar, successive five-year holidays, age cutoffs, squad lists, recovery and career selection. The preparation tests use temporary files. Actual in-game results depend on the enabled database and the career.

ZstdSharp.Port 0.8.8 is distributed under the [MIT license](ZstdSharp-LICENSE.txt).
