using System.Globalization;

namespace ColorsDev.FM27.YouthIntakeLive;

// Evidence is from the actual season, including promoted teams and Serie C.
// FM's transient team numbers are checked against the live club before dispatch.
internal sealed record YouthFamily(Academy Club, bool Primavera, Dictionary<int,int> Teams,
    bool SammarineseCalendar=false);
internal readonly record struct YouthPlayer(int Parent, int Current, int Id, DateTime Birth,
    DateTime Start, DateTime End, int Gk, bool Owned) {
    internal bool Available(DateTime day) => Owned && Id>0 && Birth!=default &&
        Birth<=day.AddYears(-14) && Birth>day.AddYears(-60) &&
        Start!=default && Start<=day && End>day;
    internal bool Matches(Registration r) => r.Attached && r.Unique==Id && r.Current==Current &&
        r.Parent==Parent && r.Start==Start && r.End==End && r.Birth==Birth;
}
internal sealed record YouthMove(YouthPlayer Player, int Destination, bool Keeper);
internal enum KeeperStatus { Covered, Recoverable, Protected, Missing, Uncertain }
internal sealed record YouthPlan(YouthFamily Family, YouthMove[] Moves, KeeperStatus Status,
    int Overage, int IntakeYear);
internal sealed record YouthSnapshot(Dictionary<int,YouthFamily> Families, YouthPlayer[] Players,bool Partial=false) {
    internal void CheckCalendar(Dictionary<int,Academy> scope) {
        if (Partial && !scope.Values.Where(a=>a.U18>0).Select(a=>a.Parent).ToHashSet().SetEquals(Families.Keys))
            throw new InvalidDataException("Incomplete Under 18 Serie A/B membership");
        foreach(var f in Families.Values) {
            var a=f.Club;
            bool matched=scope.TryGetValue(a.Parent,out var first);
            if ((!matched && a.Parent!=YouthBalance.SanMarinoAcademy) || f.Primavera!=(first?.U20>0) ||
                f.Primavera && first!.U20!=a.U20 || first?.U18>0 && first.U18!=a.U18 ||
                first?.U23>0 && first.U23!=a.U23)
                throw new InvalidDataException("Mismatched first team or affiliate");
        }
    }
    static DateTime Date(int value) => value==0 ? default : DateTime.ParseExact(
        value.ToString(CultureInfo.InvariantCulture),"yyyyMMdd",CultureInfo.InvariantCulture);
    internal static YouthSnapshot Read(string folder, DateTime day, string hash,bool allowPartial=false) {
        string path=Path.Combine(folder,"youth.tsv"), check=Path.Combine(folder,"youth.sha");
        if (!ReviewRun.Regular(path) || new FileInfo(path).Length>3000000 ||
            !ReviewRun.Regular(check) || new FileInfo(check).Length!=64 ||
            ReviewRun.Digest(path)!=File.ReadAllText(check))
            throw new InvalidDataException("Missing or incomplete youth snapshot");
        var lines=File.ReadAllLines(path);
        bool partial=allowPartial && lines.Length>=3 && lines[0]==$"YIR96-AB\t{day:yyyyMMdd}\t{hash}";
        if (lines.Length<3 || !partial && lines[0]!=$"YIR96\t{day:yyyyMMdd}\t{hash}" ||
            hash.Length!=64 || !hash.All(Uri.IsHexDigit)) throw new InvalidDataException("Wrong youth snapshot");
        var families=new Dictionary<int,YouthFamily>();
        var players=new List<YouthPlayer>();
        var clubs=new HashSet<int>();
        var teams=new HashSet<int>();
        var people=new HashSet<int>();
        foreach(var line in lines.Skip(1).SkipLast(1)) {
            var fields=line.Split('\t');
            int[] x=fields.Skip(1).Select(s=>int.Parse(s,CultureInfo.InvariantCulture)).ToArray();
            if (fields[0]=="T" && x.Length is 9 or 10 && players.Count==0 && x[4] is 0 or 1) {
                var a=new Academy("YIR "+x[0],x[0],x[1],x[2],x[3]);
                if (x.Length==10 && (x[9] is not (0 or 1) || x[9]==1 && a.Parent!=YouthBalance.SanMarinoAcademy))
                    throw new InvalidDataException("Invalid Sammarinese calendar marker");
                if (a.U23<0 || (a.U23==0 && x[8]!=0) ||
                    a.U23>0 && !Academy.All.Any(b=>b.Parent==a.Parent && b.U23==a.U23))
                    throw new InvalidDataException("Unknown U23");
                var map=new Dictionary<int,int>();
                for(int i=0;i<(a.U23>0?4:3);i++) {
                    if (x[i]<=0 || x[5+i] is <=0 or >=0x1000000 ||
                        !clubs.Add(x[i]) || !teams.Add(x[5+i])) throw new InvalidDataException("Youth affiliate");
                    map.Add(x[i],x[5+i]);
                }
                families.Add(a.Parent,new(a,x[4]==1,map,x.Length==10 && x[9]==1));
            } else if (fields[0]=="P" && x.Length==8 && families.TryGetValue(x[0],out var family) &&
                family.Teams.ContainsKey(x[1]) && (x[2]>0 && people.Add(x[2]) || x[2]==0 && x[7]==0) &&
                x[6] is >=-1 and <=20 && x[7] is 0 or 1) {
                players.Add(new(x[0],x[1],x[2],Date(x[3]),Date(x[4]),Date(x[5]),x[6],x[7]==1));
            } else throw new InvalidDataException("Unexpected youth record");
        }
        if (!ValidCoverage(families.Count,families.ContainsKey(YouthBalance.SanMarinoAcademy),partial) ||
            players.Count is <1000 or >30000 || lines[^1]!=$"END\t{families.Count}\t{players.Count}")
            throw new InvalidDataException("Incomplete youth groups");
        return new(families,players.ToArray(),partial);
    }

