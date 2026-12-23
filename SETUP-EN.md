# Youth Intake Live 0.16.1 for FM27

[Collaudo 2026–2036](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/COLLAUDO-095-2026-2036.md) · [Ten-season results](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/TEST-095-2026-2036.md)

**What's new in 0.16.1.** With Italian Youth Revolution V.0.95.0, the contract review reads the three U18 Serie A and B groups. When a U23 side reaches Serie B, its parent club still fields a single U18 side. The reader checks parent clubs and home and away fixtures. It accepts 36 to 40 U18 teams depending on the number of second teams. The four U18 Serie C groups are outside the contract review. Senior Serie C sides remain in scope.

If a squad changes during the review, YIL compares the same save with the live squads again, up to three comparisons in total. It sends requests only after two consecutive readings agree and only for players eligible in every check. If the squads keep changing, YIL waits for the next regular FM save.

Close FM and replace both the DLL and the reader if you use contract reviews. Start a new career for the new FMF. For a plugin-only update on an existing registered copy, keep the profile and receipts.

Youth Intake Live is an optional companion to [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution). The [Steam Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) supplies the editor data. Install this plugin separately.

## Before you start

Use Windows x64, Football Manager 27 build `27.2.1+2536568`, BepInEx for Unity IL2CPP and the matching Italian Youth Revolution database. Start a local single-player career with one human manager. You can manage a team or start unemployed. Keep an independent backup. The unemployed mode updates the running game's squad lists while the simulation is paused and is experimental.

## Requirements for 0.16.1

