namespace ColorsDev.FM27.YouthIntakeLive;

// Database IDs, never the transient team indices from one particular career.
internal sealed record Academy(string Name,int Parent,int U18,int U20,int U23) {
    internal static readonly Academy[] All={
        new("Milan",1099,2000778302,2000778271,2000376493),
        new("Roma",1100,2000778324,2000778254,0),
        new("Atalanta",1106,2000778301,2000778269,2000277208),
        new("Bari",1110,2000778334,2000778284,0),
        new("Bologna",1111,2000778318,2000778250,0),
        new("Cagliari",1114,2000778326,2000778262,0),
        new("Catanzaro",1119,2000778333,2000778282,0),
        new("Cesena",1120,2000778317,2000778248,0),
        new("Como",1123,2000778300,2000778247,0),
        new("Cremonese",1125,2000778305,2000778273,0),
        new("Empoli",1126,2000778323,2000778260,0),
        new("Fiorentina",1129,2000778312,2000778259,0),
        new("Genoa",1132,2000778313,2000778264,0),
        new("Inter",1135,2000778299,2000778270,2000475415),
        new("Juventus",1139,2000778303,2000778245,43457016),
        new("Lazio",1140,2000778329,2000778255,0),
        new("Lecce",1141,2000778331,2000778263,0),
        new("Modena",1147,2000778322,2000778280,0),
        new("Monza",1149,2000778306,2000778253,0),
        new("Napoli",1150,2000778325,2000778288,0),
        new("Padova",1154,2000778307,2000778291,0),
        new("Parma",1156,2000778315,2000778252,0),
        new("Pescara",1158,2000778335,2000778246,0),
        new("Reggiana",1164,2000778316,2000778293,0),
        new("Salernitana",1166,2000778328,2000778298,0),
        new("Sampdoria",1167,2000778321,2000778272,0),
        new("Spezia",1173,2000778336,2000778266,0),
        new("Torino",1174,2000778319,2000778257,0),
        new("Udinese",1178,2000778311,2000778279,0),
        new("Venezia",1179,2000778308,2000778275,0),
        new("Benevento",2188,2000778332,2000778281,0),
        new("Palermo",2194,2000778327,2000778261,0),
        new("Frosinone",2199,2000778337,2000778256,0),
        new("Verona",2201,2000778304,2000778268,0),
        new("Pisa",2215,2000778320,2000778297,0),
        new("Sassuolo",3800256,2000778314,2000778249,0),
        new("Union Brescia",2000478007,2000778309,2000778267,0),
    };
}

internal readonly record struct Registration(int Person,int Unique,int Parent,int Current, DateTime Birth,DateTime Start,DateTime End,bool Attached);
internal readonly record struct Promotion(Registration Player,int Destination);

internal static class IntakeRouting {
    internal const int ScheduledDay = 30;

    // Let a normal Continue cross the scheduled day, but never replay the
    // summer update against a roster from later in the season.
    internal static bool IsRunDate(DateTime day) => day.Year>=2027 &&
        (day.Month==7 && day.Day>=ScheduledDay || day.Month==8 && day.Day<=6);

    internal static bool IsDue(DateTime day, int attemptedYear) =>
        day.Year!=attemptedYear && IsRunDate(day);

    internal static bool CanRecheck(DateTime day) => day.Year>=2027 &&
        (day.Month is 8 or 9 || day.Month==7 && day.Day>=ScheduledDay);

    internal static bool ControlsAffiliate(Academy club, int? managedClub) =>
        managedClub is >0 && (managedClub==club.U18 || managedClub==club.U20 || managedClub==club.U23);

    internal static bool RoutesIntake(Academy club, int protectedClub, int? managedClub) =>
        club.Parent==protectedClub ? ControlsAffiliate(club,managedClub) : club.U23>0;

    internal static bool VerifiedCohort(Registration[] players) =>
        players.Length>=5 && players.Select(player=>player.Start).Distinct().Count()==1;

