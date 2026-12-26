namespace ColorsDev.FM27.YouthIntakeLive;

// One request per date, not one per frame. A native break request is never
// evidence that processing has actually stopped. Only an idle frame can read.
internal sealed class IntakePause {
    internal const int LimitMs=98000;
    internal DateTime Requested {get; private set;}
    internal DateTime Presented {get; private set;}
    internal long Started {get; private set;}
    internal string? Result {get; private set;}
    internal bool Open => Presented!=default;
    internal bool Due(DateTime day,DateTime previous,bool pending,bool ordinary) =>
        Cycle.JulyTrial && ordinary && pending && SpringDay.Window(day) && previous!=day;
    internal bool Interrupt(DateTime day,bool due,bool processing) {
        if(!due || !processing || Open || Requested==day)return false;
        Requested=day;return true;
    }
    internal void Present(DateTime day,long now) {
        Presented=day; Started=now; Result=null;
    }
    internal bool Expired(long now)=>Open && Result==null && now-Started>=LimitMs;
    internal string Waiting => $"Verifica della leva in corso • {Presented:dd/MM/yyyy}\nYIL sta controllando le rose e i portieri delle Under 18. Attendi prima di continuare.";
    internal void Finish(DateTime previous,int pending,int applied,bool done) {
        if(!Open || Result!=null)return;
        bool first=Presented==SpringDay.First(Presented.Year);
        string title=first?"Rose di partenza registrate.":previous!=Presented.AddDays(-1)?
            "Manca la lettura di ieri. Oggi nessun giovane è stato modificato.":"Controllo della leva completato.";
        string detail=applied>0?$" Portieri inseriti oggi: {applied}.":"";
        string next=!done?$" Prossimo controllo il {Presented.AddDays(1):dd/MM}.":
             pending>0?" Finestra conclusa con verifiche in sospeso.":" Verifiche giornaliere concluse.";
        Result=$"{Presented:dd/MM/yyyy} • {title}{detail}{next}\nPremi OK per tornare alla partita.";
    }
    internal void Fail() => Result??="YIL non ha potuto completare la verifica della leva. Controlla il registro. Premi OK per tornare alla partita.";
    internal void Close() {Presented=default;Started=0;Result=null;}
}
