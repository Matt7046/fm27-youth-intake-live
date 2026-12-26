namespace ColorsDev.FM27.YouthIntakeLive;

// A saved contract date alone is not proof of an open intake. Validate
// the whole cohort, even players who cannot win the PA tiebreaker.
internal sealed record IntakeDay(int Parent, DateTime Day, NewPlace[] Arrivals, int CoveredKeepers,
                                 DateTime? ObservedOn=null) {
    internal DateTime ObservationDay => ObservedOn ?? Day;
    internal int[] ConversionSlots() => IntakeKeeper.LowestPotentialSlots(
        Arrivals.Where(p=>p.Goalkeeping==1).Select(p=>(p.Id,p.Ability,p.Potential)).ToArray(),
        IntakeKeeper.MissingKeepers(CoveredKeepers));

    internal static int Covered(IEnumerable<YouthPlayer> roster, int parent, int under18, DateTime day,
                                IReadOnlySet<int>? arrivals=null) =>
        roster.Count(p=>p.Parent==parent && p.Gk==20 && p.Birth>=Graduation.AllieviFrom(day.Year) &&
            p.Available(day) && (p.Current==under18 || arrivals?.Contains(p.Id)==true));

    internal static IntakeDay? Compare(IntakeObservation before,IntakeObservation today,int parent,
                                       int protectedClub,IEnumerable<Registration> live) {
        var day=today.Day;
        if(parent==YouthBalance.SanMarinoAcademy || day.Year<2027 || before.Day!=day.AddDays(-1) || (Cycle.JulyTrial?day.Month!=7 || day.Day is <15 or >21:day.Month is <3 or >5) || protectedClub is 0 or <-1 ||
           !before.Snapshot.Families.TryGetValue(parent,out var old) ||
           !today.Snapshot.Families.TryGetValue(parent,out var current) ||
           JuneReview.InScope(current.Club,protectedClub) || old.Club!=current.Club ||
           current.Club.Parent!=parent || old.Teams.Count!=current.Teams.Count ||
           old.Teams.Any(t=>!current.Teams.TryGetValue(t.Key,out int id) || id!=t.Value))return null;
        var cutoff=Graduation.AllieviFrom(day.Year);
        var prior=before.Snapshot.Players.Where(x=>x.Parent==parent).ToArray();
        var rows=today.Snapshot.Players.Where(x=>x.Parent==parent).ToArray();
        if(prior.Length==0 || rows.Length==0 || prior.Concat(rows).Any(p=>p.Id<=0 || p.Birth==default ||
            p.Birth>=cutoff && (p.Gk is <1 or >20 || !current.Teams.ContainsKey(p.Current))))return null;
        var previous=prior.Select(p=>p.Id).ToHashSet();
        if(previous.Count!=prior.Length || !previous.IsSubsetOf(before.Known) ||
           rows.Any(p=>!today.Known.Contains(p.Id)) || rows.Select(p=>p.Id).Distinct().Count()!=rows.Length)return null;
        // Senior lists may differ between the save and FM. Require a complete live
        // match for the eligible cohort, never infer a vacant role from absence.
        var check=live.Where(r=>r.Parent==parent).ToArray();
        if(check.Any(r=>r.Birth==default || r.Unique<=0) ||
           check.Select(r=>r.Unique).Distinct().Count()!=check.Length ||
           !check.Where(r=>r.Birth>=cutoff).Select(r=>r.Unique).ToHashSet()
               .SetEquals(rows.Where(r=>r.Birth>=cutoff).Select(r=>r.Id)))return null;
        var result=new List<NewPlace>();
        foreach(var p in rows) {
            if(p.Birth<cutoff) {
                if(!previous.Contains(p.Id) && !before.Known.Contains(p.Id))return null;
                continue;
            }
            var match=check.Single(x=>x.Unique==p.Id);
            if(match.Current!=p.Current || match.Birth!=p.Birth)return null;
            if(previous.Contains(p.Id))continue;
            if(before.Known.Contains(p.Id) || !p.Available(day) || p.Start!=day ||
               p.End<=new DateTime(day.Year,7,2) || p.Birth<cutoff ||
               (p.Current!=parent && p.Current!=current.Club.U18) ||
               p.Gk is not (1 or 20) || !p.Matches(match) || !today.Levels.TryGetValue(p.Id,out var level))return null;
            result.Add(new(p.Id,parent,p.Birth,p.Start,level.CA,level.PA,p.Gk,true,false));
        }
        // In the 2029 trial a full intake of 16 had 21 skipped IDs. Allow
        // interleaving only in large cohorts, with no isolated outlier. The
        // live spring check still requires every ID to be new since yesterday.
        if(result.Count<2 || result.Count>32 || !CohortRange(result) ||
           rows.Where(p=>result.Any(q=>q.Id==p.Id)).Select(p=>p.Current).Distinct().Count()!=1 ||
           IntakeKeeper.LowestPotential(result.Select(p=>(p.Id,p.Ability,p.Potential)).ToArray())==0)
            return null;
        int covered=Covered(rows,parent,current.Club.U18,day,result.Select(p=>p.Id).ToHashSet());
        return covered>=IntakeKeeper.TargetKeepers ? null :
            new(parent,day,result.OrderBy(x=>x.Id).ToArray(),covered);
    }

    internal static bool CohortRange(IReadOnlyCollection<NewPlace> rows) {
        var ids=rows.Select(p=>p.Id).OrderBy(n=>n).ToArray();
        int spread=ids[^1]-ids[0];
        if(spread<=2*ids.Length)return true;
        return ids.Length>=12 && spread<=3*ids.Length &&
            ids.Skip(1).Zip(ids,(right,left)=>right-left).All(gap=>gap<=8);
    }
}
