namespace ColorsDev.FM27.YouthIntakeLive;

internal sealed record IntakeRatings(IntakeObservation Today,Dictionary<int,RoleRatings> Ratings) {
    internal static IntakeRatings Read(IntakeObservation today,string folder,string hash) {
        string file=Path.Combine(folder,"ratings.tsv"),digest=Path.Combine(folder,"ratings.sha");
        if(!ReviewRun.Regular(digest) || new FileInfo(digest).Length!=64 ||
            !ReviewRun.Regular(file) || new FileInfo(file).Length>5_000_000 ||
            !ReviewRun.Trusted(file,File.ReadAllText(digest)))throw new InvalidDataException("Profile digest");
        var lines=File.ReadAllLines(file);
        if(lines.Length<3 || lines.Length>30002 || lines[0]!=$"YIR96-R\t{today.Day:yyyyMMdd}\t{hash}" ||
           lines[^1]!=$"END\t{lines.Length-2}")throw new InvalidDataException("Profile identity");
        var roles=new Dictionary<int,RoleRatings>();
        foreach(var line in lines.Skip(1).SkipLast(1)) {
            var r=line.Split('\t');
            if(r.Length!=3 || !int.TryParse(r[0],out int id) || !today.Levels.ContainsKey(id) ||
               r[1].Length!=30 || r[2].Length!=104 ||
               !roles.TryAdd(id,new(Convert.FromHexString(r[1]),Convert.FromHexString(r[2]))))
                throw new InvalidDataException("Unexpected technical ratings");
        }
        foreach(var p in today.Snapshot.Players)
            if(p.Id>0 && roles.TryGetValue(p.Id,out var role) && role.Positions[0]!=p.Gk)
                throw new InvalidDataException("Role mismatch");
        return new(today,roles);
    }

    // This adapter cannot allocate new identities. Only the fallback can run,
    // after a full same-day check. Never interpret a pending result as refusal.
    internal KeeperProfile[] Fallback(IntakeDay group,ExtraPlace extra) {
        if(extra is not (ExtraPlace.Unavailable or ExtraPlace.RefusedNoChange) ||
           group.ObservationDay!=Today.Day || group.Arrivals.Any(p=>p.Owner!=group.Parent ||
           !p.Own || p.FirstDay!=group.Day || p.Goalkeeping is not (1 or 20) ||
           !Ratings.TryGetValue(p.Id,out var skill) || !skill.Valid || skill.Positions[0]!=p.Goalkeeping))
            return Array.Empty<KeeperProfile>();
        var slots=group.ConversionSlots();
        var plans=new List<KeeperProfile>(slots.Length);
        foreach(int slot in slots) {
            var profile=KeeperProfile.Generate(group,Today,slot,Ratings);
            if(profile==null)return Array.Empty<KeeperProfile>();
            plans.Add(profile);
        }
        return plans.ToArray();
    }
}
