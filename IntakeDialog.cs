using SI.Bindable;
using FM.UI;
using FM.GamePlugin;
using HarmonyLib;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string IntakeId="ColorsDev.YIL.Intake";
    const string SingleIntakeNoticeId="ColorsDev.YIL.SingleIntakeComplete";
    IntakePause pause=new();
    bool intakeVisible,intakeUpdated;
    long intakeShownAt;
    DateTime intakeSkipped;

    void ShowSingleIntakeNotice(DateTime date, int promoted, int routed, int keepers,bool ageOnly=false,int pending=0) {
        if (split!=null || trip!=null || restarting || !SingleIntakeSafe(date) ||
            DialogManager.Instance==null || FMDialogHandler.Instance is not {} ui) return;
        try {
            var detail=ageOnly
                ? $"Promozioni di categoria verificate: {promoted}." +
                  (pending>0 ? $"\nAltre promozioni richieste a FM: {pending}." : "") +
                  "\n\nPer verificare le nuove leve e i portieri serve il riferimento pre-leva."
                : "Youth Intake Live ha completato il controllo estivo delle rose.\n\n" +
                  $"Promozioni di categoria: {promoted}\n" +
                  $"Giovani della leva spostati in Under 18: {routed}\n" +
                  $"Giovani della leva convertiti in portieri: {keepers}";
            ui.CreateOkDialog(SingleIntakeNoticeId, "Gestione nuove leve",
                detail+"\n\nPremi OK per tornare alla partita.",
                new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
            Log.LogInfo($"INTAKE completion notice requested {date:yyyy-MM-dd}.");
        } catch (Exception e) {
            Warn("INTAKE completion notice unavailable. " + e.Message);
        }
    }

    void WatchContinue(Harmony harmony) {
        try {
            var send=AccessTools.Method(typeof(ContinueManagerModule),"SendEvent",new[]{typeof(InteropEventIDs)});
            if(send==null)throw new MissingMethodException("SendEvent");
            harmony.Patch(send,prefix:new HarmonyMethod(typeof(Plugin),nameof(AllowContinue)));
        } catch(Exception e) {Log.LogWarning("INTAKE continue guard unavailable "+e.Message);}
    }
    // Guard only an ordinary Continue on our own date. Never suppress
    // BreakIntoProcessing, a match, a task, a save or a holiday action.
    static bool AllowContinue(InteropEventIDs __0) {
        if(__0 is not (InteropEventIDs.EventFmxContinueGame or InteropEventIDs.EventFmxContinueGameOnIdle
            or InteropEventIDs.EventFmxContinueGameFromTimer) || plugin is not {} p)return true;
        try {
            if(p.HoldReloadContinue() && (__0!=InteropEventIDs.EventFmxContinueGameOnIdle || p.Idle()))
                return false;
            if(!Cycle.JulyTrial || !p.ManualIntake() || !p.Idle())return true;
            if(SpringDay.Window(p.day) && p.pause.Open && p.pause.Presented==p.day &&
               DialogManager.Instance?.IsDialogVisibleOrQueued(IntakeId)==true)return false;
            if(SpringDay.Window(p.day) && p.reload==null && p.ManualDue() && p.ReadyForSpring() && DialogManager.Instance is {} dm &&
               !dm.m_isDialogVisible && !dm.m_isPanelOpening && !dm.m_isPanelOpen &&
               FMDialogHandler.Instance!=null) {
                p.Log.LogInfo($"INTAKE waiting for daily check {p.day:yyyy-MM-dd}.");
                return false;
            }
            if(__0==InteropEventIDs.EventFmxContinueGame)p.MarkManualContinue();
        } catch(Exception e) {p.Log.LogWarning("INTAKE continue guard "+e.Message);}
        return true;
    }

    bool ManualIntake() => Cycle.JulyTrial && split==null && trip==null && !blocked && !restarting &&
        CareerContext() &&
        control!=null && !control.IsLoading && control.m_gameManagersOnClient.Value==1 &&
        (control.m_gameStateFlags & (Flags.OnHoliday|Flags.RunningToDate|Flags.Saving|Flags.AddingHumanManager|
          Flags.NeedHumanManager|Flags.Match|Flags.MatchLoading))==0;
    bool ManualDue()=>intakeSkipped!=day && pause.Due(day,lastSpring?.Date??default,
        SpringStop(day.Year),ManualIntake());

    void CloseIntake() {
        if(!pause.Open)return;
        try {
            var dm=DialogManager.Instance;
            if(dm!=null && dm.IsDialogVisibleOrQueued(IntakeId)) {
                if(dm.IsDialogVisible(IntakeId) && dm.m_currentDialog.Value.Type==IntakeId)
                    FMDialogHandler.Instance?.m_primaryButton?.SetEnabled(true);
                dm.CloseDialog(IntakeId);
            }
        } catch(Exception e) {Log.LogWarning("INTAKE close "+e.Message);}
        pause.Close();intakeVisible=intakeUpdated=false;intakeShownAt=0;
    }
    void ResetIntake() {
        CloseIntake();pause=new();intakeSkipped=default;
    }
    void ManualIntakeFrame(long now) {
        if(!pause.Open && (!SpringDay.Window(day) || !ManualIntake() || reload!=null ||
           !ManualDue()))return;
        if(pause.Open && (pause.Presented!=day || !ManualIntake() || !juneSession || File.Exists(StopFile))) {
            Log.LogWarning($"INTAKE context changed {pause.Presented:yyyy-MM-dd} -> {day:yyyy-MM-dd}.");
            CloseIntake();return;
        }
        if(!pause.Open && (control!.IsProcessing || (control.m_gameStateFlags & Flags.Processing)!=0)) {
            if(pause.Interrupt(day,true,true)) {
                Log.LogInfo($"INTAKE requesting break {day:yyyy-MM-dd} flags={control.m_gameStateFlags}.");
                ContinueManagerModule.SendEvent(InteropEventIDs.EventFmxBreakIntoProcessing);
            }
            return;
        }
        var dm=DialogManager.Instance;
        var ui=FMDialogHandler.Instance;
        if(dm==null || ui==null) {
            if(pause.Open)CloseIntake();
            if(Idle())ObserveSpringBreak();
            return;
        }
        if(!pause.Open) {
            if(!ReadyForSpring() || dm.m_isDialogVisible || dm.m_isPanelOpening || dm.m_isPanelOpen)return;
            pause.Present(day,now);
            ui.CreateOkDialog(IntakeId,"Youth Intake Live",pause.Waiting,
                new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
            Log.LogInfo($"INTAKE dialog requested {day:yyyy-MM-dd} idle={Idle()}.");
            return;
        }
        if(!dm.IsDialogVisible(IntakeId) || dm.m_currentDialog.Value.Type!=IntakeId) {
            if(!dm.IsDialogVisibleOrQueued(IntakeId) && (intakeVisible || now-pause.Started>5000)) {
                Log.LogInfo($"INTAKE dialog closed {day:yyyy-MM-dd} complete={intakeUpdated}.");
                if(!intakeVisible)intakeSkipped=day;
                CloseIntake();
            } else if(!intakeVisible && now-pause.Started>10000) {
                intakeSkipped=day;CloseIntake();Log.LogWarning("INTAKE dialog did not open.");
            }
            return;
        }
        if(!intakeVisible) {
            intakeVisible=true;intakeShownAt=now;
            Log.LogInfo($"INTAKE dialog visible {day:yyyy-MM-dd}.");
        }
        if(intakeUpdated)return;
        var ok=ui.m_primaryButton;
        if(ok!=null && ok.enabledSelf)ok.SetEnabled(false);
        if(pause.Expired(now) || !SpringEnabled())pause.Fail();
        if(pause.Result==null) {
            // Render at least one frame before starting the reader.
            if(now-intakeShownAt<400 || !ReadyForSpring())return;
            // Do not release OK before the separate order check has run on this date.
            if(Cycle.Dynamic && (season.Window(day) || season.Due(day)) &&
               intakeVerified!=day && now-intakeShownAt<6000)return;
            var prior=lastSpring?.Date??default;
            if(!ObserveSpringBreak())return;
            if(lastSpring?.Date==day)pause.Finish(prior,intakePending,intakeApplied,springDone);
            else pause.Fail();
        }
        if(ok!=null && ReplaceStatus(ui.m_dialogRoot,pause.Result!,pause.Waiting)) {
            ok.SetEnabled(true); intakeUpdated=true;
            Log.LogInfo($"INTAKE OK available {day:yyyy-MM-dd} {pause.Result!.Replace('\n',' ')}");
        } else if(now-intakeShownAt>4000) {
            // A different skin may not expose the original description element.
            ok?.SetEnabled(true);dm.CloseDialog(IntakeId);
            ui.CreateOkDialog(IntakeId,"Youth Intake Live",pause.Result!,
                new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
            intakeUpdated=true;
        }
    }
}
