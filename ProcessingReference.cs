using Flags = FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private (ClubLists.Entry[] Rows, HashSet<int> Ids)? referenceSample;
    private long nextReferenceSample;
    private bool referenceWasProcessing;
    private DateTime comparedReferenceDate;
    private HashSet<int>? dateChangeReference;
    private bool CompareReference =>
        string.Equals(approved, Cycle.ProcessingComparisonSave, StringComparison.OrdinalIgnoreCase);

    private void ClearProcessingReference()
    {
        referenceSample = null;
        nextReferenceSample = 0;
    }

    private bool CanSampleProcessingReference()
    {
        const Flags required = Flags.Processing | Flags.Waiting;
        const Flags excluded = Flags.Saving | Flags.Match | Flags.MatchLoading | Flags.TeamTalk |
                               Flags.WarmUp | Flags.LeaveMatch | Flags.AddingHumanManager | Flags.NeedHumanManager;
        return control != null && !control.IsLoading && control.IsProcessing && control.IsInProcessingCardState &&
               (control.m_gameStateFlags & required) == required &&
               (control.m_gameStateFlags & excluded) == 0;
    }

    private void CaptureProcessingReference(ClubLists reader)
    {
        if (!CanSampleProcessingReference() || managerChanged)
        {
            ClearProcessingReference();
            return;
        }
        var now = Environment.TickCount64;
        if (now < nextReferenceSample) return;
        nextReferenceSample = now + 150;
        var date = day;
        var employer = selected;
        try
        {
            var rows = reader.Snapshot(inter);
            if (rows.Any(row => row.Temporary))
            {
                referenceSample = null;
                return;
            }
            // Read values only. Keep no player addresses and require the same IDs and
            // team order again in a later frame before making the reference available.
            var ids = reader.RosterIds(rows);
            if (day != date || selected != employer || !CareerContext() || !CanSampleProcessingReference() ||
                ids.Count == 0 || !rows.SequenceEqual(reader.Snapshot(inter)))
            {
                referenceSample = null;
                return;
            }
            if (referenceSample is { } prior && prior.Rows.SequenceEqual(rows) && prior.Ids.SetEquals(ids))
            {
                SetIntakeReference(ids, "processing");
                return;
            }
            referenceSample = (rows, ids);
        }
        catch (InvalidOperationException)
        {
            referenceSample = null;
        }
    }

    private void CompareIdleReference(ClubLists reader)
    {
        var processing = referenceWasProcessing ? earlyIds : dateChangeReference;
        if (comparedReferenceDate == day || processing == null || managerChanged ||
            Environment.TickCount64 < nextReferenceSample) return;
        nextReferenceSample = Environment.TickCount64 + 150;
        var date = day;
        var rows = reader.Snapshot(inter);
        if (rows.Any(row => row.Temporary)) return;
        var ids = reader.RosterIds(rows);
        if (day != date || !Idle() || !CareerContext() || ids.Count == 0 ||
            !rows.SequenceEqual(reader.Snapshot(inter))) return;
        if (referenceSample is { } prior && prior.Rows.SequenceEqual(rows) && prior.Ids.SetEquals(ids))
        {
            comparedReferenceDate = date;
            ClearProcessingReference();
            var onlyProcessing = string.Join(",", processing.Except(ids).OrderBy(id => id));
            var onlyIdle = string.Join(",", ids.Except(processing).OrderBy(id => id));
            Log.LogInfo($"Intake reference comparison {date:yyyy-MM-dd} processing={processing.Count} " +
                        $"idle={ids.Count} source={(referenceWasProcessing ? "frame" : "date-change")} " +
                        $"onlyProcessing=[{onlyProcessing}] onlyIdle=[{onlyIdle}].");
            return;
        }
        referenceSample = (rows, ids);
    }

    private void SampleComparisonOnDateChange()
    {
        if (!CompareReference || day.Month != 7 || day.Day != 14 || blocked || !career || active != null ||
            checkRecovery || db is not { } reader || inter == 0 || !CareerContext() || managerChanged ||
            File.Exists(StopFile) || !CanSampleProcessingReference()) return;
        var date = day;
        var employer = selected;
        try
        {
            var rows = reader.Snapshot(inter);
            if (rows.Any(row => row.Temporary)) return;
            var ids = reader.RosterIds(rows);
            if (ids.Count == 0 || !ids.SetEquals(reader.RosterIds(rows)) || !rows.SequenceEqual(reader.Snapshot(inter)) ||
                date != day || employer != selected || !CareerContext() || !CanSampleProcessingReference()) return;
            // This sample is only compared with the idle snapshot. The reference
            // used for intake still requires the separate multi-frame check.
            dateChangeReference = ids;
            Log.LogInfo($"Intake reference comparison sample {date:yyyy-MM-dd} processing={ids.Count} source=date-change.");
        }
        catch (InvalidOperationException error)
        {
            Warn("Intake reference comparison unavailable: " + error.Message);
        }
    }
}
