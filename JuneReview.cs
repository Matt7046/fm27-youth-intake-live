namespace ColorsDev.FM27.YouthIntakeLive;

// All club competitions, across every team in a season. A missing season is never zero.
internal readonly record struct SeasonTotal(int StartYear, int Starts, int Subs, int Minutes, bool Covered) {
    internal bool Empty(int year) => StartYear==year && Covered && Starts==0 && Subs==0 && Minutes==0;
}
internal readonly record struct JunePlayer(int Id,int Parent,int Current,int Team,DateTime Birth,
    DateTime Start,DateTime End,int Goalkeeper,bool Loan,int Owner,int Occurrences,SeasonTotal Last,
    string Rule="",string Division="",int CA=0,int PA=0,int Keep1=0,int Keep2=0,int Keep3=0);
internal static class JuneReview {
    internal static int Window(DateTime day) => day.Year-(day.Month<6 ? 1:0);
    internal static bool Due(DateTime day) => Window(day) is >=2027 and <=2400;
    internal static bool Early(DateTime day) => day.Month==6 && day.Day<30;
    // Keep the old 0630 receipt as the closing marker, including installations
    // upgraded after a successful June 30 review. The header has the real date.
    internal static DateTime Marker(DateTime day) => new(Window(day),6,Early(day)?1:30);
    internal static string Receipt(string folder,DateTime day)=>Path.Combine(folder,Marker(day).ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture)+".attempted");
    internal static bool Completed(string folder,DateTime day) =>
        File.Exists(Receipt(folder,day)) || (Early(day) && File.Exists(Receipt(folder,new(day.Year,6,30))));
    internal static HashSet<int>? ReplayPlayers(string folder,DateTime day,string digest,int? protectedClub) {
        var path=Receipt(folder,day);
        if (!File.Exists(path))return null;
        var lines=File.ReadAllLines(path);
        var head=lines.FirstOrDefault()?.Split('\t');
        if (head?.Length!=4 || head[0]!=$"{day:yyyyMMdd}" || head[1]!=digest ||
            !int.TryParse(head[3],out int protect) || protect is 0 or <-1 ||
            protectedClub.HasValue && protect!=protectedClub.Value ||
            !int.TryParse(head[2],out int count) || count is <1 or >4000 ||
            lines.Length!=count+2 || lines[^1]!=$"END\t{count}")return null;
        var ids=new HashSet<int>();
        foreach(var line in lines.Skip(1).Take(count)) {
            var fields=line.Split('\t');
            if (fields.Length!=6 || !int.TryParse(fields[0],out int id) || id<=0 || !ids.Add(id))
                return null;
        }
        return ids;
    }
    internal static HashSet<int> AlreadySent(string folder,DateTime day) {
        var ids=new HashSet<int>();
        if (Early(day))return ids;
        var marker=new DateTime(Window(day),6,1);
        var path=Receipt(folder,marker);
        if (!File.Exists(path))return ids;
        var lines=File.ReadAllLines(path);
        var head=lines.FirstOrDefault()?.Split('\t');
        if(head?.Length!=4 || !DateTime.TryParseExact(head[0],"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,out var when) || Marker(when)!=marker ||
            head[1].Length!=64 || !head[1].All(Uri.IsHexDigit) || !int.TryParse(head[2],out int count) ||
            count<0 || count>4000 || lines.Length!=count+2 || lines[^1]!=$"END\t{count}")
            throw new InvalidDataException("Incomplete earlier receipt. No repeat.");
        foreach(var line in lines.Skip(1).Take(count)) {
            var fields=line.Split('\t');
            if(fields.Length!=6 || !int.TryParse(fields[0],out int id) || id<=0 || !ids.Add(id))
                throw new InvalidDataException("Invalid earlier player. No repeat.");
        }
        return ids;
    }
    internal static bool InScope(Academy a,int id) =>
        id>0 && (id==a.Parent || id==a.U23 || id==a.U20 || id==a.U18);
    static bool Policy(DateTime day, JunePlayer p) {
        int season=Window(day)-1;
        if(p.Rule=="")return p.Goalkeeper==1 && p.Last.Empty(season);
        if(p.Parent!=p.Current || p.Birth>=Graduation.PrimaveraFrom(season+1) ||
           p.CA<=0 || p.PA<=0 || p.Last.StartYear!=season || !p.Last.Covered)return false;
        var (ca,pa,gca,gpa)=p.Division switch {
            "A"=>(100,120,90,115), "B"=>(85,105,75,100),
            "C"=>(65,90,60,85), "D"=>(50,70,45,65), _=>(0,0,0,0)
        };
        if(p.Rule=="Y")return p.Goalkeeper==1 && p.CA<ca && p.PA<pa &&
            p.Last.Starts>=0 && p.Last.Subs>=0 && p.Last.Minutes>=0 &&
            (p.Last.Starts>0 || p.Last.Subs>0);
        if(p.Rule!="G" || p.Goalkeeper!=20 || p.CA>=gca || p.PA>=gpa || !p.Last.Empty(season))return false;
        return new[]{p.Keep1,p.Keep2,p.Keep3}.Where(id=>id>0 && id!=p.Id).Distinct().Count()==3;
    }
    internal static bool Eligible(DateTime day,JunePlayer p,Academy a,int? humanClub) =>
        Due(day) && humanClub.HasValue && (humanClub==-1 || humanClub>0) &&
        !InScope(a,humanClub.Value) && p.Id>0 && p.Occurrences==1 && p.Team>0 &&
        p.Parent==a.Parent && p.Owner==a.Parent && InScope(a,p.Current) &&
        !p.Loan && p.Birth!=default && p.Birth<day &&
        p.Start!=default && p.Start<=day && p.End>day &&
        Policy(day,p);
    internal static bool Matches(JunePlayer p,Registration r) =>
        r.Attached && r.Person is >0 and <0x1000000 && r.Unique==p.Id && r.Parent==p.Parent &&
        r.Current==p.Current && r.Birth==p.Birth && r.Start==p.Start && r.End==p.End;
    internal static bool VerifiedJob(SaveSummary today,Job job,bool known,int? selected) =>
        known && (today.Unemployed ? ManagerCheck.Matches(today,job,known,selected) :
            today.Club>0 && job==Job.Club && selected>0);
    internal static int? Protected(int? selected,bool unemployed,Dictionary<int,ClubLists.School> schools,int managerClub) {
        if (unemployed) return selected is null or <0 && managerClub==-1 ? -1:null;
        if (selected is not >0 || managerClub<=0)return null;
        var found=schools.Values.Where(x=>x.Sides.Values.Any(v=>v.Id==selected)).Take(2).ToArray();
        if (found.Length==1 && InScope(found[0].A,managerClub))return found[0].A.Parent;
        if (found.Length==0 && !Academy.All.Any(a=>InScope(a,managerClub)))return managerClub;
        return null;
    }
    internal static (JunePlayer Player,int Person)[] Prepare(DateTime day,JunePlayer[] rows,
        Dictionary<int,ClubLists.School> schools,int? protect,Registration[] current,int actor) {
        var index=current.ToLookup(r=>r.Unique);
        var people=current.ToLookup(r=>r.Person);
        var result=new List<(JunePlayer,int)>();
        var asked=rows.Select(p=>p.Id).ToHashSet();
        bool Retained(int id, JunePlayer p) {
            if(asked.Contains(id) || index[id].Count()!=1)return false;
            var r=index[id].Single();
            return r.Attached && r.Parent==p.Parent && r.Current==p.Current && r.Start!=default &&
                r.Start<=day && r.End>day && r.Person is >0 and <0x1000000 && people[r.Person].Count()==1;
        }
        foreach (var group in rows.GroupBy(x=>x.Id)) {
            if(group.Count()!=1)continue;
            var p=group.Single();
            if(!schools.TryGetValue(p.Parent,out var school) || !Eligible(day,p,school.A,protect) ||
               !school.Sides.TryGetValue(p.Current,out var side) || side.Id!=p.Team)continue;
            if(index[p.Id].Count()!=1)continue;
            var found=index[p.Id].Single();
            if(actor<=0 || found.Person==actor || !Matches(p,found) || people[found.Person].Count()!=1)continue;
            if(p.Rule=="G" && !(Retained(p.Keep1,p) && Retained(p.Keep2,p) && Retained(p.Keep3,p)))continue;
            result.Add((p,found.Person));
        }
        return result.ToArray();
    }
    // Only re-read live registrations. Do not retry a dispatch or consume the
    // receipt while the evidence is changing. The saved stats are immutable.
    internal static (JunePlayer Player,int Person)[] StablePlan(
        Func<bool> safe, Func<Registration[]> read,
        Func<Registration[],(JunePlayer Player,int Person)[]> plan, Action<int> changed) {
        void CheckContext() {
            if (!safe())throw new InvalidDataException("Review context changed before dispatch");
        }
        CheckContext();
        var before=read();
        HashSet<(int Player,int Person)>? common=null;
        for (int attempt=1;attempt<=3;attempt++) {
            CheckContext();
            var batch=plan(before);
            CheckContext();
            var after=read();
            CheckContext();
            // Each plan revalidates the candidate's live contract, unique
            // person reference and, for keepers, all three players retained.
            // Unrelated changes elsewhere in the division cannot block it.
            var verified=plan(after);
            CheckContext();
            var known=batch.Select(x=>(x.Player.Id,x.Person)).ToHashSet();
            if (before.Length>0 && after.Length>0 &&
                known.SetEquals(verified.Select(x=>(x.Player.Id,x.Person))))
                return common==null ? verified :
                    verified.Where(x=>common.Contains((x.Player.Id,x.Person))).ToArray();
            // A changed eligibility check must never add a candidate
            // to a batch that was already being validated.
            if (common==null)common=known.ToHashSet();
            else common.IntersectWith(known);
            changed(attempt);
            before=after;
        }
        throw new InvalidDataException("Registrations did not stabilise before dispatch");
    }

    // Resolve only the saved season's participants. A younger side may be in
    // scope even when the senior team is outside the four national divisions.
    internal static Dictionary<int,Academy> ReadTeams(string path,JunePlayer[] rows) {
        if (new FileInfo(path).Length>60000)throw new InvalidDataException("Scope size");
        var expected=new Dictionary<string,int>{{"A",20},{"B",20},{"C",60},{"D",162},{"P1",20},{"P2",32}};
        var lowerPrimavera=new Dictionary<string,int>{{"P3",24},{"P4",22}};
        var seniorAB=new HashSet<int>();
        var youthAB=new HashSet<int>();
        var schools=new Dictionary<int,Academy>();
        var teams=new Dictionary<int,(int Parent,int Id)>();
        var divisions=new Dictionary<int,string>();
        var ids=new HashSet<int>();
        foreach(var line in File.ReadLines(path)) {
            var fields=line.Split('\t');
            if(fields.Length!=4)throw new InvalidDataException("Division row");
            string division=fields[0];
            if(division!="U18") {
                var counts=lowerPrimavera.ContainsKey(division) ? lowerPrimavera : expected;
                if(!counts.ContainsKey(division) || --counts[division]<0)
                    throw new InvalidDataException("Division size");
            }
            int team=int.Parse(fields[1]),uid=int.Parse(fields[2]),parent=int.Parse(fields[3]);
            if (team is <=0 or >=0x1000000 || uid<=0 || parent<=0 || !ids.Add(uid) || !teams.TryAdd(team,(parent,uid)))
                throw new InvalidDataException("Duplicate or unknown club");
            divisions[team]=fields[0];
            if ((fields[0] is "A" or "B") && uid==parent)seniorAB.Add(parent);
            if (fields[0]=="U18" && !youthAB.Add(parent))
                throw new InvalidDataException("Duplicate U18 parent");
            if (!schools.TryGetValue(parent,out var a))a=new("FM "+parent,parent,0,0,0);
            schools[parent]=fields[0] switch {
                "U18" when uid!=parent && a.U18==0=>a with{U18=uid},
                "P1" or "P2" or "P3" or "P4" when uid!=parent && a.U20==0=>a with{U20=uid},
                "A" or "B" or "C" or "D" when uid==parent=>a,
                "B" or "C" or "D" when Academy.All.Any(x=>x.Parent==parent && x.U23==uid)=>a with{U23=uid},
                _=>throw new InvalidDataException("Unknown affiliate")
            };
        }
        // Check the identities independently of the reader. A known U23 in B
        // never needs its own U18, even when its parent is outside Serie A/B.
        if(seniorAB.Count is <36 or >40 || !seniorAB.SetEquals(youthAB))
            throw new InvalidDataException("Missing or unrelated U18 affiliate");
        bool lowerComplete=lowerPrimavera.Values.All(value=>value==0);
        bool lowerAbsent=lowerPrimavera["P3"]==24 && lowerPrimavera["P4"]==22;
        if((!lowerComplete && !lowerAbsent) || expected.Values.Any(value=>value!=0) ||
            rows.Any(r=>!teams.TryGetValue(r.Team,out var pair) || pair!=(r.Parent,r.Current) ||
                     (r.Rule!="" && r.Division!=divisions[r.Team])))
            throw new InvalidDataException("Player or league outside current calendar");
        return schools;
    }
    internal static JunePlayer[] Read(string path,DateTime date,string hash) {
        static int N(string s)=>int.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
        static DateTime D(string s)=>s=="-" ? default:DateTime.ParseExact(s,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        if (!Due(date) || new FileInfo(path).Length>6000000) throw new InvalidDataException("Review date or size");
        using var f=File.OpenText(path);
        if (f.ReadLine()!=$"YIL16S\t{date:yyyyMMdd}\t{hash}")throw new InvalidDataException("Different June save");
        var result=new List<JunePlayer>();
        while (f.ReadLine() is {} line) {
            var p=line.Split('\t');
            if (p.Length==2 && p[0]=="END" && N(p[1])==result.Count && f.ReadLine()==null)return result.ToArray();
            if ((p.Length!=16 && p.Length!=23) || result.Count>=20000)throw new InvalidDataException("Invalid review row");
            SeasonTotal Total(int i)=>new(N(p[i]),N(p[i+1]),N(p[i+2]),N(p[i+3]),p[i+4]=="1");
            var row=new JunePlayer(N(p[0]),N(p[1]),N(p[2]),N(p[3]),D(p[4]),D(p[5]),D(p[6]),N(p[7]),p[8]!="0",N(p[9]),N(p[10]),Total(11));
            if(p.Length==23) {
                if(p[16] is not ("G" or "Y"))throw new InvalidDataException("Unknown roster policy");
                row=row with{Rule=p[16],Division=p[17],CA=N(p[18]),PA=N(p[19]),
                             Keep1=N(p[20]),Keep2=N(p[21]),Keep3=N(p[22])};
            }
            result.Add(row);
        }
        throw new InvalidDataException("Incomplete review");
    }
}
