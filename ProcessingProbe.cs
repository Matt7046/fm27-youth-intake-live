using System.Reflection;
using FM.UI;
using HarmonyLib;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    internal const string ProcessingProbeSave = "YIL - Sonda Elaborazione.fm";
    private readonly Dictionary<string, string> lastProcessingState = new(StringComparer.Ordinal);
    private readonly object processingTraceLock = new();

    private bool ProcessingProbe =>
        string.Equals(approved, ProcessingProbeSave, StringComparison.OrdinalIgnoreCase);
    private bool ProcessingTrial => Cycle.ProcessingTrialName(approved);

    private void WatchProcessingProbe(Harmony harmony)
    {
        string[] names = [
            "OnGameProcessingChanged", "OnGameWaitingChanged", "OnIsOnHolidayChanged",
            "OnProcessingPanelVisibilityChanged", "ContinueGame", "ReturnFromHoliday"
        ];
        var owner = typeof(Plugin);
        var before = new HarmonyMethod(AccessTools.Method(owner, nameof(BeforeProcessingEvent)));
        var after = new HarmonyMethod(AccessTools.Method(owner, nameof(AfterProcessingEvent)));
        foreach (string name in names)
        {
            var methods = AccessTools.GetDeclaredMethods(typeof(ContinueManagerModule))
                .Where(m => m.Name == name && !m.IsStatic && !m.ContainsGenericParameters)
                .ToArray();
            foreach (var method in methods)
            {
                try { harmony.Patch(method, prefix: before, postfix: after); }
                catch (Exception e) { Log.LogWarning($"SONDA evento {name} non disponibile. {e.Message}"); }
            }
        }
    }

    private static void BeforeProcessingEvent(ContinueManagerModule __instance, MethodBase __originalMethod) =>
        plugin?.TraceProcessing("prima/" + __originalMethod.Name, __instance);

    private static void AfterProcessingEvent(ContinueManagerModule __instance, MethodBase __originalMethod) =>
        plugin?.TraceProcessing("dopo/" + __originalMethod.Name, __instance);

    private void TraceProcessing(string source, ContinueManagerModule? manager)
    {
        if (!(ProcessingProbe || ProcessingTrial) || !career || manager == null || day == default) return;
        try
        {
            string state = $"data={day:yyyy-MM-dd} flags={manager.m_gameStateFlags} " +
                $"processing={manager.IsProcessing} loading={manager.IsLoading} " +
                $"scheda={manager.IsInProcessingCardState} idle={Idle()}";
            lock (processingTraceLock)
            {
                if (lastProcessingState.TryGetValue(source, out string? previous) && previous == state) return;
                lastProcessingState[source] = state;
            }
            Log.LogInfo($"SONDA {Environment.TickCount64} thread={Environment.CurrentManagedThreadId} {source} {state}");
        }
        catch (Exception e)
        {
            lock (processingTraceLock)
            {
                if (lastProcessingState.TryAdd("errore/" + source, "")) Log.LogWarning($"SONDA {source} {e.Message}");
            }
        }
    }
}
