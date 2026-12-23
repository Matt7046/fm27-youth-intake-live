using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using TypedValue=SI.Core.TypedValue;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

[BepInPlugin(Id,"Youth Intake Live","0.16.1")]
public sealed partial class Plugin : BasePlugin
{
    const string Id="tech.colorsdev.fm27.youth-intake-live";
    static Plugin? plugin;
    Harmony? hooks;
    ClubLists? db;
    ContinueManagerModule? control;
    DateTime day;
    long inter, nextCheck, idleSince;
    int attempts;
    int? selected;
    ClubLists.Entry[]? active;
    Season season=new();
    HashSet<int> baseline=new();
    bool blocked, managerKnown, checkRecovery, confirmedUnemployed;
    Job job;
    bool trial,pendingTrial,inTick;
    bool career,pendingCareer;
    int? careerHuman,careerSession;
    long nextBind;
    SaveSummary? initial;
    bool matchedManager,managerChanged;
    GameWorldTabsAndBookmarksModule? tabs;
    string lastFlow="";
    string session="",last="",approved="",pending="";
    static string ArmFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.once");
    static string StopFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.stop");
    static string AnnualFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.annual");
    static string TrialFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.trial");
    static string CareersFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.careers");
    string RecoveryFile=>career?CareersFile+"."+approved+".season":
        trial?TrialFile+"."+approved+".season":Path.Combine(Paths.ConfigPath,"YouthIntakeLive.season");
    static string Games=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Sports Interactive","Football Manager 27","games");

