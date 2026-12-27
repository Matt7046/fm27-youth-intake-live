# Youth Intake Live 0.18.1

Plugin facoltativo per Football Manager 27 su Windows x64, collaudato con il database Italian Youth Revolution 1.00.0. Il gioco usa un solo allenatore in modalità singolo. Ogni aggiornamento di Football Manager va verificato prima di usare di nuovo il plugin.

## Installazione

1. Chiudi Football Manager. Installa BepInEx 6 per Unity IL2CPP, Windows x64. La build usata per il collaudo è la 785. Avvia il gioco una volta per completare la configurazione di BepInEx, poi chiudilo.
2. Estrai la cartella `BepInEx` di questo ZIP nella cartella di installazione del gioco. Controlla che `BepInEx/plugins/YouthIntakeLive` contenga le due DLL, `YILReview.exe`, `PreparaCarriera.bat` e `PreparaCarriera.ps1`.
3. Attiva il solo FMF Italian Youth Revolution 1.00.0 e crea una nuova carriera. Per replicare il collaudo, rendi giocabile l’Italia fino al Campionato Nazionale Under 18 Serie C. Salva in locale.
4. Al primo salvataggio, scegli **Sì, attiva**. FM crea e apre una copia con il prefisso `YIL - `. Conserva l’originale come backup. Il messaggio di caricamento indica quante società e affiliate sono state verificate.
5. Per preparare manualmente una copia da un salvataggio locale compatibile, chiudi del tutto FM, esegui `PreparaCarriera.bat`, scegli il file originale e riapri direttamente la copia `YIL - `. Per la rotazione usa sempre il nome base della carriera.

[BepInEx 6, build 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [Italian Youth Revolution](https://colorsdev.tech/fm27-italian-youth-revolution/) · [Youth Intake Live](https://colorsdev.tech/fm27-youth-intake-live/)

## Che cosa fa su Italian Youth Revolution 1.00.0

- La revisione dei contratti parte dal primo salvataggio utile dal 1° giugno, compreso l’autosalvataggio scelto in FM. Le richieste di svincolo riguardano le società CPU. Sono protetti il club che alleni, i prestiti e almeno tre portieri della prima squadra.
- Quando carichi una partita locale compatibile senza registrazione YIL, anche da un backup, puoi attivarla da FM. Il gioco apre una copia nuova con prefisso YIL. Da quel momento puoi usare Salva partita sulla copia, lasciando disponibile il backup di partenza.
- La linguetta **YIL** in basso a destra apre e richiude lo stato. Clicca sullo stato per attivare o disattivare YIL per la carriera. **Salva con nome** conserva lo stato quando YIL verifica che il nuovo file locale appartiene alla stessa carriera, anche senza il prefisso.
- Il 30 luglio YIL gestisce i passaggi fuori età, le leve dei quattro club con Under 23 gestiti dalla CPU e il controllo portieri. Se alleni la prima squadra, gestisci tu la leva e i passaggi del tuo club. Se alleni l’Under 18, l’Under 20 o l’Under 23, YIL assegna all’Under 18 i nuovi tesserati in età e usa i limiti di età per i passaggi successivi. La tutela sugli svincoli vale per tutta la società in ogni incarico. Se i quattro gironi Under 18 Serie C sono assenti nel salvataggio, il ciclo usa le società dei calendari Under 18 A/B verificati. Una vacanza che attraversa la data include un rientro tecnico seguito dalla ripartenza.
- Se **Continua** attraversa il 30 luglio ancora in elaborazione, YIL recupera alla prima pausa utile fino al 6 agosto, se dispone del riferimento pre-leva verificato per quella carriera. Fuori vacanza, **Gestione nuove leve** mostra le promozioni, i giovani spostati in Under 18 e i portieri ottenuti dalla leva. Premi **OK** per tornare alla partita.
- Il controllo portieri cerca fino a due portieri in età. Dove serve e la leva è verificata, converte fino a due nuovi tesserati scelti dal potenziale più basso, con l’abilità attuale come criterio in caso di parità. I giocatori già in rosa sono preservati. La verifica del collaudo considera anche i portieri disponibili nel resto del club.
- Dopo una ricarica, YIL aspetta la prima pausa utile per verificare le società. Poi recupera le operazioni mancanti compatibili con il riferimento pre-leva e con il salvataggio. Se ricarichi la copia esatta che ha generato le richieste di svincolo, rivalida quelle ancora applicabili.
- Gli autosalvataggi trimestrali vanno bene. Se manca un salvataggio della nuova stagione, YIL può usare l’ultima copia verificata dello stesso anno per le società già note. Una neopromossa che il plugin non può verificare viene saltata mentre le altre proseguono.
- Se alleni l’Under 18, l’Under 20 o l’Under 23 e FM firma un ragazzo della leva direttamente in prima squadra, YIL chiede a FM di spostarlo in Under 18. Il cambio diventa visibile quando FM elabora la richiesta con **Continua**. Negli altri club, YIL attende un’assegnazione giovanile verificabile prima di spostarlo.

[Report e rose del collaudo](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)
