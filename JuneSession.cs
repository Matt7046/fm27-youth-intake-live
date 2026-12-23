using BepInEx;
using SI.Bindable;
using SI.Interop;
using FM.GamePlugin;
using FM.UI;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;
using TypedValue=SI.Core.TypedValue;
using Values=Il2CppSystem.Collections.Generic.List<SI.Core.TypedValue>;
using Pairs=Il2CppSystem.Collections.Generic.List<SI.Interop.InteropReference.Pair>;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    static string ReaderPath=>Path.Combine(Paths.PluginPath,"YouthIntakeLive","YILReview.exe");
    static string ReaderSHA=>typeof(Plugin).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().SingleOrDefault(a=>a.Key=="YILReviewSHA256")?.Value??"";
    string juneFolder="",juneId="";
    SaveRotation? juneSlot;
    DateTime juneLoaded;
    bool juneHooks;
    static void JuneSaveAs(SaveGameEvent __0) {
        if(plugin is {} p && p.juneSession && __0!=null && __0.IsSaveAs) {
            p.juneSession=false;
            p.Warn("JUNE Save As. No more contract actions this session.");
        }
    }
    bool juneSession;
    DateTime juneFinished;
    long junePoll;
    void ClearJune() {
        juneSlot=null; juneSession=false; junePoll=0; juneFinished=default;
    }
    void ArmJune(SaveRotation? slot) {
        if (!juneHooks || slot is not {} loaded || initial==null || !File.Exists(ReaderPath))return;
        try {
            if (!ReviewRun.Trusted(ReaderPath,ReaderSHA))
                throw new InvalidDataException("Mismatched reader. Check the installed version.");
            var file=Path.Combine(Games,loaded.FileName);
            if (SaveSummary.Load(file,out juneId)!=initial)throw new InvalidDataException("Changing save");
            juneFolder=Path.Combine(Paths.ConfigPath,"YouthIntakeLive.June",ReviewRun.Family(loaded.Registered,juneId));
            juneLoaded=DateTime.UtcNow;
            juneSlot=loaded;
            juneSession=true;
            Log.LogInfo("JUNE enabled for this registered career. First usable local save from 1 June.");
        } catch(Exception e) {Warn("JUNE not armed: "+e.Message);}
    }
    bool JuneContext()=>JuneContextForDispatch() && juneFinished!=day;
    bool JuneContextForDispatch()=>juneSession && approved==juneSlot?.Registered && career && !blocked && !managerChanged &&
        CareerContext() && !checkRecovery && !season.Active && active==null && managerKnown &&
        season.Mode==Mode.Annual && initial!=null && db!=null && cachedSchools?.Count==Academy.All.Length &&
        liveHuman is >0 and <0x1000000 && sessionId>0 && channel!=null && !File.Exists(StopFile) &&
        JuneReview.Due(day) && SafeSaveState();
    bool SafeSaveState() {
        if (control==null || control.IsLoading || control.m_gameManagersOnClient.Value!=1)return false;
        const Flags busy=Flags.Saving|Flags.Match|Flags.MatchLoading|Flags.AddingHumanManager|
            Flags.NeedHumanManager|Flags.TeamTalk|Flags.WarmUp|Flags.LeaveMatch;
        if ((control.m_gameStateFlags & busy)!=0)return false;
        if (trip==null)return Idle();
        return trip.Actor==liveHuman && trip.Session==sessionId && trip.Club==selected &&
            trip.Start<=day && holidayEnabled && (control.m_gameStateFlags & (Flags.OnHoliday|Flags.Processing))!=0;
    }
    void JuneTick() {
        var now=Environment.TickCount64;
        if (now<junePoll || juneSlot is not {} slot || juneFinished==day)return;
        junePoll=now+120;
        if (JuneReview.Completed(juneFolder,day)) {juneFinished=day;return;}
        var file=Path.Combine(Games,slot.Registered);
        if (!ReviewRun.Regular(file))return;
        var written=File.GetLastWriteTimeUtc(file);
        if (written<=juneLoaded || !JuneContext())return;
        SaveSummary saved;
        string identity;
        try { saved=SaveSummary.Load(file,out identity); }
        catch(IOException) {return;}
        if (saved.Date>day)return;
        if (identity!=juneId || saved.Date!=day) {
            juneLoaded=written;
            Log.LogInfo($"JUNE no dispatch for a stale save {saved.Date:yyyy-MM-dd} on {day:yyyy-MM-dd}.");
            return;
        }
        if (saved.Club!=initial!.Club || season.Career==null || !season.Career.Matches(saved,selected) ||
            !JuneReview.VerifiedJob(saved,job,managerKnown,selected))
            throw new InvalidDataException("Manager does not match the saved game");
        var receipt=JuneReview.Receipt(juneFolder,day);
        // Consume a completed normal FM save exactly once. No game save input,
        // Continue action or additional holiday leg. Keep this frame bounded
        // while the read-only companion checks the snapshot for this date.
        juneLoaded=written;
        Log.LogInfo($"JUNE reviewing FM save {day:yyyy-MM-dd} holiday={trip!=null} flags={control?.m_gameStateFlags}.");
        using var review=new ReviewRun(ReaderPath,ReaderSHA,juneFolder,file,day,juneId,initial.Club);
        if (!review.WaitForResult(90000))throw new InvalidDataException("Reader timed out");
        var rows=review.Result();
        var digest=review.Hash;
        var today=SaveSummary.Load(review.Source,out var id);
        if (id!=juneId || today!=saved || today.Date!=day || today.Club!=initial.Club ||
            File.GetLastWriteTimeUtc(file)!=written || !JuneContext())
            throw new InvalidDataException("Unverified current date or employer");
        var scope=db!.Schools(calendar:review.Scope);
        Log.LogInfo($"JUNE calendar parents={scope.Count}/{review.Scope.Count} after {Environment.TickCount64-now} ms.");
        if (season.Career==null || !season.Career.Matches(today,selected) ||
            !JuneReview.VerifiedJob(today,job,managerKnown,selected))
            throw new InvalidDataException("Missing human job confirmation");
        int? protect=JuneReview.Protected(selected,today.Unemployed,cachedSchools!,today.Club);
        if (protect is >0) {
            var parents=review.Scope.Values.Where(a=>JuneReview.InScope(a,protect.Value)).ToArray();
            if (parents.Length>1)throw new InvalidDataException("Ambiguous employer");
            if (parents.Length==1)protect=parents[0].Parent;
        }
        if (protect==null)throw new InvalidDataException("Missing human club confirmation");
        var sent=JuneReview.AlreadySent(juneFolder,day);
        int actor=liveHuman!.Value;
        var session=sessionId;
        var employer=selected;
        bool StillCurrent() => JuneContext() && sessionId==session && liveHuman==actor &&
            selected==employer && today.Date==day && season.Career!=null &&
            season.Career.Matches(today,selected) && JuneReview.VerifiedJob(today,job,managerKnown,selected) &&
            ReviewRun.Regular(file) && File.GetLastWriteTimeUtc(file)==written;
        var prepared=JuneReview.StablePlan(StillCurrent,
            ()=>scope.Values.SelectMany(db.Members).ToArray(),
            snapshot=>JuneReview.Prepare(day,rows,scope,protect,snapshot,actor)
                .Where(item=>!sent.Contains(item.Player.Id)).ToArray(),
            attempt=>Log.LogInfo($"JUNE registration difference {day:yyyy-MM-dd} comparison={attempt}. No dispatch yet."));
        Log.LogInfo($"JUNE {day:yyyy-MM-dd} filtered={rows.Length} matched={prepared.Length} protected={protect}.");
        if (!StillCurrent())throw new InvalidDataException("Review context changed at receipt");
        // Claim the batch before queuing even one action. A partial batch must never be replayed.
        using var ledger=new StreamWriter(new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
        ledger.WriteLine($"{day:yyyyMMdd}\t{digest}\t{prepared.Length}\t{protect}");
        ledger.Flush();
        juneFinished=day;
        foreach(var (player,person) in prepared) {
            if (!JuneContextForDispatch() || today.Date!=day || !season.Career.Matches(today,selected) ||
                sessionId!=session || liveHuman!=actor || selected!=employer)
                throw new InvalidDataException("Stopped during dispatch. Do not retry this save.");
            var action=TerminationReference(sessionId!.Value);
            var data=TerminationRequest(liveHuman!.Value,person,player.Team);
            ledger.WriteLine($"{player.Id}\t{person}\t{player.Parent}\t{player.Current}\t{player.Team}\t{player.End:yyyyMMdd}");
            ledger.Flush();
            channel!.SendEvent((uint)InteropEventIDs.EventFmxDoAction,action,data);
        }
        ledger.WriteLine($"END\t{prepared.Length}");
        ledger.Flush();
        Log.LogInfo($"JUNE queued={prepared.Length} date={day:yyyy-MM-dd}. Verify each outcome in a later save.");
    }
    static ActionReference TerminationReference(int session) {
        var pairs=new Pairs();
        pairs.Add(new(ScopeKey,1)); pairs.Add(new(SessionKey,session));
        pairs.Add(new(ActionKey,(int)ActionID.PersonTerminateContract));
        return new ActionReference(pairs);
    }
    static TypedValue TerminationRequest(int actor,int person,int team) {
        if (team is <=0 or >=0x1000000 || person is <=0 or >=0x1000000 ||
            actor is <=0 or >=0x1000000 || actor==person)throw new InvalidDataException("Invalid action reference");
        var data=new DynamicReference {IsInteroperable=true};
        var who=new Values();
        who.Add(DataRef(0x1000000+person));
        data.Add(Team,DataRef(0x18000000+team));
        data.Add(Actor,DataRef(0x1000000+actor));
        data.Add(Entity,DataRef(0x1000000+person));
        data.Add(People,TypedValue.CreateFromBoxed(who));
        data.Add(Count,TypedValue.Create(1u));
        data.Add(Confirm,TypedValue.Create(true));
        return TypedValue.CreateFromBoxed(data);
    }
}
