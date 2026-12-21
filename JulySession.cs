namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    bool julyChecked;
    int julyAttempts;
    Dictionary<int,ClubLists.School>? schools;
    Promotion[] plan=Array.Empty<Promotion>();
    JulyRun julyRun=new();
    void ResetJuly() {
        julyChecked=false; schools=null; julyAttempts=0;
        plan=Array.Empty<Promotion>();
        julyRun=new(); commands.Clear(); julyDispatched=queuedOnHoliday=false;
    }

    bool JulyIdle()=>julyTest && CareerContext() && approved.Length>0 && initial!=null && season.Mode==Mode.Annual &&
        !season.Active && active==null && Graduation.Due(day) && !File.Exists(StopFile) &&
        managerKnown && tabs!=null && !tabs.m_hasNoCurrentManager && control!=null &&
        control.m_gameManagersOnClient.Value==1 && Idle();

    void JulyTick(long now) {
        bool holiday=HolidayQueue();
        // While unemployed no FM action is issued. Wait for the actual holiday return.
        if (holiday && selected is null or <0) { idleSince=0; return; }
        if (!holiday) {
            if (!JulyIdle()) { idleSince=0; return; }
            if (idleSince==0) { idleSince=now; return; }
            if (now-idleSince<1400) return;
        }
        if (julyChecked) { CheckLiveCommands(holiday);return; }
        if (julyAttempts>=3) return;
        ++julyAttempts;
        db??=new ClubLists();
        schools=holiday?cachedSchools!:cachedSchools??db.Schools();
        var rows=schools.Values.SelectMany(db.Members).ToArray();
        if (holiday) {
            if (!HolidayQueue() || !HolidayStart.SameRoster(rows,schools.Values.SelectMany(db.Members).ToArray())) {
                Warn("HOLIDAY roster changed during verification. No requests sent.");return;
            }
            Log.LogInfo($"HOLIDAY stable registrations={rows.Length}. Using FM action queue.");
        } else if (!JulyIdle()) return;
        plan=Graduation.Plan(day,rows);
        julyChecked=true;
        var unknown=Academy.All.Where(a=>!schools.ContainsKey(a.Parent)).Select(a=>a.Name);
        Log.LogInfo($"JULY preview {day:yyyy-MM-dd} schools={schools.Count} missing=[{string.Join(",",unknown)}] manager={selected} included=true players={rows.Length} promotions={plan.Length}");
        foreach(var a in Academy.All.Where(a=>schools.ContainsKey(a.Parent))) {
            var group=plan.Where(move=>move.Player.Parent==a.Parent).ToArray();
            Log.LogInfo($"JULY {a.Name} to20={group.Count(m=>m.Destination==a.U20)} to23={group.Count(m=>m.Destination==a.U23)} toFirst={group.Count(m=>m.Destination==a.Parent)}");
            if (a.Parent==1135) foreach(var m in group) {
                var sides=schools[a.Parent].Sides;
                Log.LogInfo($"JULY example person={m.Player.Person} year={m.Player.Birth.Year} from={sides[m.Player.Current].Id} to={sides[m.Destination].Id}");
            }
        }
        CheckLiveCommands(holiday);
    }
}
