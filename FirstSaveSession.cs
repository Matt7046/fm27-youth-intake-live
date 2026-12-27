using BepInEx;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using System.Diagnostics;
using Record=SI.Core.Record;
using DM=SI.Bindable.DialogManager;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string OfferId="ColorsDev.YIL.Activate";
    const string SetupNoticeId="ColorsDev.YIL.Setup";
    static string SetupHash=>typeof(Plugin).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().SingleOrDefault(a=>a.Key=="YILSetupSHA256")?.Value??"";
    static string SetupScript=>Path.Combine(Paths.PluginPath,"YouthIntakeLive","PreparaCarriera.ps1");
    sealed class PendingSetup(FirstSave file, DateTime stamp,bool loaded=false) {
        internal readonly FirstSave File=file;
        internal readonly bool Loaded=loaded;
        internal readonly DateTime Began=stamp;
        internal long When=Environment.TickCount64,Stable;
        internal bool Shown,Accepted,Visible,Reported,Answered;
        internal long Closing;
        internal SaveSummary? Summary;

        internal DateTime Written;
        internal string Digest="";
        internal int? Actor,Session,Team;
    }
    PendingSetup? offer;
    FirstSave? lastSetupSource;
    bool previouslyLoaded,offered;
    LoadGameHandlerModule? loader;
    void WatchFirstSave(Harmony harmony) {
        try {
            void Before(Type t,string name,string handler) => harmony.Patch(
                AccessTools.Method(t,name)??throw new MissingMethodException(name),
                prefix:new HarmonyMethod(AccessTools.Method(typeof(Plugin),handler)));
            Before(typeof(NewGameHandlerModule),"StartNewGameSetup",nameof(NewCareer));
            Before(typeof(NewGameHandlerModule),"SendCreateGameEvent",nameof(NewCareer));
            Before(typeof(LoadGameHandlerModule),"Init",nameof(LoadModule));
            Before(typeof(LoadGameHandlerModule),"Destroy",nameof(UnloadModule));
            Before(typeof(SaveGameHandlerModule),"DoSaveGame",nameof(CaptureSave));
            Before(typeof(SaveGameHandlerModule),"SaveGameCallback",nameof(CaptureSaveEvent));
            Before(typeof(FMDialogHandler),"PressPrimaryButton",nameof(AcceptOffer));
            Before(typeof(FMDialogHandler),"PressSecondaryButton",nameof(DeclineOffer));
            Log.LogInfo("SETUP first-save listener ready.");
        } catch(Exception e) {offered=true;Log.LogWarning("SETUP listener unavailable "+e.Message);}
    }
    // Returning to the title screen may not trigger a panel-ready event.
    // Clear any previous career before FM creates the next game world.
    static void NewCareer() {
        if(plugin is not {} p)return;
        try {
            if(p.previouslyLoaded || p.offered || p.career || p.approved!="" || p.pending!="" || p.day!=default)
                p.Forget("New career");
            p.Log.LogInfo("SETUP new career started.");
        } catch {p.blocked=true;p.Log.LogWarning("SETUP could not reset the previous session.");}
    }
    static void LoadModule(LoadGameHandlerModule __instance) {
        if(plugin is {} p)p.loader=__instance;
    }
    static void UnloadModule(LoadGameHandlerModule __instance) {
        if(plugin is {} p && p.loader?.Pointer==__instance.Pointer)p.loader=null;
    }
    void ResetOffer(string why) {
        offer=null;
        lastSetupSource=null;
        if(why=="New career" || why.StartsWith("MainMenuScreen",StringComparison.Ordinal)){previouslyLoaded=false;offered=false;}
        if(why=="Load requested"){previouslyLoaded=true;offered=false;}
    }
    static void CaptureSaveEvent(SaveGameEvent __0) {
        if(plugin is not {} p || __0==null || p.career || p.approved!="" || p.pending!="")return;
        try {
            p.Log.LogInfo($"SETUP event as={__0.IsSaveAs} loaded={p.previouslyLoaded} offered={p.offered} loader={p.loader!=null}");
            if(__0.IsSaveAs && __0.SaveGameRecord!=null)CaptureSave(__0.SaveGameRecord);
        } catch(Exception e) {p.Log.LogWarning("SETUP event unavailable "+e.GetType().Name);}
    }
    static void CaptureSave(Record __0) {
        if(plugin is not {} p || __0==null)return;
        if(p.career) {
            try {p.CaptureSavedBranch(__0);}
            catch(Exception e) {p.Warn("CAREER save target unavailable. "+e.Message);}
            return;
        }
        if(p.approved!="" || p.pending!="" ||
           p.previouslyLoaded || p.offered || p.blocked || File.Exists(StopFile))return;
        try {
            var candidate=LocalCandidate(__0);
            if(candidate==null || File.Exists(candidate.Source) || !candidate.Unused(CareersFile)) {
                p.Log.LogInfo($"SETUP no free local target. Resolved={candidate!=null}.");return;
            }
            p.offered=true;
            p.lastSetupSource=candidate;
            p.offer=new(candidate,DateTime.UtcNow);
            p.Log.LogInfo("SETUP waiting for first save.");
        } catch(Exception e) {p.Log.LogWarning("SETUP skipped "+e.GetType().Name);}
    }
    void OfferLoadedSave(Record record) {
        if (offered || File.Exists(StopFile))return;
        string? Read(uint key)=>record.ContainsKey(key) && record[key]?.DataType?.Name=="String"?
            record[key].AsString():null;
        var candidate=FirstSave.FromLoaded(Games,Read(SaveTitle),Read(Extension),Read(Folder),CareersFile);
        if (candidate==null)return;
        offered=true;
        lastSetupSource=candidate;
        offer=new(candidate,DateTime.UtcNow,loaded:true);
        Log.LogInfo("SETUP checking an unregistered local save after loading.");
    }

    bool RequestSetupFromStatus() {
        if(career || offer!=null || lastSetupSource is not {} saved || blocked || File.Exists(StopFile))
            return false;
        if(!ReviewRun.Regular(saved.Source) || !saved.Unused(CareersFile))return false;
        offer=new(saved,DateTime.UtcNow,loaded:previouslyLoaded);
        return true;
    }

    bool OwnOffer()=>offer is {Shown:true,Visible:true} && DM.Instance is {} dm &&
        dm.IsDialogVisible(OfferId) && dm.m_currentDialog.Value.Type==OfferId;
    // Only intercept our two buttons. The data-only dialog has no game
    // action attached, so close it explicitly from the next update.
    static bool AcceptOffer()=>plugin?.HoldReloadOk()!=true && AnswerOffer(true);
    static bool DeclineOffer()=>AnswerOffer(false);
    static bool AnswerOffer(bool accept) {
        try {
            if(plugin is not {} p || !p.OwnOffer())return true;
            var s=p.offer!;
            if(!s.Answered) {
                s.Accepted=accept;
                s.Answered=true;
                p.Log.LogInfo(accept?"SETUP accepted.":"SETUP declined. Original unchanged.");
            }
            return false;
        } catch {return true;}
    }
    bool ValidSource()=>!blocked && offer?.Loaded==previouslyLoaded && !career && approved=="" && pending=="" &&
        !File.Exists(StopFile) && Idle() && control!.m_gameManagersOnClient.Value==1 &&
        managerKnown && tabs!=null && !tabs.m_hasNoCurrentManager && job!=Job.Country;
    bool VerifySetupJob(SaveSummary saved) {
        ReadJob();
        var unknownState=default(HumanJobState);
        var actual=tabs!.m_currentHumanJobState;
        var applied=tabs.m_appliedHumanJobState;
        bool blankLiveJob=actual.HasValue && actual.Value==unknownState &&
            applied.HasValue && applied.Value==unknownState;
        return FirstSave.MatchesJob(saved,job,managerKnown,selected,blankLiveJob);
    }
    void InitialSaveFrame() {
        if(offer is not {} s)return;
        var now=Environment.TickCount64;
        if(!s.Shown && now-s.When>120000) {offer=null;Log.LogInfo("SETUP save wait expired.");return;}
        var dm=DM.Instance;
        if(s.Shown && dm!=null && dm.IsDialogVisible(OfferId)) {
            s.Visible=true;
            if(s.Answered && OwnOffer() && (s.Closing==0 || now-s.Closing>1500)) {
                if(s.Closing==0)dm.CloseDialog(OfferId);
                else dm.CloseCurrentDialogEvent();
                s.Closing=now;
            }
            return;
        }
        if(s.Answered && !s.Accepted){offer=null;return;}
        if(s.Closing!=0 && now-s.Closing>7000) {
            offer=null;Log.LogWarning("SETUP session no longer ready.");return;
        }
        if(!ValidSource() || dm==null) {
            if(!s.Reported && now-s.When>5500) {
                s.Reported=true;
                Log.LogInfo($"SETUP waiting. Flags={control?.m_gameStateFlags} managers={control?.m_gameManagersOnClient.Value} known={managerKnown} tabs={tabs!=null} idle={Idle()}.");
            }
            s.Stable=0;return;
        }
        var file=s.File;
        if(!s.Shown) {
            if(dm.m_isDialogVisible || dm.m_isPanelOpening || dm.m_isPanelOpen ||
                !ReviewRun.Regular(file.Source) || !file.Unused(CareersFile))return;
            var written=File.GetLastWriteTimeUtc(file.Source);
            if(s.Stable==0 || written!=s.Written) {s.Stable=now;s.Written=written;return;}
            if(now-s.Stable<1600 || !s.Loaded && written<s.Began.AddSeconds(-2))return;
            SaveSummary saved;
            try {saved=SaveSummary.Load(file.Source);}catch(IOException){return;}
            if((day!=default && day!=saved.Date) || !VerifySetupJob(saved) ||
                !ReviewRun.Trusted(SetupScript,SetupHash)) {
                Log.LogInfo($"SETUP skipped. Day={day:yyyy-MM-dd} save={saved.Date:yyyy-MM-dd} job={job} script={ReviewRun.Trusted(SetupScript,SetupHash)}.");
                offer=null;return;
            }
            if (s.Loaded && (!ReviewRun.Trusted(ReaderPath,ReaderSHA) ||
                DatabaseCalendar.Identify(ReaderPath,file.Source)=="legacy")) {
                offer=null;
                Log.LogInfo("SETUP loaded save uses an unsupported database.");
                return;
            }
            s.Summary=saved;s.Digest=ReviewRun.Digest(file.Source);
            s.Actor=liveHuman;s.Session=sessionId;s.Team=selected;
            s.Shown=true;s.When=now;
            dm.ShowDialog(new DM.DialogData{
                Type=OfferId, Title="Vuoi attivare Youth Intake Live?",
                Description="Verrà creata e aperta una copia YIL della carriera. I salvataggi manuali proseguiranno sulla copia. L’originale resterà intatto.",
                PrimaryButton=new DM.DialogButtonData{Text="Sì, attiva",IsVisible=true},
                SecondaryButton=new DM.DialogButtonData{Text="No, grazie",IsVisible=true},
                TertiaryButton=new DM.DialogButtonData{IsVisible=false},
                QuaternaryButton=new DM.DialogButtonData{IsVisible=false},
                DoNotShowAgain=new Il2CppSystem.Nullable<DoNotShowAgainDialogID>()
            });
            Log.LogInfo("SETUP confirmation requested. Loader="+(loader!=null));
            return;
        }
        if(dm.IsDialogVisibleOrQueued(OfferId) || dm.m_isPanelOpen || dm.m_isPanelOpening ||
           (!s.Visible && now-s.When<5000))return;
        if(!s.Visible || !s.Accepted || dm.m_isDialogVisible) {
            offer=null;
            Log.LogInfo("SETUP dismissed. No copy requested.");return;
        }
        bool SameGame()=>ValidSource() && s.Actor==liveHuman && s.Session==sessionId &&
            s.Team==selected && (day==default || day==s.Summary!.Date) &&
            VerifySetupJob(s.Summary!);
        if(!SameGame() || !file.Unused(CareersFile) || !ReviewRun.Regular(file.Source) ||
           s.Written!=File.GetLastWriteTimeUtc(file.Source) || ReviewRun.Digest(file.Source)!=s.Digest)
            throw new InvalidDataException("Save or session changed");
        // A short, bounded wait keeps FM on the saved date. Never hand a file
        // to the game while the installer is still copying it or after a timeout.
        using var task=Process.Start(file.Prepare(SetupScript,SetupHash,Paths.BepInExRootPath));
        if(task==null || !task.WaitForExit(20000) || task.ExitCode!=0 ||
           !ReviewRun.Regular(file.Destination) || !SameGame() ||
           ReviewRun.Digest(file.Destination)!=s.Digest || ReviewRun.Digest(file.Source)!=s.Digest ||
           SaveSummary.Load(file.Destination)!=s.Summary || !ReviewRun.Regular(CareersFile) ||
           SaveRotation.Resolve(File.ReadLines(CareersFile).Take(128),new[]{file.Name},Games)?.Slot!=1)
            throw new InvalidDataException("Copy not confirmed");
        Log.LogInfo("SETUP verified original and copy.");
        offer=null;
        bool opened;
        try { opened=OpenPrepared(file); }
        catch(Exception e) { Log.LogWarning("SETUP automatic loading failed "+e.GetType().Name); opened=false; }
        if(!opened)
            SetupMessage("Copia YIL verificata. Apri Carica partita e scegli la nuova copia con il prefisso «YIL - ».");
    }
    // A brand new FM 27.2.1 career has only a title, no selected previous
    // file. Save As on an existing save may refer to a different file.
    // Never use those fields as the source, or keep pooled UI values alive.
    const uint Extension=0x434E714D, Folder=0x6667666E, SaveTitle=0x6C67666E;
    static FirstSave? LocalCandidate(Record source) {
        if(source.Count!=6 || !source.ContainsKey(Extension) || !source.ContainsKey(Folder) ||
           !source.ContainsKey(SaveTitle) || !source.ContainsKey(0x79703161) ||
           !source.ContainsKey(0x41383020) || !source.ContainsKey(0x43714D41))return null;
        string? Read(uint key)=>source[key]?.DataType?.Name=="String"?source[key].AsString():null;
        bool Zero(uint key)=>source[key]?.DataType?.Name=="DynamicNumber" &&
            source[key].Get<SI.Core.DynamicNumber>().ToString()=="0";
        if(!Zero(0x79703161) || !Zero(0x41383020) || source[0x43714D41]?.DataType?.Name!="Object")return null;
        return FirstSave.FromTitle(Games,Read(SaveTitle),Read(Extension),Read(Folder));
    }
    bool OpenPrepared(FirstSave file) {
        if(loader==null || !ReviewRun.Regular(file.Destination))return false;
        var written=File.GetLastWriteTime(file.Destination);
        var record=new Record(6);
        record.Add(SaveTitle,SI.Core.TypedValue.Create(Path.GetFileNameWithoutExtension(file.Name)));
        record.Add(0x79703161,SI.Core.TypedValue.Create(0));
        record.Add(Folder,SI.Core.TypedValue.Create(""));
        record.Add(0x41383020,SI.Core.TypedValue.Create(0));
        record.Add(Extension,SI.Core.TypedValue.Create(".fm"));
        record.Add(0x43714D41,SI.Core.TypedValue.Create(new Il2CppSystem.DateTime(written.Ticks)));
        Log.LogInfo("SETUP requesting local copy through FM.");
        loader.StartLoadingSave(record);
        Log.LogInfo($"SETUP requested. Recognized={pending==file.Name || approved==file.Name}.");
        return true;
    }
    void SetupMessage(string message) {
        FMDialogHandler.Instance?.CreateOkDialog(SetupNoticeId,"Youth Intake Live",message,
            new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
    }
}
