using System.Reflection;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using DisplayStyle = UnityEngine.UIElements.DisplayStyle;
using Flags = FM.UI.ContinueManagerModule.ContinueFlowFlags;
using TypedValue = SI.Core.TypedValue;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private const long RestorationCardLimit = 4500;
    private sealed record CardHide(Panel Panel, Panel.HideTransition Transition,
        Panel.TransitionCompleteCallback? OnComplete, DateTime Date, long At, bool Manual);
    private Panel? processingCardPanel;
    private CardHide? restorationCard;
    private bool restorationCardRestored, replayingCardHide;
    private RestorationStopSignal restorationStopSignals;
    private DateTime manualContinueDay;

    private bool ManualProcessingTrial =>
        string.Equals(approved, Cycle.ManualProcessingSave, StringComparison.OrdinalIgnoreCase);

    private bool ProcessingRestoreTrial =>
        ManualProcessingTrial ||
        string.Equals(approved, Cycle.ProcessingRestoreSave, StringComparison.OrdinalIgnoreCase);

    private bool ManualRestorationContext() =>
        ManualProcessingTrial && ManualIntake() && active != null && !checkRecovery && !managerChanged &&
        CareerContext() && season.ActiveYear == day.Year && day >= Cycle.Review(day.Year).AddDays(-1) &&
        day <= Cycle.RestoreBy(day.Year) && !File.Exists(StopFile);

    private void MarkManualContinue()
    {
        if (!ManualRestorationContext()) return;
        manualContinueDay = day;
        Log.LogInfo($"RESTORE CARD manual Continue {day:yyyy-MM-dd}.");
    }

    private void WatchRestorationCard(Harmony harmony)
    {
        try
        {
            var opened = AccessTools.Method(typeof(ContinueManagerModule), "OpenedProcessingPanel", new[] { typeof(Panel) })
                ?? throw new MissingMethodException("OpenedProcessingPanel");
            var hide = AccessTools.Method(typeof(Panel), "Hide",
                new[] { typeof(Panel.HideTransition), typeof(Panel.TransitionCompleteCallback) })
                ?? throw new MissingMethodException("Panel.Hide");
            harmony.Patch(opened, postfix: new HarmonyMethod(typeof(Plugin), nameof(RememberRestorationPanel)));
            harmony.Patch(hide, prefix: new HarmonyMethod(typeof(Plugin), nameof(DeferRestorationPanelHide)));
            foreach (string name in new[] { "OnGameProcessingChanged", "OnGameWaitingChanged", "OnIsOnHolidayChanged" })
            {
                var signal = AccessTools.Method(typeof(ContinueManagerModule), name,
                    new[] { typeof(Bindings.Key), typeof(TypedValue) }) ?? throw new MissingMethodException(name);
                harmony.Patch(signal, postfix: new HarmonyMethod(typeof(Plugin), nameof(ObserveRestorationStopSignal)));
            }
            Log.LogInfo("RESTORE CARD exact hide hook ready.");
        }
        catch (Exception e) { Log.LogWarning("Restoration card unavailable. " + e.Message); }
    }

    private static void RememberRestorationPanel(ContinueManagerModule __instance, Panel __0)
    {
        if (plugin is { } p && p.ProcessingRestoreTrial && p.control?.Pointer == __instance.Pointer)
            p.processingCardPanel = __0;
    }

    private static void ObserveRestorationStopSignal(ContinueManagerModule __instance, TypedValue __1,
        MethodBase __originalMethod)
    {
        if (plugin is not { } p || !p.ProcessingRestoreTrial || p.processingReturnRequested != p.day ||
            p.control?.Pointer != __instance.Pointer) return;
        try
        {
            var signal = __originalMethod.Name switch
            {
                "OnGameProcessingChanged" => RestorationStopSignal.Processing,
                "OnGameWaitingChanged" => RestorationStopSignal.Waiting,
                "OnIsOnHolidayChanged" => RestorationStopSignal.Holiday,
                _ => RestorationStopSignal.None
            };
            p.restorationStopSignals &= ~signal;
            if (__1 != null && !__1.IsNull && __1.DataType?.FullName == "System.Boolean" && !__1.Get<bool>())
                p.restorationStopSignals |= signal;
            p.Log.LogInfo($"RESTORE CARD acknowledgement {p.day:yyyy-MM-dd} {p.restorationStopSignals}.");
        }
        catch (Exception e) { p.Warn("Restoration stop signal unavailable. " + e.Message); }
    }

    private bool CanRestoreBehindProcessingCard()
    {
        if (restorationCard is not { } held || control is not { } manager || held.Date != day ||
            processingReturnRequested != day || active == null || !CheckTripContext()) return false;
        return RestorationBoundary.Ready(restorationStopSignals, manager.m_gameStateFlags == Flags.None,
            CardContentVisible(held.Panel) == true && !manager.IsInProcessingCardState,
            Environment.TickCount64 - held.At, RestorationCardLimit);
    }

    private static bool DeferRestorationPanelHide(Panel __instance, Panel.HideTransition __0,
        Panel.TransitionCompleteCallback? __1)
    {
        if (plugin is not { } p || !p.ProcessingRestoreTrial || p.replayingCardHide ||
            p.processingCardPanel?.Pointer != __instance.Pointer) return true;
        try
        {
            // A second native close always wins. Release the first one so its
            // original completion callback cannot be left waiting.
            if (p.restorationCard != null)
            {
                p.ReleaseRestorationCard("second native hide");
                return true;
            }
            bool manual = p.manualContinueDay != default && p.manualContinueDay <= p.day &&
                p.ManualRestorationContext() && p.day >= Cycle.Review(p.day.Year);
            p.manualContinueDay = default;
            if (!manual && (p.processingReturnRequested != p.day || p.active == null || p.split == null ||
                !p.CheckTripContext())) return true;
            if (p.CardContentVisible(__instance) != true) return true;

            p.restorationCard = new(__instance, __0, __1, p.day, Environment.TickCount64, manual);
            p.Log.LogInfo($"RESTORE CARD deferred hide {p.day:yyyy-MM-dd} manual={manual} transition={__0} callback={__1 != null}.");
            return false;
        }
        catch (Exception e) { p.Warn("Restoration card hold unavailable. " + e.Message); return true; }
    }

    private bool? CardContentVisible(Panel panel)
    {
        try
        {
            var content = control?.m_processingPanelFirstChild;
            return panel.IsVisible && content != null && content.panel != null && content.visible &&
                content.resolvedStyle.display != DisplayStyle.None &&
                content.worldBound.width > 0 && content.worldBound.height > 0;
        }
        catch (Exception e) { Warn("Restoration card visibility unavailable. " + e.Message); return null; }
    }

    private void RecordRestorationUnderCard(bool acknowledged)
    {
        if (restorationCard is not { } held) return;
        restorationCardRestored = true;
        Log.LogInfo($"RESTORE CARD order verified {day:yyyy-MM-dd} visible={CardContentVisible(held.Panel)} " +
            $"idle={Idle()} acknowledged={acknowledged} flags={control?.m_gameStateFlags}.");
        if (held.Manual) ReleaseRestorationCard("order restored after manual Continue");
        else if (acknowledged) ReleaseRestorationCard("order restored at acknowledged stop");
    }

    private void ExpireRestorationCard()
    {
        if (restorationCard is not { } held) return;
        try
        {
            if (day != held.Date || blocked || control == null || control.IsLoading ||
                (held.Manual ? !ManualRestorationContext() : split == null || StopInput()) ||
                Environment.TickCount64 - held.At >= RestorationCardLimit)
                ReleaseRestorationCard("guard released");
        }
        catch (Exception e) { ReleaseRestorationCard("verification failed: " + e.Message); }
    }

    private void BeginRestorationCardHandoff()
    {
        ReleaseRestorationCard(restorationCardRestored ? "native continuation after restoration" : "native continuation");
    }

    private void ReleaseRestorationCard(string reason)
    {
        if (restorationCard is not { } held) return;
        restorationCard = null;
        restorationCardRestored = false;
        replayingCardHide = true;
        try
        {
            Log.LogInfo($"RESTORE CARD releasing hide {day:yyyy-MM-dd} {reason} idle={Idle()} " +
                $"flags={control?.m_gameStateFlags} visible={CardContentVisible(held.Panel)}.");
            held.Panel.Hide(held.Transition, held.OnComplete);
        }
        catch (Exception e) { Warn("Restoration card hide unavailable. " + e.Message); }
        finally { replayingCardHide = false; }
    }
}
