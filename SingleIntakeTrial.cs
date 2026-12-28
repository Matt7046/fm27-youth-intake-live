using FM.GamePlugin;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private int singleIntakeAttemptYear;
    private int ageOnlyAttemptYear;
    private Promotion[] pendingManagedAgeMoves=Array.Empty<Promotion>();
    private DateTime managedAgeMoveDay;
    private long nextManagedAgeCheck;
    private DateTime singleIntakeComplete;
    private string? singleIntakeLastWaiting;
    private Registration[] deferredSeniorIntake=Array.Empty<Registration>();
    private int deferredIntakeYear;
    private DateTime lastDeferredIntakeCheck;
    private long nextSingleIntakePlan;
    private readonly HashSet<int> requestedSeniorIntake=new();

    private bool SingleIntakeTrial => julyAcademyCalendar;

    private int? IntakeProtectedClub(Dictionary<int,ClubLists.School> schools)
    {
        if (initial is not {} loaded || season.Career is not {} mapping) return null;
        if (mapping.Matches(loaded,selected))
            return JuneReview.Protected(selected,loaded.Unemployed,schools,loaded.Club);
        // A live switch between affiliates keeps the parent club protected.
        if (!loaded.Unemployed && selected is >0 &&
            schools.Values.Any(s=>JuneReview.InScope(s.A,loaded.Club) &&
                s.Sides.Values.Any(v=>v.Id==selected)))
            return JuneReview.Protected(selected,false,schools,loaded.Club);
        var former = FormerHolidayTeam(day);
        return former.HasValue && mapping.Matches(loaded,former)
            ? JuneReview.Protected(former,false,schools,loaded.Club) : null;
    }

    private int? ManagedIntakeTeam(Dictionary<int,ClubLists.School> schools,int protectedClub) {
        if (selected is not >0 || !schools.TryGetValue(protectedClub,out var school)) return null;
        return school.Sides.FirstOrDefault(side=>side.Value.Id==selected).Key;
    }

    private bool SingleIntakeSafe(DateTime expected) =>
        SingleIntakeTrial && juneSession && career && !blocked && !managerChanged && !checkRecovery &&
        CareerContext() && !File.Exists(StopFile) && day == expected && Idle();

    private void ClearSingleIntake()
    {
        singleIntakeAttemptYear = 0;
        ageOnlyAttemptYear = 0;
        pendingManagedAgeMoves=Array.Empty<Promotion>();
        managedAgeMoveDay=default;
        nextManagedAgeCheck=0;
        singleIntakeComplete = default;
        singleIntakeLastWaiting = null;
        deferredSeniorIntake=Array.Empty<Registration>();
        deferredIntakeYear=0;
        lastDeferredIntakeCheck=default;
        nextSingleIntakePlan=0;
        requestedSeniorIntake.Clear();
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
        if (!IntakeRouting.CanRecheck(day) ||
            !SingleIntakeSafe(day) || db is not { } reader || cachedSchools is not { } schools)
            return;
        var date = day;
        VerifyManagedAgeMoves(date,reader,schools);
        if (!IntakeRouting.IsDue(date,singleIntakeAttemptYear)) {
            LoadDeferredIntake(date);
            if (deferredSeniorIntake.Length>0)
                RecheckSeniorIntake(date,reader,schools);
            return;
        }
        if (singleKeeperReference?.Day.Year != date.Year || singleKeeperSchools == null || singleKeeperReference.Known.Count==0) {
            WaitSingleIntake(date,"verified pre-intake goalkeeper reference missing");
            ApplyAgeMovesWithoutIntakeReference(date,reader,schools);
            return;
        }
        if (WaitingForJulyCalendar) {
            WaitSingleIntake(date,"reading the current U18 season calendar");
            return;
        }
        var now=Environment.TickCount64;
        if (now<nextSingleIntakePlan)return;
        nextSingleIntakePlan=now+1200;

        var reference = singleKeeperReference.Known;
        int previousHighest = reference.Max();

        if (IntakeProtectedClub(schools) is not {} protect) {
            WaitSingleIntake(date,"manager club cannot be verified");
            return;
        }
        var managedClub=ManagedIntakeTeam(schools,protect);
        var verifiedSchools=schools.Values.Where(s=>!singleKeeperCalendar!.Snapshot.Partial ||
            singleKeeperSchools.ContainsKey(s.A.Parent)).ToDictionary(s=>s.A.Parent);
        var families=verifiedSchools.Values.Where(s=>IntakeRouting.RoutesIntake(s.A,protect,managedClub))
            .ToDictionary(s=>s.A.Parent);
        var before=verifiedSchools.Values.SelectMany(reader.Members).OrderBy(row=>row.Person).ToArray();
        // Validate the persisted calendar and its PA calibration before any
        // moves. The keeper check performs a fresh read after the transaction.
        reader.ObserveSpring(date,singleKeeperSeasonCalendar??singleKeeperCalendar!,singleKeeperSchools,
            reference,verifiedJulyCalendar:true);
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
        var deferredSenior = new List<Registration>();
        var cohortCounts = new List<string>();
        foreach (var school in families.Values)
        {
            var club=school.A;
            var players=groups[club.Parent].ToArray();
            var target=reader.MissingYouthTarget(school,club.U18);
            if (!IntakeRouting.VerifiedCohort(players))
            {
                Warn($"INTAKE routing deferred date={date:yyyy-MM-dd} club={club.Name} " +
                    $"parent={club.Parent} count={players.Length} reason=unverified-cohort.");
                continue;
            }
            int skipped=0, senior=0;
            foreach (var row in players)
            {
                if (target!="" || !IntakeRouting.VerifiedYouthSource(club,row,previousHighest) ||
                    row.Current!=club.U18 && reader.MissingYouthAssignment(school,row)!="")
                {
                    skipped++;
                    if(row.Current==club.Parent) {
                        senior++;
                        if(row.Attached && row.Unique>previousHighest)deferredSenior.Add(row);
                    }
                    continue;
                }
                verified.Add(row);
            }
            if(skipped>0)
                Warn($"INTAKE routing deferred date={date:yyyy-MM-dd} club={club.Name} " +
                    $"parent={club.Parent} count={skipped} senior={senior} " +
                    $"reason={(target==""?"unverified-youth-assignment":target)}.");
            cohortCounts.Add($"{club.Name}={players.Length-skipped}/{players.Length}");
        }

        var intake = verified.Where(row => row.Current != families[row.Parent].A.U18)
            .Select(row => new Promotion(row, families[row.Parent].A.U18)).ToArray();
        int alreadyUnder18 = verified.Count - intake.Length;
        var promotions=PlanAgeMoves(date,verifiedSchools,before,protect,managedClub);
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
        deferredSeniorIntake=deferredSenior.ToArray();
        StoreDeferredIntake(date);
        try
        {
            // A confirmed storage constraint does not invalidate the other academies.
            // FitYouth retries only before writes, with the whole constrained club excluded.
            var completed = moves.ToList();
            int reused = ClubLists.FitYouth(completed,
                batch => reader.ApplyVerifiedRoster(verifiedSchools, batch, () => SingleIntakeSafe(date),
                    true, before, false, allowOtherYouthBuffers:true),
                (parent, reason) => Warn($"INTAKE combined deferred date={date:yyyy-MM-dd} " +
                    $"club={verifiedSchools[parent].A.Name} parent={parent}. {reason}"));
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
            ReviewCalendarPrimavera(date,reader,schools,protect);
            FillShortUnder18(date,reader,protect);
            RequestManagedSeniorIntake(date,reader,verifiedSchools,protect,managedClub);
            if (initial?.Date!=date || completed.Count>0 || converted>0)
                ShowSingleIntakeNotice(date, completed.Count-intakeDone.Length, intakeDone.Length, converted);
        }
        catch (InvalidOperationException error)
        {
            Warn("INTAKE combined stopped. " + error.Message);
        }
    }

    private static Promotion[] PlanAgeMoves(DateTime date,Dictionary<int,ClubLists.School> schools,
        Registration[] before,int protect,int? managedClub) =>
        Graduation.PlanSeasonRollover(date,
            before.Where(row=>Graduation.AllowsRollover(schools[row.Parent].A,protect,managedClub)));

    // The verified live registration and birth date are enough to graduate
    // existing players. The pre-intake snapshot is only needed to identify the
    // new cohort and review its goalkeeper coverage.
    private void ApplyAgeMovesWithoutIntakeReference(DateTime date,ClubLists reader,
        Dictionary<int,ClubLists.School> schools) {
        if(ageOnlyAttemptYear==date.Year || IntakeProtectedClub(schools) is not {} protect)return;
        ageOnlyAttemptYear=date.Year;
        var before=schools.Values.SelectMany(reader.Members).OrderBy(row=>row.Person).ToArray();
        var moves=PlanAgeMoves(date,schools,before,protect,ManagedIntakeTeam(schools,protect));
        var ready=new List<Promotion>();
        foreach(var move in moves) {
            var school=schools[move.Player.Parent];
            var reason=reader.MissingYouthTarget(school,move.Destination);
            if(reason=="")reason=reader.MissingYouthAssignment(school,move.Player);
            if(reason=="")ready.Add(move);
            else Warn($"INTAKE age move held date={date:yyyy-MM-dd} parent={move.Player.Parent} " +
                $"uid={move.Player.Unique} reason={reason}.");
        }
        Promotion[] constrained=Array.Empty<Promotion>();
        ClubLists.FitYouth(ready,
            batch=>reader.ApplyVerifiedRoster(schools,batch,()=>SingleIntakeSafe(date),
                true,before,false,allowOtherYouthBuffers:true),
            (parent,reason)=> {
                Warn($"INTAKE age moves held date={date:yyyy-MM-dd} parent={parent}. {reason}");
                if(parent==protect)constrained=moves.Where(move=>move.Player.Parent==parent).ToArray();
            });
        Log.LogInfo($"INTAKE age moves without pre-intake reference date={date:yyyy-MM-dd}: " +
            $"verified={ready.Count}/{moves.Length}. Contracts unchanged.");
        foreach(var move in ready)
            Log.LogInfo($"INTAKE age move date={date:yyyy-MM-dd} uid={move.Player.Unique} " +
                $"from={move.Player.Current} to={move.Destination}.");
        if(constrained.Length>0)RequestManagedAgeMoves(date,reader,schools,protect,constrained);
        if(ready.Count>0 || pendingManagedAgeMoves.Length>0)
            ShowSingleIntakeNotice(date,ready.Count,0,0,ageOnly:true,pending:pendingManagedAgeMoves.Length);
    }

    private void RequestManagedAgeMoves(DateTime date,ClubLists reader,
        Dictionary<int,ClubLists.School> schools,int parent,Promotion[] constrained) {
        if(parent<=0 || ManagedIntakeTeam(schools,parent)!=parent ||
           channel==null || liveHuman is not int actor || sessionId is not int session)return;
        var school=schools[parent];
        var club=school.A;
        var sides=new[]{club.Parent,club.U23,club.U20,club.U18}
            .Where(uid=>uid>0).Select(uid=>school.Sides[uid].Id).ToArray();
        var live=reader.Members(school).ToLookup(row=>row.Unique);
        var action=Reference(session);
        var sent=new List<Promotion>();
        foreach(var move in constrained) {
            if(!SingleIntakeSafe(date) || liveHuman!=actor || sessionId!=session ||
               ManagedIntakeTeam(schools,parent)!=parent)break;
            var old=move.Player;
            int source=school.Sides[old.Current].Id,target=school.Sides[move.Destination].Id;
            if(live[old.Unique].Take(2).ToArray() is not [var current] || current!=old ||
               !JulyRun.ValidRoute(actor,current.Person,sides,source,target))continue;
            channel.SendEvent((uint)InteropEventIDs.EventFmxDoAction,action,
                BuildAffiliateRequest(actor,current.Person,sides,source,target));
            sent.Add(move);
            Log.LogInfo($"INTAKE FM age move requested date={date:yyyy-MM-dd} uid={old.Unique} from={old.Current} to={move.Destination}.");
        }
        pendingManagedAgeMoves=sent.ToArray();
        managedAgeMoveDay=date;
    }

    private void VerifyManagedAgeMoves(DateTime date,ClubLists reader,Dictionary<int,ClubLists.School> schools) {
        if(pendingManagedAgeMoves.Length==0)return;
        var now=Environment.TickCount64;
        if(now<nextManagedAgeCheck)return;
        nextManagedAgeCheck=now+1200;
        int parent=pendingManagedAgeMoves[0].Player.Parent;
        if(IntakeProtectedClub(schools)!=parent || ManagedIntakeTeam(schools,parent)!=parent) {
            pendingManagedAgeMoves=Array.Empty<Promotion>();
            return;
        }
        var (arrived,origin)=JulyRun.Observe(pendingManagedAgeMoves,reader.Members(schools[parent]).ToArray());
        if(arrived!=pendingManagedAgeMoves.Length && date==managedAgeMoveDay)return;
        Log.LogInfo($"INTAKE FM age moves observed date={date:yyyy-MM-dd} parent={parent} " +
            $"arrived={arrived}/{pendingManagedAgeMoves.Length} origin={origin}.");
        pendingManagedAgeMoves=Array.Empty<Promotion>();
    }

    // Let FM create the missing youth assignment through its normal squad
    // action. Never send this on behalf of CPU clubs or the senior manager.
    private void RequestManagedSeniorIntake(DateTime date,ClubLists reader,
        Dictionary<int,ClubLists.School> schools,int protect,int? managedClub) {
        if(!schools.TryGetValue(protect,out var school) ||
           !IntakeRouting.ControlsAffiliate(school.A,managedClub) ||
           channel==null || liveHuman is not int actor || sessionId is not int session)return;
        var club=school.A;
        var candidates=deferredSeniorIntake.Where(row=>row.Parent==club.Parent).ToArray();
        if(candidates.Length==0)return;
        var live=reader.Members(school).ToLookup(row=>row.Unique);
        var teams=new[]{club.Parent,club.U23,club.U20,club.U18}
            .Where(uid=>uid>0).Select(uid=>school.Sides[uid].Id).ToArray();
        var action=Reference(session);
        foreach(var candidate in candidates) {
            if(!SingleIntakeSafe(date) || liveHuman!=actor || sessionId!=session ||
                ManagedIntakeTeam(schools,protect)!=managedClub)return;
            if(requestedSeniorIntake.Contains(candidate.Unique) ||
               live[candidate.Unique].Take(2).ToArray() is not [var current] ||
               current.Person==actor || !IntakeRouting.CanRequestSeniorIntake(club,managedClub,date,candidate,current))
                continue;
            var data=BuildAffiliateRequest(actor,current.Person,teams,teams[0],teams[^1]);
            requestedSeniorIntake.Add(current.Unique);
            channel.SendEvent((uint)InteropEventIDs.EventFmxDoAction,action,data);
            Log.LogInfo($"INTAKE senior to U18 requested date={date:yyyy-MM-dd} parent={club.Parent} uid={current.Unique}.");
        }
    }

    private void FillShortUnder18(DateTime date,ClubLists reader,int protect) {
        if (singleKeeperSeasonCalendar is not {} calendar || singleKeeperSchools==null ||
            singleKeeperReference==null)return;
        var fresh=reader.ObserveSpring(date,calendar,singleKeeperSchools,singleKeeperReference.Known,
            verifiedJulyCalendar:true);
        var byClub=fresh.Facts.Snapshot.Players.ToLookup(p=>p.Parent);
        var schools=singleKeeperSchools.Where(p=>!JuneReview.InScope(p.Value.A,protect) &&
            calendar.Snapshot.Families.ContainsKey(p.Key))
            .ToDictionary(p=>p.Key,p=>p.Value);
        var moves=new List<Promotion>();
        var cutoff=Graduation.AllieviFrom(date.Year);
        foreach (var (parent,school) in schools) {
            var club=school.A;
            var family=calendar.Snapshot.Families[parent];
            bool academy=club.Parent==YouthBalance.SanMarinoAcademy && family.SammarineseCalendar;
            var current=byClub[parent].ToArray();
            if (current.Count(p=>p.Current==club.U18 && p.Birth>=cutoff && p.Available(date))>=11 ||
                reader.MissingYouthTarget(school,club.U18)!="")continue;
            var verified=new Dictionary<int,Registration>();
            foreach (var row in fresh.Teams[parent].Where(r=>(r.Current==club.U20 || academy && r.Current==club.Parent) && r.Attached &&
                r.Birth>=cutoff && r.End>date)) {
                string issue=reader.MissingYouthAssignment(school,row);
                if (issue=="") verified.Add(row.Unique,row);
                else if (academy && row.Current==club.Parent)
                    Log.LogInfo($"INTAKE Academy senior candidate held uid={row.Unique} reason={issue}.");
            }
            moves.AddRange(YouthBalance.FillFromOlderSquads(family,current,date,
                verified.Keys.ToHashSet()).Select(p=>new Promotion(verified[p.Id],club.U18)));
        }
        if (moves.Count==0)return;
        var before=schools.Keys.SelectMany(parent=>fresh.Teams[parent]).OrderBy(row=>row.Person).ToArray();
        ClubLists.FitYouth(moves,
            batch=>reader.ApplyVerifiedRoster(schools,batch,()=>SingleIntakeSafe(date),
                true,before,followUp:true),
            (parent,reason)=>Warn($"INTAKE U18 balance held date={date:yyyy-MM-dd} parent={parent}. {reason}"));
        foreach (var move in moves)
            Log.LogInfo($"INTAKE U18 balance date={date:yyyy-MM-dd} parent={move.Player.Parent} " +
                        $"uid={move.Player.Unique} to={move.Destination}. Contract unchanged.");
    }

    private void ReviewCalendarPrimavera(DateTime date,ClubLists reader,
        Dictionary<int,ClubLists.School> standard,int protect) {
        if (singleKeeperSeasonCalendar is not {} calendar || singleKeeperSchools==null)return;
        var schools=singleKeeperSchools.Where(p=>!standard.ContainsKey(p.Key) &&
            calendar.Snapshot.Families[p.Key].Primavera &&
            p.Key!=YouthBalance.SanMarinoAcademy && Graduation.AllowsRollover(
                p.Value.A,protect,ManagedIntakeTeam(singleKeeperSchools,p.Key)))
            .ToDictionary(p=>p.Key,p=>p.Value);
        var before=schools.Values.SelectMany(reader.Members).OrderBy(row=>row.Person).ToArray();
        var academies=schools.ToDictionary(p=>p.Key,p=>p.Value.A);
        var planned=Graduation.PlanCalendarPrimavera(date,before,academies);
        var moves=new List<Promotion>();
        foreach (var group in planned.GroupBy(move=>move.Player.Parent)) {
            var school=schools[group.Key];
            int held=0;
            foreach (var move in group) {
                if (reader.MissingYouthTarget(school,move.Destination)=="" &&
                    reader.MissingYouthAssignment(school,move.Player)=="")moves.Add(move);
                else held++;
            }
            Log.LogInfo($"INTAKE Primavera over-age date={date:yyyy-MM-dd} parent={group.Key} " +
                        $"eligible={group.Count()-held} held={held}.");
        }
        ClubLists.FitYouth(moves,
            batch=>reader.ApplyVerifiedRoster(schools,batch,()=>SingleIntakeSafe(date),
                true,before,false,allowOtherYouthBuffers:true),
            (parent,reason)=>Warn($"INTAKE Primavera held date={date:yyyy-MM-dd} parent={parent}. {reason}"));
        foreach (var move in moves)
            Log.LogInfo($"INTAKE Primavera graduate date={date:yyyy-MM-dd} parent={move.Player.Parent} " +
                        $"uid={move.Player.Unique} to={move.Destination}. Contract unchanged.");
    }

    private string DeferredIntakePath(int year)=>Path.Combine(juneFolder,$"july-deferred-{year}.json");

    private void StoreDeferredIntake(DateTime date) {
        deferredIntakeYear=date.Year;
        try {
            new DeferredIntake(juneId,initial!.Club,date,deferredSeniorIntake).Write(DeferredIntakePath(date.Year));
        } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
            Warn("INTAKE deferred registrations could not be saved: "+error.Message);
        }
    }

    private void LoadDeferredIntake(DateTime date) {
        if (deferredIntakeYear==date.Year)return;
        deferredIntakeYear=date.Year;
        deferredSeniorIntake=Array.Empty<Registration>();
        try {
            var saved=DeferredIntake.Read(DeferredIntakePath(date.Year));
            if (saved?.Matches(juneId,initial!.Club,initial.Date,date)==true) {
                deferredSeniorIntake=saved.Players;
                Log.LogInfo($"INTAKE deferred registrations restored date={date:yyyy-MM-dd} count={saved.Players.Length}.");
            }
        } catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or
            System.Text.Json.JsonException) {
            Warn("INTAKE deferred registrations could not be restored: "+error.Message);
        }
    }

    private void RecheckSeniorIntake(DateTime date,ClubLists reader,Dictionary<int,ClubLists.School> schools) {
        if (lastDeferredIntakeCheck==date || IntakeProtectedClub(schools) is not {} protect)return;
        lastDeferredIntakeCheck=date;

        var parents=deferredSeniorIntake.Select(row=>row.Parent).ToHashSet();
        var managedClub=ManagedIntakeTeam(schools,protect);
        var eligibleSchools=schools.Values.Where(s=>parents.Contains(s.A.Parent) &&
                IntakeRouting.RoutesIntake(s.A,protect,managedClub))
            .ToDictionary(s=>s.A.Parent);
        var before=eligibleSchools.Values.SelectMany(reader.Members).OrderBy(row=>row.Person).ToArray();
        var live=before.ToLookup(row=>row.Unique);
        var finished=new HashSet<int>();
        var moves=new List<Promotion>();
        foreach (var original in deferredSeniorIntake) {
            if (!eligibleSchools.TryGetValue(original.Parent,out var school))continue;
            var matches=live[original.Unique].Take(2).ToArray();
            if (matches is not [var current] || current.End<=date ||
                !IntakeRouting.SameIntakeAfterSenior(school.A,original,current))
                continue;
            if (current.Current==school.A.U18) {
                finished.Add(current.Unique);
                continue;
            }
            if (reader.MissingYouthTarget(school,school.A.U18)=="" && reader.MissingYouthAssignment(school,current)=="") {
                moves.Add(new(current,school.A.U18));
            }
        }
        ClubLists.FitYouth(moves,
            batch=>reader.ApplyVerifiedRoster(eligibleSchools,batch,()=>SingleIntakeSafe(date),
                true,before,false,allowOtherYouthBuffers:true),
            (parent,reason)=>Warn($"INTAKE late youth held date={date:yyyy-MM-dd} parent={parent}. {reason}"));
        foreach (var move in moves) {
            finished.Add(move.Player.Unique);
            Log.LogInfo($"INTAKE late youth verified date={date:yyyy-MM-dd} parent={move.Player.Parent} " +
                        $"uid={move.Player.Unique} from={move.Player.Current} to={move.Destination}.");
        }
        deferredSeniorIntake=deferredSeniorIntake.Where(row=>!finished.Contains(row.Unique)).ToArray();
        RequestManagedSeniorIntake(date,reader,eligibleSchools,protect,managedClub);
    }
}