    internal static bool ValidCoverage(int count,bool includesAcademy,bool partial) {
        return partial ? count is >=36 and <=40 && !includesAcademy : count is >=92 and <=101 && includesAcademy;
    }
}

internal static class YouthBalance {
    // The V.0.96 trial covers the Italian calendar, plus the Academy's U18.
    // The Sammarinese league is not simulated in this profile. Only graduate
    // registered players here. The other San Marino club plays in Italy.
    internal const int SanMarinoAcademy=60021565;
    // At most one successful review per checkpoint. Never repeat the June contract batch.
    internal static int Season(DateTime day)=>day.Year-(day.Month<7?1:0);
    internal static string? Checkpoint(DateTime day) => day.Month switch {
        6=>null, 7 when day.Day<=2=>null,
        7=>$"{Season(day)}-july",
        >=8 and <=10=>$"{Season(day)}-summer",
        11 or 12 or 1 or 2=>$"{Season(day)}-winter",
        _=>$"{Season(day)}-intake"
    };
    // Never use a previous transfer window, a future save or an old season
    // as authority for a holiday check. The live registration must also match.
    internal static bool Recent(DateTime saved, DateTime today) =>
        saved>=new DateTime(2026,8,1) && saved<=today && (today-saved).Days<=35 &&
        Checkpoint(saved) is {} slot && slot==Checkpoint(today);

    internal static int Destination(YouthFamily f,DateTime birth,int season) {
        if (birth==default || birth>=Graduation.AllieviFrom(season)) return 0;
        var a=f.Club;
        if (f.Primavera && birth>=Graduation.PrimaveraFrom(season)) return a.U20;
        return a.U23>0?a.U23:a.Parent;
    }

