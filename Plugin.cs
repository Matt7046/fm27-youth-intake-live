using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using TypedValue=SI.Core.TypedValue;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

[BepInPlugin(Id,"Youth Intake Live","0.21.1")]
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
    int seenOrders;
    HashSet<int>? earlyIds;
    int earlyYear;
    // Include the day before the configured date when the game exposes it.
    // These are IDs only, and the snapshot never changes team order.
    void CaptureBeforeIntake() {
        if(!Cycle.Dynamic || day.Month!=7 || day.Day!=14 ||
           !career || !CareerContext() || active!=null || checkRecovery ||
           db==null || inter==0 || File.Exists(StopFile))return;
        if(earlyYear==day.Year) {
            if(CompareReference && Idle()) CompareIdleReference(db);
            return;
        }
        if(!Idle()) {
            if(ProcessingTrial) CaptureProcessingReference(db);
            return;
        }
        var rows=db.Snapshot(inter);
        if(rows.Any(r=>r.Temporary))return;
        var ids=db.RosterIds(rows);
        if(!Idle() || ids.Count==0 || !rows.SequenceEqual(db.Snapshot(inter)))return;
        SetIntakeReference(ids, "idle");
    }
    void SetIntakeReference(HashSet<int> ids, string source) {
        earlyIds=ids;earlyYear=day.Year;
        referenceWasProcessing=source=="processing";
        ClearProcessingReference();
        Log.LogInfo($"Intake reference {day:yyyy-MM-dd} identities={ids.Count} source={source}.");
    }
    bool blocked, managerKnown, checkRecovery, confirmedUnemployed;
    Job job;
    bool trial,pendingTrial,inTick;
    bool career;
    SaveRotation? pendingRotation;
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
            WatchFirstSave(hooks);
            WatchMovements(hooks);
            try {
                After(typeof(SaveGameHandlerModule),"SaveGameCallback",nameof(JuneSaveAs));
                juneHooks=true;
            } catch(Exception e) { Log.LogWarning("June save events unavailable. "+e.Message); }
            WatchHolidayOptions(hooks);
            WatchContinue(hooks);
            WatchProcessingProbe(hooks);
            WatchRestorationCard(hooks);
            WatchProfileTabs(hooks);
            try { After(typeof(ContinueManagerModule),"GoingOrReturningFromHolidayEvent",nameof(HolidayChange)); }
            catch(Exception e) { Log.LogWarning("Holiday events not available. "+e.Message); }
            Log.LogInfo("Monitoring. Waiting for an approved local career or trial.");
            StartUpdateChecks();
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
            if (names.Any(candidate=>Cycle.MatchesFile(IntakeLabSave,candidate))) {
                string path=Path.Combine(Games,IntakeLabSave);
                if (matches.Count!=0 || ReviewRun.Digest(path)!=IntakeLabDigest) {
                    p.Warn("INTAKE LAB: diagnostic copy did not match.");
                    return;
                }
                matches.Add((IntakeLabSave,true));
            }
            if (names.Any(candidate=>Cycle.MatchesFile(EarlyOrderSave,candidate))) {
                string path=Path.Combine(Games,EarlyOrderSave);
                if (matches.Count!=0 || ReviewRun.Digest(path)!=EarlyOrderDigest) {
                    p.Warn("EARLY ORDER: diagnostic copy did not match.");
                    return;
                }
                matches.Add((EarlyOrderSave,true));
            }
            SaveRotation? rotation=File.Exists(CareersFile)
                ? SaveRotation.Resolve(File.ReadLines(CareersFile).Take(128),names,Games) : null;
            rotation ??= ResolveSavedBranch(names);
            if (matches.Count+(rotation.HasValue?1:0)!=1) {
                if (matches.Count==0 && !rotation.HasValue && __0!=null)p.OfferLoadedSave(__0);
                if (p.offer==null)p.Log.LogInfo("Unrecognised or ambiguous save. Monitor only.");
                return;
            }
            var (file,pilot)=rotation is {} slot ? (slot.Registered,false) : matches.Single();
            var info=rotation?.ReadSummary(Games) ?? SaveSummary.Load(Path.Combine(Games,file));
            if (rotation is {} loaded) p.Log.LogInfo($"CAREER rotation slot={loaded.Slot} date={info.Date:yyyy-MM-dd}.");
            p.initial=info;
            p.pending=file;
            p.pendingTrial=pilot;
            p.pendingRotation=rotation;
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
            p.career=p.pendingRotation.HasValue;
            p.reload=ReloadCheck.ForLoad(p.career,File.Exists(StopFile));
            if (!p.ProcessingProbe) p.ArmJune(p.pendingRotation);
            p.pendingRotation=null;
            p.julyTest=File.Exists(JulyFile) && File.ReadLines(JulyFile).Any(line=>Cycle.MatchesFile(line.Trim(),p.approved));
            p.holidayEnabled=p.pendingTrial && File.Exists(HolidayFile) &&
                File.ReadLines(HolidayFile).Take(16).Any(line=>Cycle.MatchesFile(line.Trim(),p.approved));
            if (p.holidayEnabled) p.Log.LogInfo($"Holiday stops enabled for this test. IntakeMonth={Cycle.IntakeMonth} July={p.julyTest}.");
            if (p.julyTest) p.Log.LogInfo("July promotions enabled.");
            p.trial=p.pendingTrial; p.pendingTrial=false;
            p.season.Mode=p.career?Mode.Monitor:Mode.Annual;
            p.checkRecovery=File.Exists(p.RecoveryFile);
            p.Log.LogInfo(p.career?"CAREER verifying roster identities before activation.":"Annual mode for approved save.");
        }
        if (!p.SingleIntakeTrial && d.Year>=2027 && p.day.Year==d.Year && p.day<=new DateTime(d.Year,Cycle.IntakeMonth,Cycle.LastPreparationDay) &&
            d>new DateTime(d.Year,Cycle.IntakeMonth,Cycle.LastPreparationDay) && p.season.Mode==Mode.Annual &&
            !p.season.Active && p.season.CompletedYear<d.Year)
            p.Log.LogWarning("Intake preparation window passed without a change of order.");
        if (!p.SingleIntakeTrial && p.julyTest && Graduation.Due(p.day) && !p.julyChecked)
            p.Log.LogWarning("July 2 passed without a verified idle window. No late changes.");
        if (p.day.Year!=d.Year && !p.season.Active) {
            p.ResetJuly();
            p.attempts=0;
            p.inter=0;
            p.session="";
        }
        p.day=d;
        p.ClearProcessingReference();
        p.ClearProcessingReview();
        p.dateChangeReference=null;
        p.intakeVerified=default;
        p.nextCheck=p.idleSince=0;
        if (p.holidayEnabled && d.Month==7 && d.Day<=4)
            p.Log.LogInfo($"HOLIDAY date={d:yyyy-MM-dd} trip={p.trip!=null} flags={p.control?.m_gameStateFlags}");
        if ((Cycle.JulyTrial?d.Month==7:d.Month is 3 or 4) || p.active!=null || (p.julyTest && d.Month==7 && d.Day<=3))
            p.Log.LogInfo($"Calendar {d:yyyy-MM-dd}");
        p.Boundary("date");
        p.TraceProcessing("data", p.control);
        p.SampleComparisonOnDateChange();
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
            p.ReleaseRestorationCard("continue screen deactivated");
            p.processingCardPanel=null;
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
                var rotation=p.pendingRotation;
                var start=p.initial;
                var loadedOffer=p.offer is {Loaded:true}?p.offer:null;
                p.Forget(id);
                if (loadedOffer!=null) {
                    p.offer=loadedOffer;
                    p.lastSetupSource=loadedOffer.File;
                    p.offered=true;
                }
                p.pending=requested;
                p.pendingTrial=pilot;
                p.pendingRotation=rotation;
                p.initial=start;
            } else if (id.StartsWith("MainMenuScreen")) p.Forget(id);
            else p.statusPanel=__0;
        } catch(Exception e) { p.Warn(e.Message); }
    }
    void Forget(string why) {
        ClearEarlyOrderLab();
        ClearSingleIntake();
        ClearStatusButton();
        ReleaseRestorationCard("career changed");
        processingCardPanel=null;
        ResetOffer(why);
        ClearReload();
        ResetIntake();ClearSpring();ClearKeeper();keeperSeen=default;keeperPoll=0;
        holidayBoundary=null;
        holidayMoveSample=null;
        ClearProcessingReference();
        ClearProcessingReview();
        comparedReferenceDate=default;referenceWasProcessing=false;dateChangeReference=null;
        ClearJune();
        profileIndex=null;
        if (active!=null) Log.LogWarning("Previous test session ended while order was temporary. No further writes to old data.");
        inter=0; control=null; day=default; nextCheck=idleSince=0; attempts=0; active=null;
        db=null; career=false; pendingRotation=null; careerHuman=careerSession=null; nextBind=0;
        blocked=checkRecovery=managerKnown=confirmedUnemployed=false;
        trial=pendingTrial=false; lastFlow=""; job=Job.Unknown;
        initial=null; tabs=null; matchedManager=managerChanged=false;
        ResetJuly();
        julyTest=holidayEnabled=false; trip=null; cachedSchools=null; lastCacheAttempt=0;
        measured=intakeVerified=default;
        ClearTripBindings();
        channel=null; liveHuman=null; sessionId=null;
        approved=pending=session=last=""; selected=null; season=new(); baseline.Clear(); seenOrders=earlyYear=0; earlyIds=null;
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
            var snapshot=actual.Value switch {
                HumanJobState.ClubManager=>Job.Club,
                HumanJobState.NationManager=>Job.Country,
                HumanJobState.Unemployed=>Job.Unemployed,
                _=>Job.Unknown
            };
            // FM can still expose 0 in both snapshot fields after a definite job event.
            // The event and the career reset invalidate this value when the manager changes.
            if(snapshot!=Job.Unknown)job=snapshot;
        } catch(Exception e) { Warn("Job on load "+e.Message); }
    }
    static void Frame() {
        if (plugin is not {} p || p.inTick) return;
        p.UpdateStatusButton();
        p.ExpireRestorationCard();
        if(p.offer!=null) {
            bool accepted=p.offer.Accepted;
            try { p.inTick=true; p.InitialSaveFrame(); }
            catch(Exception e) {
                p.offer=null; p.Log.LogWarning("SETUP stopped "+e);
                if(accepted)try{p.SetupMessage("Attivazione non confermata. Controlla la copia YIL in Carica partita prima di proseguire.");}catch{}
            }
            finally {p.inTick=false;}
        }
        if(p.reload!=null && (p.blocked || p.season.Career!=null))p.UpdateReload();
        if(p.blocked){p.CloseIntake();return;}
        if (p.day==default) {
            if (p.pending.Length==0 || !p.managerKnown) return;
            try { p.inTick=true; p.ReadInitialState(); }
            catch(Exception e) { p.Warn("Calendar startup "+e.Message); }
            finally { p.inTick=false; }
            if (p.day==default || p.blocked) return;
        }
        if (p.approved==EarlyOrderSave) {
            try { p.inTick=true; p.RunEarlyOrderLab(); }
            finally { p.inTick=false; }
            return;
        }
        if (p.approved==IntakeLabSave) {
            try { p.inTick=true; p.RunIntakeLab(); }
            finally { p.inTick=false; }
            return;
        }
        if (p.career && p.season.Career==null) {
            try { p.inTick=true; p.BindCareerWhenIdle(); }
            catch(Exception e) { p.blocked=true; p.Warn("CAREER inactive. "+e.Message); }
            finally { p.UpdateReload(); p.inTick=false; }
            if(p.season.Career==null || p.blocked) return;
        }
        if(p.savedBranch!=null) {
            try {p.CompleteSavedBranch();}
            catch(Exception e) {
                p.savedBranch=null;
                p.juneSession=false;
                p.saveAsUnverified=true;
                p.Warn("CAREER could not keep YIL active after Save As. "+e.Message);
            }
        }
        if(p.career && (p.saveAsUnverified || p.careerPaused || p.savedBranch!=null))return;
        if (p.ProcessingProbe) {
            p.TraceProcessing("frame", p.control);
            return;
        }
        if (p.HolidayBoundaryTrial || p.HolidayMoveTrial) {
            try {
                if (p.HolidayMoveTrial) p.ProbeHolidayMove();
                else p.ObserveHolidayBoundary();
                p.HolidayFrame();
            } catch (Exception e) {
                p.holidayBoundary=null;
                p.Warn("HOLIDAY BOUNDARY " + e.Message);
            }
            return;
        }
        if (p.holidayEnabled) {
            try { p.inTick=true; p.ObserveHolidayUnemployment(); p.HolidayFrame(); p.ContinueBreak(); }
            catch(Exception e) { p.CancelBreak("holiday check failed"); p.Warn("Holiday check "+e.Message); }
            finally { p.inTick=false; }
        }
        if(Cycle.Dynamic && p.day.Month==7 && p.day.Day==14) {
            try {p.inTick=true; p.CaptureBeforeIntake();}
            catch(Exception e) {p.Warn("Intake reference unavailable "+e.Message);}
            finally {p.inTick=false;}
        }
        if (p.ProcessingReviewTrial && p.season.Active && !p.Idle()) {
            try { p.inTick=true; p.ReviewIntakeDuringProcessing(); }
            catch(Exception e) { p.Warn("Intake processing review unavailable. "+e.Message); }
            finally { p.inTick=false; }
        }
        if(p.pause.Open && (!p.juneSession || !Cycle.JulyTrial))p.CloseIntake();
        if(!p.SingleIntakeTrial && (p.juneSession || p.keeperPrevious!=null)) {
            try { p.inTick=true; p.KeeperTick(); p.ObserveOrdinarySpring(Environment.TickCount64); }
            catch(Exception e) { p.ClearKeeper(); p.keeperSeen=DateTime.MaxValue; p.Warn("KEEPER held. "+e.Message); }
            finally { p.inTick=false; }
        }
        if (p.juneSession && JuneReview.Due(p.day)) {
            try {p.inTick=true; p.JuneTick();}
            catch(Exception e) {p.juneFinished=p.day; p.Warn("JUNE stopped. "+e.Message);}
            finally {p.inTick=false;}
        }
        if(p.returnWatch!=null) {
            try {p.inTick=true; p.ObserveReturns();}
            catch(Exception e) {p.returnWatch=null; p.Warn("U18 follow suspended. "+e.Message);}
            finally {p.inTick=false;}
        }
        bool july=!p.SingleIntakeTrial && p.julyTest && Graduation.Due(p.day) && p.active==null && !p.checkRecovery;
        if (!july && p.commands.Count>0 && p.day>new DateTime(p.day.Year,7,2)) {
            try { p.VerifyCommands(); } catch(Exception e) { p.Warn(e.Message);p.commands.Clear(); }
        }
        if (!july && p.SingleIntakeTrial && !p.checkRecovery) {
            try {
                p.inTick=true;
                p.ObserveSingleKeeperReference();
                p.SingleIntakeTick();
            }
            catch(Exception e) { p.Warn("INTAKE combined could not verify the live roster. "+e.Message); }
            finally { p.inTick=false; }
            return;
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
        var ticket=new Ticket(approved,day.Year,protect,baseline.ToArray(),seenOrders);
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
        baseline=new(ticket.Present);seenOrders=ticket.Seen;
        season.Started(ticket.Year,ticket.Excluded);
        Log.LogInfo($"Resumed verified temporary order from {ticket.Year} excluded={ticket.Excluded}");
        return true;
    }
    void Tick(long now) {
        if (control==null) { Warn("Waiting for ContinueManager"); return; }
        bool cardStop=CanRestoreBehindProcessingCard();
        bool CanRestoreNow()=>Idle() || cardStop && CanRestoreBehindProcessingCard();
        if (!CanRestoreNow()) { idleSince=0; Warn("Waiting for idle state "+control.m_gameStateFlags); return; }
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
        if (!cancel) CompareProcessingReviewAtIdle(counts);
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
        int pendingMask=Cycle.Dynamic && active!=null?Cycle.Mask(rows.Select(r=>r.Temporary)):0;
        var action=season.PlanFor(day,CanRestoreNow(),cancel,managers,known,selected,counts,pendingMask);
        if (cardStop && !Idle() && action!=Plan.Restore) {
            ReleaseRestorationCard("no verified restoration at boundary");
            return;
        }
        if (!CanRestoreNow()) return;
        if (action==Plan.Observe) {
            // The four lists and the current intake have been checked. If not
            // enough contracts have arrived, recheck at the hard restore deadline.
            if (active!=null && season.Active && !cancel && known && managers==1 &&
                season.Excluded==protect && Cycle.Reviews(day.Year).Contains(day)) intakeVerified=day;
            if (restorationCard?.Manual==true) ReleaseRestorationCard("no verified restoration due after manual Continue");
            return;
        }
        int exclude=season.Active?season.Excluded:protect;
        if (action==Plan.Prepare) {
            baseline=Cycle.Dynamic && earlyYear==day.Year && earlyIds!=null ? new(earlyIds):db.RosterIds(rows);
            seenOrders=Cycle.Dynamic?1<<Cycle.Mask(rows.Select(r=>r.F.Parent!=exclude)):0;
            Log.LogInfo($"Baseline for {day.Year} recorded {baseline.Count} distinct player IDs.");
            WriteTicket(exclude);
            if (!Idle()) return;
        }
        try {
            int restoreMask=action==Plan.Restore && Cycle.Dynamic?Cycle.ReadyMask(counts,pendingMask):pendingMask;
            if(Cycle.Dynamic && action!=Plan.Prepare && restoreMask==0)
                throw new InvalidDataException("No matching temporary club to restore.");
            int remaining=pendingMask & ~restoreMask;
            if(remaining!=0) {
                // Older rotating saves can contain any previously verified subset.
                // Persist the permitted order before the synchronous exchange.
                seenOrders|=1<<remaining;
                WriteTicket(exclude);
                if(!CanRestoreNow())return;
            }
            var swapped=db.Exchange(rows,exclude,restoreMask);
            if (action==Plan.Prepare) {
                active=swapped;
                season.Started(day.Year,exclude);
            } else if(remaining!=0) {
                active=swapped;
            } else {
                active=null;
                season.Restored();
                baseline.Clear();
            }
            if(Cycle.Dynamic && action!=Plan.Prepare) {
                string Names(int mask)=>string.Join(",",rows.Where((r,i)=>(mask&(1<<i))!=0).Select(r=>r.F.Name));
                Log.LogInfo($"ORDER {day:yyyy-MM-dd} restored=[{Names(restoreMask)}] pending=[{Names(remaining)}] reason={action}.");
            }
            string orders=string.Join(" ",swapped.Select(r=>r.F.Name+"="+(r.Temporary?"B/18/20":"B/20/18")));
            intakeVerified=action==Plan.Cancel?default:day;
            Log.LogInfo($"VERIFIED {action} {day:yyyy-MM-dd} {orders} U18/U20 {report} excluded={exclude} mode={season.Mode} job={effectiveJob}");
            if ((action==Plan.Restore || action==Plan.RestoreLate && restorationCard?.Manual==true) && restorationCard!=null)
                RecordRestorationUnderCard(cardStop);
        } catch(Exception e) {
            blocked=true;
            Log.LogError("Stopped. Reload the clean test copy if necessary. "+e);
        }
    }
    public override bool Unload() {
        if (active!=null) { Log.LogWarning("Temporary order active. Use the stop flag at idle before unloading."); return false; }
        StopUpdateChecks();
        ReleaseRestorationCard("plugin unloaded");
        ClearReload();
        hooks?.UnpatchSelf();
        plugin=null;
        return true;
    }
}
