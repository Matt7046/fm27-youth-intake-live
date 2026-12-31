# Youth Intake Live 0.21.1

## Italiano

- Riconosce le carriere create con Italian Youth Revolution 1.11.0 e usa il relativo calendario per le verifiche di YIL.

## English

- Recognises careers created with Italian Youth Revolution 1.11.0 and uses their calendar for YIL checks.

---

# Youth Intake Live 0.21

## Italiano

- Supporta Italian Youth Revolution 1.1. Le presenze ufficiali di Primavera 3 e 4 contano per il controllo delle rose e degli svincoli CPU. YIL legge il calendario della carriera, anche per chi usa ancora la 1.00.0.
- Il controllo del 30 luglio funziona anche scegliendo la durata in giorni. Dopo le operazioni, la vacanza riparte in automatico verso la data di ritorno originaria.

## English

- Supports Italian Youth Revolution 1.1. Competitive appearances in Primavera 3 and 4 count towards AI squad and contract reviews. YIL reads the career’s own calendar, including on 1.00.0 saves.
- The 30 July check also works when a holiday is set by number of days. After the check, FM resumes the holiday automatically and keeps the original return date.

---

# Youth Intake Live 0.20

## Italiano

- Installa manualmente lo ZIP completo della 0.20 una volta sola. Da questa versione, YIL controlla in background le release GitHub. La linguetta mostra la versione installata e segnala quando un aggiornamento è pronto.
- Il pacchetto firmato aggiorna il plugin e i suoi strumenti al prossimo avvio di FM. La copia precedente rimane disponibile per il ripristino.
- Puoi disattivare gli aggiornamenti nel file di configurazione. Il controllo non richiede un account e non usa i salvataggi.

## English

- Install the full 0.20 ZIP once. YIL now checks GitHub releases in the background. The YIL tab shows the installed version and signals when an update is ready.
- The signed update installs the plugin and its tools the next time FM starts. The previous installation remains available for rollback.
- Automatic updates can be turned off in the configuration file. Update checks use neither an account nor save data.

---

# Youth Intake Live 0.19

## Italiano

- Quando alleni la prima squadra, YIL promuove i giocatori fuori età dall’Under 18 all’Under 20 e dall’Under 20 all’Under 23. Se il club non ha un’Under 23, i fuori età dell’Under 20 passano in prima squadra. Le promozioni dall’Under 23 alla prima squadra restano a tua discrezione.
- Una carriera YIL attivata da un backup di luglio può eseguire le promozioni anche se manca il riferimento pre-leva. Quel riferimento serve ancora per assegnare i nuovi tesserati e verificare i portieri.
- Se durante il controllo le liste del tuo club non hanno spazio per completare le promozioni, YIL invia gli spostamenti a FM. Con **Continua**, FM elabora quelle richieste e YIL verifica l’arrivo dei giocatori.

## English

- As first-team manager, YIL moves over-age players from U18 to U20 and from U20 to U23. For clubs without a U23 side, over-age U20 players move to the first team. U23-to-first-team promotions stay under your control.
- A YIL career activated from a July backup can process age-group promotions without a pre-intake reference. The reference is still required for new intake assignments and goalkeeper checks.
- If your club’s squad lists lack space during the check, YIL submits those moves to FM. FM processes the requests on **Continue**, and YIL verifies the players reached the intended squad.

---

# Youth Intake Live 0.18.1

## Italiano

- YIL riprende la verifica dopo la ricarica appena Football Manager termina l’elaborazione.
- La linguetta YIL in basso a destra permette di vedere lo stato e di attivare o disattivare il plugin per la carriera. Un nuovo salvataggio locale verificato conserva lo stato con **Salva con nome**.
- Corretto il passaggio della leva all’Under 18 con il calendario ridotto. Negli incarichi giovanili, YIL chiede a FM di assegnare all’Under 18 anche i nuovi tesserati del proprio club finiti in prima squadra.

## English

- YIL resumes verification after loading as soon as Football Manager finishes processing.
- The YIL tab at the lower right shows the career’s status and lets you enable or disable it. A verified local **Save As** keeps that setting.
- Fixed intake assignments to the U18s when only part of the youth calendar is available. If you coach a youth side, YIL asks FM to assign your club’s new first-team intake players to the U18s.

---

# Youth Intake Live 0.18.0

## Italiano

Youth Intake Live è un plugin facoltativo per Italian Youth Revolution 1.00.0 su Windows x64. Al primo salvataggio locale propone l’attivazione, conserva l’originale e apre una copia registrata. Dopo il caricamento mostra il risultato del controllo delle 37 società e 78 affiliate.

