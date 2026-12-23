# Youth Intake Live 0.16.1

[Collaudo 2026–2036](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/COLLAUDO-095-2026-2036.md) · [Ten-season results](https://github.com/Matt7046/fm27-italian-youth-revolution/blob/V.0.95.0/TEST-095-2026-2036.md)

**Novità della 0.16.1.** Con Italian Youth Revolution V.0.95.0, il controllo dei contratti legge i tre gironi Under 18 Serie A e B. Se una Under 23 sale in B, il suo club continua ad avere una sola Under 18. Il lettore verifica le società madri e le gare di andata e ritorno. Accetta da 36 a 40 U18 in base alle seconde squadre presenti. I quattro gironi U18 di Serie C restano fuori dal controllo dei contratti. Le prime squadre di Serie C restano incluse.

Se durante il controllo cambia una rosa, YIL confronta di nuovo i dati dello stesso salvataggio con le rose in gioco. Effettua al massimo tre confronti. Invia richieste solo dopo due letture consecutive uguali e solo per i giocatori idonei in tutte le verifiche. Se le rose continuano a cambiare, attende il prossimo salvataggio ordinario di FM.

A gioco chiuso sostituisci insieme DLL e lettore se usi la funzione contratti. Per passare al nuovo FMF crea una nuova carriera. Per il solo aggiornamento del plugin su una copia già registrata conserva il profilo e le ricevute.

Plugin facoltativo per Football Manager 27 su Windows x64, versione 27.2.1+2536568. Richiede BepInEx IL2CPP e una carriera in singolo con le 37 società di [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution) e le rispettive giovanili. L'aggiornamento delle rose da disoccupato modifica la memoria della partita aperta ed è sperimentale. Usa una copia separata.

## Tre download per iniziare

1. **Italian Youth Revolution V.0.95.0** aggiunge squadre e campionati. Iscriviti su [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) oppure scarica il solo file `.fmf` dalla [release V.0.95.0](https://github.com/Matt7046/fm27-italian-youth-revolution/releases/tag/V.0.95.0) e mettilo in `Documenti\Sports Interactive\Football Manager 27\editor data`. Attiva una sola copia. Per giocare basta il file FMF.
2. **[Scarica BepInEx 6 per Windows x64, build 785](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785+6abdba4.zip)**. È il programma che carica il plugin all’avvio. Nel [catalogo ufficiale](https://builds.bepinex.dev/projects/bepinex_be) cerca la build 785 e scegli `Unity.IL2CPP-win-x64`. Il pacchetto Mono, la versione x86 e BepInEx 5 sono incompatibili con questa configurazione. [Istruzioni ufficiali](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html).
3. Usa il pacchetto `Youth-Intake-Live-0.16.1-Windows-x64.zip`. Il Workshop installa solo i dati della mod. Se aggiorni una copia già registrata, conserva la cartella `BepInEx/config` e salta la preparazione della carriera.

## 1. Installa BepInEx una sola volta

Se BepInEx è già attivo, verifica versione e registro al punto 4. Conserva le altre mod e passa all’installazione del plugin. Se usi un altro caricatore o trovi una DLL omonima, evita di sovrascriverla. Salva una copia delle cartelle interessate e verifica prima la compatibilità.

1. Chiudi FM27. In Steam apri **Libreria → Football Manager 27 → ingranaggio → Gestisci → Sfoglia i file locali**. Individua `fm.exe`. Questa è la cartella di installazione anche quando la libreria si trova su un altro disco. La cartella `editor data` nei Documenti serve all’FMF.
2. In Esplora file attiva **Visualizza → Mostra → Estensioni nomi file**. Estrai lo ZIP di BepInEx in una cartella temporanea. Su una nuova installazione, per riprodurre la configurazione provata su FM27, rinomina **solo il file appena estratto** da `winhttp.dll` a `version.dll`. Se `version.dll` o `winhttp.dll` esiste già accanto a `fm.exe`, fermati e verifica il caricatore presente. Non modificare file di Windows.
3. Copia il **contenuto** della cartella estratta accanto a `fm.exe`. Includi `BepInEx`, `dotnet`, `doorstop_config.ini`, `version.dll` e gli altri file dello ZIP. Evita un livello di cartelle aggiuntivo. Usa un solo nome per la DLL di avvio.
4. Avvia il gioco da Steam. Il primo avvio può richiedere diversi minuti per creare i file di `interop`. Arrivato al menu principale, esci dal gioco. Apri `BepInEx\LogOutput.log` con Blocco note e verifica che riporti la build `6.0.0-be.785` e `Chainloader startup complete`. Se manca il registro, ricontrolla i percorsi prima di creare la carriera.

## 2. Installa Youth Intake Live

1. A gioco chiuso estrai lo ZIP di Youth Intake Live. Unisci la sua cartella `BepInEx` a quella accanto a `fm.exe`. In alternativa copia la sola cartella `YouthIntakeLive` in `BepInEx\plugins`. Verifica che il percorso non contenga `BepInEx\BepInEx`. Tieni insieme le due DLL, il BAT e lo script PowerShell.
2. Confronta la tua installazione con questo schema. Le cartelle `config` e `interop` vengono generate al primo avvio.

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

3. All’avvio successivo cerca `Loading [Youth Intake Live 0.16.1]` in `BepInEx\LogOutput.log`. Questa riga conferma il caricamento del plugin. La copia della carriera viene attivata nei passaggi successivi. Non serve installare un ambiente di sviluppo.

## Prima attivazione di una carriera

1. **Crea la partita.** Avvia FM27 da Steam. Inizia una nuova carriera in singolo con un solo allenatore, seleziona l’FMF di Italian Youth Revolution e carica i campionati italiani fino al Campionato Nazionale Under 18 Serie C.
2. **Salva in locale.** Appena entri in carriera, usa **Salva partita con nome**. Scegli la cartella locale `Documenti\Sports Interactive\Football Manager 27\games` e un nome riconoscibile, per esempio `Carriera Italia.fm`. Attendi la fine del salvataggio.
3. **Chiudi completamente Football Manager.** Usa **Esci dal gioco** e attendi che Steam mostri di nuovo **Gioca**. Tornare al menu principale può lasciare in memoria i dati della partita precedente.
4. **Apri il BAT.** Fai doppio clic su `PreparaCarriera.bat`. Seleziona il file originale appena salvato, nell’esempio `Carriera Italia.fm`.
5. **Attendi «Copia verificata».** Leggi il nome indicato nella finestra. Il programma registra la copia `YIL - Carriera Italia.fm` e conserva l’originale. Premi un tasto per chiudere la finestra.
6. **Riapri FM27 da Steam.** Se il gioco era ancora aperto quando hai creato la copia, esci completamente e riavvialo. Scegli subito **Carica partita**, senza aprire prima altre carriere. Il pulsante della carriera più recente potrebbe aprire l’originale.
7. **Apri il salvataggio con il prefisso `YIL - `.** Nell’esempio scegli `YIL - Carriera Italia.fm`. Attendi circa dieci secondi prima di avanzare.
8. **Controlla l’attivazione.** In `BepInEx\LogOutput.log` cerca la riga più recente con `CAREER ready`, la data della partita e `schools=37`. Se leggi `CAREER inactive`, fermati e controlla la versione dell’FMF, la carriera scelta e il riavvio del gioco. Il messaggio «Copia verificata» riguarda solo la preparazione sul disco.

## Quando torni a giocare

Salva i progressi sulla copia con il nome registrato. Al prossimo avvio apri direttamente quella copia da **Carica partita**. Il prefisso da solo non registra un file. Il plugin richiede un salvataggio locale.

### Autosalvataggio a tre file

Puoi lasciare attiva la rotazione di FM. La partita già aperta resta attiva mentre FM salva. Quando ricarichi una carriera, Youth Intake Live controlla il nome del file selezionato.

| File scelto in Carica partita | Comportamento con la registrazione dell’esempio |
| --- | --- |
| `YIL - Carriera Italia.fm` | Il plugin verifica la carriera e può attivarsi. Cerca `CAREER ready` nel log. |
| `YIL - Carriera Italia (v02).fm` o `YIL - Carriera Italia (v03).fm` | Il plugin legge la data e la squadra della versione scelta e verifica la stessa carriera registrata. |
| `Carriera Italia.fm` | È l’originale. Le operazioni automatiche restano disattivate. |

Scegli in base alla data di gioco. FM gestisce le tre versioni. Il log indica `CAREER rotation slot=1`, `2` o `3`. Attendi anche `CAREER ready` prima di avanzare. Il registro di marzo è condiviso dalle tre copie. Se la gerarchia è temporanea e manca un registro compatibile, il plugin resta inattivo. Conserva un backup indipendente.

**Usa il BAT una volta per ogni nuova carriera.** Se esistono copie della rotazione, il programma impedisce la sostituzione con una partita diversa. Per una nuova carriera scegli un nome libero. In assenza di copie della rotazione il programma riutilizza il nome registrato. Ricrea una copia mancante e sostituisce una copia diversa. In caso di sostituzione conserva la versione precedente in `Football Manager 27\YIL Backup`, in una cartella con data e ora. Ripetere il BAT sull’originale può quindi riportarti alla data iniziale.

### Vacanza e data di rientro

Scegli **Rientro in data** e una data entro dieci anni dalla partenza, se FM consente la data. Il limite vale per ogni singola vacanza. Per esempio, puoi programmare il rientro dal 10 agosto 2026 al 10 agosto 2031. Una volta rientrato, puoi partire di nuovo fino al 10 agosto 2036. Il plugin calcola le soste di ogni stagione a partire dalla data attuale.

**Se rientri in anticipo**, la vacanza programmata viene annullata. Per ripartire, scegli di nuovo **Rientro in data** e imposta la destinazione che desideri. Se ti sei fermato per correggere la data, puoi proseguire dalla giornata raggiunta.

**Se FM mostra una data diversa, lascia proseguire il gioco.** La data visualizzata può indicare la prossima sosta automatica. Il plugin ricorda il rientro che hai scelto e gestisce due operazioni, la leva di marzo e i passaggi di categoria del 2 luglio. La leva può richiedere più soste.

Per esempio, nella prova dal 10 agosto 2027 al 10 agosto 2028 la simulazione ha seguito questo percorso.

| Data | Cosa succede |
| --- | --- |
| 4 marzo 2028 | Il plugin prepara le squadre per la leva. |
| 26 marzo 2028 | Controlla gli ingressi nelle U18 e ripristina l’ordine delle squadre. Se serve un altro controllo, può fermarsi anche il 1° aprile. |
| 2 luglio 2028 | Gestisce i passaggi dei giocatori fuori età tra le rose. |
| **10 agosto 2028** | **Termina la vacanza nella data scelta dal giocatore.** |

A ogni sosta intermedia la vacanza riparte automaticamente. Non serve premere **Continua**, reinserire la data o impostare una nuova vacanza.

Il file `PreparaCarriera.bat` usa `RemoteSigned` solo per la sessione di Windows PowerShell che apre. Le impostazioni permanenti del PC restano invariate. Avvia il file `.bat` anche se l'esecuzione diretta del file `.ps1` è disabilitata.

Puoi scegliere un nome più breve o diverso da PowerShell nella cartella del programma. Il nome della copia va dato senza estensione e senza prefisso. Aggiungi `-Controlla` per verificare la scelta senza creare o registrare la copia.

```powershell
.\PreparaCarriera.bat -Partita 'La mia carriera.fm' -NomeCopia 'Inter 2028'
```

## Prima squadra e registrazione

Se cerchi direttamente **Lazio Under 20**, il profilo si apre sulla giovanile. Nel menu del profilo, **Prima squadra** apre la rosa della Lazio. La stessa regola vale per le U18 e per le U23 presenti nel progetto.

Se alleni la Lazio U20, apri **Rosa → Prima squadra → Registrazione** per gestire la lista della Primavera. Questa schermata segue la squadra che alleni, anche dopo aver visitato il profilo della Lazio.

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
- YIL invia una richiesta al gioco dopo il salvataggio. Gli effetti si verificano nella partita in corso e vengono registrati al successivo salvataggio di FM. Se ricarichi la copia precedente, la ricevuta impedisce di inviare di nuovo le stesse richieste.

Il lettore lavora in locale e include Python e FM Save 0.21.0. Il supporto alla build 27.2.1+2536568 è parziale. YIL verifica versione, carriera, data, allenatore e rose prima dell’invio. Conserva le copie di sicurezza delle verifiche e le ricevute in `BepInEx/config/YouthIntakeLive.June`. Prevedi spazio per una copia per verifica.

## Leva e passaggi tra squadre

- **Marzo**. Inter, Milan, Atalanta e Juventus gestite dalla CPU ricevono la leva nelle U18. La società allenata da te, incluse le sue affiliate del progetto, viene esclusa. Durante la preparazione cambia temporaneamente l'ordine di U18 e U20. Il plugin ricontrolla le firme il 26 marzo e ripristina la gerarchia entro la prima pausa utile di aprile. Se usi Salva con nome, attendi prima `VERIFIED Restore` o `VERIFIED RestoreLate`.
- Il **2 luglio** i fuori età delle U18 ancora idonei alla Primavera passano in U20. I fuori età della U20 passano in U23 a Inter, Milan, Atalanta e Juventus e in prima squadra negli altri 33 club. I limiti seguono la data di riferimento del campionato. La regola include la squadra che alleni. I ragazzi già fuori età per la Primavera che risultano ancora in U18 possono passare direttamente alla U23 dove presente. Con incarico il plugin usa i comandi di FM. Da disoccupato aggiorna le rose a simulazione ferma dopo aver verificato capienze, giocatori e affiliazioni. Gli spostamenti non vengono ripetuti se FM cambia le rose nei giorni successivi.

### Prelievo di giocatori dall’U18 durante la leva

**Durante lo scambio temporaneo l’U20 non può prelevare giocatori dall’U18.** Per far arrivare la nuova leva nell’U18, il plugin inverte per qualche settimana la posizione delle due squadre. Il comando torna disponibile quando viene ripristinato l’ordine U23 → U20 → U18.

Nelle cinque vacanze annuali di prova il limite è durato **dal 4 al 26 marzo** di ogni stagione. Le date sono indicative. Se giochi giorno per giorno, lo scambio può iniziare già il 1° marzo. Se le firme sono ancora da verificare il 26 marzo, il ripristino può slittare alla prima pausa utile di aprile. Se ti serve un ragazzo dell’U18 per l’U20, prelevalo prima della leva oppure aspetta il ripristino.

Il limite riguarda solo Inter, Milan, Atalanta e Juventus quando il plugin interviene per la CPU. Se alleni una di queste società o una delle sue squadre del progetto, il plugin esclude tutta la società dalla gestione della leva. I passaggi del 2 luglio si applicano anche alla società che alleni.

## Interruzione e ripristino

Per sospendere crea un file vuoto `YouthIntakeLive.stop` in `BepInEx\config` e lascia il gioco fermo. Se marzo è in corso, attendi il ripristino confermato nel log prima di uscire o disattivare la copia. Conserva il file `.season` associato alla partita. Per disattivare la copia ai caricamenti successivi rimuovi il suo nome da `YouthIntakeLive.careers` a gioco chiuso. Rimuovi il file di stop se vuoi usare altre carriere. Le vecchie liste di prova restano separate.

Se la vacanza si interrompe, controlla il log prima di proseguire. Se vedi un errore di ripristino, chiudi senza salvare e riapri la copia iniziale. La verifica immediata non garantisce la stabilità di tutte le carriere. Il plugin non modifica l'XML o l'FMF.

## Se qualcosa non funziona

| Sintomo | Controllo |
|---|---|
| Il gioco non arriva al menu | Chiudi FM e sposta la cartella `YouthIntakeLive` fuori da `plugins`. Prova il solo BepInEx. Su un’installazione nuova, per tornare all’avvio originale sposta fuori dalla cartella del gioco solo il caricatore che hai aggiunto. Se usavi già altre mod, ripristina la tua copia. |
| Manca la voce del plugin nel registro | Controlla che la DLL compaia una volta sola sotto `BepInEx\plugins`, che le due DLL siano insieme e che FM sia stato riavviato. |
| Il BAT segnala che l’esecuzione di script è disabilitata | Controlla di aver scaricato lo ZIP dalla release ufficiale. Se Windows lo contrassegna come file scaricato, dopo averne controllato provenienza e contenuto usa **Proprietà → Generale → Annulla blocco → Applica** sullo ZIP, se disponibile. Estrai di nuovo i file e avvia il BAT. Se il PC applica criteri aziendali, rivolgiti all’amministratore. |
| Manca la copia nel menu | Scegli i salvataggi locali e verifica la cartella `games`. Attendi «Copia verificata» e riapri FM da Steam. |
| Compare `CAREER inactive` | Verifica il nome registrato, il suffisso (nessuno, `(v02)` o `(v03)`), la versione del gioco e le 37 società. Dopo un aggiornamento di FM aspetta la conferma di compatibilità prima di continuare con il plugin. |
