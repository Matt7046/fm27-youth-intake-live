# Youth Intake Live 0.18.0 for Football Manager 27

[Windows x64 ZIP](https://github.com/Matt7046/fm27-youth-intake-live/releases/tag/v0.18.0) · [Colors Dev](https://colorsdev.tech/fm27-youth-intake-live/) · [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/)

Youth Intake Live is an optional plugin for Italian Youth Revolution 1.00.0. It can activate a separate copy at the first local save and displays the result of the affiliate check when opening each YIL save. On 30 July it handles age-group moves, intake routing and goalkeeper coverage. The contract review starts from the first eligible normal save or autosave on or after 1 June.

Youth Intake Live è un plugin facoltativo per Italian Youth Revolution 1.00.0. Può attivare una copia separata al primo salvataggio locale e mostra l’esito della verifica delle affiliate quando apri una copia YIL. Il 30 luglio unisce passaggi di categoria, destinazione della nuova leva e controllo portieri. La revisione dei contratti parte dal primo salvataggio utile dal 1° giugno, anche tramite autosalvataggio di FM.

[Guida italiana](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Release notes](NOTE_RILASCIO.md) · [Report del collaudo e rose](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)

With normal Continue, the 30 July check can run at the next safe stop through 6 August and shows a summary in FM. · Con Continua, il controllo del 30 luglio può recuperare alla prima sosta utile fino al 6 agosto e mostra un riepilogo in FM.

## Build and verification

- Use FM27 for Steam on Windows x64, BepInEx 6 Unity IL2CPP build 785 and the generated FM interop files. The test game version is 27.2.1+2536568.
- Install Python dependencies from `tools/requirements-build.txt`. From the repository root, run `python -m PyInstaller --onefile --name YILReview --collect-data fmsave --copy-metadata fmsave --add-data Graduation.cs:. --exclude-module tkinter --exclude-module pandas --exclude-module polars tools/roster_review.py`.
- Build the C# project with the BepInEx folder passed as `-p:Lib=<path>` and the SHA-256 of `YILReview.exe` passed as `-p:ReviewSHA=<checksum>`. The project embeds the SHA-256 of `PreparaCarriera.ps1`.
- Run the C# tests with `dotnet run --project tests/Tests.csproj`. Set `PYTHONPATH` to `tools` before running `python -m unittest discover -s tests -p "test_*.py"`.

[Previous version 0.17.1](https://github.com/Matt7046/fm27-youth-intake-live/releases/tag/v0.17.1)
