namespace ColorsDev.FM27.YouthIntakeLive;

// Only the four families verified in the reference career.
internal record Family(string Name,int Row,int Parent,int Senior,int B,int BUid,int Primavera,int PrimaveraUid,int Allievi,int AllieviUid)
{
    internal static readonly Family[] All = {
        new("Inter",724,1135,907,27494,2000475415,28871,2000778270,28900,2000778299),
        new("Milan",691,1099,874,26245,2000376493,28872,2000778271,28903,2000778302),
        new("Atalanta",698,1106,881,23453,2000277208,28870,2000778269,28902,2000778301),
        new("Juventus",727,1139,910,15146,43457016,28846,2000778245,28904,2000778303)
    };
}

internal readonly record struct Counts(int U18,int U20);
internal enum Plan { Observe, Prepare, Restore, RestoreLate, Cancel }
internal enum Mode { Monitor, Once, Annual }
internal enum Job { Unknown, Club, Country, Unemployed }
internal static class ManagerCheck
{
    internal static bool Matches(SaveSummary summary, Job job,bool received,int? team) {
        if (!received || job==Job.Country) return false;
        if (summary.Unemployed)
            return team is null or <0 && job is Job.Unknown or Job.Unemployed;
        if (team is null or <0 || job==Job.Unemployed) return false;
        foreach(var f in Family.All) {
            if (summary.Club==f.Parent) return team==f.Senior;
            if (summary.Club==f.BUid) return team==f.B;
            if (summary.Club==f.PrimaveraUid) return team==f.Primavera;
            if (summary.Club==f.AllieviUid) return team==f.Allievi;
        }
        // The layout of clubs outside the four verified families is not known.
        return false;
    }

    // Missing data and an explicitly unemployed manager have different meanings.
    internal static bool Ready(Job job,bool received,int? team,bool manual) {
        if (!received) return false;
        if (team is >=0) return job is Job.Club or Job.Unknown;
        return job==Job.Unemployed || (job==Job.Unknown && manual);
    }
}
internal sealed record Ticket(string Save,int Year,int Excluded,int[] Present)
{
    internal string Encode()=>string.Join("\n",Save,Year.ToString(),Excluded.ToString(),string.Join(",",Present));
    internal static Ticket? Decode(string text,string name,int currentYear,bool[] temporary) {
        var s=text.Replace("\r","").Split('\n');
        if (s.Length!=4 || !s[0].Equals(name,StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(s[1],out var year) || year<2027 || year>currentYear ||
            !int.TryParse(s[2],out var excluded) ||
            (excluded!=0 && !Family.All.Any(f=>f.Parent==excluded)) ||
            !Family.All.Select(f=>f.Parent!=excluded).SequenceEqual(temporary)) return null;
        var ids=new HashSet<int>();
        if (s[3]!="") foreach(var part in s[3].Split(',')) {
            if (!int.TryParse(part,out var id) || id<=0 || !ids.Add(id) || ids.Count>4096) return null;
        }
        return new Ticket(name,year,excluded,ids.ToArray());
    }
}

internal sealed class Season
{
    internal CareerMap? Career {get;set;}
    internal int Protection(int? team)=>Cycle.ProtectedClub(team??-1,Career?.Families);
    internal Mode Mode { get; set; }
    internal int ActiveYear { get; private set; }
    internal int CompletedYear { get; private set; }
    internal int Excluded { get; private set; }
    internal bool Active=>ActiveYear!=0;

    internal bool Window(DateTime day)=>day.Year>=2027 && day.Year>CompletedYear &&
        day.Month==3 && day.Day<=15;

    internal bool Due(DateTime day)=>Active
        ? day.Year!=ActiveYear || day.Month>3 || (day.Month==3 && day.Day>=26)
        : Mode==Mode.Annual && Window(day);


