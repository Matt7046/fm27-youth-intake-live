# Youth Intake Live 0.21.1

## Aggiornamenti automatici

Per la prima installazione, estrai lo ZIP completo della 0.21.1 a gioco chiuso. Unisci la cartella `BepInEx` dello ZIP a quella del gioco. Lo ZIP contiene il componente di avvio in `BepInEx/patchers/`. Se hai già attivato gli aggiornamenti automatici, la linguetta YIL segnala quando la 0.21.1 è pronta.

YIL verifica le nuove release pubbliche GitHub in background, dopo l’avvio e poi ogni 30 minuti. Quando l’aggiornamento è pronto, la linguetta YIL lo segnala. Il pacchetto firmato viene applicato al prossimo avvio di Football Manager. Salvataggi e impostazioni della carriera restano intatti.

Per disattivare il controllo e l’installazione, chiudi FM e imposta `Enabled = false` nella sezione `[Updates]` di `BepInEx/config/tech.colorsdev.fm27.youth-intake-live.cfg`.

Per tornare alla versione precedente, con FM chiuso disattiva gli aggiornamenti, sposta `BepInEx/plugins/YouthIntakeLive/` fuori dalla cartella `plugins` e copia la cartella della versione desiderata da `BepInEx/YouthIntakeLiveUpdates/previous/` in `BepInEx/plugins/`, chiamandola `YouthIntakeLive`.

Plugin facoltativo per Football Manager 27 su Windows x64, compatibile con Italian Youth Revolution 1.11.0, 1.1 e con il calendario della 1.00.0. Il gioco usa un solo allenatore in modalità singolo. Ogni aggiornamento di Football Manager va verificato prima di usare di nuovo il plugin.

## Installazione

1. Chiudi Football Manager. Installa BepInEx 6 per Unity IL2CPP, Windows x64. La build usata per il collaudo è la 785. Avvia il gioco una volta per completare la configurazione di BepInEx, poi chiudilo.
2. Estrai la cartella `BepInEx` di questo ZIP nella cartella di installazione del gioco. Controlla che `BepInEx/plugins/YouthIntakeLive` contenga le due DLL, `YILReview.exe`, `PreparaCarriera.bat` e `PreparaCarriera.ps1`.
3. Per una nuova carriera, attiva il solo FMF Italian Youth Revolution 1.1. Per replicare il collaudo, rendi giocabile l’Italia fino al Campionato Nazionale Under 18 Serie C. Salva in locale.
4. Al primo salvataggio, scegli **Sì, attiva**. FM crea e apre una copia con il prefisso `YIL - `. Conserva l’originale come backup. Il messaggio di caricamento indica quante società e affiliate sono state verificate.
5. Per preparare manualmente una copia da un salvataggio locale compatibile, chiudi del tutto FM, esegui `PreparaCarriera.bat`, scegli il file originale e riapri direttamente la copia `YIL - `. Per la rotazione usa sempre il nome base della carriera.

[BepInEx 6, build 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/) · [Youth Intake Live](https://colorsdev.tech/fm27-youth-intake-live/)

## Che cosa fa su Italian Youth Revolution

- La revisione dei contratti parte dal primo salvataggio utile dal 1° giugno, compreso l’autosalvataggio scelto in FM. Le richieste di svincolo riguardano le società CPU. Sono protetti il club che alleni, i prestiti e almeno tre portieri della prima squadra. Con Italian Youth Revolution 1.1 contano anche le presenze ufficiali in Primavera 3 e 4.
- Se la vacanza attraversa il 30 luglio, dopo il controllo YIL riparte verso la scadenza originaria. Funziona sia con una data fissa, sia con una durata in giorni.
- Quando carichi una partita locale compatibile senza registrazione YIL, anche da un backup, puoi attivarla da FM. Il gioco apre una copia nuova con prefisso YIL. Da quel momento puoi usare Salva partita sulla copia, lasciando disponibile il backup di partenza.
- La linguetta **YIL** in basso a destra apre e richiude lo stato. Clicca sullo stato per attivare o disattivare YIL per la carriera. **Salva con nome** conserva lo stato quando YIL verifica che il nuovo file locale appartiene alla stessa carriera, anche senza il prefisso.
- Il 30 luglio YIL gestisce i passaggi fuori età anche se alleni la prima squadra. I fuori età dell’Under 18 passano all’Under 20 se sono ancora in età per la Primavera. I fuori età dell’Under 20 passano all’Under 23, oppure in prima squadra se il club è privo dell’Under 23. Il passaggio dall’Under 23 alla prima squadra è manuale. Se alleni la prima squadra, decidi tu dove assegnare la nuova leva. Se alleni l’Under 18, l’Under 20 o l’Under 23, YIL assegna all’Under 18 i nuovi tesserati in età. La tutela sugli svincoli vale per tutta la società in ogni incarico. Se i quattro gironi Under 18 Serie C sono assenti nel salvataggio, il ciclo usa le società dei calendari Under 18 A/B verificati. Una vacanza che attraversa la data include un rientro tecnico seguito dalla ripartenza.
- Se **Continua** attraversa il 30 luglio ancora in elaborazione, YIL recupera alla prima pausa utile fino al 6 agosto. Le promozioni dei fuori età usano le rose verificate in partita, anche su una copia YIL creata da un backup di luglio. Le assegnazioni della nuova leva e il controllo portieri richiedono anche il riferimento pre-leva della stessa carriera. Fuori vacanza, **Gestione nuove leve** mostra il risultato. Se il riepilogo indica promozioni richieste a FM, premi **OK** e usa **Continua** per farle elaborare al gioco.
- Il controllo portieri cerca fino a due portieri in età. Dove serve e la leva è verificata, converte fino a due nuovi tesserati scelti dal potenziale più basso, con l’abilità attuale come criterio in caso di parità. I giocatori già in rosa sono preservati. La verifica del collaudo considera anche i portieri disponibili nel resto del club.
- Dopo una ricarica, YIL aspetta la prima pausa utile per verificare le società. Poi recupera le operazioni mancanti compatibili con il riferimento pre-leva e con il salvataggio. Se ricarichi la copia esatta che ha generato le richieste di svincolo, rivalida quelle ancora applicabili.
- Gli autosalvataggi trimestrali vanno bene. Se manca un salvataggio della nuova stagione, YIL può usare l’ultima copia verificata dello stesso anno per le società già note. Una neopromossa che il plugin non può verificare viene saltata mentre le altre proseguono.
- Se alleni l’Under 18, l’Under 20 o l’Under 23 e FM firma un ragazzo della leva direttamente in prima squadra, YIL chiede a FM di spostarlo in Under 18. Il cambio diventa visibile quando FM elabora la richiesta con **Continua**. Negli altri club, YIL attende un’assegnazione giovanile verificabile prima di spostarlo.

[Report e rose del collaudo](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)
