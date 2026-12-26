using System.Globalization;

namespace ColorsDev.FM27.YouthIntakeLive;

// The save does not say that the intake is still open. Keep this result
// separate from KeeperPlan, which requires a real event before any action.
internal sealed record IntakeHint(int Parent,DateTime Date,int Count,int Id,int CA,int PA) {
    internal string Line=>$"IF_NO_EXTRA\t{Parent}\t{Date:yyyyMMdd}\t{Count}\t{Id}\t{CA}\t{PA}";
}

internal sealed record IntakeObservation(DateTime Day, YouthSnapshot Snapshot, HashSet<int> Known,
                                          Dictionary<int,(int CA,int PA)> Levels) {
    internal static IntakeObservation FromReview(string folder,string save,string career,int club) {
        if(!ReviewRun.Regular(save))throw new InvalidDataException("Missing earlier save");
        var summary=SaveSummary.Load(save,out var id);
        if(id!=career || summary.Club!=club)throw new InvalidDataException("Different career or employer");
        string hash=ReviewRun.Digest(save);
        var snap=YouthSnapshot.Read(folder,summary.Date,hash);
        var rows=JuneReview.Read(Path.Combine(folder,$"{summary.Date:yyyyMMdd}.tsv"),summary.Date,hash);
        snap.CheckCalendar(JuneReview.ReadTeams(Path.Combine(folder,"teams.tsv"),rows));
        return Read(folder,summary.Date,hash,snap);
    }
    internal static IntakeObservation Read(string folder,DateTime day,string hash,YouthSnapshot snap) {
        string path=Path.Combine(folder,"intake.tsv"),digest=Path.Combine(folder,"intake.sha");
        if(!ReviewRun.Regular(path) || new FileInfo(path).Length>12_000_000 ||
           !ReviewRun.Regular(digest) || new FileInfo(digest).Length!=64 ||
           ReviewRun.Digest(path)!=File.ReadAllText(digest)) throw new InvalidDataException("Intake digest");
        var lines=File.ReadAllLines(path);
        if(lines.Length<4 || lines.Length>30003 || lines[0]!=$"YIR96-K\t{day:yyyyMMdd}\t{hash}")
            throw new InvalidDataException("Intake source");
        static int Num(string text)=>int.Parse(text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture);
        var known=new HashSet<int>();
        foreach(string value in lines[1].Split('\t')) {
            int id=Num(value);
            if(id<=0 || !known.Add(id))throw new InvalidDataException("Invalid global ID");
        }
        var levels=new Dictionary<int,(int,int)>();
        foreach(string line in lines.Skip(2).SkipLast(1)) {
            var values=line.Split('\t');
            if(values.Length!=3 || !known.Contains(Num(values[0])) ||
                !levels.TryAdd(Num(values[0]),(Num(values[1]),Num(values[2]))))
                throw new InvalidDataException("Intake ability");
        }
        if(known.Count<1000 || lines[^1]!=$"END\t{known.Count}\t{levels.Count}" ||
           !snap.Players.Where(p=>p.Id>0).Select(p=>p.Id).ToHashSet().SetEquals(levels.Keys))
            throw new InvalidDataException("Incomplete intake observation");
        return new(day,snap,known,levels);
    }

    internal IntakeHint[] Preview(IntakeObservation before,int protect) {
        if(protect is 0 or <-1 || Day.Month is <3 or >5 || Day<=before.Day ||
           YouthBalance.Season(before.Day)!=YouthBalance.Season(Day))return Array.Empty<IntakeHint>();
        var cutoff=Graduation.AllieviFrom(Day.Year); // next U18 season
        var prev=before.Snapshot.Players.ToLookup(x=>x.Parent);
        var current=Snapshot.Players.ToLookup(x=>x.Parent);
        var result=new List<IntakeHint>();
        foreach(var f in Snapshot.Families.Values.OrderBy(x=>x.Club.Parent)) {
            int c=f.Club.Parent;
            if(c==YouthBalance.SanMarinoAcademy || JuneReview.InScope(f.Club,protect) || !before.Snapshot.Families.TryGetValue(c,out var old) ||
               old.Club.U18!=f.Club.U18 || !prev[c].Any() ||
               prev[c].Concat(current[c]).Any(x=>x.Birth==default ||
                    x.Birth>=cutoff && (x.Id<=0 || x.Gk is <1 or >20)))continue;
            // Do not rank only a subset of a cohort if the day, club, loan,
            // ownership, PA or age of one of the new players is ambiguous.
            var fresh=current[c].Where(p=>!before.Known.Contains(p.Id) && p.Birth>=cutoff).ToArray();
            if(fresh.Length==0 || fresh.Any(p=>!p.Available(Day) || p.Start!=fresh[0].Start ||
               p.Start<=before.Day || p.Start.Year!=Day.Year || p.Start.Month is <3 or >5 ||
               p.Birth>p.Start.AddYears(-14) || p.End<=new DateTime(Day.Year,7,2) ||
               p.Gk is not (1 or 20) || !Levels.ContainsKey(p.Id) ||
               Levels[p.Id].CA is <1 or >200 || Levels[p.Id].PA<Levels[p.Id].CA ||
               Levels[p.Id].PA>200))continue;
            int covered=IntakeDay.Covered(current[c],c,f.Club.U18,Day,fresh.Select(p=>p.Id).ToHashSet());
            var slots=IntakeKeeper.LowestPotentialSlots(
                fresh.Where(p=>p.Gk==1).Select(p=>(p.Id,Levels[p.Id].CA,Levels[p.Id].PA)).ToArray(),
                IntakeKeeper.MissingKeepers(covered));
            foreach(int id in slots)
                result.Add(new(c,fresh[0].Start,fresh.Length,id,Levels[id].CA,Levels[id].PA));
        }
        return result.ToArray();
    }
}