    internal static bool VerifiedYouthSource(Academy club,Registration player,int previousHighest) =>
        player.Attached && player.Parent==club.Parent &&
        (player.Current==club.U18 || player.Current==club.U20 ||
         (club.U23>0 && player.Current==club.U23 && player.Unique>previousHighest));

    internal static bool SameIntakeAfterSenior(Academy club,Registration senior,Registration current) =>
        senior.Attached && senior.Current==club.Parent && senior.Unique>0 &&
        (current with {Current=senior.Current, Person=senior.Person}) == senior &&
        VerifiedYouthSource(club,current,senior.Unique-1);

    internal static bool CanRequestSeniorIntake(Academy club,int? managedClub,DateTime day,
        Registration observed,Registration live) =>
        CanRecheck(day) && ControlsAffiliate(club,managedClub) &&
        observed.Attached && observed.Unique>0 && observed.Parent==club.Parent &&
        observed.Current==club.Parent && (live with {Person=observed.Person})==observed &&
        live.Person is >0 and <0x1000000 && live.Birth>=Graduation.AllieviFrom(day.Year) &&
        live.Birth<=live.Start.AddYears(-14) && live.End>day &&
        live.Start.Year==day.Year && live.Start.Month==7 && live.Start.Day is >=15 and <=17;
}

internal enum CheckMove { Ready, Arrived, Conflict }
// A holiday must have started in the same single-player session. A normal
// Continue or a renamed / reloaded career cannot inherit this permission.
internal sealed record HolidayStart(int Session,int Actor,int? Club,DateTime Start) {
    internal bool CanQueue(DateTime day,int? session,int? actor,int? club,bool enabled,
        bool processing,bool unsafeState,int managers) =>
        enabled && processing && !unsafeState && managers==1 && Graduation.Due(day) &&
        Start!=default && Start<day && Session>0 && Actor>0 &&
        Session==session && Actor==actor && Club==club;

    internal static bool SameRoster(Registration[] before,Registration[] after) =>
        before.Length>0 && before.Length==after.Length &&
        before.OrderBy(r=>r.Person).SequenceEqual(after.OrderBy(r=>r.Person));
}
internal sealed class JulyRun {
    // Report the location seen on a later day, never retry a July move.
    internal static (int Arrived,int Origin) Observe(IEnumerable<Promotion> plan,Registration[] current) {
        int arrived=0,origin=0;
        foreach (var m in plan) {
            var matches=current.Where(r=>r.Unique==m.Player.Unique || r.Person==m.Player.Person).Take(2).ToArray();
            if (matches.Length!=1) continue;
            var row=matches[0];
            if (row.Unique!=m.Player.Unique || row.Person!=m.Player.Person || row.Parent!=m.Player.Parent) continue;
            if (row.Current==m.Destination) arrived++;
            else if (row.Current==m.Player.Current) origin++;
        }
        return (arrived,origin);
    }
    DateTime? firstReceipt;
    internal bool CheckDue(DateTime now)=>firstReceipt==null || now.Date>firstReceipt.Value;
    // On the return screen the queue may still refer to the last processing
    // step of the holiday. Keep the receipt, never issue the requests again.
    internal bool AwaitSettlement(DateTime now,bool holiday,int confirmed,int requested) {
        if (!holiday || requested<=0 || confirmed>=requested) return false;
        firstReceipt??=now.Date;
        return now.Date==firstReceipt.Value;
    }
    internal static bool ValidRoute(int actor,int person,int[] sides,int from,int to) =>
        actor is >0 and <0x1000000 && person is >0 and <0x1000000 && person!=actor &&
        sides.Length is 3 or 4 && sides.All(x=>x is >0 and <0x1000000) &&
        sides.Distinct().Count()==sides.Length && (
            from==sides[^1] && to==sides[^2] ||
            from==sides[^2] && to==sides[^3] ||
            sides.Length==4 && from==sides[^1] && to==sides[1]);
    readonly HashSet<int> issued=new();
    int year;
    internal static CheckMove Verify(DateTime day, Promotion move, IEnumerable<Registration> roster) {
        var src=move.Player;
        var matches=roster.Where(r=>r.Unique==src.Unique || r.Person==src.Person).ToArray();
        if (matches.Length!=1 || !Graduation.Due(day)) return CheckMove.Conflict;
        var row=matches[0];
        if (row==src with { Current=move.Destination }) return CheckMove.Arrived;
        if (row!=src || !Graduation.Plan(day,matches).Contains(move)) return CheckMove.Conflict;
        return CheckMove.Ready;
    }
    internal bool Claim(DateTime day,Promotion next,bool approved,bool canEnqueue,bool stopped,int managers) {
        if (!approved || !canEnqueue || stopped || managers!=1 || !Graduation.Due(day) || day.Year<year) return false;
        if (year!=day.Year) { issued.Clear(); year=day.Year; }
        return issued.Add(next.Player.Unique);
    }
}
internal static class Graduation {
    internal static bool Due(DateTime day)=>day.Year>=2027 && day.Month==7 && day.Day==2;