Il ciclo di fine luglio gestisce le promozioni per età, le assegnazioni della nuova leva e il controllo del ruolo dei portieri. Ha una sola data tecnica per le vacanze con una data di rientro specifica. Se Football Manager interrompe la vacanza per l’elaborazione prevista, YIL riprende mantenendo la destinazione selezionata. Con Continua il gioco mostra il riepilogo quando torna disponibile. La gestione delle rose avviene sui club CPU e rispetta il club allenato dall’utente.

Le revisioni dei contratti usano i salvataggi locali ordinari dal 1° giugno, compresi gli autosalvataggi. Se ricarichi esattamente il salvataggio che ha generato le richieste, YIL ricontrolla quelle ancora valide prima di reinviarle. La modifica copre anche il caso in cui il gioco toglie l’incarico all’allenatore durante una vacanza e l’autosalvataggio successivo arriva dopo la leva. Le variazioni nelle rose estranee alla richiesta di svincolo non ritardano i contratti già verificati. Per i portieri resta la verifica dei tre portieri da conservare.

Con il passare delle stagioni FM può accumulare giocatori sotto contratto che non scendono mai in campo. Per lasciare spazio alle nuove leve e contenere le rose, YIL può chiedere a FM di svincolare i giocatori inutilizzati che soddisfano i criteri previsti. In Serie A–D valuta anche i fuori età con abilità e potenziale sotto le soglie della categoria, secondo le regole dettagliate nella guida. Il club che alleni e i giocatori in prestito sono protetti. Per svincolare un portiere, devono restarne almeno tre in prima squadra.

In prove dedicate con Heffem Academy Manager 1.3.19, Youth Intake Live si è attivato allenando Inter, Inter Under 23, Inter Under 20 e Inter Under 18. Dalla prima squadra, tutti e tre i prospetti annunciati da Academy Manager sono entrati nella leva ufficiale e sono rimasti dopo la ricarica. Negli incarichi giovanili, il pannello Heffem rimanda all’accademia della società madre, gestibile dalla prima squadra.

## English

Youth Intake Live is an optional Windows x64 plugin for Italian Youth Revolution 1.00.0. On the first local save, it offers to activate the plugin, preserves the original and opens a registered copy. On load it shows the result of verifying 37 clubs and 78 youth or reserve affiliates.

The late-July cycle handles age-group moves, intake assignments and goalkeeper coverage. Dated holidays have one scheduled checkpoint, after which YIL resumes the holiday to the selected destination. With Continue, the intake summary appears when the game returns control. Squad management runs for AI clubs and protects the club managed by the player.

Contract reviews use regular local saves from 1 June onward, including autosaves. When you reload the exact save that triggered the requests, YIL revalidates eligible requests before sending them again. This version also handles losing a job on holiday when the first confirming autosave comes after the intake checkpoint. Unrelated squad changes do not delay verified release requests. Goalkeeper releases still require three keepers to remain.

Over several seasons FM can accumulate players who stay under contract without playing. To make room for incoming youth players and keep squads manageable, YIL can ask FM to release unused players who meet its criteria. In Serie A–D it also checks players who have aged out against ability and potential thresholds for their division, as detailed in the guide. Your club and players on loan are protected. A goalkeeper can only be released if at least three senior goalkeepers remain.

In dedicated tests with Heffem Academy Manager 1.3.19, Youth Intake Live activated when managing Inter, Inter U23, Inter U20 and Inter U18. From the first-team role, all three players announced by Academy Manager joined the official intake and were still there after reloading. In the youth roles, Heffem points to the parent club’s academy, which is managed from the first-team role.

[Guida italiana](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Report del collaudo / Test report](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)

---

# Youth Intake Live 0.17.1

Se **Continua** attraversa il 30 luglio durante l’elaborazione, YIL recupera alla prima sosta utile fino al 6 agosto, con il riferimento pre-leva verificato nella stessa sessione. Fuori vacanza, **Gestione nuove leve** mostra il riepilogo delle operazioni concluse. Per aggiornare una copia YIL già registrata, chiudi FM e sostituisci i file del plugin.

If **Continue** processes past 30 July, YIL catches up at the next safe stop through 6 August with a verified pre-intake reference from the same session. Outside a holiday, **Gestione nuove leve** summarises the completed changes. To update an existing registered career, close FM and replace the plugin files.

Plugin opzionale Windows x64 per Italian Youth Revolution 0.96.0. Al primo salvataggio locale può creare e aprire la copia YIL. A ogni caricamento della copia mostra l’esito della verifica delle affiliate. Il 30 luglio riunisce i passaggi di categoria, l’assegnazione della nuova leva e il controllo portieri. La revisione dei contratti continua a usare i normali salvataggi di FM dal 1° giugno.

