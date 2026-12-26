using System.Runtime.InteropServices;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string EarlyOrderSave = "YIL - Prova ordine Juve Atalanta.fm";
    const string EarlyOrderDigest = "526B0C4C017C317C3AD7F8A6FE78D5031C1600FA9B43ACE6C04FB1F598DBE529";
    static readonly DateTime EarlyOrderDay = new(2034,7,15);
    static readonly DateTime EarlyOrderReview = new(2034,7,17);
    ClubLists? earlyOrderDatabase;
    Dictionary<int,ClubLists.School>? earlyOrderSchools;
    HashSet<int>? earlyOrderBaseline;
    bool earlyOrderDone;

    void RunEarlyOrderLab() {
        bool Safe() => initial is { Unemployed: true } saved && managerKnown &&
            selected is null or <0 && !managerChanged &&
            ManagerCheck.Matches(saved,job,managerKnown,selected) &&
            tabs is { m_hasNoCurrentManager: false } &&
            control?.m_gameManagersOnClient.Value == 1 && Idle();
        if (earlyOrderDone || !Safe()) return;
        try {
            if (earlyOrderDatabase is null && day == EarlyOrderDay) {
                var wanted=Academy.All.Where(a=>Family.All.Any(f=>f.Parent==a.Parent))
                    .ToDictionary(a=>a.Parent);
                var view=new ClubLists { Reloaded=true };
                var schools=view.Schools(calendar:wanted);
                var baseline=schools.Values.SelectMany(view.Members).Select(p=>p.Unique).ToHashSet();
                int switched=view.ExchangeEarlyOrder(schools,true,Safe);
                earlyOrderDatabase=view;
                earlyOrderSchools=schools;
                earlyOrderBaseline=baseline;
                Log.LogInfo($"EARLY ORDER prepared {day:yyyy-MM-dd} clubs={switched} baseline={baseline.Count}.");
            }
            if (earlyOrderDatabase is {} database && earlyOrderSchools is {} scoped &&
                earlyOrderBaseline is {} before && day>=EarlyOrderReview) {
                var sampleDate=day;
                try {
                    foreach(var school in scoped.Values) {
                        var rows=database.Members(school)
                            .Where(p=>p.Unique>0 && !before.Contains(p.Unique) && p.Attached &&
                                  p.Start>=EarlyOrderDay && p.Start<=sampleDate &&
                                  p.Birth>=Graduation.AllieviFrom(sampleDate.Year) && p.End>sampleDate)
                            .GroupBy(p=>p.Current).ToDictionary(g=>g.Key,g=>g.Count());
                        var a=school.A;
                        Log.LogInfo($"EARLY ORDER sample {sampleDate:yyyy-MM-dd} {a.Name} senior={rows.GetValueOrDefault(a.Parent)} " +
                                    $"U18={rows.GetValueOrDefault(a.U18)} U20={rows.GetValueOrDefault(a.U20)} U23={rows.GetValueOrDefault(a.U23)}.");
                    }
                } finally {
                    int switched=database.ExchangeEarlyOrder(scoped,false,Safe);
                    Log.LogInfo($"EARLY ORDER restored {day:yyyy-MM-dd} clubs={switched}.");
                    earlyOrderDone=true;
                }
            }
        } catch(Exception e) {
            earlyOrderDone=true;
            Log.LogWarning("EARLY ORDER stopped. " + e.Message);
        }
    }

    void ClearEarlyOrderLab() {
        earlyOrderDatabase=null;
        earlyOrderSchools=null;
        earlyOrderBaseline=null;
        earlyOrderDone=false;
    }
}

internal sealed partial class ClubLists {
    sealed record EarlyOrder(School School,long List,bool Selected) {
        internal long U23 => School.Sides[School.A.U23].Address;
        internal long U20 => School.Sides[School.A.U20].Address;
        internal long U18 => School.Sides[School.A.U18].Address;
    }

    internal int ExchangeEarlyOrder(Dictionary<int,School> schools,bool prepare,Func<bool> safe) {
        Check(safe() && Family.All.All(f=>schools.ContainsKey(f.Parent)) &&
              schools.Count==Family.All.Length,"Four verified CPU clubs required.");
        var rows=Family.All.Select(f=>{
            var school=schools[f.Parent];
            var club=Read(school.Address,72);
            Check(L(club,0)==clubTag && I(club,12)==f.Parent,"Club identity changed.");
            long list=L(club,48);
            Check(list>=65536 && list%8==0 && L(club,56)==list+24 && L(club,64)==list+24,
                  "Three affiliate entries required.");
            return new EarlyOrder(school,list,f.Parent is 1139 or 1106);
        }).ToArray();
        Check(rows.Select(r=>r.List).Distinct().Count()==4,"Overlapping club lists.");
        bool Matches(EarlyOrder row,bool inverted) {
            var a=Read(row.School.Address,72);
            if (L(a,0)!=clubTag || I(a,12)!=row.School.A.Parent ||
                L(a,48)!=row.List || L(a,56)!=row.List+24 || L(a,64)!=row.List+24)
                return false;
            var order=Read(row.List,24);
            return L(order,0)==row.U23 && L(order,8)==(inverted?row.U18:row.U20) &&
                L(order,16)==(inverted?row.U20:row.U18);
        }
        void Swap(EarlyOrder row) {
            if (!row.Selected) return;
            var current=Read(row.List,24);
            Marshal.Copy(new[]{L(current,16),L(current,8)},0,(nint)(row.List+8),2);
        }
        foreach(var row in rows) {
            var s=row.School;
            var observed=Resolve(s.A,s.Address,calendar:true);
            Check(observed.Sides.All(kv=>s.Sides[kv.Key]==kv.Value),"Academy references changed.");
        }
        Check(safe(),"FM resumed before the list update.");
        Cycle.Apply(rows,row=>Matches(row,row.Selected && !prepare),Swap,
                         row=>Matches(row,row.Selected && prepare));
        return rows.Count(r=>r.Selected);
    }
}
