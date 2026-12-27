namespace ColorsDev.FM27.YouthIntakeLive;

// One instance per loaded career. No dialog callback can start a read.
internal sealed class ReloadCheck {
    // The first registered load and subsequent loads share one verification per opening.
    internal static ReloadCheck? ForLoad(bool registered,bool stopped) =>
        registered && !stopped ? new ReloadCheck() : null;
    internal const int SettleMs=1800, LimitMs=8000;
    internal const string Waiting="Verifica delle società in corso. Attendi prima di continuare.";
    internal const string Failed="Youth Intake Live non ha potuto verificare questa carriera. Ricarica il salvataggio per riprovare.";
    internal string? Result {get;private set;}
    internal bool Started {get;private set;}
    internal bool Reading {get;private set;}
    internal bool Pending=>Result==null;
    long? idle;
    internal bool Due(long now,bool ready) {
        if(Reading || !Pending)return false;
        if(!ready){idle=null;return false;}
        Started=true;
        idle??=now;
        if(now-idle<SettleMs)return false;
        Reading=true;
        return true;
    }
    internal void Finish(bool ok,int clubs,int youth,bool june,bool paused=false) {
        if(Result!=null)return;
        if(!Reading || !ok || clubs!=Academy.All.Length ||
           youth!=Academy.All.Sum(a=>a.U23>0?3:2)) {
            Result=Failed;
            return;
        }
        if(paused) {
            Result="Youth Intake Live è disattivato per questo salvataggio. Puoi riattivarlo dalla linguetta YIL in basso a destra.";
            return;
        }
        Result=$"Youth Intake Live è attivo. Verificate {clubs} società e {youth} squadre affiliate."+
            (june?"":" Controllo di giugno disattivato.")+" Premi OK, poi usa Continua.";
    }
}
