namespace ColorsDev.FM27.YouthIntakeLive;

// Opt-in, local, unemployed single-player trial. No save command, pause,
// holiday manipulation, contract operation or action on the user's behalf.
// Two natural consecutive save dates are required. If the game advances
// while either report is being read, discard it instead of catching up.
public sealed partial class Plugin {
    ReviewRun? keeperPrevious,keeperCurrent;
    DateTime keeperDay,keeperSeen;
    long keeperPoll,keeperStarted;
    string KeeperRoot=>Path.Combine(juneFolder,"intake-096");
    bool KeeperEnabled() {
        string flag=Path.Combine(juneFolder,"keeper-096.test");
        return ReviewRun.Regular(flag) && new FileInfo(flag).Length<=16 &&
            File.ReadAllText(flag).Trim()=="slots";
    }
    void ClearKeeper() {
        keeperPrevious?.Dispose();keeperPrevious=null;
        keeperCurrent?.Dispose();keeperCurrent=null;
        keeperDay=default;
    }
    bool KeeperContext()=>career && !blocked && !managerChanged && juneSession &&
        juneSlot is {Slot:1} slot && slot.FileName==approved && slot.Registered==approved &&
        initial?.Unemployed==true && managerKnown && selected is null or <0 &&
        job!=Job.Country && CareerContext() && db!=null && cachedSchools?.Count==Academy.All.Length &&
        liveHuman>0 && sessionId>0 && !checkRecovery && Idle() && !File.Exists(StopFile);
    void KeeperTick() {
        long now=Environment.TickCount64;
        if(now<keeperPoll)return;
        keeperPoll=now+800;
        if(keeperPrevious!=null) {
            if(day!=keeperDay || now-keeperStarted>150000 || !KeeperContext() || !KeeperEnabled()) {
                ClearKeeper();
                Log.LogInfo("KEEPER context changed. No delayed action.");
                return;
            }
            if(keeperPrevious.Pending || keeperCurrent!.Pending)return;
            try {CheckIntakePair(keeperPrevious,keeperCurrent);}
            finally {ClearKeeper();}
            return;
        }
        if(day.Month is <3 or >5 || !juneSession || !KeeperEnabled() || !KeeperContext())return;
        var source=Path.Combine(Games,approved);
        if(!ReviewRun.Regular(source))return;
        DateTime changed=File.GetLastWriteTimeUtc(source);
        if(changed<=keeperSeen || initial==null)return;
        var summary=SaveSummary.Load(source,out var id);
        if(summary.Date!=day || id!=juneId || !summary.Unemployed || summary.Club!=initial.Club)return;
        keeperSeen=changed;
        string? preceding=null;
        foreach(var alt in SaveRotation.Slots(approved).Skip(1)) {
            var path=Path.Combine(Games,alt.FileName);
            if(!ReviewRun.Regular(path))continue;
            var earlier=SaveSummary.Load(path,out var identity);
            if(earlier.Date!=day.AddDays(-1))continue;
            if(identity!=juneId || earlier.Club!=initial.Club || !earlier.Unemployed || preceding!=null ||
               File.GetLastWriteTimeUtc(path)>changed)return;
            preceding=path;
        }
        if(preceding==null)return;
        keeperDay=day;
        keeperStarted=now;
        keeperPrevious=new ReviewRun(ReaderPath,ReaderSHA,KeeperRoot,preceding,day.AddDays(-1),juneId,initial.Club,true);
        keeperCurrent=new ReviewRun(ReaderPath,ReaderSHA,KeeperRoot,source,day,juneId,initial.Club,true);
        Log.LogInfo($"KEEPER checking consecutive local saves {day:yyyy-MM-dd}.");
    }
    void CheckIntakePair(ReviewRun previous,ReviewRun current) {
        bool Stable()=>KeeperContext() && keeperDay==day && current.Day==day && KeeperEnabled() &&
            File.GetLastWriteTimeUtc(current.Source)==keeperSeen;
        if(!Stable() || !ReviewRun.Trusted(current.Source,current.Hash) ||
           !ReviewRun.Trusted(previous.Source,previous.Hash))return;
        previous.Result();current.Result();
        var before=previous.Observation();
        var data=current.Technical();
        var today=data.Today;
        var hints=today.Preview(before,-1).Where(x=>x.Date==day).ToArray();
        int applied=0;
        foreach(var clubHints in hints.GroupBy(h=>h.Parent)) {
            int parent=clubHints.Key;
            var receipt=Path.Combine(KeeperRoot,$"{day.Year}-{parent}.attempted");
            if(File.Exists(receipt) || !Stable())continue;
            var family=today.Snapshot.Families[parent];
            ClubLists.School? school;
            if(!cachedSchools!.TryGetValue(parent,out school)) {
                var other=db!.Schools(calendar:new(){{parent,family.Club}});
                if(!other.TryGetValue(parent,out school))continue;
            }
            if(family.Teams.Count!=school.Sides.Count || family.Teams.Any(t=>
                !school.Sides.TryGetValue(t.Key,out var side) || side.Id!=t.Value))continue;
            var members=db!.Members(school);
            var group=IntakeDay.Compare(before,today,parent,-1,members);
            if(group==null || clubHints.Any(h=>h.Count!=group.Arrivals.Length))continue;
            // No facility to allocate an extra person in this adapter. No
            // queued request. Do not retry with another player on any error.
            var plans=data.Fallback(group,ExtraPlace.Unavailable);
            if(plans.Length==0 || !plans.Select(p=>(p.Id,p.PA,p.CA))
                .SequenceEqual(clubHints.Select(h=>(h.Id,h.PA,h.CA))) || !Stable())continue;
            using var log=new StreamWriter(new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
            log.WriteLine($"{day:yyyyMMdd} {parent} covered={group.CoveredKeepers} {previous.Hash} {current.Hash}");
            db.ApplyKeeperProfiles(school,members,group,plans,Stable);
            foreach(var plan in plans) {
                log.WriteLine($"APPLIED {plan.Id} CA={plan.CA} PA={plan.PA} {Convert.ToHexString(plan.Result.Skills)}");
                Log.LogInfo($"KEEPER confirmed parent={parent} arrivals={group.Arrivals.Length} slot={plan.Id} CA={plan.CA} PA={plan.PA}.");
            }
            applied+=plans.Length;
        }
        Log.LogInfo($"KEEPER teams={today.Snapshot.Families.Count} same-day={hints.Length} applied={applied}.");
    }
}
