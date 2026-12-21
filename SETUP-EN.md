# Youth Intake Live 0.14.0 for FM27

Youth Intake Live is an optional companion to [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution). The [Steam Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) supplies the editor data. Install this plugin separately.

## Before you start

Use Windows x64, Football Manager 27 build `27.2.1+2536568`, BepInEx for Unity IL2CPP and the matching Italian Youth Revolution database. Start a local single-player career with one human manager. You can manage a team or start unemployed. Keep an independent backup. The unemployed mode updates the running game's squad lists while the simulation is paused and is experimental.

1. With FM closed, copy the plugin folder into the game's installation. Check that `BepInEx\plugins\YouthIntakeLive` contains `ColorsDev.FM27.YouthIntakeLive.dll`, `ZstdSharp.dll`, `PreparaCarriera.bat` and `PreparaCarriera.ps1`. Keep the two scripts together. The BAT prepares a save once the plugin is installed.
2. Launch FM from Steam. Start a new career with a single version of the Italian Youth Revolution FMF enabled. Load the Italian leagues down to the Allievi level.
3. Save locally in `Documents\Sports Interactive\Football Manager 27\games`. Choose a distinctive name such as `Italy Test.fm` and wait for the save to finish.
4. **Exit FM completely.** Wait for the Play button to return in Steam.
5. Double-click `PreparaCarriera.bat` and choose the original save. Wait for **Copia verificata** and check the new filename, for example `YIL - Italy Test.fm`. The original stays in place.
6. Restart FM from Steam. Use **Load Game** to open the registered file beginning with `YIL - `. Give the plugin about ten seconds to inspect the save.
7. In `BepInEx\LogOutput.log`, check the latest `CAREER ready` line for the correct game date and `schools=37`. If it says `CAREER inactive`, check the selected filename, active database and game version, then restart FM before trying again.

## Continuing your career

Keep saving to the registered filename. **Do not rerun the BAT to continue a career.** If the registered save has changed, preparing the same original again replaces that copy. The previous version is archived in the game's documents folder under `YIL Backup`.

Three-file autosave rotation can stay on. Loading a rotated copy such as `YIL - Italy Test (v02).fm` or `(v03)` directly leaves both features inactive. Check the date and load the registered file without a suffix. The original save also remains outside the plugin.

## Holidays and squad changes

Choose a specific return date up to five calendar years after departure. You can schedule another holiday when you return, for example from 10 August 2031 to 10 August 2036. FM may display the next automatic stop. The plugin remembers the final date. Allow it to resume after each stop without pressing Continue. Returning early cancels the planned trip. Choose a new return date when you want to leave again.

- **March intake.** At AI-managed Inter, Milan, Atalanta and Juventus, the plugin temporarily swaps the U18 and U20 positions so new academy players can join the U18s. U20 coaches cannot call up U18 players during this interval, usually 4–26 March. It can start as early as 1 March and extend into early April. Call-ups resume when the usual order returns. If you manage a club or one of its youth teams, that whole club is excluded from the March swap.
- **2 July promotions.** The plugin applies the competitions' age cutoffs at all 37 clubs, including yours. Players leaving the U18s who still qualify for the U20s move there. Players who age out of the U20s go to the U23s at the four clubs above and to the senior side at the other 33. U18 players already too old for the U20s can move directly to the U23s where available. FM can change squads again later. The plugin makes one annual pass.

## Stopping safely

Wait for `VERIFIED Restore` or `VERIFIED RestoreLate` in the log before using Save As during the intake period. Keep the corresponding `.season` file. To pause the plugin, place an empty `YouthIntakeLive.stop` in `BepInEx\config` and leave FM idle. Check that the normal order has been restored before closing. If restoration fails, exit without saving and return to a backup from before the swap. To disable one save, close FM and remove its exact name from `BepInEx\config\YouthIntakeLive.careers`. Remove the stop file before using other registered careers.