    // ita_u18_0 uses over_19 with January 1 +2, Primavera 1/2 use over_20 with January 1 +1.
    internal static DateTime AllieviFrom(int season)=>new DateTime(season+2,1,1).AddYears(-19);
    internal static DateTime PrimaveraFrom(int season)=>new DateTime(season+1,1,1).AddYears(-20);

    internal static Promotion[] Plan(DateTime day,IEnumerable<Registration> list) {
        return Due(day) ? PlanSeasonRollover(day,list) : Array.Empty<Promotion>();
    }

    internal static Promotion[] PlanSeasonRollover(DateTime day,IEnumerable<Registration> list) {
        return PlanSeasonRollover(day,list,Academy.All.ToDictionary(a=>a.Parent),false);
    }

    internal static bool AllowsRollover(Academy club,int protectedClub,int? managedTeam) =>
        !JuneReview.InScope(club,protectedClub) ||
        managedTeam is int uid && JuneReview.InScope(club,uid);

    internal static Promotion[] PlanCalendarPrimavera(DateTime day,IEnumerable<Registration> list,
        IReadOnlyDictionary<int,Academy> teams) => PlanSeasonRollover(day,list,teams,true);

    private static Promotion[] PlanSeasonRollover(DateTime day,IEnumerable<Registration> list,
        IReadOnlyDictionary<int,Academy> teams,bool primaveraOnly) {
        var candidates=list.ToArray();
        var index=candidates.CountByKey(r=>r.Person);
        var ids=candidates.CountByKey(r=>r.Unique);
        var result=new List<Promotion>();
        foreach(var r in candidates) {
            if (r.Person<0 || r.Unique<=0 || index[r.Person]!=1 || ids[r.Unique]!=1 || !r.Attached ||
                !teams.TryGetValue(r.Parent,out var a) || r.Start==default || r.Start>day || r.End<day ||
                r.Birth.Year<day.Year-50 || r.Birth.Year>day.Year-13 ||
                primaveraOnly && (a.U20<=0 || r.Current!=a.U20 || r.End==day)) continue;
            int dest=SeasonRolloverTarget(a,day,r.Birth,r.Current);
            if (dest!=0) result.Add(new Promotion(r,dest));
        }
        // Snapshot both generations first. A newly promoted player never goes through a second pass.
        return result.OrderBy(p=>p.Player.Parent).ThenBy(p=>p.Player.Person).ToArray();
    }
    static Dictionary<int,int> CountByKey(this Registration[] rows,Func<Registration,int> key)=>
        rows.GroupBy(key).ToDictionary(g=>g.Key,g=>g.Count());

    internal static int Target(Academy a,DateTime day,DateTime born,int current) {
        return Due(day) ? SeasonRolloverTarget(a,day,born,current) : 0;
    }

    private static int SeasonRolloverTarget(Academy a,DateTime day,DateTime born,int current) {
        if (born.Year<1900 || born>=day) return 0;
        if (current==a.U20 && born<PrimaveraFrom(day.Year))
            return a.U23>0 ? a.U23 : a.Parent;
        if (current!=a.U18 || born>=AllieviFrom(day.Year)) return 0;
        return born<PrimaveraFrom(day.Year) ? a.U23 : a.U20;
    }
}
