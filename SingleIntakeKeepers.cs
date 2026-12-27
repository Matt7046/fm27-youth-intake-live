using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    ReviewRun? singleKeeperReader;
    ReviewRun? singleKeeperSeasonReader;
    IntakeObservation? singleKeeperCalendar;
    IntakeObservation? singleKeeperSeasonCalendar;
    IntakeObservation? singleKeeperReference;
    Dictionary<int,ClubLists.School>? singleKeeperSchools;
    HashSet<int>? singleKeeperCatchUp;
    int singleKeeperYear;
    bool checkedJulyReference;
    long nextSingleKeeperCheck, singleKeeperSeasonStarted;

    bool WaitingForJulyCalendar =>
        singleKeeperSeasonCalendar == null && singleKeeperSeasonReader != null &&
        Environment.TickCount64 - singleKeeperSeasonStarted < 45_000;

    void ClearSingleKeeperReference() {
        singleKeeperReader?.Dispose();
        singleKeeperReader=null;
        singleKeeperSeasonReader?.Dispose();
        singleKeeperSeasonReader=null;
        singleKeeperSeasonCalendar=null;
        singleKeeperCalendar=null;
        singleKeeperReference=null;
        singleKeeperSchools=null;
        singleKeeperCatchUp=null;
        singleKeeperYear=0;
        checkedJulyReference=false;
        nextSingleKeeperCheck=singleKeeperSeasonStarted=0;
    }

    void ObserveSingleKeeperReference() {
        if (day.Year<2027 ||
            (day.Month is <6 or >7 && !IntakeRouting.IsRunDate(day)) ||
            !juneSession || !CareerContext() || blocked || managerChanged || checkRecovery ||
            db is not { } reader || initial==null ||
            control==null || control.IsLoading || File.Exists(StopFile)) return;
        const Flags excluded=Flags.Saving|Flags.Match|Flags.MatchLoading|Flags.TeamTalk|
            Flags.WarmUp|Flags.LeaveMatch|Flags.AddingHumanManager|Flags.NeedHumanManager;
        if ((control.m_gameStateFlags & excluded)!=0) return;
        if (singleKeeperYear!=day.Year) {
            ClearSingleKeeperReference();
            singleKeeperYear=day.Year;
        }
        var now=Environment.TickCount64;
        if (now<nextSingleKeeperCheck) return;
        nextSingleKeeperCheck=now+1200;

        try {
            if (singleKeeperReference!=null) {
                ObserveCurrentKeeperSeason(reader);
                if (singleKeeperCatchUp is {} clubs && SingleIntakeSafe(day) && IntakeRouting.IsRunDate(day)) {
                    singleKeeperCatchUp=null;
                    var catchUpDate=day;
                    int converted=ReviewSingleKeeperCoverage(catchUpDate,reader,clubs);
                    Log.LogInfo($"INTAKE keeper catch-up date={catchUpDate:yyyy-MM-dd} clubs={clubs.Count} converted={converted}.");
                    if (cachedSchools is {} standard && IntakeProtectedClub(standard) is {} protect) {
                        ReviewCalendarPrimavera(catchUpDate,reader,standard,protect);
                        FillShortUnder18(catchUpDate,reader,protect);
                    }
                }
                return;
            }

            bool afterIntake=day.Month>7 || day.Month==7 && day.Day>14;
            var referencePath=Path.Combine(juneFolder,$"july-reference-{day.Year}.json");
            if (afterIntake && !checkedJulyReference) {
                checkedJulyReference=true;
                var savedReference=JulyReference.Read(referencePath);
                if (savedReference?.Matches(juneId,initial.Club,initial.Date,day)==true) {
                    var families=savedReference.Families.ToDictionary(f=>f.Club.Parent);
                    var clubs=families.ToDictionary(p=>p.Key,p=>p.Value.Club);
                    var restoredSchools=reader.Schools(calendar:clubs);
                    if (restoredSchools.Count!=families.Count || families.Any(p=>
                        !restoredSchools.TryGetValue(p.Key,out var school) || school.A!=p.Value.Club ||
                        school.Sides.Count!=p.Value.Teams.Count || p.Value.Teams.Any(team=>
                            !school.Sides.TryGetValue(team.Key,out var side) || team.Value!=side.Id)))
                        throw new InvalidDataException("Changed academy IDs in restored July reference");
                    var snapshot=new YouthSnapshot(families,Array.Empty<YouthPlayer>(),savedReference.Partial);
                    var known=savedReference.Known.ToHashSet();
                    var potentials=savedReference.Potentials.ToDictionary(p=>p.Key,p=>(0,p.Value));
                    singleKeeperCalendar=new(savedReference.Calendar,snapshot,known,potentials);
                    singleKeeperReference=new(savedReference.Observed,snapshot,known,new());
                    singleKeeperSchools=restoredSchools;
                    Log.LogInfo($"INTAKE keeper reference restored {savedReference.Observed:yyyy-MM-dd} " +
                                $"clubs={restoredSchools.Count} identities={known.Count}.");
                    ObserveCurrentKeeperSeason(reader);
                    return;
                }
            }

            if (singleKeeperCalendar==null) {
                if (singleKeeperReader==null) {
                    var path=FindSingleKeeperCalendar(currentSeason:false,referenceOnly:afterIntake);
                    if (path!=null) {
                        var saved=SaveSummary.Load(path);
                        singleKeeperReader=new ReviewRun(ReaderPath,ReaderSHA,KeeperRoot,path,saved.Date,juneId,saved.Club,
                            true,true,transientInput:true,summer:true);
                        Log.LogInfo($"INTAKE keeper calendar reading {saved.Date:yyyy-MM-dd}.");
                    }
                    return;
                }
                if (singleKeeperReader.Pending)return;
                singleKeeperCalendar=singleKeeperReader.Spring();
                singleKeeperReader.Dispose();
                singleKeeperReader=null;
            }
            if (!afterIntake && !JulyReference.BeforeIntake(day)) return;

            var calendar=singleKeeperCalendar;
            if (afterIntake && !JulyReference.BeforeIntake(calendar.Day)) {
                // A spring calendar alone cannot establish a pre-intake roster
                // after resuming in July. Look for an actual July rotation save.
                singleKeeperCalendar=null;
                return;
            }
            var date=day;
            var map=calendar.Snapshot.Families.ToDictionary(p=>p.Key,p=>p.Value.Club);
            var schools=reader.Schools(calendar:map);
            var live=reader.ObserveSpring(date,calendar,schools,calendar.Known,verifiedJulyCalendar:true).Facts;
            if (day!=date || !CareerContext() || control.IsLoading || (control.m_gameStateFlags & excluded)!=0)
                return;
            var observation=afterIntake?calendar:live;
            var recorded=new JulyReference(juneId,initial.Club,observation.Day,calendar.Day,
                calendar.Snapshot.Families.Values.ToArray(),observation.Known.ToArray(),
                calendar.Levels.Where(p=>p.Value.PA is >=1 and <=200).ToDictionary(p=>p.Key,p=>p.Value.PA),
                calendar.Snapshot.Partial);
            if (!recorded.Matches(juneId,initial.Club,date,date))
                throw new InvalidDataException("Invalid July reference");
            singleKeeperSchools=schools;
            singleKeeperReference=observation;
            recorded.Write(referencePath);
            if (calendar.Snapshot.Partial)
                Log.LogInfo("INTAKE Under 18 Serie C calendar unavailable. Using verified Serie A/B youth clubs.");
            Log.LogInfo($"INTAKE keeper reference {observation.Day:yyyy-MM-dd} clubs={schools.Count} " +
                        $"identities={observation.Known.Count} source={(afterIntake?"rotation":"live")}.");
            if (afterIntake)ObserveCurrentKeeperSeason(reader);
        } catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException or
            UnauthorizedAccessException or System.Text.Json.JsonException) {
            singleKeeperReader?.Dispose();
            singleKeeperReader=null;
            singleKeeperSeasonReader?.Dispose();
            singleKeeperSeasonReader=null;
            nextSingleKeeperCheck=now+3000;
            Warn("INTAKE keeper reference waiting: "+error.Message);
        }
    }

    void ObserveCurrentKeeperSeason(ClubLists reader) {
        if (singleKeeperSeasonCalendar!=null) return;
        var basis=singleKeeperCalendar!;
        if (basis.Day.Month==7) {
            singleKeeperSeasonCalendar=basis;
            return;
        }
        if (singleKeeperSeasonReader==null) {
            var path=FindSingleKeeperCalendar(currentSeason:true);
            if (path==null)return;
            var saved=SaveSummary.Load(path);
            singleKeeperSeasonReader=new ReviewRun(ReaderPath,ReaderSHA,KeeperRoot,path,saved.Date,juneId,
                saved.Club,true,true,transientInput:true,summer:true);
            singleKeeperSeasonStarted=Environment.TickCount64;
            Log.LogInfo($"INTAKE keeper new season reading {saved.Date:yyyy-MM-dd}.");
            return;
        }
        if (singleKeeperSeasonReader.Pending)return;
        var calendar=singleKeeperSeasonReader.Spring();
        var map=calendar.Snapshot.Families.ToDictionary(p=>p.Key,p=>p.Value.Club);
        var schools=reader.Schools(calendar:map);
        if (schools.Count!=map.Count || !calendar.Snapshot.Partial && !schools.ContainsKey(YouthBalance.SanMarinoAcademy))
            throw new InvalidDataException("Incomplete live academy list for the current season.");
        var newcomers=schools.Keys.Except(singleKeeperSchools!.Keys).ToHashSet();
        Log.LogInfo($"INTAKE keeper new season confirmed {calendar.Day:yyyy-MM-dd} clubs={schools.Count} " +
                    $"newcomers={string.Join(",",newcomers.OrderBy(id=>id))}.");
        if (singleIntakeComplete.Year==day.Year) singleKeeperCatchUp=newcomers;
        singleKeeperSeasonCalendar=calendar;
        singleKeeperSchools=schools;
        singleKeeperSeasonReader.Dispose();
        singleKeeperSeasonReader=null;
    }

    string? FindSingleKeeperCalendar(bool currentSeason,bool referenceOnly=false) {
        foreach (var slot in SaveRotation.Slots(approved)) {
            var path=Path.Combine(Games,slot.FileName);
            if (!ReviewRun.Regular(path))continue;
            SaveSummary saved;
            string identity;
            try { saved=SaveSummary.Load(path,out identity); }
            catch (Exception error) when (error is IOException or InvalidDataException) { continue; }
            if (identity==juneId && CareerMap.SameEmployer(saved.Club,initial!.Club) &&
                saved.Date<=day && saved.Date.Year==day.Year &&
                (!referenceOnly || JulyReference.BeforeIntake(saved.Date) && saved.Date<=initial.Date) &&
                (currentSeason ? saved.Date.Month==7 || IntakeRouting.IsRunDate(saved.Date) :
                    saved.Date>=new DateTime(day.Year,4,1) && saved.Date<new DateTime(day.Year,7,15)))
                return path;
        }
        return null;
    }

    int ReviewSingleKeeperCoverage(DateTime date, ClubLists reader, HashSet<int>? onlyClubs=null) {
        bool Stable()=>SingleIntakeSafe(date);
        var before=singleKeeperReference!;
        var schools=singleKeeperSchools!;
        var calendar=singleKeeperSeasonCalendar??singleKeeperCalendar!;
        if (singleKeeperSeasonCalendar==null)
            Warn($"INTAKE keeper calendar fallback date={date:yyyy-MM-dd}: " +
                 $"using verified {calendar.Day:yyyy-MM-dd} list; newly eligible clubs are unverified.");
        var current=reader.ObserveSpring(date,calendar,schools,before.Known,verifiedJulyCalendar:true);
        if (!Stable())throw new InvalidDataException("Intake context changed before keeper verification.");
        var clubs=current.Facts.Snapshot.Players.ToLookup(p=>p.Parent);
        int converted=0;
        int protect = IntakeProtectedClub(cachedSchools!) ??
            throw new InvalidDataException("Manager club cannot be verified for intake");
        var reviewClubs=schools.Values.Where(s=>onlyClubs==null || onlyClubs.Contains(s.A.Parent))
            .OrderBy(s=>s.A.Parent).ToArray();
        foreach (var school in reviewClubs) {
            if (school.A.Parent==YouthBalance.SanMarinoAcademy || JuneReview.InScope(school.A,protect))continue;
            int parent=school.A.Parent;
            var members=clubs[parent].ToArray();
            var group=SingleKeeperCohort(date,school.A,members,before,current);
            if (group==null)continue;
            var profiles=current.Data.Fallback(group,ExtraPlace.Unavailable);
            var keeperCutoff=Graduation.AllieviFrom(date.Year);
            if (profiles.Length==0 &&
                !members.Any(p=>p.Gk==20 && p.Birth>=keeperCutoff && p.Available(date))) {
                var clubGroup=SingleKeeperCohort(date,school.A,members,before,current,includeSenior:true);
                if (clubGroup!=null) {
                    profiles=current.Data.Fallback(clubGroup,ExtraPlace.Unavailable);
                    if (profiles.Length>0) {
                        group=clubGroup;
                        Log.LogInfo($"INTAKE keeper senior fallback date={date:yyyy-MM-dd} parent={parent}.");
                    }
                }
            }
            if (profiles.Length==0) {
                Log.LogWarning($"INTAKE keeper held date={date:yyyy-MM-dd} parent={parent} covered={group.CoveredKeepers}.");
                continue;
            }
            reader.ApplyKeeperProfiles(school,current.Teams[parent],group,profiles,Stable);
            converted+=profiles.Length;
            foreach (var profile in profiles)
                Log.LogInfo($"INTAKE keeper converted date={date:yyyy-MM-dd} parent={parent} uid={profile.Id} " +
                            $"from={group.CoveredKeepers} CA={profile.CA} PA={profile.PA}.");
        }
        var after=reader.ObserveSpring(date,calendar,schools,before.Known,verifiedJulyCalendar:true);
        if (!Stable())throw new InvalidDataException("Intake context changed after keeper verification.");
        var final=after.Facts.Snapshot.Players.ToLookup(p=>p.Parent);
        var cutoff=Graduation.AllieviFrom(date.Year);
        var firstIntakeDay=new DateTime(date.Year,7,15);
        var lastIntakeDay=firstIntakeDay.AddDays(2);
        var initialIntake=current.Facts.Snapshot.Players.ToLookup(p=>p.Parent);
        int checkedClubs=0, shortUnder18=0;
        var missing=new List<int>();
        foreach (var school in reviewClubs) {
            if (school.A.Parent==YouthBalance.SanMarinoAcademy)continue;
            int parent=school.A.Parent;
            var players=final[parent].Where(p=>p.Birth>=cutoff && p.Available(date)).ToArray();
            int team=players.Count(p=>p.Current==school.A.U18 && p.Gk==20);
            int club=players.Count(p=>p.Gk==20);
            checkedClubs++;
            if (team<IntakeKeeper.TargetKeepers)shortUnder18++;
            if (club==0)missing.Add(parent);

            int eligibleInU18=players.Count(p=>p.Current==school.A.U18);
            if (eligibleInU18<11) {
                var newIntake=initialIntake[parent].Where(p=>p.Birth>=cutoff && p.Available(date) &&
                    p.Start>=firstIntakeDay && p.Start<=lastIntakeDay && !before.Known.Contains(p.Id)).ToArray();
                int overage=final[parent].Count(p=>p.Current==school.A.U18 && p.Birth<cutoff && p.Available(date));
                Log.LogInfo($"INTAKE U18 roster date={date:yyyy-MM-dd} parent={parent} " +
                            $"eligible={eligibleInU18} overage={overage} eligibleInOtherSquads={players.Length-eligibleInU18} " +
                            $"newClubIntake={newIntake.Length} newIntakeOutsideU18={newIntake.Count(p=>p.Current!=school.A.U18)}.");
            }
        }
        Log.LogInfo($"INTAKE keeper coverage date={date:yyyy-MM-dd} clubs={checkedClubs} converted={converted} " +
                    $"under18BelowTwo={shortUnder18} clubsWithoutKeeper={missing.Count} IDs={string.Join(",",missing)}.");
        return converted;
    }

    static IntakeDay? SingleKeeperCohort(DateTime date,Academy club,YouthPlayer[] members,
                                          IntakeObservation before,SpringDay current,bool includeSenior=false) {
        int covered=IntakeDay.Covered(members,club.Parent,club.U18,date);
        if (covered>=IntakeKeeper.TargetKeepers)return null;
        var first=new DateTime(date.Year,7,15);
        var last=first.AddDays(2);
        var cutoff=Graduation.AllieviFrom(date.Year);
        int highestBefore=before.Known.Max();
        var rows=members.Where(p=>p.Id>highestBefore && p.Birth>=cutoff && p.Start>=first && p.Start<=last).ToArray();
        if (rows.Length is <2 or >32 || rows.Select(p=>p.Start).Distinct().Count()!=1 ||
            rows.Select(p=>p.Id).Distinct().Count()!=rows.Length ||
            rows.Any(p=>p.Gk is not (1 or 20) || !p.Available(date) || p.Birth>p.Start.AddYears(-14) ||
                !current.Facts.Levels.TryGetValue(p.Id,out var rating) ||
                rating.CA is <1 or >200 || rating.PA<rating.CA || rating.PA>200))return null;
        NewPlace Place(YouthPlayer p) {
            var level=current.Facts.Levels[p.Id];
            return new(p.Id,club.Parent,p.Birth,p.Start,level.CA,level.PA,p.Gk,true,false);
        }
        if (!IntakeDay.CohortRange(rows.Select(Place).ToArray()))return null;
        // FM can initially keep the whole new intake in the parent squad.
        // On this path the keeper is available to the club while FM is still
        // responsible for its youth registration.
        var arrivals=rows.Where(p=>p.Current==club.U18 || (includeSenior && p.Current==club.Parent))
            .Select(Place).ToArray();
        return new(club.Parent,rows[0].Start,arrivals,covered,date);
    }
}
