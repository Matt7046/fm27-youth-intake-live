namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private int singleIntakeAttemptYear;
    private DateTime singleIntakeComplete;
    private string? singleIntakeLastWaiting;

    private bool SingleIntakeTrial => julyAcademyCalendar;

    private int? IntakeProtectedClub(Dictionary<int,ClubLists.School> schools) =>
        initial is {} loaded && season.Career?.Matches(loaded,selected)==true
            ? JuneReview.Protected(selected,loaded.Unemployed,schools,loaded.Club) : null;

    private bool SingleIntakeSafe(DateTime expected) =>
        SingleIntakeTrial && career && !blocked && !managerChanged && !checkRecovery &&
        CareerContext() && !File.Exists(StopFile) && day == expected && Idle();

    private void ClearSingleIntake()
    {
        singleIntakeAttemptYear = 0;
        singleIntakeComplete = default;
        singleIntakeLastWaiting = null;
        ClearSingleKeeperReference();
    }

    private HolidayLeg? SingleIntakeLeg(DateTime until, int actor, int session)
    {
        if (!CareerContext() || cachedSchools?.Count != Academy.All.Length ||
            until <= day || until > day.AddYears(HolidayLeg.MaximumYears)) return null;

        for (int year = Math.Max(2027, day.Year); year <= until.Year; year++)
        {
            DateTime intake = new(year, 7, IntakeRouting.ScheduledDay);
            if (intake > day && intake < until)
                return new(day, until, actor, session, selected, intake, HolidayTask.IntakeRouting);
        }
        return null;
    }

    private void WaitSingleIntake(DateTime date,string reason)
    {
        if (singleIntakeLastWaiting == reason) return;
        singleIntakeLastWaiting = reason;
        Warn($"INTAKE combined waiting on {date:yyyy-MM-dd}: {reason}.");
    }

    private void SingleIntakeTick()
    {
        if (!IntakeRouting.IsDue(day, singleIntakeAttemptYear) ||
            !SingleIntakeSafe(day) || db is not { } reader || cachedSchools is not { } schools)
            return;
        var date = day;
        if (singleKeeperReference?.Day.Year != date.Year || singleKeeperSchools == null || singleKeeperReference.Known.Count==0) {
            WaitSingleIntake(date,"verified pre-intake goalkeeper reference missing");
            return;
        }
        if (WaitingForJulyCalendar) {
            WaitSingleIntake(date,"reading the current U18 season calendar");
            return;
        }

        var reference = singleKeeperReference.Known;
        int previousHighest = reference.Max();

        if (IntakeProtectedClub(schools) is not {} protect) {
            WaitSingleIntake(date,"manager club cannot be verified");
            return;
        }
        var families = Family.All.Where(family => family.Parent!=protect)
            .Select(family => schools[family.Parent]).ToDictionary(school => school.A.Parent);
        var before = schools.Values.SelectMany(reader.Members).OrderBy(row => row.Person).ToArray();
        var cohort = before.Where(row => families.ContainsKey(row.Parent) &&
            !reference.Contains(row.Unique) && row.Unique > 0 &&
            row.Start >= new DateTime(date.Year, 7, 15) && row.Start <= new DateTime(date.Year, 7, 17) &&
            row.End > date && row.Birth >= Graduation.AllieviFrom(date.Year) &&
            row.Birth <= date.AddYears(-14)).ToArray();
        if (cohort.Select(row => row.Unique).Distinct().Count() != cohort.Length)
        {
            WaitSingleIntake(date,"duplicate intake identity");
            return;
        }

        // FM can sign a complete intake to the senior side without producing
        // the secondary registration that the youth move updates. Keep the
        // verified moves for other players and finish the holiday checkpoint.
        var groups = cohort.ToLookup(row=>row.Parent);
        var verified = new List<Registration>();
        var cohortCounts = new List<string>();
        foreach (var school in families.Values)
        {
            var club=school.A;
            var players=groups[club.Parent].ToArray();
            var target=reader.MissingYouthTarget(school,club.U18);
            if (!IntakeRouting.VerifiedCohort(players) || target!="")
            {
                Warn($"INTAKE routing deferred date={date:yyyy-MM-dd} club={club.Name} " +
                    $"parent={club.Parent} count={players.Length} reason={(target==""?"unverified-cohort":target)}.");
                continue;
            }
            int skipped=0, senior=0;
            foreach (var row in players)
            {
                if (!IntakeRouting.VerifiedYouthSource(club,row,previousHighest) ||
                    row.Current!=club.U18 && reader.MissingYouthAssignment(school,row)!="")
                {
                    skipped++;
                    if(row.Current==club.Parent)senior++;
                    continue;
                }
                verified.Add(row);
            }
            if(skipped>0)
                Warn($"INTAKE routing deferred date={date:yyyy-MM-dd} club={club.Name} " +
                    $"parent={club.Parent} count={skipped} senior={senior} reason=unverified-youth-assignment.");
            cohortCounts.Add($"{club.Name}={players.Length-skipped}/{players.Length}");
        }

        var intake = verified.Where(row => row.Current != families[row.Parent].A.U18)
            .Select(row => new Promotion(row, families[row.Parent].A.U18)).ToArray();
        int alreadyUnder18 = verified.Count - intake.Length;
        var promotions = Graduation.PlanSeasonRollover(date, before);
        var moves = promotions.Concat(intake).ToArray();
        singleIntakeAttemptYear = date.Year;
        if (moves.Select(move => move.Player.Unique).Distinct().Count() != moves.Length)
        {
            Warn("INTAKE combined stopped. A player appears in both plans.");
            return;
        }

        if (date.Month!=7 || date.Day!=IntakeRouting.ScheduledDay)
            Log.LogInfo($"INTAKE combined catch-up {date:yyyy-MM-dd} (scheduled {date.Year}-07-{IntakeRouting.ScheduledDay:00}).");
        Log.LogInfo($"INTAKE combined plan {date:yyyy-MM-dd}: promotions={promotions.Length}; " +
            string.Join(", ",cohortCounts) + ".");
        try
        {
            // A confirmed storage constraint does not invalidate the other academies.
            // FitYouth retries only before writes, with the whole constrained club excluded.
            var completed = moves.ToList();
            int reused = ClubLists.FitYouth(completed,
                batch => reader.ApplyVerifiedRoster(schools, batch, () => SingleIntakeSafe(date),
                    true, before, false, allowOtherYouthBuffers:true),
                (parent, reason) => Warn($"INTAKE combined deferred date={date:yyyy-MM-dd} " +
                    $"club={schools[parent].A.Name} parent={parent}. {reason}"));
            var intakeIds = intake.Select(move => move.Player.Unique).ToHashSet();
            var intakeDone = completed.Where(move => intakeIds.Contains(move.Player.Unique)).ToArray();
            int fromUnder23 = intakeDone.Count(move => move.Player.Current == families[move.Player.Parent].A.U23);
            Log.LogInfo($"INTAKE combined verified promotions={completed.Count-intakeDone.Length}, " +
                        $"U20 to U18={intakeDone.Length-fromUnder23}; U23 to U18={fromUnder23}; " +
                        $"already U18={alreadyUnder18}; {reused} squad buffers reassigned. Contracts unchanged.");
            foreach (var move in completed)
                Log.LogInfo($"INTAKE combined move date={date:yyyy-MM-dd} uid={move.Player.Unique} " +
                            $"from={move.Player.Current} to={move.Destination}.");
            int converted = ReviewSingleKeeperCoverage(date,reader);
            singleIntakeComplete = date;
            ShowSingleIntakeNotice(date, completed.Count-intakeDone.Length, intakeDone.Length, converted);
        }
        catch (InvalidOperationException error)
        {
            Warn("INTAKE combined stopped. " + error.Message);
        }
    }
}
