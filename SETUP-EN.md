# Youth Intake Live 0.21

## Automatic updates

For a first installation, extract the complete 0.21 ZIP with FM closed. Merge its `BepInEx` folder into the game folder, including the updater DLL under `BepInEx/patchers/`. If automatic updates are already enabled in 0.20, the YIL tab will signal when 0.21 is ready.

YIL checks public GitHub releases in the background shortly after startup and then every 30 minutes. The YIL tab signals when an update is ready. FM installs the signed package the next time it starts. Saves and career settings stay intact.

To turn checks and installation off, close FM and set `Enabled = false` under `[Updates]` in `BepInEx/config/tech.colorsdev.fm27.youth-intake-live.cfg`.

To restore a prior version, close FM and turn off automatic updates. Move `BepInEx/plugins/YouthIntakeLive/` outside `plugins`, then copy the desired version folder from `BepInEx/YouthIntakeLiveUpdates/previous/` into `BepInEx/plugins/` as `YouthIntakeLive`.

Optional Windows x64 plugin for Football Manager 27, compatible with Italian Youth Revolution 1.1 and the 1.00.0 calendar. Use one manager in a single-player career. Verify compatibility after an FM game update before using the plugin again.

## Installation

1. Exit Football Manager. Install BepInEx 6 for Unity IL2CPP, Windows x64. The test used build 785. Start FM once to finish setting up BepInEx, then exit.
2. Extract this ZIP’s `BepInEx` folder into your game installation. Check that `BepInEx/plugins/YouthIntakeLive` contains both DLLs, `YILReview.exe`, `PreparaCarriera.bat` and `PreparaCarriera.ps1`.
3. For a new career, enable one Italian Youth Revolution 1.1 FMF. To match the test setup, make Italy playable down to the national Under 18 Serie C league. Save locally.
4. On the first save, choose **Sì, attiva** (Yes, enable). FM creates and opens a copy prefixed `YIL - `. Keep the original as a backup. The load message shows how many clubs and affiliates were verified.
5. To prepare a copy manually from a compatible local save, exit FM, run `PreparaCarriera.bat`, select the original and then open the `YIL - ` copy directly. Keep the original base filename when using rotating saves.

[BepInEx 6, build 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/) · [Youth Intake Live](https://colorsdev.tech/fm27-youth-intake-live/)

## What it does with Italian Youth Revolution

- Contract reviews use the first eligible save from 1 June, including a regular FM autosave. Release requests apply to AI clubs. Your club, loan players and at least three senior goalkeepers are protected. With Italian Youth Revolution 1.1, official Primavera 3 and 4 appearances count in the review.
- When a holiday crosses 30 July, YIL resumes it after the check and keeps the original return date. This works with a fixed return date or a duration in days.
- To activate a compatible local save or backup, accept the prompt in FM. Click the **YIL** tab at the lower right to reveal or hide its status. Click the status to enable or disable YIL for that career. **Save As** keeps that setting when YIL verifies that the new local file belongs to the same career.
- On 30 July YIL handles age-group moves at 37 verified clubs, including a club whose first team you manage. Over-age U18 players move up to U20 if eligible. Over-age U20 players move to U23, or to the first team if the club has no U23 side. Moving a player from U23 to the first team is a manual decision. You also control intake assignments when you manage the first team. YIL places the intake into the U18s at the four AI clubs with U23s and checks goalkeeper coverage. A holiday across that date includes a technical return and resumes when the checks finish.
- If **Continue** processes past 30 July, YIL catches up at the next safe stop through 6 August. Age-group promotions use the verified live squads, including on a YIL copy created from a July backup. Intake assignments and goalkeeper checks also require a verified pre-intake reference for that career. Outside a holiday, **Gestione nuove leve** shows the result. If it lists promotions requested from FM, select **OK** and use **Continue** to let the game process them.
- The goalkeeper check aims for up to two age-eligible keepers. When the intake can be verified, it can convert up to two newly signed youth players, selecting the lowest potential and using current ability to break ties. Existing squad members are preserved. The test also checks keeper availability across the whole club.
- After a reload, YIL waits for FM to return to idle before verifying the clubs. It then uses the pre-intake reference to pick up pending actions that still match the save. When you reload the exact save that triggered the contract requests, it revalidates the requests that are still applicable.
- Quarterly autosaves are supported. If a new-season save is unavailable, the plugin can use the latest verified save from the same calendar year for clubs it knows. An unverified newly promoted club is skipped while the rest continue.
- If you manage the U18s, U20s or U23s and FM signs an intake player directly to the first team, YIL asks FM to assign the player to the U18s. The move appears after FM processes the request when you use **Continue**. For other clubs, YIL waits for a verified youth assignment before moving the player.

[Test results and squad sizes](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)
