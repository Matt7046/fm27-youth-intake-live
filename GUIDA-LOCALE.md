# Youth Intake Live 0.14.0

Plugin facoltativo per Football Manager 27 su Windows x64, versione 27.2.1+2536568. Richiede BepInEx IL2CPP e una carriera in singolo con le 37 società di [Italian Youth Revolution](https://github.com/Matt7046/fm27-italian-youth-revolution) e le rispettive giovanili. L'aggiornamento delle rose da disoccupato modifica la memoria della partita aperta ed è sperimentale. Usa una copia separata.

## Installazione su Windows

Usa la versione di Football Manager 27 indicata sopra. Per la prova con Italian Youth Revolution Fix92 abbiamo usato BepInEx 6 IL2CPP x64, build 785. Il [Workshop di Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=3847441908) distribuisce i dati dell’Editor. Il plugin si installa separatamente. Conserva una copia dei salvataggi prima di iniziare.

- Con il gioco chiuso, metti l’FMF di Italian Youth Revolution in `Documenti\Sports Interactive\Football Manager 27\editor data`. Attiva una sola versione della mod.
- Nella cartella di installazione del gioco, con BepInEx già configurato, inserisci `ColorsDev.FM27.YouthIntakeLive.dll` e `ZstdSharp.dll` in `BepInEx\plugins\YouthIntakeLive`.
- Tieni `PreparaCarriera.bat` e `PreparaCarriera.ps1` insieme nella stessa cartella del plugin. Il BAT prepara la copia della partita e non installa le DLL.

## Prima attivazione di una carriera

1. **Crea la partita.** Avvia FM27 da Steam. Inizia una nuova carriera in singolo con un solo allenatore, seleziona l’FMF di Italian Youth Revolution e carica i campionati italiani fino agli Allievi.
2. **Salva in locale.** Appena entri in carriera, usa **Salva partita con nome**. Scegli la cartella locale `Documenti\Sports Interactive\Football Manager 27\games` e un nome riconoscibile, per esempio `Carriera Italia.fm`. Attendi la fine del salvataggio.
3. **Chiudi completamente Football Manager.** Usa **Esci dal gioco** e attendi che Steam mostri di nuovo **Gioca**. Tornare al menu principale può lasciare in memoria i dati della partita precedente.
4. **Apri il BAT.** Fai doppio clic su `PreparaCarriera.bat`. Seleziona il file originale appena salvato, nell’esempio `Carriera Italia.fm`.
5. **Attendi «Copia verificata».** Leggi il nome indicato nella finestra. Il programma registra la copia `YIL - Carriera Italia.fm` e conserva l’originale. Premi un tasto per chiudere la finestra.
6. **Riapri FM27 da Steam.** Scegli **Carica partita**. Il pulsante della carriera più recente potrebbe aprire l’originale.
7. **Apri il salvataggio con il prefisso `YIL - `.** Nell’esempio scegli `YIL - Carriera Italia.fm`. Attendi circa dieci secondi prima di avanzare.
8. **Controlla l’attivazione.** In `BepInEx\LogOutput.log` cerca la riga più recente con `CAREER ready`, la data della partita e `schools=37`. Se leggi `CAREER inactive`, fermati e controlla la versione dell’FMF, la carriera scelta e il riavvio del gioco. Il messaggio «Copia verificata» riguarda solo la preparazione sul disco.

## Quando torni a giocare

Salva i progressi sulla copia con il nome registrato. Al prossimo avvio apri direttamente quella copia da **Carica partita**. Il prefisso da solo non registra un file. Il plugin richiede un salvataggio locale.

### Autosalvataggio a tre file

Puoi lasciare attiva la rotazione di FM. La partita già aperta resta attiva mentre FM salva. Quando ricarichi una carriera, Youth Intake Live 0.14.0 controlla il nome del file selezionato.

| File scelto in Carica partita | Comportamento con la registrazione dell’esempio |
| --- | --- |
| `YIL - Carriera Italia.fm` | Il plugin verifica la carriera e può attivarsi. Cerca `CAREER ready` nel log. |
| `YIL - Carriera Italia (v02).fm` o `YIL - Carriera Italia (v03).fm` | Sono copie precedenti della rotazione. Aprendole direttamente il plugin resta in sola lettura. |
| `Carriera Italia.fm` | È l’originale. Le operazioni automatiche restano disattivate. |

Per riprendere la prova, controlla la data e scegli la copia registrata senza suffisso. Conserva le copie precedenti, soprattutto se una è stata salvata durante lo scambio di marzo.

**Usa il BAT una volta per ogni nuova carriera.** Se ripeti la preparazione selezionando lo stesso originale, il programma riutilizza il nome registrato. Ricrea una copia mancante e sostituisce una copia diversa. In caso di sostituzione conserva la versione precedente in `Football Manager 27\YIL Backup`, in una cartella con data e ora. Ripetere il BAT sull’originale può quindi riportarti alla data iniziale.

### Vacanza e data di rientro

Scegli **Rientro in data** e una data entro cinque anni dalla partenza. Il limite vale per ogni singola vacanza. Per esempio, puoi programmare il rientro dal 10 agosto 2026 al 10 agosto 2031. Una volta rientrato, puoi partire di nuovo fino al 10 agosto 2036. Il plugin calcola le soste di ogni stagione a partire dalla data attuale.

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

## Due interventi annuali

- **Marzo**. Inter, Milan, Atalanta e Juventus gestite dalla CPU ricevono la leva nelle U18. La società allenata da te, incluse le sue affiliate del progetto, viene esclusa. Durante la preparazione cambia temporaneamente l'ordine di U18 e U20. Il plugin ricontrolla le firme il 26 marzo e ripristina la gerarchia entro la prima pausa utile di aprile. Se usi Salva con nome, attendi prima `VERIFIED Restore` o `VERIFIED RestoreLate`.
- Il **2 luglio** i fuori età degli Allievi ancora idonei alla Primavera passano in U20. I fuori età della U20 passano in U23 a Inter, Milan, Atalanta e Juventus e in prima squadra negli altri 33 club. I limiti seguono la data di riferimento del campionato. La regola include la squadra che alleni. I ragazzi già fuori età per la Primavera che risultano ancora in U18 possono passare direttamente alla U23 dove presente. Con incarico il plugin usa i comandi di FM. Da disoccupato aggiorna le rose a simulazione ferma dopo aver verificato capienze, giocatori e affiliazioni. Gli spostamenti non vengono ripetuti se FM cambia le rose nei giorni successivi.

### Prelievo di giocatori dall’U18 durante la leva

**Durante lo scambio temporaneo l’U20 non può prelevare giocatori dall’U18.** Per far arrivare la nuova leva nell’U18, il plugin inverte per qualche settimana la posizione delle due squadre. Il comando torna disponibile quando viene ripristinato l’ordine U23 → U20 → U18.

Nelle cinque vacanze annuali di prova il limite è durato **dal 4 al 26 marzo** di ogni stagione. Le date sono indicative. Se giochi giorno per giorno, lo scambio può iniziare già il 1° marzo. Se le firme sono ancora da verificare il 26 marzo, il ripristino può slittare alla prima pausa utile di aprile. Se ti serve un ragazzo dell’U18 per l’U20, prelevalo prima della leva oppure aspetta il ripristino.

Il limite riguarda solo Inter, Milan, Atalanta e Juventus quando il plugin interviene per la CPU. Se alleni una di queste società o una delle sue squadre del progetto, il plugin esclude tutta la società dalla gestione della leva. I passaggi del 2 luglio si applicano anche alla società che alleni.

## Interruzione e ripristino

Per sospendere crea un file vuoto `YouthIntakeLive.stop` in `BepInEx\config` e lascia il gioco fermo. Se marzo è in corso, attendi il ripristino confermato nel log prima di uscire o disattivare la copia. Conserva il file `.season` associato alla partita. Per disattivare la copia ai caricamenti successivi rimuovi il suo nome da `YouthIntakeLive.careers` a gioco chiuso. Rimuovi il file di stop se vuoi usare altre carriere. Le vecchie liste di prova restano separate.

Se la vacanza si interrompe, controlla il log prima di proseguire. Se vedi un errore di ripristino, chiudi senza salvare e riapri la copia iniziale. La verifica immediata non garantisce la stabilità di tutte le carriere. Il plugin non modifica l'XML o l'FMF.