[BepInEx 6 · Unity IL2CPP · Windows x64 · 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [V.0.95.0](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/V.0.95.0)

BepInEx loads the plugin when FM starts. Choose **Unity.IL2CPP-win-x64** from [build 785](https://builds.bepinex.dev/projects/bepinex_be). Use the Youth Intake Live 0.16.1 Windows ZIP. The source archives do not include the compiled plugin. For V.0.95.0 use either the Workshop subscription or the FMF from GitHub in `Documents\Sports Interactive\Football Manager 27\editor data`. Enable one copy.

## Install BepInEx once

1. Exit FM. In Steam open **Library → Football Manager 27 → Manage → Browse local files**. Locate `fm.exe`. Keep a backup of any existing mods. If BepInEx already works, check the version in step 4 and skip to the plugin.
2. Show file extensions in Explorer. Extract the BepInEx ZIP to a temporary directory. For the tested FM27 setup rename the extracted `winhttp.dll` to `version.dll`. If either file already exists beside `fm.exe`, check your existing loader before proceeding. Never replace a Windows system file or load the same DLL twice.
3. Copy the full contents of the extracted folder beside `fm.exe`, including `BepInEx`, `dotnet`, `version.dll` and `doorstop_config.ini`. [Official IL2CPP installation guide](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html).
4. Launch from Steam and allow time for interop generation. At the main menu exit FM and open `BepInEx\LogOutput.log`. Check for `6.0.0-be.785` and `Chainloader startup complete`.

## Install Youth Intake Live

Extract `Youth-Intake-Live-0.16.1-Windows-x64.zip` and merge its `BepInEx` folder into the game installation. You can also copy the entire `YouthIntakeLive` folder to `BepInEx\plugins`. Check the paths below.

```text
Football Manager 27\
├── fm.exe
├── doorstop_config.ini
├── version.dll
├── dotnet\
└── BepInEx\
    ├── core\
    ├── config\
    ├── interop\
    └── plugins\
        └── YouthIntakeLive\
            ├── ColorsDev.FM27.YouthIntakeLive.dll
            ├── ZstdSharp.dll
            ├── YILReview.exe
            ├── PreparaCarriera.bat
            └── PreparaCarriera.ps1
```

On your next launch, look for `Loading [Youth Intake Live 0.16.1]` in the log. This confirms installation. Follow the next steps to enable a career.

## Activate a local career

1. With FM closed, copy the plugin folder into the game's installation. Check that `BepInEx\plugins\YouthIntakeLive` contains `ColorsDev.FM27.YouthIntakeLive.dll`, `ZstdSharp.dll`, `YILReview.exe`, `PreparaCarriera.bat` and `PreparaCarriera.ps1`. Keep the two scripts together. The BAT prepares a save once the plugin is installed.
2. Launch FM from Steam. Start a new career with a single version of the Italian Youth Revolution FMF enabled. Load the Italian leagues through the Under 18 Serie C level.
3. Save locally in `Documents\Sports Interactive\Football Manager 27\games`. Choose a distinctive name such as `Italy Test.fm` and wait for the save to finish.
4. **Exit FM completely.** Wait for the Play button to return in Steam.
5. Double-click `PreparaCarriera.bat` and choose the original save. Wait for **Copia verificata** and check the new filename, for example `YIL - Italy Test.fm`. The original stays in place.
6. If FM was still running when you created the copy, exit the game completely. Restart FM from Steam. Use **Load Game** to open the registered `YIL - ` save before opening any other career. Give the plugin about ten seconds to inspect the save.
7. In `BepInEx\LogOutput.log`, check the latest `CAREER ready` line for the correct game date and `schools=37`. If it says `CAREER inactive`, check the selected filename, active database and game version, then restart FM before trying again.

## Continuing your career

FM manages the three local save slots. Existing users should keep the BepInEx config folder. **Do not rerun the BAT to continue a career.** The BAT blocks replacement while older slots exist. Without those slots, rerunning it on the original can replace a progressed copy. The previous version is archived in the game's documents folder under `YIL Backup`.

Use **Load Game** to open `YIL - Italy Test.fm`, `YIL - Italy Test (v02).fm` or `YIL - Italy Test (v03).fm`. Check the date. The log shows `CAREER rotation slot=` with 1, 2 or 3. Wait for `CAREER ready` before advancing. The three slots share the registered name for March recovery. If a temporary order has no matching recovery record, the plugin stays inactive. The original remains outside the plugin.

## Club profiles and squad registration

After you search for a U18, U20 or U23 club, **First Team** on its profile opens the parent club’s senior squad. The **Registration** screen in your own squad menu follows the team you manage. For example, a Lazio U20 manager sees the Primavera competition there.

## Contract review from 1 June

**The plugin can release players at AI-managed clubs.** This feature runs on registered careers with `YILReview.exe` installed. To use the other features alone, leave that file out of the plugin folder while FM is closed. Keep an independent backup.

Starting on 1 June 2027, YIL checks the first usable local save in each annual window. **Save Game** and normal FM autosaves both count, using your own interval and rotation. No specific save date is required. The review never invokes Save Game, presses Continue or adds a holiday stop. The read can take several seconds. Wait for FM to respond. **Save As** disables contract actions until you reload a registered copy.

From 1 June 2027 through 31 May 2028, for example, the review covers **one season**, 2026/27. If the first usable save comes in November, a subsequent competitive appearance or a move to a new club protects the player. A renewal at the same club does not. The reader needs documented season data. Early June history can be incomplete. The first usable save from 30 June can then cover outstanding cases without repeating earlier requests.

The saved calendar determines which teams are in Serie A, B, C and D, Primavera 1 and 2, and U18 Serie A and B. This includes U23 sides playing in the senior divisions. The 2 July player moves still apply to the original 37 clubs.

**Inactivity.** The standard rule covers outfield players with a full season of zero competitive appearances across all teams. Substitute appearances, past loans and youth teams count. YIL considers club leagues, cups and continental competitions. It excludes friendlies and international matches.

**Serie A–D first teams.** Two additional checks apply to players over the Primavera age limit, calculated as for the 2 July moves. YIL uses the division at save time. Both current ability (CA) and potential ability (PA) must be **strictly below** their respective limits. These experimental thresholds were calibrated on a test career.

| Serie | Outfield CA / PA | Goalkeeper CA / PA |
|---|---:|---:|
| A | 100 / 120 | 90 / 115 |
| B | 85 / 105 | 75 / 100 |
| C | 65 / 90 | 60 / 85 |
| D | 50 / 70 | 45 / 65 |

- An outfield player can also be released if all appearances in the reviewed season were with the same club’s Primavera or U18. Any first-team, U23 or other club appearance protects them. The original inactivity rule works independently of CA and PA.
- A goalkeeper must have no competitive appearances anywhere. YIL checks that at least three other contracted first-team keepers who are not on loan remain, prioritising the highest CA. It skips this check when there are three or fewer.
- Players on loan, everyone at your managed club and cases with insufficient evidence are protected. To count a full season, YIL checks that the player was already with the club by 31 August of the season in question. New March intake players are therefore spared in their first few months.
- YIL submits a request after FM saves. Any changes occur in the running career and appear in the next FM save. Reloading an earlier copy does not replay the same requests.

The local reader includes Python and FM Save 0.21.0. Reader support for build 27.2.1+2536568 is partial. YIL checks the version, career, date, manager and squads before dispatch. It keeps pre-action copies and receipts in `BepInEx/config/YouthIntakeLive.June`. Allow space for a backup per review.

## Holidays and squad changes

Choose a specific return date within ten calendar years of departure, subject to the dates allowed by FM. You can schedule another holiday when you return, for example from 10 August 2031 to 10 August 2036. FM may display the next automatic stop. The plugin remembers the final date. Allow it to resume after each stop without pressing Continue. Returning early cancels the planned trip. Choose a new return date when you want to leave again.

- **March intake.** At AI-managed Inter, Milan, Atalanta and Juventus, the plugin temporarily swaps the U18 and U20 positions so new academy players can join the U18s. U20 coaches cannot call up U18 players during this interval, usually 4–26 March. It can start as early as 1 March and extend into early April. Call-ups resume when the usual order returns. If you manage a club or one of its youth teams, that whole club is excluded from the March swap.
- **2 July promotions.** The plugin applies the competitions' age cutoffs at all 37 clubs, including yours. Players leaving the U18s who still qualify for the U20s move there. Players who age out of the U20s go to the U23s at the four clubs above and to the senior side at the other 33. U18 players already too old for the U20s can move directly to the U23s where available. FM can change squads again later. The plugin makes one annual pass.

## Stopping safely

Wait for `VERIFIED Restore` or `VERIFIED RestoreLate` in the log before using Save As during the intake period. Keep the corresponding `.season` file. To pause the plugin, place an empty `YouthIntakeLive.stop` in `BepInEx\config` and leave FM idle. Check that the normal order has been restored before closing. If restoration fails, exit without saving and return to a backup from before the swap. To disable one save, close FM and remove its exact name from `BepInEx\config\YouthIntakeLive.careers`. Remove the stop file before using other registered careers.

## Troubleshooting

If Windows blocks a downloaded script, verify the release and inspect its contents. If available, use **Properties → Unblock → Apply** on that trusted ZIP, extract it again and run the BAT. Leave system execution policies in place. If FM cannot reach the menu, exit the game and move the YouthIntakeLive folder outside `plugins`. Check BepInEx on its own. Restore your previous loader from backup if needed. If a game update changes the build, verify compatibility before continuing.
