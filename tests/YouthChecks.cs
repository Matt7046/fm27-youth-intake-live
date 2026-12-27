using ColorsDev.FM27.YouthIntakeLive;
using System.Globalization;

internal static class YouthChecks {
    internal static void Replay(string dir,string date,string sha) {
        var day=DateTime.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        var snap=YouthSnapshot.Read(dir,day,sha);
        var excluded=new HashSet<int>();
        var evidence=Path.Combine(dir,$"{day:yyyyMMdd}.tsv");
        var review=JuneReview.Read(evidence,day,sha);
        snap.CheckCalendar(JuneReview.ReadTeams(Path.Combine(dir,"teams.tsv"),review));
        foreach(var p in review) {
            excluded.UnionWith(new[]{p.Id,p.Keep1,p.Keep2,p.Keep3});
        }
        var plans=YouthBalance.Plan(snap,day,-1,excluded);
        var moves=plans.SelectMany(p=>p.Moves).ToArray();
        if (moves.Select(m=>m.Player.Id).Distinct().Count()!=moves.Length ||
            moves.Any(m=>excluded.Contains(m.Player.Id)))throw new Exception("Conflicting requests");
        // Exercise the runtime matching path with reconstructed registrations.
        // This verifies the check only, never actual FM movements.
        foreach(var plan in plans) {
            var a=plan.Family.Club;
            var live=snap.Players.Where(p=>p.Parent==a.Parent && p.Id>0)
                .Select((p,i)=>new Registration(i+1,p.Id,a.Parent,p.Current,p.Birth,p.Start,p.End,p.Owned)).ToArray();
            foreach(var m in plan.Moves) {
                if(YouthBalance.LivePerson(snap,plan,m,day,-1,90000,live,excluded)<=0)
                    throw new Exception("Cannot match reconstructed registration "+m.Player.Id);
            }
        }
        File.WriteAllLines(Path.Combine(dir,"plans.tsv"),plans.Select(p=>
            $"{p.Family.Club.Parent}\t{p.Overage}\t{p.Moves.Count(x=>!x.Keeper)}\t{p.Status}\t{p.IntakeYear}"));
        File.WriteAllLines(Path.Combine(dir,"moves.tsv"),moves.Select(m=>
            $"{m.Player.Parent}\t{m.Player.Id}\t{m.Player.Current}\t{m.Destination}\t{m.Keeper}"));
        Console.WriteLine($"{date}: {plans.Length} families, {plans.Sum(x=>x.Overage)} overage, {moves.Count(x=>!x.Keeper)} promotions. "+
            string.Join(" ",plans.GroupBy(x=>x.Status).Select(x=>$"{x.Key}={x.Count()}")));
    }

