namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private Counts[]? processingReviewSample;
    private Counts[]? processingReviewCounts;
    private long nextProcessingReview;

    private bool ProcessingReviewTrial =>
        string.Equals(approved, Cycle.ProcessingReviewSave, StringComparison.OrdinalIgnoreCase) ||
        ProcessingRestoreTrial;

    private void ClearProcessingReview()
    {
        processingReviewSample = processingReviewCounts = null;
        nextProcessingReview = 0;
        manualContinueDay = default;
    }

    private void ReviewIntakeDuringProcessing()
    {
        int year = season.ActiveYear;
        if (active is not { } expected || db is not { } reader || inter == 0 || checkRecovery ||
            baseline.Count == 0 || day.Year != year || day < Cycle.Review(year) || day >= Cycle.RestoreBy(year) ||
            season.Excluded != season.Protection(selected) || managerChanged || !CareerContext() ||
            !CanSampleProcessingReference() || File.Exists(StopFile)) return;

        long now = Environment.TickCount64;
        if (now < nextProcessingReview) return;
        nextProcessingReview = now + 150;
        var date = day;
        var rows = reader.Snapshot(inter);
        if (!expected.SequenceEqual(rows))
        {
            processingReviewSample = null;
            return;
        }
        var counts = rows.Select(row => reader.Count(row, year, baseline)).ToArray();
        if (day != date || active != expected || !CanSampleProcessingReference() ||
            !CareerContext() || !rows.SequenceEqual(reader.Snapshot(inter)))
        {
            processingReviewSample = null;
            return;
        }
        if (processingReviewSample == null || !processingReviewSample.SequenceEqual(counts))
        {
            processingReviewSample = counts;
            return;
        }
        if (processingReviewCounts == null || !processingReviewCounts.SequenceEqual(counts))
        {
            processingReviewCounts = counts;
            Log.LogInfo($"INTAKE processing review {day:yyyy-MM-dd} U18/U20 {IntakeCounts(counts)}.");
        }
        int pending = Cycle.Mask(expected.Select(row => row.Temporary));
        if (Cycle.ReadyMask(counts, pending) != 0) RequestProcessingReviewReturn();
    }

    private void RequestProcessingReviewReturn()
    {
        if (processingReturnRequested != default || split is not { } leg || !confirmedAway ||
            trip is not { } departure || control == null || departure.Start != leg.Started ||
            departure.Actor != leg.Actor || departure.Session != leg.Session ||
            !CheckTripContext() || !leg.CanRequestReviewReturn(day, liveHuman, sessionId, selected, CurrentReturn()))
            return;

        // The UI's OnHoliday flag drops at day changes. The same departure
        // and the live return date continue to identify the native holiday.
        processingReturnRequested = day;
        restorationStopSignals = RestorationStopSignal.None;
        restarting = true;
        try
        {
            Log.LogInfo($"TRIP requesting return for confirmed intake {day:yyyy-MM-dd}.");
            control!.ReturnFromHoliday();
        }
        finally { restarting = false; }
    }

    private void CompareProcessingReviewAtIdle(Counts[] counts)
    {
        if (processingReviewCounts is not { } measured) return;
        processingReviewCounts = null;
        Log.LogInfo($"INTAKE review readback {day:yyyy-MM-dd} equal={measured.SequenceEqual(counts)} " +
            $"processing=[{IntakeCounts(measured)}] idle=[{IntakeCounts(counts)}].");
    }

    private static string IntakeCounts(Counts[] counts) =>
        string.Join(" ", Family.All.Select((family,index) => $"{family.Name}={counts[index].U18}/{counts[index].U20}"));
}