Optional Windows x64 plugin for Italian Youth Revolution 0.96.0. On the first local save it can create and open a YIL copy. Each load shows the affiliate check. On 30 July it combines age-group moves, intake routing and goalkeeper checks. Contract reviews continue to use normal FM saves from 1 June.

[Guida italiana](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md) · [Report del collaudo / Test report](https://colorsdev.tech/fm27-italian-youth-revolution/#collaudo)

---

## Versioni precedenti / Previous releases

# Youth Intake Live 0.16.1

[Collaudo 2026–2036](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/COLLAUDO-095-2026-2036.md) · [Ten-season results](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/TEST-095-2026-2036.md)

**Novità della 0.16.1.** Con Italian Youth Revolution V.0.95.0, il controllo dei contratti legge i tre gironi Under 18 Serie A e B. Se una Under 23 sale in B, il suo club continua ad avere una sola Under 18. Il lettore verifica le società madri e le gare di andata e ritorno. Accetta da 36 a 40 U18 in base alle seconde squadre presenti. I quattro gironi U18 di Serie C restano fuori dal controllo dei contratti. Le prime squadre di Serie C restano incluse.

Se durante il controllo cambia una rosa, YIL confronta di nuovo i dati dello stesso salvataggio con le rose in gioco. Effettua al massimo tre confronti. Invia richieste solo dopo due letture consecutive uguali e solo per i giocatori idonei in tutte le verifiche. Se le rose continuano a cambiare, attende il prossimo salvataggio ordinario di FM.

A gioco chiuso sostituisci insieme DLL e lettore se usi la funzione contratti. Per passare al nuovo FMF crea una nuova carriera. Per il solo aggiornamento del plugin su una copia già registrata conserva il profilo e le ricevute.

**What's new in 0.16.1.** With Italian Youth Revolution V.0.95.0, the contract review reads the three U18 Serie A and B groups. When a U23 side reaches Serie B, its parent club still fields a single U18 side. The reader checks parent clubs and home and away fixtures. It accepts 36 to 40 U18 teams depending on the number of second teams. The four U18 Serie C groups are outside the contract review. Senior Serie C sides remain in scope.

If a squad changes during the review, YIL compares the same save with the live squads again, up to three comparisons in total. It sends requests only after two consecutive readings agree and only for players eligible in every check. If the squads keep changing, YIL waits for the next regular FM save.

Close FM and replace both the DLL and the reader if you use contract reviews. Start a new career for the new FMF. For a plugin-only update on an existing registered copy, keep the profile and receipts.

[BepInEx 6 · Unity IL2CPP · Windows x64 · 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip) · [V.0.95.0](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/V.0.95.0)

[Guida completa](GUIDA-LOCALE.md) · [English setup](SETUP-EN.md)

## Contratti dal 1° giugno

**Il plugin può svincolare giocatori delle società gestite dalla CPU.** La funzione è attiva nelle carriere registrate quando installi anche `YILReview.exe`. Se vuoi usare solo le altre funzioni, lascia questo file fuori dalla cartella del plugin a gioco chiuso. Conserva un salvataggio indipendente.

Dal 1° giugno 2027 YIL usa il primo salvataggio locale utile di ciascuna stagione. Valgono **Salva partita** e gli autosalvataggi di FM con la frequenza e la rotazione che hai scelto. Non occorre salvare in un giorno preciso. YIL non ordina un salvataggio, non preme Continua e non aggiunge una sosta alla vacanza per le rescissioni. La lettura può richiedere alcune decine di secondi. Attendi che il gioco risponda. **Salva con nome** disattiva gli interventi sui contratti fino al caricamento di una copia registrata.

Per esempio, dal 1° giugno 2027 al 31 maggio 2028 YIL controlla **una stagione**, la 2026/27. Se il primo salvataggio utile arriva a novembre, una presenza ufficiale successiva o un cambio di società nel frattempo escludono il giocatore. Un rinnovo nella stessa società non lo esclude. Serve una stagione documentata. Se la cronologia di inizio giugno è ancora incompleta, il primo salvataggio utile dal 30 giugno permette di verificare i casi rimasti senza ripetere le richieste già inviate.

YIL legge i partecipanti ai campionati dal calendario della partita salvata. Sono comprese Serie A, B, C e D, Primavera 1 e 2 e Under 18 Serie A e B, incluse le U23 iscritte ai campionati senior. I passaggi del 2 luglio restano limitati alle 37 società previste.

**Inattività.** Per i giocatori di movimento la regola di base richiede una stagione intera a zero presenze ufficiali in tutte le squadre. Contano anche gli ingressi dalla panchina, i prestiti passati e le partite con le giovanili. Si considerano i campionati, le coppe e le competizioni continentali di club. Sono escluse amichevoli e nazionali.

**Prime squadre di Serie A–D.** Si aggiungono due controlli per chi ha superato il limite della Primavera, calcolato come nei passaggi del 2 luglio. La categoria è quella del salvataggio. Sia l’abilità attuale (CA) sia il potenziale (PA) devono essere **strettamente inferiori** ai rispettivi limiti. Queste soglie sperimentali sono state calibrate su una carriera di prova.

| Serie | CA / PA movimento | CA / PA portieri |
|---|---:|---:|
| A | 100 / 120 | 90 / 115 |
| B | 85 / 105 | 75 / 100 |
| C | 65 / 90 | 60 / 85 |
| D | 50 / 70 | 45 / 65 |

- Un giocatore di movimento può essere svincolato anche se ha giocato soltanto con Primavera o U18 della stessa società nella stagione esaminata. Una presenza in prima squadra, U23 o altrove lo protegge. La regola di base per gli inattivi resta indipendente da CA e PA.
- Un portiere deve aver totalizzato zero presenze ufficiali in tutte le squadre. YIL verifica che restino almeno tre altri portieri della prima squadra con contratto attivo e fuori prestito, dando precedenza a quelli con CA più alta. Se sono già tre o meno, non interviene.
- Restano protetti i giocatori in prestito, tutto il club allenato dall’utente e i casi senza riscontri sufficienti. Per riconoscere una stagione intera si verifica la presenza nel club entro il 31 agosto della stagione esaminata. Le nuove leve di marzo non sono quindi valutate dopo pochi mesi.
- YIL invia una richiesta al gioco dopo il salvataggio. Gli effetti si verificano nella partita in corso e vengono registrati al successivo salvataggio di FM. Quando ricarichi il salvataggio esatto precedente alle richieste, YIL lo riconosce dalla ricevuta e invia di nuovo soltanto quelle ancora valide.

Il lettore lavora in locale e include Python e FM Save 0.21.0. Il supporto alla build 27.2.1+2536568 è parziale. YIL verifica versione, carriera, data, allenatore e rose prima dell’invio. Conserva le copie di sicurezza delle verifiche e le ricevute in `BepInEx/config/YouthIntakeLive.June`. Prevedi spazio per una copia per verifica.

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

## Navigazione nei profili delle società

Nelle carriere YIL attive, **Prima squadra** apre la rosa senior anche se arrivi dalla ricerca diretta di una U18, U20 o U23. Il menu **Rosa → Prima squadra → Registrazione** continua a usare la squadra che alleni. Con la Lazio U20 trovi il campionato Primavera.

## Prima di partire in vacanza

**Ogni vacanza può durare fino a dieci anni dalla partenza se la data è disponibile in FM.** Seleziona **Rientro in data**. Dal 10 agosto 2026 puoi scegliere il 10 agosto 2031. Al rientro puoi programmare un’altra vacanza fino al 10 agosto 2036. Il plugin gestisce le operazioni di ogni stagione mantenendo la data finale.

### Perché FM mostra una data di rientro diversa?

**La data finale che hai scelto resta memorizzata.** Durante la vacanza FM può mostrare la data della prossima sosta automatica. Youth Intake Live gestisce due operazioni durante la stagione.

1. **Leva di marzo.** Il plugin prepara l’ingresso dei giovani nelle U18, controlla le assegnazioni e ripristina l’ordine delle squadre. Questa fase può richiedere più di una sosta.
2. Il **2 luglio** i fuori età delle U18 ancora idonei alla Primavera passano in U20. I giocatori della U20 che superano il limite della Primavera passano in U23 a Inter, Milan, Atalanta e Juventus. Negli altri 33 club passano in prima squadra. La regola vale anche per la società che alleni.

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

## Novità nella rotazione a tre file

Dopo la prima registrazione puoi caricare direttamente `YIL - Carriera Italia.fm`, `YIL - Carriera Italia (v02).fm` o `YIL - Carriera Italia (v03).fm`. Il plugin verifica i dati della versione scelta. Per i salvataggi durante lo scambio di marzo serve il registro compatibile della carriera. Il file originale resta escluso.

Il BAT impedisce di preparare una seconda volta una copia YIL e protegge le rotazioni esistenti dalla sostituzione. Usa il BAT una volta sola per ogni nuova carriera. Controlla la data e la riga `CAREER ready` nel log. Il caricamento dei tre file è da collaudare in gioco.

Vedi la [guida completa](GUIDA-LOCALE.md) per compatibilità, installazione, gestione degli autosalvataggi e ripristino. La modalità da disoccupato è sperimentale.