    internal static void Run(Action<bool,string> expect) {
        expect(ClubLists.UninitializedTarget(0,0,0) &&
            !ClubLists.UninitializedTarget(0,0,8) && !ClubLists.UninitializedTarget(65536,65536,65544),
            "Only a null storage triple identifies an uninitialized squad");
        var start=new DateTime(2026,8,31);
        var stop=new DateTime(2026,9,20);
        HolidayLeg? Roster(DateTime from,DateTime until,bool enabled=true) =>
            HolidayLeg.Plan(from,until,8,91,null,1,null,false,null,enabled);
        expect(Roster(start,stop.AddDays(1)) is {Task:HolidayTask.YouthReview} leg && leg.Stop==stop,
            "Autumn review in first season");
        expect(Roster(start,stop)==null && Roster(start,stop.AddDays(10),false)==null,
            "No new stop at user return date or without profile");
        expect(Roster(stop,new(2027,3,14))?.Stop==new DateTime(2026,12,20) &&
            Roster(new(2026,12,20),new(2027,3,16))?.Stop==new DateTime(2027,3,13),
            "Winter and spring checks outside March inversion");
        expect(YouthBalance.Recent(start,stop) && !YouthBalance.Recent(stop.AddDays(1),stop) &&
            !YouthBalance.Recent(start,stop.AddDays(17)) &&
            !YouthBalance.Recent(new(2027,2,28),new(2027,3,13)),
            "No future, stale or previous-window roster");
        var day=new DateTime(2031,8,10);
        var cutoff=new DateTime(2014,1,1);
        var a=new Academy("test",100,110,120,0);
        YouthPlayer P(int id,int club=110,int gk=1)=>new(100,club,id,cutoff,day.AddMonths(-2),day.AddYears(1),gk,true);
        YouthFamily f=new(a,true,new(){{100,1},{110,2},{120,3}});
        YouthPlan[] Batch(int protect,DateTime d,HashSet<int> excluded,params YouthPlayer[] rows)=>
            YouthBalance.Plan(new(new(){{100,f}},rows),d,protect,excluded);
        YouthPlan Plan(params YouthPlayer[] rows)=>Batch(-1,day,new(),rows).Single();
        void Test(bool ok,string name) => expect(ok,"Youth: "+name);
        var old=P(1) with {Birth=cutoff.AddDays(-1)};
        var reg=new Registration(11,old.Id,100,110,old.Birth,old.Start,old.End,true);
        var prior=new Promotion(reg,120);
        var donor=Enumerable.Range(20,13).Select(id=>P(id,120,id==20?20:1)).ToArray();
        var selection=donor.Select(p=>p.Id).ToHashSet();
        var oneShort=donor.Concat(Enumerable.Range(50,10).Select(id=>P(id))).ToArray();
        Test(YouthBalance.FillFromOlderSquads(f,oneShort,day,selection).Length==1 &&
            YouthBalance.FillFromOlderSquads(f,oneShort,day,selection).All(p=>p.Gk==1),
            "one U18 vacancy moves only one verified outfield player");
        Test(YouthBalance.FillFromOlderSquads(f,donor.Take(11).ToArray(),day,selection).Length==0 &&
            YouthBalance.FillFromOlderSquads(f,donor.Where(p=>p.Gk!=20).ToArray(),day,selection).Length==0 &&
            YouthBalance.FillFromOlderSquads(f,oneShort,day,new()).Length==0,
            "protect Primavera cover and require a verified donor");
        Test(YouthBalance.FillFromOlderSquads(f with {Primavera=false},donor.Take(11).ToArray(),day,selection).Length==10,
            "players in an Under 20 without a league can fill its active Under 18");
        var window=new DateTime(2031,7,30);
        var past=reg with {Current=a.U20,Birth=Graduation.PrimaveraFrom(2031).AddDays(-1)};
        Test(Graduation.PlanCalendarPrimavera(window,new[]{past},new Dictionary<int,Academy>{{100,a}})
            .SequenceEqual(new[]{new Promotion(past,a.Parent)}) &&
            Graduation.PlanCalendarPrimavera(window,new[]{past with {Birth=Graduation.PrimaveraFrom(2031)}},
                new Dictionary<int,Academy>{{100,a}}).Length==0 &&
            Graduation.PlanCalendarPrimavera(window,new[]{past with {Current=a.Parent}},
                new Dictionary<int,Academy>{{100,a}}).Length==0,
            "calendar Primavera promotes only verified out-of-age U20 registrations once");
        {
            const int sm=YouthBalance.SanMarinoAcademy;
            var academy=new Academy("San Marino Academy",sm,110,120,0);
            YouthFamily academyFamily=new(academy,false,new(){{sm,1},{110,2},{120,3}});
            var available=donor.Take(11).Select(p=>p with {Parent=sm,Current=academy.U20}).ToArray();
            Test(YouthBalance.FillFromOlderSquads(academyFamily,available,day,selection).Length==0 &&
                YouthBalance.FillFromOlderSquads(academyFamily with {SammarineseCalendar=true},available,day,selection).Length==10,
                "Academy U18 can recover players only with a verified domestic calendar");
            var senior=donor.Select(p=>p with {Parent=sm,Current=sm,
                Birth=p.Id==21?cutoff:cutoff.AddYears(-1)}).ToArray();
            var academyActive=academyFamily with {SammarineseCalendar=true};
            Test(YouthBalance.FillFromOlderSquads(academyActive,senior,day,selection).Select(p=>p.Id)
                    .SequenceEqual(new[]{21}) &&
                YouthBalance.FillFromOlderSquads(academyActive,senior.Take(11).ToArray(),day,selection).Length==0 &&
                YouthBalance.FillFromOlderSquads(academyActive,senior.Skip(1).ToArray(),day,selection).Length==0,
                "Academy first team keeps one goalkeeper and ten outfield players");
            var youngster=P(2,sm,20) with {Parent=sm};
            var boys=new[]{old with {Parent=sm},youngster,old with {Parent=sm,Id=3},
                youngster with {Id=4,Birth=old.Birth},youngster with {Id=5,Birth=old.Birth},
                youngster with {Id=6,Birth=old.Birth}};
            var academySnap=new YouthSnapshot(new(){{sm,academyFamily}},boys);
            var adultPlan=YouthBalance.Plan(academySnap,day,-1,new()).Single();
            Test(adultPlan.Status==KeeperStatus.Protected && adultPlan.Moves.Length==2 &&
                adultPlan.Moves.All(m=>!m.Keeper && m.Destination==sm),"Academy only graduates");
            var without=academySnap with {Players=boys.Where(x=>x.Id!=2).ToArray()};
            var missing=YouthBalance.Plan(without,day,-1,new()).Single();
            Test(missing.IntakeYear==0 && missing.Moves.SequenceEqual(adultPlan.Moves),"Academy no forced keeper");
            Test(YouthBalance.Plan(academySnap,day,sm,new()).Length==0,"protect Academy manager");
            var active=boys.Select(x=>new Registration(10+x.Id,x.Id,x.Parent,x.Current,x.Birth,x.Start,x.End,true)).ToArray();
            var liveRenewal=active.Select(x=>x.Unique==3?x with{End=day.AddYears(2)}:x).ToArray();
            var heldIds=new HashSet<int>();
            var filtered=YouthBalance.HoldDateConflicts(adultPlan,day,99,liveRenewal,heldIds);
            Test(heldIds.SetEquals(new[]{3}) && filtered.Moves.Length==1,"contract discrepancy held alone");
            var done=YouthBalance.CompleteClub(academySnap,filtered,day,99,liveRenewal,heldIds,out var err);
            Test(err=="" && done.Length==1 && done[0].Player.Unique==1 &&
                YouthBalance.ValidateMoves(academySnap,day,99,heldIds,liveRenewal,done),"only verified movement");
            Test(!YouthBalance.ValidateMoves(academySnap,day,99,heldIds,liveRenewal,
                done.Append(new Promotion(liveRenewal[2],sm)).ToArray()),"do not promote mismatched registration");
            var after=academySnap with {Players=boys.Select(x=>x.Id==1?x with{Current=sm}:x).ToArray()};
            var next=YouthBalance.Plan(after,day.AddDays(4),-1,new()).Single();
            Test(next.Moves is [var last] && last.Player.Id==3 && last.Destination==sm,"next save recovers outstanding graduation");
            Test(YouthBalance.Plan(academySnap with {Players=boys.Append(youngster with{Current=110,Id=7}).ToArray()},
                day,-1,new()).Single().Status==KeeperStatus.Covered,"keep an assigned young goalkeeper");
        }
        var may=new DateTime(2031,5,1);
        Test(YouthReturns.Slot("intake","moves",may)=="intake","legacy single review");
        Test(YouthReturns.Slot("intake","follow",may)=="intake-20310501" &&
            YouthReturns.Slot("intake","follow",may.AddDays(7))=="intake-20310508","new save date, distinct review");
        Test(YouthReturns.Slot("intake","preview",may)=="intake-05-regular","preview cadence unchanged");
        Test(YouthReturns.Window(may,may.AddDays(28)) && !YouthReturns.Window(may,may.AddDays(-1)) &&
            !YouthReturns.Window(may,may.AddMonths(1)) && !YouthReturns.Window(day,day.AddDays(36)) &&
            !YouthReturns.Window(new(2030,7,2),new(2030,7,3)),"follow-up cutoff");
        Test(YouthReturns.Returned(f,prior,reg,day.AddDays(7)),"confirmed U18 return");
        foreach(var observed in new[]{reg with {Current=120},reg with {Current=100},reg with {Person=9},
            reg with {Unique=2},reg with {Parent=9},reg with {Start=reg.Start.AddDays(1)},
            reg with {End=reg.End.AddYears(1)},reg with {Birth=cutoff},reg with {Attached=false}})
            Test(!YouthReturns.Returned(f,prior,observed,day),"do not recall changed or absent registration");
        Test(!YouthReturns.Returned(f,prior with {Destination=100},reg,day) &&
            !YouthReturns.Returned(f with {Primavera=false},prior,reg,day) &&
            !YouthReturns.Returned(f,prior,reg,reg.End),"reject stale route, date or eligibility");
        Test(!YouthReturns.Returned(f,prior with {Player=reg with {Current=120},Destination=110},
            reg with {Current=120},day),"no blind goalkeeper recall");
        var g=P(2,120,20);
        var b=P(3,120,20);
        var c=P(4,120,20);
        Test(Plan(P(1)).Moves.Length==0,"January boundary");
        Test(Plan(old).Moves.Single().Destination==120,"active Primavera");
        Test(Plan(old with{Birth=new(2012,1,1)}).Moves.Single().Destination==120,"Primavera boundary");
        Test(Plan(old with{Birth=new(2011,12,31)}).Moves.Single().Destination==100,"first team");
        Test(Plan(old with{Current=120}).Moves.Length==0 && Plan(old).Moves.Length==1,"return after graduation");
        Test(Plan(old with{Owned=false},old with{End=day},old with{Id=0},old with{Start=day.AddDays(1)}).Moves.Length==0,"unsafe contracts");
        Test(Batch(110,day,new(),old).Length==0 && Batch(100,day,new(),old).Length==0 &&
            Batch(0,day,new(),old).Length==0,"managed club and unknown job");
        Test(Batch(-1,day,new(){1},old).Single().Moves.Length==0,"contract conflict");
        Test(Plan(g,b,c).Moves.Single().Destination==110 && Plan(g,b).Status==KeeperStatus.Protected,"keep two U20");
        Test(Plan(g with{Owned=false},b,c).Moves.Length==0,"loan does not provide cover");
        Test(Plan(g with{Current=110},b,c).Status==KeeperStatus.Covered,"one keeper suffices");
        var unavailable=Enumerable.Range(5,3).Select(i=>P(i,120,20)).ToArray();
        Test(Plan(unavailable.Append(g with{Current=110,End=day}).ToArray()).Moves.Single().Keeper &&
            Plan(g with{Current=110,Owned=false},b,c).Status!=KeeperStatus.Covered,
            "an expired or unavailable U18 keeper does not cover the roster");
        Test(Plan(g with{Birth=default}).Status==KeeperStatus.Uncertain &&
            Plan(P(1)).IntakeYear==2032 && Plan(b).IntakeYear==0,"missing vs unavailable");
        Test(Plan(Enumerable.Range(1,3).Select(i=>P(i,100,20)).ToArray()).Moves.Length==0 &&
            Plan(Enumerable.Range(1,4).Select(i=>P(i,100,20)).ToArray()).Moves.Length==1,"senior cover");
        Test(YouthBalance.Checkpoint(new(2031,7,15))!=YouthBalance.Checkpoint(new(2031,8,10)) &&
            YouthBalance.Checkpoint(new(2031,8,10))==YouthBalance.Checkpoint(new(2031,9,10)),"summer returns");
        Test(YouthBalance.Checkpoint(new(2031,7,2))==null && YouthBalance.Checkpoint(new(2031,6,30))==null &&
            YouthBalance.Checkpoint(new(2031,12,31))==YouthBalance.Checkpoint(new(2032,1,1)) &&
            YouthBalance.Season(new(2032,5,31))==2031,"season rollover");
        var roster=new[]{old,g,b,c};
        var snapshot=new YouthSnapshot(new(){{100,f}},roster);
        var live=roster.Select(p=>new Registration(p.Id+20,p.Id,p.Parent,p.Current,p.Birth,p.Start,p.End,true)).ToArray();
        var job=Plan(roster);
        var keeper=job.Moves.Single(x=>x.Keeper);
        var graduate=job.Moves.Single(x=>!x.Keeper);
        int Check(YouthMove m, Registration[] r)=>YouthBalance.LivePerson(snapshot,job,m,day,-1,88,r,new());
        var expected=new[]{new Promotion(live[0],120),new Promotion(live[1],110)};
        int[] Proof(Registration[] list,YouthPlayer[]? players=null,HashSet<int>? deny=null)=>
            YouthReturns.KeeperProof(f,expected[1],players??roster,list,day,88,deny??new());
        Test(Proof(live).ToHashSet().SetEquals(new[]{2,3,4}) &&
            Proof(live,new[]{old,g with{Current=110},b,c}).Length==3,"revalidate previous keeper on original team");
        Test(Proof(live[..3]).Length==0 && Proof(live,deny:new(){3}).Length==0 &&
            Proof(live,deny:new(){2}).Length==0,"never borrow unverified keeper cover");
        Test(Proof(live,new[]{old,g with{Gk=1},b,c}).Length==0 &&
            Proof(live,new[]{old,g,b,c with{Owned=false}}).Length==0 &&
            Proof(live,new[]{old,g,b,c with{Gk=-1}}).Length==0,"invalid or missing keeper evidence");
        Test(Proof(live.Append(live[1] with{Current=110,Unique=45,Person=95}).ToArray()).Length==0 &&
            Proof(live.Append(live[1]).ToArray()).Length==0,"new age-eligible U18 or duplicate");
        foreach(var changedKeeper in new[]{live[1] with{Current=100},live[1] with{Attached=false},
                live[1] with{End=day.AddYears(2)},live[1] with{Person=77},live[1] with{Parent=210}}) {
            var list=(Registration[])live.Clone();
            list[1]=changedKeeper;
            Test(Proof(list).Length==0,"keeper evidence changed");
        }
        Test(Proof(live,new[]{old,g,b,c,P(40,110,20)}).Length==0 &&
            !YouthReturns.KeeperRoute(f,expected[1],g with{Birth=cutoff.AddDays(-1)},day),
            "still covered or age-ineligible");
        bool Accept(params Promotion[] batch)=>YouthBalance.ValidateMoves(snapshot,day,88,new(),live,batch);
        Test(Accept(expected) && !Accept(expected[0]) && !Accept(expected[0],expected[0]) &&
            !Accept(expected[0] with{Destination=100},expected[1]),"complete, current idle roster only");
        Test(!YouthBalance.ValidateMoves(snapshot,day,88,new(){1},live,expected) &&
            !YouthBalance.ValidateMoves(snapshot,day,88,new(),live[..3],expected) &&
            !YouthBalance.ValidateMoves(snapshot,day,88,new(),live.Append(live[0]).ToArray(),expected),
            "idle batch excludes changed registrations");
        var okClub=YouthBalance.CompleteClub(snapshot,job,day,88,live,new(),out var okReason);
        var badClub=YouthBalance.CompleteClub(snapshot,job,day,88,live[..3],new(),out var badReason);
        Test(okClub.SequenceEqual(expected) && okReason=="","verified club");
        Test(badClub.Length==0 && badReason.Contains("keeper-cover"),"do not split a club");
        Test(!YouthBalance.ValidateMoves(snapshot,day,88,new(),live[..3],expected[..1]),"refuse partial live plan at commit");
        var changed=(Registration[])live.Clone();
        changed[0]=changed[0] with { Start=day.AddDays(-1) };
        var blocked=new HashSet<int>();
        var subset=YouthBalance.HoldDateConflicts(job,day,88,changed,blocked);
        Test(blocked.SetEquals(new[]{1}) && subset.Moves.SequenceEqual(new[]{keeper}) &&
            YouthBalance.ValidateMoves(snapshot,day,88,blocked,changed,expected[1..]) &&
            !YouthBalance.ValidateMoves(snapshot,day,88,blocked,changed,expected),
            "hold changed contract before idle batch");
        foreach(var bad in new[]{changed[0] with { Attached=false },changed[0] with { Birth=cutoff },
                changed[0] with { Current=120 },changed[0] with { Parent=550 },changed[0] with { Person=88 }}) {
            var mismatch=changed.Prepend(bad).Where(x=>x!=changed[0]).ToArray();
            Test(YouthBalance.HoldDateConflicts(job,day,88,mismatch,new()).Moves.Length==2 &&
                !YouthBalance.ValidateMoves(snapshot,day,88,new(),mismatch,expected[1..]),"identity conflict remains fatal");
        }
        var keeperChanged=live.Select(x=>x.Unique==2?x with{End=day.AddYears(2)}:x).ToArray();
        Test(YouthBalance.HoldDateConflicts(job,day,88,keeperChanged,new()).Moves.Length==2 &&
            !YouthBalance.ValidateMoves(snapshot,day,88,new(),keeperChanged,expected[..1]),"no partial keeper moves");
        Test(Check(keeper,live)==22 && Check(graduate,live)==21,"observed rosters");
        Test(Check(keeper,live[..3])==0 && Check(graduate,live[..3])==21,"live cover changed");
        Test(Check(graduate,live.Append(live[0]).ToArray())==0 &&
            Check(graduate,live.Select(r=>r with{End=day.AddDays(1)}).ToArray())==0,"duplicated or renewed");
        Test(Check(keeper,live.Append(new Registration(31,11,100,110,cutoff,day,day.AddYears(1),true)).ToArray())==0,
            "new U18 arrival after snapshot");
        Test(YouthBalance.LivePerson(snapshot,job,graduate,day,110,88,live,new())==0 &&
            YouthBalance.LivePerson(snapshot,job,graduate,day,-1,21,live,new())==0 &&
            YouthBalance.LivePerson(snapshot,job,graduate,day,-1,88,live,new(){1})==0,
            "manager and contract protection");
        f=f with{Primavera=false};
        Test(Plan(old).Moves.Single().Destination==100 && Plan(g).Moves.Single().Keeper,"inactive Primavera");
        Test(Plan(old with{Birth=new(2011,12,31)}).Moves.Single().Destination==100,"above both ages");
        Test(YouthBalance.Destination(f with{Club=a with{Parent=60021565}},old.Birth,2031)==60021565,
            "Academy U22");
        Test(YouthBalance.Destination(f with{Teams=new(){{100,1},{110,2}}},old.Birth,2031)==100,
            "no linked U20");
        f=f with{Club=a with{U23=130}};
        Test(Plan(old).Moves.Single().Destination==130,"reserve fallback");
        Console.WriteLine("Youth balance checks passed.");
    }
}
