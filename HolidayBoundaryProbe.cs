using FM.GamePlugin;
using FM.UI;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private sealed record HolidayBoundary(DateTime Started, DateTime Until, int Actor, int Session,
        DateTime Requested = default, bool Observed = false);

    private HolidayBoundary? holidayBoundary;
    private Registration[]? holidayMoveSample;
    private bool HolidayBoundaryTrial =>
        string.Equals(approved, Cycle.HolidayBoundarySave, StringComparison.OrdinalIgnoreCase);
    private bool HolidayMoveTrial =>
        string.Equals(approved, Cycle.HolidayMoveSave, StringComparison.OrdinalIgnoreCase);

    private void ArmHolidayBoundary(DateTime until, int actor, int session)
    {
        holidayBoundary = new(day, until, actor, session);
        holidayMoveSample = null;
        Log.LogInfo($"HOLIDAY BOUNDARY original return left at {until:yyyy-MM-dd}.");
    }

    private void ObserveHolidayBoundary()
    {
        if (holidayBoundary is not { } probe || control == null || control.IsLoading ||
            probe.Actor != liveHuman || probe.Session != sessionId || !CheckTripContext() ||
            !UnityEngine.Application.isPlaying) return;

        DateTime nativeReturn = CurrentReturn();
        if (probe.Requested != default && !probe.Observed && (Idle() || day > probe.Requested))
        {
            holidayBoundary = probe with { Observed = true };
            Log.LogInfo($"HOLIDAY BOUNDARY outcome day={day:yyyy-MM-dd} idle={Idle()} " +
                $"nativeReturn={nativeReturn:yyyy-MM-dd} original={probe.Until:yyyy-MM-dd} " +
                $"flags={control.m_gameStateFlags} processing={control.IsProcessing}.");
            return;
        }

        if (probe.Requested != default || new DateTime(day.Year,7,2) != day ||
            day <= probe.Started || day >= probe.Until || nativeReturn != probe.Until ||
            trip is not { } departure || departure.Start != probe.Started || departure.Actor != probe.Actor ||
            departure.Session != probe.Session || !CanSampleProcessingReference()) return;

        // Test the same native break command used by the manual intake dialog.
        // Do not change any squad, write a save, or start a new holiday.
        holidayBoundary = probe with { Requested = day };
        Log.LogInfo($"HOLIDAY BOUNDARY requesting native break {day:yyyy-MM-dd} " +
            $"original={probe.Until:yyyy-MM-dd} flags={control.m_gameStateFlags}.");
        ContinueManagerModule.SendEvent(InteropEventIDs.EventFmxBreakIntoProcessing);
    }

    private void ProbeHolidayMove()
    {
        const int club = 1135;
        if (holidayBoundary is not { Requested: var requested } probe || requested != default ||
            selected is >= 0 || !Graduation.Due(day) || day >= probe.Until ||
            trip is not { } departure || departure.Start != probe.Started ||
            probe.Actor != liveHuman || probe.Session != sessionId || !HolidayQueue() ||
            !CheckTripContext() || !CanSampleProcessingReference() || CurrentReturn() != probe.Until ||
            cachedSchools == null || !cachedSchools.TryGetValue(club, out var school) || db == null)
            return;

        var date = day;
        var roster = db.Members(school);
        var previous = holidayMoveSample;
        holidayMoveSample = roster;
        if (previous == null || !HolidayStart.SameRoster(previous, roster)) return;

        var academy = school.A;
        var move = Graduation.Plan(date, roster)
            .FirstOrDefault(candidate => candidate.Player.Current == academy.U18 && candidate.Destination == academy.U20);
        if (move == default || JulyRun.Verify(date, move, roster) != CheckMove.Ready) return;

        int source = school.Sides[academy.U18].Id;
        int target = school.Sides[academy.U20].Id;
        int[] sides = [school.Sides[club].Id, school.Sides[academy.U23].Id, target, source];
        var reference = Reference(probe.Session);
        var data = MakeMove(probe.Actor, move.Player.Person, sides, source, target);
        if (day != date || !CheckTripContext() || !HolidayQueue() || CurrentReturn() != probe.Until ||
            !julyRun.Claim(date, move, true, true, File.Exists(StopFile), 1)) return;

        // One normal FM action, addressed to the actual local manager and never retried.
        // The separate save check determines whether FM applied the action.
        holidayBoundary = probe with { Requested = date };
        channel!.SendEvent((uint)InteropEventIDs.EventFmxDoAction, reference, data);
        Log.LogInfo($"HOLIDAY MOVE submitted day={date:yyyy-MM-dd} uid={move.Player.Unique} " +
            $"birth={move.Player.Birth:yyyy-MM-dd} parent={club} source={source} target={target} " +
            $"sourceClub={academy.U18} targetClub={academy.U20} return={probe.Until:yyyy-MM-dd}.");
    }
}
