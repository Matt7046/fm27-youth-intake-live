namespace ColorsDev.FM27.YouthIntakeLive;

// Keep only value snapshots across dates. An intake must first appear between
// two consecutive idle observations AND be absent from the season's global IDs.
internal sealed record SpringDay(IntakeRatings Data, Dictionary<int,Registration[]> Teams) {
    internal IntakeObservation Facts=>Data.Today;
    internal DateTime Date=>Facts.Day;
    internal static bool Window(DateTime d)=>d.Year>=2027 &&
        (Cycle.JulyTrial?d.Month==7 && d.Day is >=14 and <=21:
            d.Month==3 && d.Day>=18 || d.Month is 4 or 5);
    internal static DateTime First(int year)=>Cycle.JulyTrial?new(year,7,14):new(year,3,18);
    internal static DateTime Last(int year)=>Cycle.JulyTrial?new(year,7,21):new(year,5,31);
    internal static bool Calendar(DateTime saved,DateTime today) =>
        saved<=today && (Cycle.JulyTrial ?
            saved>=new DateTime(today.Year,6,1) && saved<new DateTime(today.Year,7,15) :
            YouthBalance.Season(saved)==today.Year-1);
    // A verified, freshly loaded local save inside the window may establish
    // today's reference only. Never infer a previous day from that save.
    internal static bool Restart(DateTime saved, DateTime today, DateTime loaded, bool sameSlot) =>
        Cycle.Dynamic && Cycle.JulyTrial && sameSlot && Window(today) && today.Day>=15 &&
        saved==today && loaded==today;
    internal static bool ValidBasis(DateTime saved,DateTime today) =>
        Calendar(saved,today) || (Cycle.Dynamic && Cycle.JulyTrial && Window(today) &&
        saved>=new DateTime(today.Year,7,15) && saved<=today);
    internal static bool ValidJulyBasis(DateTime saved, DateTime today) =>
        Cycle.JulyTrial && (today.Month==7 || IntakeRouting.IsRunDate(today)) &&
        saved.Year==today.Year && saved<=today &&
        saved>=new DateTime(today.Year,4,1) && saved<=new DateTime(today.Year,7,IntakeRouting.ScheduledDay);
    internal bool NeedsVisit(int parent) {
        if(parent==YouthBalance.SanMarinoAcademy || !Teams.TryGetValue(parent,out var members) ||
           members.Length==0 || !Facts.Snapshot.Families.ContainsKey(parent))return false;
        var cut=Graduation.AllieviFrom(Date.Year);
        var eligible=Facts.Snapshot.Players.Where(p=>p.Parent==parent && p.Birth>=cut).ToArray();
        int under18=Facts.Snapshot.Families[parent].Club.U18;
        return IntakeDay.Covered(eligible,parent,under18,Date)<IntakeKeeper.TargetKeepers &&
            !eligible.Where(p=>p.Start.Year==Date.Year &&
            (Cycle.JulyTrial?p.Start>=new DateTime(Date.Year,7,15):p.Start.Month>=3) && p.Start<=Date).GroupBy(p=>p.Start).Any(g=>g.Count()>=2);
    }
    internal IntakeDay? Fresh(SpringDay prior,int parent,int protect) {
        if(!Window(Date) || prior.Date.Year!=Date.Year || prior.Date!=Date.AddDays(-1) ||
           !prior.NeedsVisit(parent) || !Teams.TryGetValue(parent,out var roster))return null;
        var day=IntakeDay.Compare(prior.Facts,Facts,parent,protect,roster);
        if(day==null || prior.Facts.Known.Count<1000)return null;
        int previousHigh=prior.Facts.Known.Max();
        var newIds=day.Arrivals.Select(p=>p.Id).ToHashSet();
        if(newIds.Any(id=>id<=previousHigh) || day.Arrivals.Any(p=>p.Born>Date.AddYears(-14)) ||
           prior.Teams.Values.SelectMany(v=>v).Any(p=>newIds.Contains(p.Unique)))return null;
        var people=roster.Where(r=>newIds.Contains(r.Unique)).Select(r=>r.Person).ToHashSet();
        if(people.Count!=newIds.Count || people.Any(i=>i<=0) ||
           prior.Teams.Values.SelectMany(v=>v).Any(p=>people.Contains(p.Person)) ||
           Teams.Values.SelectMany(v=>v).Count(p=>newIds.Contains(p.Unique) || people.Contains(p.Person))!=newIds.Count)
            return null;
        return day;
    }
}

internal sealed partial class ClubLists {
    // CA and PA are read-only. Compared on 3,301 players against the separate
    // save reader on the exact build checked by ClubLists at session start.
    internal static (int CA,int PA) AbilityPair(byte[] record)=>
        (BitConverter.ToInt16(record,612),BitConverter.ToInt16(record,614));
    internal SpringDay ObserveSpring(DateTime date,IntakeObservation basis,
        Dictionary<int,School> clubs,IEnumerable<int> known,bool verifiedJulyCalendar=false) {
        bool validDate=verifiedJulyCalendar
            ? SpringDay.ValidJulyBasis(basis.Day,date)
            : SpringDay.ValidBasis(basis.Day,date);
        Check(validDate && clubs.Count==basis.Snapshot.Families.Count,"Wrong calendar for intake");
        var rows=new List<YouthPlayer>();
        var levels=new Dictionary<int,(int CA,int PA)>();
        var ratings=new Dictionary<int,RoleRatings>();
        var teams=new Dictionary<int,Registration[]>();
        var identities=new HashSet<int>(known);
        int matched=0;
        var cut=Graduation.AllieviFrom(date.Year);
        foreach(var (parent,club) in clubs) {
            var family=basis.Snapshot.Families[parent];
            Check(club.Calendar && family.Club==club.A && family.Teams.Count==club.Sides.Count &&
                family.Teams.All(p=>club.Sides.TryGetValue(p.Key,out var side) && side.Id==p.Value),
                "Spring affiliate changed");
            var roster=Members(club);
            var active=new Dictionary<int,byte[]>();
            foreach(var side in club.Sides.Values)foreach(var p in Players(side.Address)) {
                if(L(p,304)!=side.Address || L(p,648)!=PersonTag)continue;
                int id=I(p,0x294);
                if(id>0)identities.Add(id);
                Check(active.TryAdd(I(p,0x290),p),"Ambiguous spring registration");
            }
            Check(active.Count==roster.Length,"Incomplete spring roster");
            foreach(var r in roster) {
                var p=active[r.Person];
                Check(I(p,0x294)==r.Unique && L(p,304)==club.Sides[r.Current].Address &&
                    r.Birth==ParseDate(I(p,0x310)),"Player changed during spring observation");
                var id=r.Unique;
                rows.Add(new(parent,r.Current,id,r.Birth,r.Start,r.End,p[336],r.Attached));
                if(id<=0)continue;
                var values=AbilityPair(p);
                if(basis.Levels.TryGetValue(id,out var saved) && saved.PA>0 && saved.PA==values.PA)matched++;
                if(r.Birth<cut)continue;
                var role=new RoleRatings(p[336..351],p[351..375].Concat(p[377..405]).ToArray());
                if(!role.Valid || !levels.TryAdd(id,values))continue;
                ratings.Add(id,role);
            }
            teams.Add(parent,roster);
        }
        Check(matched>=1000,"Spring PA comparison incomplete");
        return new(new(new(date,new(basis.Snapshot.Families,rows.ToArray()),identities,levels),ratings),teams);
    }
}
