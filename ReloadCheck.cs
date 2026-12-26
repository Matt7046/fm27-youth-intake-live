namespace ColorsDev.FM27.YouthIntakeLive;

// One instance per loaded career. No dialog callback can start a read.
internal sealed class ReloadCheck {
    // The first registered load and subsequent loads share one verification per opening.
    internal static ReloadCheck? ForLoad(bool registered,bool stopped) =>
        registered && !stopped ? new ReloadCheck() : null;
    internal const int SettleMs=1800, LimitMs=8000;
    internal const string Waiting="Verifica delle società in corso. Attendi prima di continuare.";
    internal const string Failed="Youth Intake Live non si è attivato. Chiudi FM e riapri direttamente questa copia YIL.";
    internal string? Result {get;private set;}
    internal bool Started=>start.HasValue;
    internal bool Reading {get;private set;}
    long? start, idle;
    internal bool Expired(long now)=>start is long t && Result==null && now-t>=LimitMs;
    internal bool Due(long now,bool ready) {
        if(Reading || Result!=null || Expired(now))return false;
        if(!ready){idle=null;return false;}
        start??=now;
        idle??=now;
        if(now-idle<SettleMs)return false;
        Reading=true;
        return true;
    }
    internal void Finish(bool ok,int clubs,int youth,bool june) {
        if(Result!=null)return;
        if(!Reading || !ok || clubs!=Academy.All.Length ||
           youth!=Academy.All.Sum(a=>a.U23>0?3:2)) {
            Result=Failed;
            return;
        }
        Result=$"Youth Intake Live è attivo. Verificate {clubs} società e {youth} squadre affiliate."+
            (june?"":" Controllo di giugno disattivato.")+" Premi OK, poi usa Continua.";
    }
}
