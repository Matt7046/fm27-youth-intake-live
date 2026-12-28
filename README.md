# Youth Intake Live 0.20 for Football Manager 27

[Windows x64 ZIP](https://github.com/Matt7046/fm27-youth-intake-live/releases/tag/v0.20) · [Colors Dev](https://colorsdev.tech/fm27-youth-intake-live/) · [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/)

Youth Intake Live is an optional Windows plugin that helps AI-managed clubs manage squad turnover. It assigns new intake players to the intended squad, moves players up when they age out and checks goalkeeper coverage.

Youth Intake Live è il plugin facoltativo per Windows che aiuta i club controllati dal gioco a gestire il ricambio delle rose. Assegna i ragazzi della nuova leva alla squadra prevista, accompagna chi supera i limiti d’età alla categoria successiva e controlla che ci siano portieri disponibili.

Over several seasons FM can accumulate players who stay under contract without playing. To make room for incoming youth players and keep squads manageable, YIL can ask FM to release unused players who meet its criteria. In Serie A–D it also checks players who have aged out against ability and potential thresholds for their division, as detailed in the guide. Your club and players on loan are protected. A goalkeeper can only be released if at least three senior goalkeepers remain.

Con il passare delle stagioni FM può accumulare giocatori sotto contratto che non scendono mai in campo. Per lasciare spazio alle nuove leve e contenere le rose, YIL può chiedere a FM di svincolare i giocatori inutilizzati che soddisfano i criteri previsti. In Serie A–D valuta anche i fuori età con abilità e potenziale sotto le soglie della categoria, secondo le regole dettagliate nella guida. Il club che alleni e i giocatori in prestito sono protetti. Per svincolare un portiere, devono restarne almeno tre in prima squadra.

In dedicated tests with Heffem Academy Manager 1.3.19, Youth Intake Live activated when managing Inter, Inter U23, Inter U20 and Inter U18. From the first-team role, all three players announced by Academy Manager joined the official intake and were still there after reloading. In the youth roles, Heffem points to the parent club’s academy, which is managed from the first-team role.

In prove dedicate con Heffem Academy Manager 1.3.19, Youth Intake Live si è attivato allenando Inter, Inter Under 23, Inter Under 20 e Inter Under 18. Dalla prima squadra, tutti e tre i prospetti annunciati da Academy Manager sono entrati nella leva ufficiale e sono rimasti dopo la ricarica. Negli incarichi giovanili, il pannello Heffem rimanda all’accademia della società madre, gestibile dalla prima squadra.

[Guida italiana](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Release notes](NOTE_RILASCIO.md) · [Report del collaudo e rose](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)

With normal Continue, the 30 July check can run at the next safe stop through 6 August and shows a summary in FM. · Con Continua, il controllo del 30 luglio può recuperare alla prima sosta utile fino al 6 agosto e mostra un riepilogo in FM.

Install the full **0.20** ZIP once to enable automatic updates. YIL downloads signed releases in the background and applies them when FM next starts. · Installa una volta lo ZIP completo della **0.20**. YIL scarica gli aggiornamenti firmati in background e li applica al prossimo avvio di FM.

## Build and verification

- Use FM27 for Steam on Windows x64, BepInEx 6 Unity IL2CPP build 785 and the generated FM interop files. The test game version is 27.2.1+2536568.
- Install Python dependencies from `tools/requirements-build.txt`. From the repository root, run `python -m PyInstaller --onefile --name YILReview --collect-data fmsave --copy-metadata fmsave --add-data Graduation.cs:. --exclude-module tkinter --exclude-module pandas --exclude-module polars tools/roster_review.py`.
- Build the C# project with the BepInEx folder passed as `-p:Lib=<path>` and the SHA-256 of `YILReview.exe` passed as `-p:ReviewSHA=<checksum>`. The project embeds the SHA-256 of `PreparaCarriera.ps1`.
- Build `Updates/Updater.csproj` with the same `Lib` and package `ColorsDev.FM27.YILUpdater.dll` under `BepInEx/patchers/`. Run `tools/Sign-Update.ps1 -Version <version> -Package <zip>` on the Windows account that holds the non-exportable signing key. Attach the ZIP, `YIL-Update.json`, and `YIL-Update.json.sig` together to the GitHub release. Update protocol 1 replaces the five managed files inside `BepInEx/plugins/YouthIntakeLive/`. A new preloader requires a manual installation.
- Run the C# tests with `dotnet run --project tests/Tests.csproj`. Set `PYTHONPATH` to `tools` before running `python -m unittest discover -s tests -p "test_*.py"`.

[Previous version 0.19](https://github.com/Matt7046/fm27-youth-intake-live/releases/tag/v0.19)