    public override void Load()
    {
        plugin=this;
        hooks=new Harmony(Id);
        try {
            void After(Type t,string name,string handler) => hooks.Patch(
                AccessTools.Method(t,name)??throw new MissingMethodException(name),
                postfix:new HarmonyMethod(AccessTools.Method(typeof(Plugin),handler)));
            After(typeof(NewGenPortraitManager),"ProcessDateChange",nameof(OnDay));
            After(typeof(ContinueManagerModule),"OnGameProcessingChanged",nameof(Flow));
            After(typeof(ContinueManagerModule),"UpdateContinueState",nameof(Flow));
            After(typeof(ContinueManagerModule),"OnGameSavingChanged",nameof(Flow));
            After(typeof(ContinueManagerModule),"OnGameWaitingChanged",nameof(Flow));
            After(typeof(ContinueManagerModule),"OnIsOnHolidayChanged",nameof(Flow));
            After(typeof(ContinueManagerModule),"Deactivate",nameof(Leave));
            After(typeof(GameWorldTabsAndBookmarksModule),"OnHumanTeamSet",nameof(Manager));
            After(typeof(GameWorldTabsAndBookmarksModule),"OnHumanJobState",nameof(JobChanged));
            After(typeof(GameWorldTabsAndBookmarksModule),"OnPanelReady",nameof(PanelReady));
            hooks.Patch(AccessTools.Method(typeof(Bindings),"Update",Type.EmptyTypes),
                postfix:new HarmonyMethod(AccessTools.Method(typeof(Plugin),nameof(Frame))));
            // An unrecognised load can still be armed explicitly for this session.
            try {
                hooks.Patch(AccessTools.Method(typeof(LoadGameHandlerModule),"StartLoadingSave",new[]{typeof(SI.Core.Record)})
                    ??throw new MissingMethodException("StartLoadingSave"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Loading)));
            } catch(Exception e) { Log.LogWarning("Named start unavailable. Session mode only. "+e.Message); }
            WatchMovements(hooks);
            try {
                After(typeof(SaveGameHandlerModule),"SaveGameCallback",nameof(JuneSaveAs));
                juneHooks=true;
            } catch(Exception e) { Log.LogWarning("June save events unavailable. "+e.Message); }
            WatchHolidayOptions(hooks);
            WatchProfileTabs(hooks);
            try { After(typeof(ContinueManagerModule),"GoingOrReturningFromHolidayEvent",nameof(HolidayChange)); }
            catch(Exception e) { Log.LogWarning("Holiday events not available. "+e.Message); }
            Log.LogInfo("Monitoring. Waiting for an approved local career or trial.");
        } catch(Exception e) { hooks.UnpatchSelf(); Log.LogError(e); }
    }

    static void CollectNames(SI.Core.Record record,List<string> names,int depth=0) {
        if (depth>1 || record==null || record.Count>128) return;
        foreach (var item in record) {
            var value=item.Value;
            if (value==null) continue;
            string type=value.DataType?.FullName??"";
            if (type=="System.String") names.Add(value.AsString()??"");
            if (type=="SI.Core.Record") CollectNames(value.Get<SI.Core.Record>(),names,depth+1);
        }
    }
    static void Loading(SI.Core.Record __0) {
        if (plugin is not {} p) return;
        p.Forget("Load requested");
        try {
            var names=new List<string>();
            CollectNames(__0,names);
            var matches=new List<(string name,bool trial)>();
            foreach (string config in new[]{TrialFile,AnnualFile}) {
                if (!File.Exists(config)) continue;
                foreach(string line in File.ReadLines(config).Take(16)) {
                    string name=line.Trim();
                    if (Cycle.MatchesFile(name,name) && names.Any(candidate=>Cycle.MatchesFile(name,candidate) &&
                        (!Path.IsPathRooted(candidate) ||
                         string.Equals(Path.GetDirectoryName(Path.GetFullPath(candidate)),Games,StringComparison.OrdinalIgnoreCase))))
                        matches.Add((name,config==TrialFile));
                }
            }
            SaveRotation? rotation=File.Exists(CareersFile)
                ? SaveRotation.Resolve(File.ReadLines(CareersFile).Take(128),names,Games) : null;
            if (matches.Count+(rotation.HasValue?1:0)!=1) {
                p.Log.LogInfo("Unrecognised or ambiguous save. Monitor only."); return;
            }
            var (file,pilot)=rotation is {} slot ? (slot.Registered,false) : matches.Single();
            var info=rotation?.ReadSummary(Games) ?? SaveSummary.Load(Path.Combine(Games,file));
            if (rotation is {} loaded) p.Log.LogInfo($"CAREER rotation slot={loaded.Slot} date={info.Date:yyyy-MM-dd}.");
            p.initial=info;
            p.pending=file;
            p.pendingTrial=pilot;
            p.pendingCareer=rotation.HasValue;
            p.ArmJune(rotation);
            p.Log.LogInfo($"Local summary {info.Date:yyyy-MM-dd} club={info.Club} trial={pilot}. Waiting for live manager.");
        } catch(Exception e) { p.Warn("Cannot verify local save. Monitor only. "+e.Message); }
    }

    static void OnDay(GameDate __0) {
        if (plugin is not {} p) return;
        try {
            var when=GameDate.ToDateTime(__0);
            var d=new DateTime(when.Year,when.Month,when.Day);
            Calendar(p,d);
        } catch(Exception e) { p.Warn("Calendar "+e.Message); }
    }
    static void Calendar(Plugin p,DateTime d) {
        if (p.day==d || d.Year<2026) return;
        if (p.day>d) p.Forget("Time reversed");
        if (p.pending.Length!=0 && p.initial!=null) {
            if (d<p.initial.Date || (d-p.initial.Date).TotalDays>1) {
                p.Forget("Calendar differs from loaded file. Monitor only.");
                return;
            }
            p.approved=p.pending; p.pending="";
            p.career=p.pendingCareer; p.pendingCareer=false;
            p.julyTest=File.Exists(JulyFile) && File.ReadLines(JulyFile).Any(line=>Cycle.MatchesFile(line.Trim(),p.approved));
            p.holidayEnabled=p.pendingTrial && File.Exists(HolidayFile) &&
                File.ReadLines(HolidayFile).Take(16).Any(line=>Cycle.MatchesFile(line.Trim(),p.approved));
            if (p.holidayEnabled) p.Log.LogInfo($"Holiday stops enabled for this test. March=true July={p.julyTest}.");
            if (p.julyTest) p.Log.LogInfo("July promotions enabled.");
            p.trial=p.pendingTrial; p.pendingTrial=false;
            p.season.Mode=p.career?Mode.Monitor:Mode.Annual;
            p.checkRecovery=File.Exists(p.RecoveryFile);
            p.Log.LogInfo(p.career?"CAREER verifying roster identities before activation.":"Annual mode for approved save.");
        }
        if (p.day!=default && p.day.Year==d.Year && p.day.Month==3 && p.day.Day<=15 &&
            (d.Month>3 || d.Day>15) && p.season.Mode==Mode.Annual && !p.season.Active && p.season.CompletedYear<d.Year)
            p.Log.LogWarning("No verified idle window for the March intake. No order changes made.");
        if (p.julyTest && Graduation.Due(p.day) && !p.julyChecked)
            p.Log.LogWarning("July 2 passed without a verified idle window. No late changes.");
        if (p.day.Year!=d.Year && !p.season.Active) {
            p.ResetJuly();
            p.attempts=0;
            p.inter=0;
            p.session="";
        }
        p.day=d;
        p.intakeVerified=default;
        p.nextCheck=p.idleSince=0;
        if (p.holidayEnabled && d.Month==7 && d.Day<=4)
            p.Log.LogInfo($"HOLIDAY date={d:yyyy-MM-dd} trip={p.trip!=null} flags={p.control?.m_gameStateFlags}");
        if (d.Month is 3 or 4 || p.active!=null || (p.julyTest && d.Month==7 && d.Day<=3))
            p.Log.LogInfo($"Calendar {d:yyyy-MM-dd}");
        p.Boundary("date");
    }

    static void Flow(ContinueManagerModule __instance) {
        if (plugin is not {} p) return;
        p.control=__instance;
        try {
            if (p.holidayEnabled && p.trip==null && (__instance.m_gameStateFlags & Flags.OnHoliday)!=0)
                p.BeginHoliday();
            p.Boundary("flow");
        } catch(Exception e) { p.Warn("Flow "+e.Message); }
    }
    static void Leave(ContinueManagerModule __instance) {
        if (plugin is {} p && p.control?.Pointer==__instance.Pointer) {
            p.control=null;
            p.idleSince=0;
        }
    }
    static void PanelReady(Panel __0) {
        if (plugin is not {} p || __0==null) return;
        try {
            var id=__0.PanelID?.name ?? "";
            if (id.StartsWith("LoadGameLoadingScreen")) {
                string requested=p.pending;
                bool pilot=p.pendingTrial;
                bool explicitCareer=p.pendingCareer;
                var start=p.initial;
                p.Forget(id);
                p.pending=requested;
                p.pendingTrial=pilot;
                p.pendingCareer=explicitCareer;
                p.initial=start;
            } else if (id.StartsWith("MainMenuScreen")) p.Forget(id);
        } catch(Exception e) { p.Warn(e.Message); }
    }
    void Forget(string why) {
        ClearJune();
        profileIndex=null;
        if (active!=null) Log.LogWarning("Previous test session ended while order was temporary. No further writes to old data.");
        inter=0; control=null; day=default; nextCheck=idleSince=0; attempts=0; active=null;
        db=null; career=pendingCareer=false; careerHuman=careerSession=null; nextBind=0;
        blocked=checkRecovery=managerKnown=confirmedUnemployed=false;
        trial=pendingTrial=false; lastFlow=""; job=Job.Unknown;
        initial=null; tabs=null; matchedManager=managerChanged=false;
        ResetJuly();
        julyTest=holidayEnabled=false; trip=null; cachedSchools=null; lastCacheAttempt=0;
        measured=intakeVerified=default;
        ClearTripBindings();
        channel=null; liveHuman=null; sessionId=null;
        approved=pending=session=last=""; selected=null; season=new(); baseline.Clear();
        Log.LogInfo("Session cleared "+why);
    }
    static void JobChanged(GameWorldTabsAndBookmarksModule __instance,TypedValue __1) {
        if (plugin is not {} p) return;
        p.tabs=__instance;
        p.job=Job.Unknown;
        p.confirmedUnemployed=false;
        p.idleSince=0;
        try {
            if (__1!=null && !__1.IsNull && !__instance.m_hasNoCurrentManager) {
                p.job=__instance.CurrentHumanJobState switch {
                    HumanJobState.ClubManager=>Job.Club,
                    HumanJobState.NationManager=>Job.Country,
                    HumanJobState.Unemployed=>Job.Unemployed,
                    _=>Job.Unknown
                };
            }
            p.Log.LogInfo($"Manager job {p.job} noManager={__instance.m_hasNoCurrentManager}");
        } catch(Exception e) { p.Warn("Job state "+e.Message); }
    }
    static void Manager(GameWorldTabsAndBookmarksModule __instance,Bindings.Key __0,TypedValue __1) {
        if (plugin is not {} p) return;
        try {
            p.tabs=__instance;
            var raw=__1?.Get();
            p.selected=raw?.TryCast<TeamReference>()?.Index;
            p.managerKnown=raw==null || p.selected.HasValue;
            if (!p.career && p.matchedManager && p.initial!=null &&
                !ManagerCheck.Matches(p.initial,Job.Unknown,p.managerKnown,p.selected)) p.managerChanged=true;
            p.confirmedUnemployed=false;
            p.idleSince=0;
            p.Log.LogInfo("Human team "+(p.managerKnown?p.selected?.ToString()??"none":"unknown"));
        } catch(Exception e) { p.managerKnown=false; p.selected=null; p.Warn(e.Message); }
    }
    void Warn(string message) {
        if (last!=message) Log.LogWarning(message);
        last=message;
    }

    void ReadInitialState() {
        if (initial==null || tabs==null || !managerKnown || control==null || !Idle() ||
            control.m_gameManagersOnClient.Value!=1 || tabs.m_hasNoCurrentManager) return;
        ReadJob();
        Calendar(this,initial.Date);
    }
    void ReadJob() {
        if (tabs==null) return;
        try {
            var actual=tabs.m_currentHumanJobState;
            var applied=tabs.m_appliedHumanJobState;
            Log.LogInfo($"Manager on load actual={(actual.HasValue?actual.Value.ToString():"none")} applied={(applied.HasValue?applied.Value.ToString():"none")} noManager={tabs.m_hasNoCurrentManager}");
            if (tabs.m_hasNoCurrentManager || !actual.HasValue || (applied.HasValue && applied.Value!=actual.Value)) return;
            job=actual.Value switch {
                HumanJobState.ClubManager=>Job.Club,
                HumanJobState.NationManager=>Job.Country,
                HumanJobState.Unemployed=>Job.Unemployed,
                _=>Job.Unknown
            };
        } catch(Exception e) { Warn("Job on load "+e.Message); }
    }
    static void Frame() {
        if (plugin is not {} p || p.blocked || p.inTick) return;
        if (p.day==default) {
            if (p.pending.Length==0 || !p.managerKnown) return;
            try { p.inTick=true; p.ReadInitialState(); }
            catch(Exception e) { p.Warn("Calendar startup "+e.Message); }
            finally { p.inTick=false; }
            if (p.day==default || p.blocked) return;
        }
        if (p.career && p.season.Career==null) {
            try { p.inTick=true; p.BindCareerWhenIdle(); }
            catch(Exception e) { p.blocked=true; p.Warn("CAREER inactive. "+e.Message); }
            finally { p.inTick=false; }
            if(p.season.Career==null || p.blocked) return;
        }
        if (p.holidayEnabled) {
            try { p.inTick=true; p.HolidayFrame(); p.ContinueBreak(); }
            catch(Exception e) { p.CancelBreak("holiday check failed"); p.Warn("Holiday check "+e.Message); }
            finally { p.inTick=false; }
        }
        if (p.juneSession && JuneReview.Due(p.day)) {
            try {p.inTick=true; p.JuneTick();}
            catch(Exception e) {p.juneFinished=p.day; p.Warn("JUNE stopped. "+e.Message);}
            finally {p.inTick=false;}
        }
        bool july=p.julyTest && Graduation.Due(p.day) && p.active==null && !p.checkRecovery;
        if (!july && p.commands.Count>0 && p.day>new DateTime(p.day.Year,7,2)) {
            try { p.VerifyCommands(); } catch(Exception e) { p.Warn(e.Message);p.commands.Clear(); }
        }
        if (!july && !p.season.Active && !p.checkRecovery && !p.season.Window(p.day)) return;
        var now=Environment.TickCount64;
        if (now<p.nextCheck) return;
        p.nextCheck=now+400;
        try { p.inTick=true; if (july) p.JulyTick(now); else p.Tick(now); }
        catch(Exception e) { p.Warn(e.GetType().Name+" "+e.Message); p.nextCheck=now+2500; }
        finally { p.inTick=false; }
    }

    bool Idle() {
        const Flags busy=Flags.Processing|Flags.Saving|Flags.Waiting|
            Flags.Match|Flags.MatchLoading|Flags.AddingHumanManager|Flags.NeedHumanManager;
        var excluded=busy|Flags.OnHoliday|Flags.RunningToDate;
        return control!=null && !control.IsLoading && !control.IsProcessing &&
            (control.m_gameStateFlags & excluded)==0;
    }
    void Boundary(string from) {
        if (!trial || blocked || inTick || day==default || control==null ||
            !(season.Active || season.Window(day) || checkRecovery)) return;
        var flags=control.m_gameStateFlags;
        string state=$"{flags} processing={control.IsProcessing} loading={control.IsLoading}";
        if (state!=lastFlow) {
            Log.LogInfo($"Flow {day:yyyy-MM-dd} {from} {state}");
            lastFlow=state;
        }
    }
    // Store only IDs. No address is reused after a save is loaded.
    void WriteTicket(int protect) {
        if (approved.Length==0) return;
        var ticket=new Ticket(approved,day.Year,protect,baseline.ToArray());
        var temp=RecoveryFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,ticket.Encode());
        File.Move(temp,RecoveryFile,true);
    }
    bool Resume(ClubLists.Entry[] rows) {
        if (!checkRecovery || approved.Length==0 || !File.Exists(RecoveryFile)) return false;
        var ticket=Ticket.Decode(File.ReadAllText(RecoveryFile),approved,day.Year,
            rows.Select(r=>r.Temporary).ToArray());
        if (ticket==null) return false;
        active=rows;
        baseline=new(ticket.Present);
        season.Started(ticket.Year,ticket.Excluded);
        Log.LogInfo($"Resumed verified temporary order from {ticket.Year} excluded={ticket.Excluded}");
        return true;
    }
    void Tick(long now) {
        if (control==null) { Warn("Waiting for ContinueManager"); return; }
        if (!Idle()) { idleSince=0; Warn("Waiting for idle state "+control.m_gameStateFlags); return; }
        if (idleSince==0) { idleSince=now; return; }
        if (now-idleSince<1400) return;
        if (inter==0) {
            if (++attempts>4) { blocked=true; Warn("Database not recognised. Read only until next load."); return; }
            db??=new ClubLists();
            inter=career?cachedSchools![1135].Address:db.Locate();
            Log.LogInfo("Four club records verified. Calendar "+day.ToString("yyyy-MM-dd"));
            session=Guid.NewGuid().ToString("N");
            Log.LogInfo("CPU test session "+session);
        }
        var rows=db!.Snapshot(inter);
        if (active==null && rows.Any(x=>x.Temporary) && !Resume(rows)) {
            Warn("Reordered lists without a matching ticket. No write. Check the game before saving.");
            blocked=true; return;
        }
        checkRecovery=false;
        if (active!=null && !active.SequenceEqual(rows)) {
            Warn("List changed since activation. No write. Check the game before saving.");
            return;
        }
        int managers=control.m_gameManagersOnClient.Value;
        int protect=season.Protection(selected);
        bool unassigned=selected is null or <0;
        bool cancel=File.Exists(StopFile);
        int year=active!=null?season.ActiveYear:day.Year;
        Counts[] counts;
        try {
            counts=rows.Select(r=>db.Count(r,year,active!=null?baseline:null)).ToArray();
        } catch(Exception e) when (active!=null) {
            // A roster read problem must never trap the club in the changed order.
            Warn("Roster check failed. Restoring verified club order. "+e.Message);
            cancel=true;
            counts=new Counts[rows.Length];
        }
        string report=string.Join(" ",rows.Select((r,i)=>$"{r.F.Name}={counts[i].U18}/{counts[i].U20}"));
        string context=control.m_currentHumanTeamContextType.ToString();
        string status=$"{day:yyyy-MM-dd} context={context} managers={managers} team={selected} protect={protect} known={managerKnown} mode={season.Mode} idle U18/U20 {report} temporary={active!=null}";
        if (last!=status) Log.LogInfo(status);
        last=status;
        if (active==null && season.Window(day) && !cancel && managerKnown && managers==1 &&
            session.Length==32 && File.Exists(ArmFile)) {
            string key=session+" "+(unassigned?"unemployed":protect.ToString());
            string cmd=File.ReadAllText(ArmFile).Trim();
            if (cmd==key || cmd==key+" annual") {
                season.Mode=cmd==key?Mode.Once:Mode.Annual;
                File.Delete(ArmFile);
                Log.LogInfo($"Explicit {season.Mode} activation accepted.");
                if (unassigned) confirmedUnemployed=true;
            }
        }
        var effectiveJob=job;
        bool managerPresent=tabs!=null && !tabs.m_hasNoCurrentManager && managerKnown;
        if (career) {
            managerPresent=managerPresent && CareerContext();
            effectiveJob=unassigned?Job.Unemployed:Job.Club;
        } else if (initial!=null && !managerChanged && !confirmedUnemployed) {
            bool agrees=ManagerCheck.Matches(initial,job,managerPresent,selected);
            if (agrees) {
                effectiveJob=initial.Unemployed?Job.Unemployed:Job.Club;
                if (!matchedManager) Log.LogInfo($"Confirmed local summary against live manager job={effectiveJob} club={initial.Club} team={selected}.");
                matchedManager=true;
            } else {
                if (active==null) { Warn("Manager differs from summary. No activation."); return; }
                managerPresent=false;
            }
        }
        bool known=ManagerCheck.Ready(effectiveJob,managerPresent,selected,confirmedUnemployed);
        if (active==null && !known) return;
        var action=season.PlanFor(day,Idle(),cancel,managers,known,selected,counts);
        if (!Idle()) return;
        if (action==Plan.Observe) {
            // The four lists and the current intake have been checked. If not
            // enough contracts have arrived on 26 March, recheck on 1 April.
            if (active!=null && season.Active && !cancel && known && managers==1 &&
                season.Excluded==protect && day.Month==3 && day.Day==26) intakeVerified=day;
            return;
        }
        int exclude=season.Active?season.Excluded:protect;
        if (action==Plan.Prepare) {
            baseline=db.RosterIds(rows);
            Log.LogInfo($"Baseline for {day.Year} recorded {baseline.Count} distinct player IDs.");
            WriteTicket(exclude);
            if (!Idle()) return;
        }
        try {
            var swapped=db.Exchange(rows,exclude);
            if (action==Plan.Prepare) {
                active=swapped;
                season.Started(day.Year,exclude);
            } else {
                active=null;
                season.Restored();
                baseline.Clear();
            }
            string orders=string.Join(" ",swapped.Select(r=>r.F.Name+"="+(r.Temporary?"B/18/20":"B/20/18")));
            intakeVerified=action==Plan.Cancel?default:day;
            Log.LogInfo($"VERIFIED {action} {day:yyyy-MM-dd} {orders} U18/U20 {report} excluded={exclude} mode={season.Mode} job={effectiveJob}");
        } catch(Exception e) {
            blocked=true;
            Log.LogError("Stopped. Reload the clean test copy if necessary. "+e);
        }
    }
    public override bool Unload() {
        if (active!=null) { Log.LogWarning("Temporary order active. Use the stop flag at idle before unloading."); return false; }
        hooks?.UnpatchSelf();
        plugin=null;
        return true;
    }
}
