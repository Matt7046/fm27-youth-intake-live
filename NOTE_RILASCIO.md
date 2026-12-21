# Youth Intake Live 0.14.1 · Note per il rilascio

[BepInEx 6 · Unity IL2CPP · Windows x64 · 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Youth Intake Live 0.14.1 ZIP](https://github.com/Matt7046/fm27-youth-intake-live/releases/download/v0.14.1/Youth-Intake-Live-0.14.1-Windows-x64.zip) · [Fix92](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/Fix92)

[Guida completa](https://github.com/Matt7046/fm27-youth-intake-live/blob/main/GUIDA-LOCALE.md) · [English setup](https://github.com/Matt7046/fm27-youth-intake-live/blob/main/SETUP-EN.md)

## Navigazione nei profili delle società

Nelle carriere YIL attive, **Prima squadra** apre la rosa senior anche se arrivi dalla ricerca diretta di una U18, U20 o U23. Il menu **Rosa → Prima squadra → Registrazione** continua a usare la squadra che alleni. Con la Lazio U20 trovi il campionato Primavera.

## Prima di partire in vacanza

**Ogni vacanza può durare fino a cinque anni dalla partenza.** Seleziona **Rientro in data**. Dal 10 agosto 2026 puoi scegliere il 10 agosto 2031. Al rientro puoi programmare un’altra vacanza fino al 10 agosto 2036. Il plugin gestisce le operazioni di ogni stagione mantenendo la data finale.

### Perché FM mostra una data di rientro diversa?

**La data finale che hai scelto resta memorizzata.** Durante la vacanza FM può mostrare la data della prossima sosta automatica. Youth Intake Live gestisce due operazioni durante la stagione.

1. **Leva di marzo.** Il plugin prepara l’ingresso dei giovani nelle U18, controlla le assegnazioni e ripristina l’ordine delle squadre. Questa fase può richiedere più di una sosta.
2. Il **2 luglio** i fuori età degli Allievi ancora idonei alla Primavera passano in U20. I giocatori della U20 che superano il limite della Primavera passano in U23 a Inter, Milan, Atalanta e Juventus. Negli altri 33 club passano in prima squadra. La regola vale anche per la società che alleni.

**Lascia ripartire la vacanza da sola.** Non serve premere **Continua**, cambiare la data o avviare un’altra vacanza. Se hai scelto il 10 agosto come rientro, puoi vedere prima le date di marzo e poi il 2 luglio. Dopo l’ultima sosta la simulazione prosegue automaticamente fino al **10 agosto**.

Se anticipi manualmente il rientro prima di una sosta, scegli nuovamente **Rientro in data** per ripartire. Se cambi incarico o ricarichi la carriera, verifica il contesto prima di impostare la nuova vacanza.

## Limite temporaneo durante la leva di marzo

**L’U20 non può prelevare giocatori dall’U18 mentre le due squadre sono invertite.** Nelle cinque stagioni di prova il limite è durato indicativamente **dal 4 al 26 marzo**. A seconda di come avanzi nel gioco, può iniziare già il 1° marzo e prolungarsi fino ai primi di aprile. Il comando torna disponibile quando il plugin ripristina l’ordine U23 → U20 → U18.

Il limite riguarda Inter, Milan, Atalanta e Juventus quando il plugin gestisce la leva per la CPU. La società che alleni è esclusa da questo intervento, anche se alleni una sua squadra giovanile. I passaggi del 2 luglio restano attivi anche per la tua società.

### March youth intake limitation

**The U20 side cannot call up U18 players while the plugin temporarily swaps the two squads.** In all five test seasons this lasted **from around 4 to 26 March**. Depending on how you advance the game, it may start as early as 1 March and last into early April. Call-ups become available again when the plugin restores the U23 → U20 → U18 order.

This affects Inter, Milan, Atalanta and Juventus when the plugin handles their youth intake under AI control. If you manage one of these clubs or one of its youth sides, the plugin skips that club’s March swap. The 2 July promotions still apply to your club.

## Prima attivazione

Con le DLL installate, crea una nuova partita con l’FMF attivo, salva in locale e chiudi completamente FM27. Esegui `PreparaCarriera.bat`, seleziona l’originale e attendi «Copia verificata». Riapri il gioco, scegli **Carica partita** e apri il salvataggio con prefisso `YIL - `. Verifica nel log la riga `CAREER ready` con `schools=37`.

Per continuare la carriera carica direttamente la copia. Eseguire di nuovo il BAT sullo stesso originale può sostituire i progressi della copia. La versione precedente viene conservata nella cartella `YIL Backup`.

## Limite della prima versione con i salvataggi a rotazione

Puoi lasciare attivo l’autosalvataggio a tre file. FM gestisce la rotazione e il plugin continua a funzionare nella partita aperta.

**Quando ricarichi la carriera, scegli il file registrato dal BAT**, per esempio `YIL - Carriera Italia.fm`. Se apri direttamente una versione precedente `(v02)` o `(v03)`, oppure l’originale senza prefisso, restano disattivati sia la gestione della leva di marzo sia i passaggi del 2 luglio. Controlla la data del salvataggio prima di riprendere la partita.

Vedi la [guida completa](GUIDA-LOCALE.md) per compatibilità, installazione, gestione degli autosalvataggi e ripristino. La modalità da disoccupato è sperimentale.
