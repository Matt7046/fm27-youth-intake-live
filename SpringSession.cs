namespace ColorsDev.FM27.YouthIntakeLive;

// A single ordinary save supplies the seasonal calendar and known identities.
// Daily observations are value snapshots, not game saves. A missing day is
// never reconstructed and no request is queued for a later player.
public sealed partial class Plugin {
    ReviewRun? springReader;
    IntakeObservation? springCalendar;
    SpringDay? lastSpring;
    Dictionary<int,ClubLists.School>? springClubs;
    int springYear,skipSpring;
    long springStart,nextObservation;
    bool springDone;
    int intakePending,intakeApplied;
    void ClearSpring() {
        springReader?.Dispose();springReader=null;
        springCalendar=null;lastSpring=null;springClubs=null;
        springYear=skipSpring=0;springDone=false;springStart=nextObservation=0;
    }
    bool SpringEnabled() {
        if(!career || blocked || !juneSession || juneSlot?.Registered!=approved ||
           !managerKnown || managerChanged || initial==null || !CareerContext() ||
           checkRecovery || season.Mode!=Mode.Annual || db==null || cachedSchools?.Count!=Academy.All.Length ||
           liveHuman is not >0 || sessionId is not >0 || File.Exists(StopFile))return false;
        string flag=Path.Combine(juneFolder,"keeper-096.test");
        return ReviewRun.Regular(flag) && new FileInfo(flag).Length<=16 && File.ReadAllText(flag).Trim()=="spring";
    }
    bool SpringStop(int year) => SpringEnabled() && skipSpring!=year && (springYear!=year || !springDone);
    bool ReadyForSpring()=>SpringEnabled() && trip==null && Idle() && control!=null &&
        control.m_gameManagersOnClient.Value==1 && season.Active==(active!=null) &&
        JuneReview.VerifiedJob(initial!,job,managerKnown,selected);
    bool StartCalendar() {
        var current=juneSlot!.Value;
        // A reloaded rotation slot is evidence only for that slot or a later
        // main save seen in this very session. Never borrow a future branch.
        foreach(var label in new[]{current.Registered,current.FileName}.Distinct()) {
            var file=Path.Combine(Games,label);
            if(!ReviewRun.Regular(file) || (label!=current.FileName && File.GetLastWriteTimeUtc(file)<=juneLoaded))continue;
            var saved=SaveSummary.Load(file,out var id);
            bool restart=SpringDay.Restart(saved.Date,day,initial!.Date,label==current.FileName);
            if((!SpringDay.Calendar(saved.Date,day) && !restart) || saved.Date<new DateTime(day.Year-1,8,1) || id!=juneId ||
               saved.Club!=initial.Club || saved.Unemployed!=initial.Unemployed)continue;
            if(restart)Log.LogInfo($"SPRING loaded reference {day:yyyy-MM-dd}. No retrospective change.");
            springReader=new ReviewRun(ReaderPath,ReaderSHA,KeeperRoot,file,saved.Date,juneId,initial.Club,true,true);
            springStart=Environment.TickCount64;
            Log.LogInfo($"SPRING reading calendar {saved.Date:yyyy-MM-dd} for {day.Year}.");
            return true;
        }
        throw new InvalidDataException("A local save for this season was not available");
    }
    bool ObserveSpringBreak() {
        if(!SpringDay.Window(day) || skipSpring==day.Year || lastSpring?.Date==day ||
           springYear==day.Year && springDone)return true;
        try {
            if(!ReadyForSpring())return true;
            if(springYear!=day.Year) {ClearSpring();springYear=day.Year;}
            if(springCalendar==null) {
                if(springReader==null){ StartCalendar();return false; }
                if(springReader.Pending) {
                    if(Environment.TickCount64-springStart>90000)throw new TimeoutException("Spring reader");
                    return false;
                }
                springCalendar=springReader.Spring();
                springReader.Dispose();springReader=null;
                var all=springCalendar.Snapshot.Families.ToDictionary(p=>p.Key,p=>p.Value.Club);
                springClubs=db!.Schools(calendar:all);
                Log.LogInfo($"SPRING calendar={springClubs.Count}/{all.Count} known={springCalendar.Known.Count}.");
            }
            var stamp=day;
            int actor=liveHuman!.Value,session=sessionId!.Value;
            var protect=JuneReview.Protected(selected,initial!.Unemployed,cachedSchools!,initial.Club);
            if(!protect.HasValue)throw new InvalidDataException("Unknown protected club");
            bool Stable()=>stamp==day && actor==liveHuman && session==sessionId && ReadyForSpring() &&
                protect==JuneReview.Protected(selected,initial.Unemployed,cachedSchools!,initial.Club);
            if(!Stable())return true;
            var prior=lastSpring;
            var now=db!.ObserveSpring(day,springCalendar,springClubs!,prior?.Facts.Known??springCalendar.Known);
            if(!Stable())return true;
            lastSpring=now;
            bool Eligible(int id)=>id!=YouthBalance.SanMarinoAcademy &&
                !JuneReview.InScope(springClubs![id].A,protect.Value) &&
                !springClubs[id].Sides.Values.Any(s=>s.Id==selected);
            int groups=0,applied=0;
            if(prior!=null && prior.Date==day.AddDays(-1)) {
                foreach(var parent in now.Teams.Keys.Where(Eligible).OrderBy(n=>n)) {
                    var receipt=Path.Combine(KeeperRoot,$"{day.Year}-{parent}.attempted");
                    if(File.Exists(receipt))continue;
                    var group=now.Fresh(prior,parent,protect.Value);
                    if(group==null)continue;
                    groups++;
                    // This adapter has no additional-person API. No request is pending.
                    var choices=now.Data.Fallback(group,ExtraPlace.Unavailable);
                    if(choices.Length==0) {
                        Log.LogWarning($"SPRING held parent={parent} day={stamp:yyyy-MM-dd} sample or ratings unavailable.");
                        continue;
                    }
                    if(!Stable() || !Eligible(parent))throw new InvalidDataException("Context changed on intake day");
                    using var log=new StreamWriter(new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
                    log.WriteLine($"{day:yyyyMMdd} {parent} covered={group.CoveredKeepers} previous={prior.Date:yyyyMMdd}");
                    foreach(var p in group.Arrivals)log.WriteLine($"IN {p.Id} {p.Ability} {p.Potential} {p.Born:yyyyMMdd} {p.Goalkeeping}");
                    db.ApplyKeeperProfiles(springClubs![parent],now.Teams[parent],group,choices,Stable);
                    foreach(var choice in choices) {
                        log.WriteLine($"APPLIED {choice.Id} CA={choice.CA} PA={choice.PA} {Convert.ToHexString(choice.Result.Skills)}");
                        Log.LogInfo($"SPRING confirmed {stamp:yyyy-MM-dd} parent={parent} arrivals={group.Arrivals.Length} slot={choice.Id} CA={choice.CA} PA={choice.PA}.");
                    }
                    applied+=choices.Length;
                }
            }
            int pending=now.Teams.Keys.Count(n=>Eligible(n) && now.NeedsVisit(n));
            intakePending=pending;intakeApplied=applied;
            springDone=pending==0 || day>=SpringDay.Last(day.Year);
            if(Cycle.JulyTrial && springDone && pending>0)
                Log.LogWarning($"JULY intake ended with {pending} uncovered families. No speculative conversion.");
            Log.LogInfo($"SPRING {stamp:yyyy-MM-dd} tracked={now.Teams.Count} uncovered-awaiting={pending} groups={groups} applied={applied}.");
            return true;
        } catch(Exception e) {
            springReader?.Dispose();springReader=null;skipSpring=day.Year;
            Log.LogWarning("SPRING suspended for "+skipSpring+" "+e.Message);
            return true;
        }
    }
    void ObserveOrdinarySpring(long now) {
        if(Cycle.JulyTrial) {
            try {ManualIntakeFrame(now);}
            catch(Exception e) {
                intakeSkipped=day;
                CloseIntake();
                Log.LogWarning("INTAKE dialog interrupted "+e);
            }
            return;
        }
        if(split!=null || trip!=null || now<nextObservation || !SpringDay.Window(day) ||
           !Idle() || !SpringStop(day.Year))return;
        nextObservation=now+800;
        ObserveSpringBreak();
    }
}
