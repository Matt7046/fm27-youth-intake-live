namespace ColorsDev.FM27.YouthIntakeLive;

// Only copies explicitly named by the local operator can use career mode.
internal sealed class CareerMap {
    internal const string Prefix="YIL - ";
    readonly Dictionary<int,int> teams;
    internal Family[] Families {get;}
    internal static bool ValidName(string name) =>
        name.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase) && name.Length<=150 &&
        name.EndsWith(".fm",StringComparison.OrdinalIgnoreCase) && name.Length>Prefix.Length+3 &&
        !string.IsNullOrWhiteSpace(name[Prefix.Length..^3]) &&
        name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !name.Contains('/') && !name.Contains('\\');
    internal static bool LocalName(string name,string candidate,string games) {
        if (!ValidName(name) || !Cycle.MatchesFile(name,candidate)) return false;
        if (candidate==Path.GetFileName(candidate)) return true;
        return Path.IsPathFullyQualified(candidate) &&
            string.Equals(Path.GetDirectoryName(Path.GetFullPath(candidate)),games,StringComparison.OrdinalIgnoreCase);
    }
    internal static (int Club,int Team)? Outside(SaveSummary summary,int? team) {
        int club=summary.Club;
        if (club<=0 || team is not >0 || Academy.All.Any(a=>a.Parent==club || a.U23==club ||
            a.U18==club || a.U20==club)) return null;
        return (club,team.Value);
    }
    internal CareerMap(Dictionary<int,ClubLists.School> schools,Func<long,int> row,(int Club,int Team)? employer=null) {
        if(schools.Count!=Academy.All.Length) throw new InvalidDataException("Need all 37 academies");
        teams=new();
        foreach(var a in Academy.All) {
            if(!schools.TryGetValue(a.Parent,out var school) || school.A!=a) throw new InvalidDataException("Missing "+a.Name);
            int[] uids=a.U23>0?new[]{a.Parent,a.U23,a.U20,a.U18}:new[]{a.Parent,a.U20,a.U18};
            if(school.Sides.Count!=uids.Length) throw new InvalidDataException("Unexpected academy");
            foreach(int uid in uids) {
                if(!school.Sides.TryGetValue(uid,out var side) || side.Id is <=0 or >=0xffffff ||
                    !teams.TryAdd(uid,side.Id)) throw new InvalidDataException("Invalid team "+uid);
            }
        }
        if (employer is {} extra && (extra.Club<=0 || extra.Team is <=0 or >=0xffffff ||
            !teams.TryAdd(extra.Club,extra.Team))) throw new InvalidDataException("Unexpected manager team");
        if (teams.Values.Distinct().Count()!=teams.Count) throw new InvalidDataException("Duplicate live team");
        Families=Family.All.Select(x=>{
            var club=schools[x.Parent];
            if (club.A.U23!=x.BUid || club.A.U20!=x.PrimaveraUid || club.A.U18!=x.AllieviUid)
                throw new InvalidDataException("Unrecognised youth identity");
            return x with { Row=row(club.Address), Senior=teams[x.Parent], B=teams[x.BUid],
                Primavera=teams[x.PrimaveraUid], Allievi=teams[x.AllieviUid] };
        }).ToArray();
        if (Families.Any(f=>f.Row<0) || Families.Select(f=>f.Row).Distinct().Count()!=Family.All.Length)
            throw new InvalidDataException("Ambiguous club index");
    }

    internal bool Matches(SaveSummary summary,int? team) =>
        summary.Unemployed ? team is null or <0 : teams.TryGetValue(summary.Club,out int known) && team==known;
    internal bool KnownTeam(int? team)=>team is null or <0 || teams.ContainsValue(team.Value);
}

internal sealed partial class ClubLists {
    Dictionary<int,long>? liveClubs;
    CareerMap? map;
    internal CareerMap BindCareer(Dictionary<int,School> schools,(int Club,int Team)? employer=null) {
        var next=new CareerMap(schools,club=>I(Read(club,16),8),employer);
        var addresses=next.Families.ToDictionary(f=>f.Parent,f=>schools[f.Parent].Address);
        foreach (var family in next.Families) Inspect(family,addresses[family.Parent]);
        liveClubs=addresses;
        map=next;
        return next;
    }
}
