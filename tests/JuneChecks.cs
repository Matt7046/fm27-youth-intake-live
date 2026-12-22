using ColorsDev.FM27.YouthIntakeLive;
static class JuneChecks {
    internal static void Verify(Action<bool,string> ok) {
        var day=new DateTime(2032,6,30);
        var noClub=new SaveSummary(day,-1);
        ok(JuneReview.VerifiedJob(noClub,Job.Unknown,true,null),"unemployed state 0 confirmed by summary and live team");
        ok(!JuneReview.VerifiedJob(noClub,Job.Unknown,false,null),"team unknown");
        ok(!JuneReview.VerifiedJob(noClub,Job.Unknown,true,102),"team changed");
        ok(!JuneReview.VerifiedJob(noClub,Job.Country,true,null),"national manager");
        ok(!JuneReview.VerifiedJob(new(day,1135),Job.Unknown,true,null),"club summary contradicts no team");
        ok(!JuneReview.VerifiedJob(new(day,1135),Job.Unknown,true,102),"club manager without job confirmation");
        var prev=new SeasonTotal(2030,0,0,0,true);
        var last=prev with{StartYear=2031};
        var a=Academy.All.Single(a=>a.Name=="Inter");
        var p=new JunePlayer(222,a.Parent,a.U18,120,new(2013,1,1),new(2031,7,1),new(2033,6,30),1,false,a.Parent,1,last);
        bool Pass(JunePlayer x)=>JuneReview.Eligible(day,x,a,-1);
        ok(Pass(p),"one complete season, CPU");
        foreach(var team in new[]{a.Parent,a.U23,a.U20,a.U18}) {
            ok(!JuneReview.Eligible(day,p,a,team),"human protected "+team);
            ok(Pass(p with {Current=team}),"current team does not decide "+team);
        }
        foreach(var date in new[]{new DateTime(2032,5,31),new DateTime(2033,6,1),new DateTime(2027,6,30)})
            ok(!JuneReview.Eligible(date,p,a,-1),"wrong date "+date);
        foreach(var date in new[]{new DateTime(2032,6,1),day.AddDays(1),new DateTime(2032,11,30),new DateTime(2033,5,31)})
            ok(JuneReview.Eligible(date,p,a,-1),"first useful save "+date);
        ok(JuneReview.Eligible(new(2032,11,30),p with{Start=new(2032,9,1)},a,-1),"same club renewal not a veto");
        var keeper=p with{Current=a.Parent,Team=100,Goalkeeper=20,Birth=new(2012,12,31),
            Rule="G",Division="A",CA=89,PA=114,Keep1=801,Keep2=802,Keep3=803};
        var youth=keeper with{Goalkeeper=1,Rule="Y",Last=last with{Subs=1},Keep1=0,Keep2=0,Keep3=0};
        foreach(var (tier,ca,pa,gca,gpa) in new[]{("A",100,120,90,115),("B",85,105,75,100),
                                                   ("C",65,90,60,85),("D",50,70,45,65)}) {
            var g=keeper with{Division=tier,CA=gca-1,PA=gpa-1};
            var y=youth with{Division=tier,CA=ca-1,PA=pa-1};
            ok(Pass(g) && !Pass(g with{CA=gca}) && !Pass(g with{PA=gpa}),"keeper "+tier);
            ok(Pass(y) && !Pass(y with{CA=ca}) && !Pass(y with{PA=pa}),"outside U20 "+tier);
        }
        foreach(var reject in new[]{keeper with{Keep3=802},keeper with{Keep1=p.Id},keeper with{Keep3=0},
                keeper with{Last=last with{Subs=1}},keeper with{Division="P1"},keeper with{Loan=true},
                youth with{Birth=new(2013,1,1)},youth with{PA=-1},youth with{Current=a.U23},youth with{Goalkeeper=20}})
            ok(!Pass(reject),"invalid senior rule");
        var receipts=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try {
            var early=JuneReview.Receipt(receipts.FullName,new(2032,6,1));
            File.WriteAllText(early,$"20320603\t{new string('A',64)}\t1\t-1\n222\t8\t1135\t1135\t120\t20330630\nEND\t1\n");
            ok(JuneReview.AlreadySent(receipts.FullName,new(2032,11,30)).SetEquals(new[]{222}),"no duplicate request");
            ok(JuneReview.Completed(receipts.FullName,new(2032,6,10)),"early receipt");
            ok(!JuneReview.Completed(receipts.FullName,day),"still check missing records");
            File.WriteAllText(early,"truncated");
            bool stopped=false;
            try {JuneReview.AlreadySent(receipts.FullName,day);}catch(InvalidDataException){stopped=true;}
            ok(stopped,"do not repeat broken receipt");
            File.WriteAllText(JuneReview.Receipt(receipts.FullName,day),"existing receipt");
            ok(JuneReview.Completed(receipts.FullName,new(2033,5,31)),"November and May share June receipt");
            ok(!JuneReview.Completed(receipts.FullName,new(2033,6,1)),"new window");
        } finally {foreach(var f in receipts.GetFiles()) f.Delete(); receipts.Delete();}
        foreach(var invalid in new[]{p with{Goalkeeper=20},p with{Goalkeeper=0},p with{Goalkeeper=5},
            p with{Start=default},p with{End=day},p with{Occurrences=2},p with{Owner=0},p with{Loan=true},
            p with{Current=0},p with{Team=-1},p with{Birth=default},p with{Parent=1},
            p with{Last=last with{Starts=10}},p with{Last=last with{Subs=1}},
            p with{Last=last with{Minutes=1}},p with{Last=last with{Covered=false}},
            p with{Last=prev},p with{Last=last with{StartYear=2028}}})
            ok(!Pass(invalid),"invalid June evidence "+invalid.Id);
        ok(!JuneReview.Eligible(day,p,a,null),"unknown manager");
        ok(JuneReview.Eligible(day,p,a,1100),"other manager");
        var reg=new Registration(8,p.Id,p.Parent,p.Current,p.Birth,p.Start,p.End,true);
        ok(JuneReview.Matches(p,reg)&&!JuneReview.Matches(p,reg with {Current=a.U20}) &&
            !JuneReview.Matches(p,reg with {Attached=false}) && !JuneReview.Matches(p,reg with{Unique=21}),"live registration");
        var sides=new[]{a.Parent,a.U23,a.U20,a.U18}.Select((x,i)=>(x,i)).ToDictionary(q=>q.x,q=>new ClubLists.Side(100+q.i,1));
        var schools=new Dictionary<int,ClubLists.School>{{a.Parent,new(a,1,sides)}};
        var live=new[]{keeper.Id,801,802,803}.Select((u,i)=>new Registration(500+i,u,a.Parent,a.Parent,keeper.Birth,keeper.Start,keeper.End,true)).ToArray();
        ok(JuneReview.Prepare(day,new[]{keeper},schools,-1,live,1).Length==1,"four senior goalkeepers");
        ok(JuneReview.Prepare(day,new[]{keeper},schools,-1,live.Take(3).ToArray(),1).Length==0,"keeper missing");
        ok(JuneReview.Prepare(day,new[]{keeper},schools,a.Parent,live,1).Length==0,"never release human keeper");
        var squads=new[]{a.Parent,a.U23,a.U20,a.U18};
        var all=squads.Select((team,i)=>p with{Current=team,Team=sides[team].Id,Id=p.Id+i}).ToArray();
        var registrations=all.Select((player,i)=>reg with{Person=500+i,Unique=player.Id,Current=player.Current}).ToArray();
        int Count(JunePlayer[] tests,int? protect,int actor=1) =>
            JuneReview.Prepare(day,tests,schools,protect,registrations,actor).Length;
        ok(Count(all,-1)==4,"four qualifying teams");
        ok(Count(all,null)==0 && Count(all,a.Parent)==0,"all human teams protected");
        ok(Count(all,-1,502)==3,"skip manager reference");
        ok(Count(all.Append(all[0]).ToArray(),-1)==3,"duplicate ID excluded");
        ok(Count(all.Select(t=>t with{Goalkeeper=20}).ToArray(),-1)==0,"no goalkeepers");
        ok(Count(all.Select(t=>t with{Team=99}).ToArray(),-1)==0,"team changed");
        ok(Count(all.Select(t=>t with{Start=day}).ToArray(),-1)==0,"contract changed");
        foreach (var t in sides)ok(JuneReview.Protected(t.Value.Id,false,schools,t.Key)==a.Parent,"protect all squads");
        ok(JuneReview.Protected(null,false,schools,a.Parent)==null &&
            JuneReview.Protected(102,true,schools,-1)==null && JuneReview.Protected(null,true,schools,-1)==-1,"manager certainty");
        string familyId=ReviewRun.Family("YIL - Prova.fm","0123456789ABCDEF");
        ok(familyId==ReviewRun.Family("YIL - PROVA.fm","0123456789ABCDEF"),"same family on Windows");
        ok(familyId!=ReviewRun.Family("YIL - Prova.fm","0123456789ABCDFF"),"different save identities");
        ok(familyId!=ReviewRun.Family("YIL - Altro.fm","0123456789ABCDEF"),"separate receipts");
        foreach (var invalid in new[]{("Base.fm","0123456789ABCDEF"),("YIL - Prova.fm",""),
            ("YIL - Prova.fm","0000000000000000"),("YIL - Prova.fm","0123456789ABCDE?")}) {
            bool rejected=false;
            try {ReviewRun.Family(invalid.Item1,invalid.Item2);} catch(InvalidDataException) {rejected=true;}
            ok(rejected,"reject invalid family");
        }
        var divisions=new[]{("A",20),("B",20),("C",60),("D",162),("P1",20),("P2",32),("U18",40)};
        var file=Path.GetTempFileName();
        try {
            var links=new List<string>();
            int id=0;
            foreach(var (code,n) in divisions) for(int j=0;j<n;j++) {
                id++;
                int owner=code is "A" or "B" or "C" or "D" ? id : 1+j+(code=="P2" ? 20 : 0);
                links.Add($"{code}\t{id+400}\t{id}\t{owner}");
            }
            File.WriteAllLines(file,links);
            var adult=p with{Current=101,Owner=101,Parent=101,Team=501};
            var pool=JuneReview.ReadTeams(file,new[]{adult});
            ok(pool.Count==262 && pool[1].U18>0 && pool[1].U20>0,"calendar mapping for all divisions");
            ok(JuneReview.Eligible(day,adult,pool[101],-1) && !JuneReview.Eligible(day,adult,pool[101],101),"D, protect managed club");
            bool Reject(JunePlayer item) {
                try {JuneReview.ReadTeams(file,new[]{item});return false;}catch(InvalidDataException){return true;}
            }
            ok(Reject(adult with{Team=502}),"reserve with same parent rejected");
            File.WriteAllLines(file,links.Skip(1));
            ok(Reject(adult),"missing club");
            links[0]=links[1];
            File.WriteAllLines(file,links);
            ok(Reject(adult),"duplicate club");
        } finally {File.Delete(file);}
        for (int year=2032;year<=2037;year++) {
            var end=new DateTime(year,8,10);
            var next=HolidayLeg.Plan(new(year,4,10),end,4,1,null,1,null,true);
            ok(next?.Stop==new DateTime(year,7,2) && next.Task==HolidayTask.JulyPromotions,"no June holiday stop "+year);
            ok(HolidayLeg.Plan(new(year,5,1),new(year,6,30),4,1,null,1)==null,"June holiday is continuous");
            ok(JuneReview.Due(new(2027,6,1)) && !JuneReview.Due(new(2027,5,31)),"first season");
        }
    }
}
