namespace ColorsDev.FM27.YouthIntakeLive;

[Flags]
internal enum RestorationStopSignal
{
    None = 0,
    Processing = 1,
    Waiting = 2,
    Holiday = 4,
    All = Processing | Waiting | Holiday
}

internal static class RestorationBoundary
{
    // The engine has acknowledged the native return. Only the deferred
    // display is still present. Without every acknowledgement use normal idle.
    internal static bool Ready(RestorationStopSignal signals,bool noActiveFlags,bool onlyCardVisible,
        long elapsed,long limit) =>
        signals == RestorationStopSignal.All && noActiveFlags && onlyCardVisible && elapsed >= 0 && elapsed < limit;
}