    internal Plan PlanFor(DateTime day,bool idle,bool stop,int managers,bool known,int? team,IReadOnlyList<Counts> stats)
    {
        int protect=Protection(team);
        bool valid=managers==1 && known;
        bool cancel=stop || !valid || (Active && protect!=Excluded);
        bool arm=Mode!=Mode.Monitor && Window(day) && valid;
        return Cycle.Decide(day,idle,arm,Active,cancel,stats,Active?Excluded:protect,ActiveYear);
    }

    // Called only after an exchange and its readback have both succeeded.
    internal void Started(int year,int exclude) { ActiveYear=year; Excluded=exclude; }
    internal void Restored() {
        CompletedYear=ActiveYear;
        ActiveYear=Excluded=0;
        if (Mode==Mode.Once) Mode=Mode.Monitor;
    }
}

internal static class Cycle
{
    internal static bool IsMarchContract(int date,int year) {
        int day=date & 511;
        return (date>>16)==year && day>=new DateTime(year,3,1).DayOfYear &&
            day<new DateTime(year,4,1).DayOfYear;
    }

    internal static bool MatchesFile(string allowed,string candidate) {
        if (string.IsNullOrWhiteSpace(allowed) || !allowed.EndsWith(".fm",StringComparison.OrdinalIgnoreCase) ||
            allowed.Length<=3 || allowed.IndexOfAny(Path.GetInvalidFileNameChars())>=0) return false;
        var leaf=Path.GetFileName(candidate.Replace('\\','/'));
        return allowed.Equals(leaf,StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileNameWithoutExtension(allowed).Equals(leaf,StringComparison.OrdinalIgnoreCase);
    }

    internal static int ProtectedClub(int team,Family[]? families=null)
    {
        if (team<0) return 0;
        return (families??Family.All).SingleOrDefault(f=>f.Senior==team || f.B==team ||
            f.Primavera==team || f.Allievi==team)?.Parent ?? 0;
    }

    internal static Plan Decide(DateTime day, bool idle, bool armed, bool active, bool cancel,
                                IReadOnlyList<Counts> stats, int exclude=0, int startYear=0)
    {
        if (!idle || stats.Count != Family.All.Length) return Plan.Observe;
        if (active && cancel) return Plan.Cancel;
        if (active && startYear!=0 && day.Year!=startYear) return Plan.RestoreLate;
        if (day.Year<2027) return Plan.Observe;
        var cpu=stats.Where((_,i)=>Family.All[i].Parent!=exclude).ToArray();
        if (!active)
            return armed && !cancel && day.Month==3 && day.Day<=15 &&
                   cpu.All(x=>x.U18+x.U20<5) ? Plan.Prepare : Plan.Observe;
        // The first observed intake reached the Inter squad two days after signing.
        if (day.Date < new DateTime(day.Year,3,26)) return Plan.Observe;
        if (cpu.All(x => x.U18>=5 && x.U20==0)) return Plan.Restore;
        // Preserve the long-term hierarchy even if this intake differed from the controls.
        return day.Month>=4 ? Plan.RestoreLate : Plan.Observe;
    }

    // The exact four lists are rechecked on the game thread before making a change.
    internal static void Apply<T>(IReadOnlyList<T> rows, Func<T,bool> valid, Action<T> swap, Func<T,bool> reversed)
    {
        if (rows.Count!=Family.All.Length || !rows.All(valid))
            throw new InvalidOperationException("Four-club preflight failed");
        int written=0;
        try {
            foreach(var r in rows) {
                if (!valid(r)) throw new InvalidOperationException("Stale team list");
                swap(r);
                ++written;
            }
            if (!rows.All(reversed)) throw new InvalidOperationException("Team order verification failed");
        } catch {
            while (written>0) {
                var r=rows[--written];
                if (reversed(r)) swap(r);
            }
            if (!rows.All(valid)) throw new InvalidOperationException("Rollback incomplete. Reload the test copy without saving.");
            throw;
        }
    }
}
