using BepInEx;
using FM.UI;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

// Read-only trip observations. Direct July and March changes still require Idle().
public sealed partial class Plugin {
    static string HolidayFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.holiday");
    bool holidayEnabled;
    HolidayStart? trip;
    Dictionary<int,ClubLists.School>? cachedSchools;
    long lastCacheAttempt,departed;
    DateTime measured;
    static void HolidayChange(GoOnHolidayEvent __0) {
        if (plugin is not {} p || !p.holidayEnabled || __0==null || p.awaitingStart) return;
        try {
            if (__0.ReturnFromHoliday) p.trip=null;
            else p.BeginHoliday();
        } catch(Exception e) { p.Warn("Holiday event "+e.Message); }
    }

    void BeginHoliday() {
        if (trip!=null || control==null || !managerKnown || control.m_gameManagersOnClient.Value!=1 ||
            sessionId is not int session || liveHuman is not int actor || day==default ||
            !holidayEnabled || File.Exists(StopFile)) return;
        trip=new(session,actor,selected,day);
        departed=Environment.TickCount64;
        Log.LogInfo($"HOLIDAY departure {day:yyyy-MM-dd} cached={cachedSchools?.Count??0}.");
    }

    void HolidayFrame() {
        if (tripBindings==null && control!=null) AttachTripBindings();
        if (cachedSchools!=null && trip==null && (commands.Count==0 || measured==day)) return;
        if (control==null || initial==null || approved.Length==0 || control.IsLoading) return;
        var now=Environment.TickCount64;
        if (measured!=day && commands.Count>0 && schools!=null && db!=null &&
            day.Month==7 && day.Day>=3 && !File.Exists(StopFile) &&
            (control.m_gameStateFlags & (Flags.Saving|Flags.Match|Flags.MatchLoading))==0) {
            measured=day;
            // Read only. An incomplete read during simulation must never cancel a trip.
            try {
                var totals=new List<string>();
                int registered=0,source=0;
                foreach(var group in commands.GroupBy(c=>c.Player.Parent)) {
                    var school=schools[group.Key];
                    var rows=db.Members(school);
                    var snapshot=JulyRun.Observe(group,rows);
                    registered+=snapshot.Arrived;
                    source+=snapshot.Origin;
                    if(snapshot.Arrived!=group.Count()) totals.Add($"{school.A.Name}={snapshot.Arrived}/{group.Count()}");
                }
                Log.LogInfo($"HOLIDAY observed {day:yyyy-MM-dd} destinations={registered}/{commands.Count} original={source} other={commands.Count-registered-source} {string.Join(" ",totals)}");
            } catch (Exception e) { Log.LogWarning($"JULY observation unavailable {day:yyyy-MM-dd} "+e.Message); }
        }
        if (!Idle()) return;
        if (trip!=null && (day>trip.Start || now-departed>1800)) {
            Log.LogInfo($"HOLIDAY returned {day:yyyy-MM-dd}.");
            trip=null;
        }
        // The slow lookup runs only while idle. Birthdays, clubs, contracts and
        // actual team memberships are re-read on July 2, never cached here.
        if (!julyTest || cachedSchools!=null || season.Active || checkRecovery || active!=null ||
            (lastCacheAttempt!=0 && now-lastCacheAttempt<15000) ||
            !managerKnown || sessionId==null || liveHuman==null || control.m_gameManagersOnClient.Value!=1 ||
            File.Exists(StopFile) || Graduation.Due(day)) return;
        lastCacheAttempt=now;
        db??=new ClubLists();
        var found=db.Schools();
        if (Idle() && found.Count==Academy.All.Length) {
            cachedSchools=found;
            Log.LogInfo($"HOLIDAY ready {day:yyyy-MM-dd} schools={found.Count}.");
        } else Log.LogWarning($"HOLIDAY incomplete mapping ({found.Count}). Need an idle July 2.");
    }

    bool HolidayQueue() {
        if (trip==null || !holidayEnabled || !(trial || career) || !CareerContext() || !julyTest || approved.Length==0 ||
            initial==null || !managerKnown || season.Active || season.Mode!=Mode.Annual ||
            active!=null || checkRecovery || tabs==null || tabs.m_hasNoCurrentManager || control==null ||
            control.IsLoading || File.Exists(StopFile) || cachedSchools==null || db==null || channel==null) return false;
        const Flags excluded=Flags.Saving|Flags.Match|Flags.MatchLoading|Flags.AddingHumanManager|
            Flags.NeedHumanManager|Flags.RunningToDate|Flags.TeamTalk|Flags.WarmUp|Flags.LeaveMatch;
        var flags=control.m_gameStateFlags;
        return trip.CanQueue(day,sessionId,liveHuman,selected,holidayEnabled,
            control.IsProcessing && (flags & Flags.Processing)!=0,
            (flags & excluded)!=0,control.m_gameManagersOnClient.Value);
    }
}
