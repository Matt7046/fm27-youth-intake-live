namespace ColorsDev.FM27.YouthIntakeLive;

// Only public, ordinary football ratings. Ability, potential, feet, physical
// attributes, technical skills for outfield play and contracts never change.
internal sealed record RoleRatings(byte[] Positions,byte[] Skills) {
    internal bool Valid=>Positions.Length==15 && Skills.Length==52 &&
        Positions.All(b=>b is >=1 and <=20) && Skills.All(b=>b is >=1 and <=100);
}

internal sealed record KeeperProfile(int Id,int CA,int PA,RoleRatings Original,RoleRatings Result,int[] Sample) {
    // Handling, aerial reach, command, communication, kicking, throwing,
    // one-on-ones and reflexes. Medians use FM's own unrounded values.
    internal static readonly int[] Specific={11,12,13,14,15,16,19,21};

    internal static KeeperProfile? Generate(IntakeDay group,IntakeObservation today,int slot,
                                            IReadOnlyDictionary<int,RoleRatings> skills) {
        if(group.ObservationDay!=today.Day || slot<=0 || !skills.TryGetValue(slot,out var orig) ||
           !orig.Valid || orig.Positions[0]!=1 || !orig.Positions.Contains((byte)20) ||
           !group.ConversionSlots().Contains(slot))
            return null;
        var chosen=group.Arrivals.Single(p=>p.Id==slot);
        if(!today.Levels.TryGetValue(slot,out var level) || level!=(chosen.Ability,chosen.Potential))return null;
        var from=Graduation.AllieviFrom(group.Day.Year);
        // In the first days of March there may not be eleven new goalkeepers
        // yet. Only as reference data, use the previous intake if still in
        // age, within one birth year and comparable in current ability.
        int[] Peers(bool includeLast)=>today.Snapshot.Players.Where(p=>p.Parent!=group.Parent && p.Gk==20 &&
            (p.Start.Year==group.Day.Year && (Cycle.JulyTrial?p.Start>=new DateTime(group.Day.Year,7,15):p.Start.Month>=3) ||
                includeLast && p.Start.Year==group.Day.Year-1 && (Cycle.JulyTrial?p.Start.Month==7:p.Start.Month is >=3 and <=5) &&
                Math.Abs(p.Birth.Year-chosen.Born.Year)<=1) &&
            p.Available(group.Day) && p.Birth>=from &&
            today.Levels.TryGetValue(p.Id,out var stats) && stats.CA is >0 and <=200 &&
            stats.PA>=stats.CA && stats.PA<=200 && skills.TryGetValue(p.Id,out var s) &&
            s.Valid && s.Positions[0]==20)
            .OrderBy(p=>Math.Abs(today.Levels[p.Id].CA-chosen.Ability)).ThenBy(p=>p.Id)
            .Take(11).Select(p=>p.Id).ToArray();
        int[] pool=Peers(false);
        if(pool.Length<11 || Math.Abs(today.Levels[pool[5]].CA-chosen.Ability)>15)
            pool=Peers(true);
        if(pool.Length<11 || pool.Distinct().Count()!=pool.Length ||
           Math.Abs(today.Levels[pool[5]].CA-chosen.Ability)>15)return null;
        var positions=Enumerable.Repeat((byte)1,15).ToArray();
        positions[0]=20;
        var next=orig.Skills.ToArray();
        foreach(var i in Specific)next[i]=pool.Select(id=>skills[id].Skills[i]).OrderBy(v=>v).ElementAt(5);
        return new(slot,level.CA,level.PA,orig,new(positions,next),pool);
    }
}