    internal static YouthPlayer[] FillFromOlderSquads(YouthFamily family,YouthPlayer[] roster,DateTime day,
        HashSet<int> available) {
        const int matchMinimum=11;
        var club=family.Club;
        if (club.U20<=0 || club.U18<=0 || club.Parent==SanMarinoAcademy && !family.SammarineseCalendar)
            return Array.Empty<YouthPlayer>();
        int season=Season(day);
        var owned=roster.Where(p=>p.Parent==club.Parent && p.Available(day)).ToArray();
        var older=owned.Where(p=>p.Current==club.U20 && p.Birth>=Graduation.PrimaveraFrom(season)).ToArray();
        var cutoff=Graduation.AllieviFrom(season);
        int eligible=owned.Count(p=>p.Current==club.U18 && p.Birth>=cutoff);
        int limit=matchMinimum-eligible;
        if (family.Primavera) {
            if (!older.Any(p=>p.Gk==20))return Array.Empty<YouthPlayer>();
            limit=Math.Min(limit,older.Count(p=>p.Gk is >=1 and <20)-10);
        }
        if (limit<=0)return Array.Empty<YouthPlayer>();
        var youthDonors=older.Where(p=>p.Birth>=cutoff && p.Gk is >=1 and <20 && available.Contains(p.Id))
            .OrderByDescending(p=>p.Birth).ThenBy(p=>p.Id).Take(limit).ToArray();
        if (club.Parent!=SanMarinoAcademy || youthDonors.Length==limit)return youthDonors;
        var firstTeam=owned.Where(p=>p.Current==club.Parent).ToArray();
        if (!firstTeam.Any(p=>p.Gk==20))return youthDonors;
        int spare=Math.Min(limit-youthDonors.Length,firstTeam.Count(p=>p.Gk is >=1 and <20)-10);
        var seniorDonors=firstTeam.Where(p=>p.Birth>=cutoff && p.Gk is >=1 and <20 && available.Contains(p.Id))
            .OrderByDescending(p=>p.Birth).ThenBy(p=>p.Id).Take(Math.Max(spare,0));
        return youthDonors.Concat(seniorDonors).ToArray();
    }
    // A plan alone is never permission to send. Match the current registration,
    // the destination and, for a keeper, the remaining cover in the other squad.
    internal static int LivePerson(YouthSnapshot snap, YouthPlan plan, YouthMove move, DateTime day,
        int protect,int actor,Registration[] current,HashSet<int> excluded) {
        var f=plan.Family;
        var a=f.Club;
        var p=move.Player;
        if (actor is <=0 or >=0x1000000 || protect is 0 or <-1 || JuneReview.InScope(a,protect) ||
            Checkpoint(day)==null || p.Parent!=a.Parent || !p.Available(day) || excluded.Contains(p.Id) ||
            !plan.Moves.Contains(move) || !f.Teams.ContainsKey(p.Current) || !f.Teams.ContainsKey(move.Destination) ||
            p.Current==move.Destination || !snap.Families.TryGetValue(a.Parent,out var source) || source!=f)
            return 0;
        var index=current.ToLookup(r=>r.Unique);
        var people=current.ToLookup(r=>r.Person);
        bool Bound(YouthPlayer x) {
            if (index[x.Id].Count()!=1)return false;
            var r=index[x.Id].Single();
            return x.Matches(r) && r.Person is >0 and <0x1000000 && r.Person!=actor &&
                people[r.Person].Count()==1;
        }
        if (!Bound(p))return 0;
        if (move.Keeper) {
            if (p.Gk!=20 || move.Destination!=a.U18 || p.Birth<Graduation.AllieviFrom(Season(day)))return 0;
            var evidence=snap.Players.Where(x=>x.Parent==a.Parent).ToArray();
            if (current.Any(r=>r.Current==a.U18 && r.Birth>=Graduation.AllieviFrom(Season(day)) &&
                !evidence.Any(x=>x.Id==r.Unique && x.Current==a.U18 && x.Birth==r.Birth)))return 0;
            var blocked=new HashSet<int>(excluded);
            foreach(var x in evidence.Where(x=>x.Gk==20 && !Bound(x)))blocked.Add(x.Id);
            var fresh=Plan(new(new(){{a.Parent,f}},evidence),day,protect,blocked);
            if(fresh.Length!=1 || !fresh[0].Moves.Contains(move))return 0;
        } else if (p.Current!=a.U18 || move.Destination!=Destination(f,p.Birth,Season(day)))return 0;
        return index[p.Id].Single().Person;
    }
    // If only contract dates differ for an over-age outfield player, remove him
    // from eligibility before validating the batch. His registration stays intact.
    // Never adjust the player used as keeper cover, the recipient or identity data.
    internal static YouthPlan HoldDateConflicts(YouthPlan plan,DateTime day,int actor,
        Registration[] live,HashSet<int> excluded) {
        var kept=new List<YouthMove>();
        foreach(var m in plan.Moves) {
            var p=m.Player;
            var rows=live.Where(x=>x.Unique==p.Id).ToArray();
            if(!m.Keeper && p.Gk is >=1 and <20 && p.Current==plan.Family.Club.U18 &&
               p.Birth<Graduation.AllieviFrom(Season(day)) && p.Available(day) &&
               rows is [var r] && r.Attached && r.Person is >0 and <0x1000000 && r.Person!=actor &&
               live.Count(x=>x.Person==r.Person)==1 && r.Parent==p.Parent && r.Current==p.Current &&
               r.Birth==p.Birth && (r.Start!=p.Start || r.End!=p.End)) {
                excluded.Add(p.Id);
                continue;
            }
            kept.Add(m);
        }
        return plan with {Moves=kept.ToArray()};
    }
    // Do not half-apply a plan for one club. Other verified clubs can
    // proceed independently, without using this club's roster buffers.
    internal static Promotion[] CompleteClub(YouthSnapshot snap,YouthPlan plan,DateTime day,int actor,
        Registration[] live,HashSet<int> excluded,out string reason) {
        reason="";
        var batch=new List<Promotion>();
        foreach(var move in plan.Moves) {
            var p=move.Player;
            int person=LivePerson(snap,plan,move,day,-1,actor,live,excluded);
            if(person==0) {
                var same=live.Where(r=>r.Unique==p.Id).ToArray();
                var why=same.Length!=1 ? "id-count-"+same.Length :
                    !same[0].Attached ? "not-attached" :
                    !p.Matches(same[0]) ? "registration" :
                    move.Keeper ? "keeper-cover-or-identity" : "identity-or-route";
                reason=$"{p.Id}\t{why}";
                return Array.Empty<Promotion>();
            }
            batch.Add(new(live.Single(r=>r.Person==person),move.Destination));
        }
        return batch.ToArray();
    }
    internal static bool ValidateMoves(YouthSnapshot snap,DateTime day,int actor,HashSet<int> excluded,
        Registration[] before,Promotion[] moves) {
        if (moves.Length==0 || moves.Select(x=>x.Player.Unique).Distinct().Count()!=moves.Length ||
            before.Select(r=>r.Person).Distinct().Count()!=before.Length)return false;
        var index=before.ToLookup(x=>x.Parent);
        var allowed=new HashSet<Promotion>();
        foreach(var plan in Plan(snap,day,-1,excluded)) {
            var live=index[plan.Family.Club.Parent].ToArray();
            if(live.Length==0)continue;
            var club=CompleteClub(snap,plan,day,actor,live,excluded,out var problem);
            if(problem.Length!=0)return false;
            allowed.UnionWith(club);
        }
        return allowed.Count==moves.Length && allowed.SetEquals(moves);
    }
    internal static YouthPlan[] Plan(YouthSnapshot snap, DateTime day, int protect, HashSet<int> excluded) {
        if (protect is 0 or <-1 || Checkpoint(day)==null) return Array.Empty<YouthPlan>();
        var pool=snap.Players.ToLookup(x=>x.Parent);
        int season=Season(day);
        var cutoff=Graduation.AllieviFrom(season);
        var output=new List<YouthPlan>();
        foreach(var f in snap.Families.Values) {
            var a=f.Club;
            if (JuneReview.InScope(a,protect)) continue;
            var rows=pool[a.Parent].ToArray();
            var moves=new List<YouthMove>();
            var over=rows.Where(p=>p.Current==a.U18 && p.Birth!=default && p.Birth<cutoff).ToArray();
            bool Free(YouthPlayer p)=>p.Available(day) && !excluded.Contains(p.Id);
            foreach(var p in over.Where(Free))
                moves.Add(new(p,Destination(f,p.Birth,season),false));
            // Never empty a donor. Do not count projected arrivals, loans or
            // pending releases as cover. Active U20/U23 keep two, seniors three.
            var keepers=rows.Where(p=>p.Gk==20 && p.Birth>=cutoff).ToArray();
            bool Spare(YouthPlayer p) {
                int min=p.Current==a.Parent?3:p.Current==a.U20 && !f.Primavera?0:2;
                return rows.Count(x=>x.Current==p.Current && x.Id!=p.Id && x.Gk==20 && Free(x)
                    && (x.Current!=a.U20 || x.Birth>=Graduation.PrimaveraFrom(season)))>=min;
            }
            bool unknown=rows.Length==0 || rows.Any(p=>p.Gk<0 || p.Gk==20 && p.Birth==default);
            KeeperStatus status;
            if (keepers.Any(x=>x.Current==a.U18 && x.Available(day))) status=KeeperStatus.Covered;
            else if (a.Parent==SanMarinoAcademy) status=KeeperStatus.Protected;
            else if (unknown) status=KeeperStatus.Uncertain;
            else if (keepers.Length==0) status=KeeperStatus.Missing;
            else {
                var candidate=keepers.Where(p=>p.Current!=a.U18 && Free(p) && Spare(p))
                    .OrderBy(p=>p.Current==a.U20?0:p.Current==a.U23?1:2)
                    .ThenByDescending(p=>p.Birth).ThenBy(p=>p.Id).FirstOrDefault();
                if (candidate.Id>0) {
                    moves.Add(new(candidate,a.U18,true));
                    status=KeeperStatus.Recoverable;
                } else status=KeeperStatus.Protected;
            }
            // Advisory only. Re-evaluate the vacancy at the intake before
            // requesting a real new player. No conversion of existing players.
            output.Add(new(f,moves.ToArray(),status,over.Length,
                status==KeeperStatus.Missing?season+1:0));
        }
        return output.ToArray();
    }
}
