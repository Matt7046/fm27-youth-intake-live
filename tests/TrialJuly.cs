using ColorsDev.FM27.YouthIntakeLive;
static class TrialJuly {
    internal static void Run(Action<bool,string> ok) {
        ok(!Cycle.JulyTrial && Cycle.TrialName("YIL - Leva 096 Luglio.fm") &&
            Cycle.TrialName("YIL - Leva 096 Luglio B.fm") && Cycle.TrialName("YIL - Leva 096 Luglio C.fm") && !Cycle.TrialName("YIL - Staff 096 YIL017.fm"),"isolated test career");
        Cycle.JulyTrial=true;
        var seasonFamilies=Enumerable.Range(1,92).Select(id=> {
            var club=new Academy("Club "+id,id,500+id,0,0);
            if (id==1)club=club with {Parent=YouthBalance.SanMarinoAcademy};
            return new YouthFamily(club,false,new() {{club.Parent,id},{club.U18,1000+id}});
        }).ToArray();
        var savedReference=new JulyReference("A3745D28017980C0",1135,new(2027,7,10),new(2027,6,30),
            seasonFamilies,Enumerable.Range(1,3000).ToArray(),Enumerable.Range(1,2000).ToDictionary(id=>id,_=>110));
        var inter=Academy.All.Single(a=>a.Parent==1135);
        var milan=Academy.All.Single(a=>a.Parent==1099);
        ok(!IntakeRouting.RoutesIntake(inter,inter.Parent,inter.Parent) &&
           new[]{inter.U18,inter.U20,inter.U23}.All(team=>IntakeRouting.RoutesIntake(inter,inter.Parent,team)) &&
           !IntakeRouting.RoutesIntake(inter,inter.Parent,milan.U18) &&
           IntakeRouting.RoutesIntake(milan,inter.Parent,inter.U20),
           "senior manager retains the intake while youth roles and CPU clubs route to U18");
        ok(CareerMap.SameEmployer(inter.U18,inter.U20) &&
           CareerMap.SameEmployer(inter.U20,inter.U23) &&
           CareerMap.SameEmployer(inter.U23,inter.Parent) &&
           !CareerMap.SameEmployer(inter.U18,milan.U18) &&
           !CareerMap.SameEmployer(inter.U20,-1),
           "same parent across affiliate jobs without inheriting another club or unemployment");
        var partial=savedReference with {Families=seasonFamilies.Skip(1).Take(40).ToArray(),Partial=true};
        ok(partial.Matches(partial.Career,inter.U20,new(2027,7,20),new(2027,7,30)) &&
           !(partial with {Partial=false}).Matches(partial.Career,inter.U20,new(2027,7,20),new(2027,7,30)) &&
           !(partial with {Families=seasonFamilies.Take(40).ToArray()}).Matches(
               partial.Career,inter.U20,new(2027,7,20),new(2027,7,30)),
           "explicit partial reference survives an affiliate job switch and excludes unverified Serie C");
        var referencePath=Path.Combine(Path.GetTempPath(),"yil-reference-"+Guid.NewGuid().ToString("N")+".json");
        try {
            savedReference.Write(referencePath);
            var restored=JulyReference.Read(referencePath)!;
            ok(restored.Families.Length==92 && restored.Known.SequenceEqual(savedReference.Known) &&
                restored.Potentials.Count==2000 && restored.Potentials[1980]==110 &&
                restored.Matches(savedReference.Career,1135,new(2027,7,20),new(2027,7,30)) &&
                !restored.Matches("6B995D28017980C0",1135,new(2027,7,20),new(2027,7,30)) &&
                !restored.Matches(savedReference.Career,1110,new(2027,7,20),new(2027,7,30)) &&
                !restored.Matches(savedReference.Career,1135,new(2027,7,9),new(2027,7,30)) &&
                !restored.Matches(savedReference.Career,1135,new(2028,7,20),new(2028,7,30)),
                "July baseline survives reload but cannot cross career, manager, earlier save or season");
        } finally {File.Delete(referencePath);}
        ok(SpringDay.ValidJulyBasis(new(2028,6,19),new(2028,8,1)) &&
            !SpringDay.ValidJulyBasis(new(2027,6,19),new(2028,8,1)) &&
            SpringDay.ValidJulyBasis(new(2028,7,31),new(2028,8,1)) &&
            SpringDay.ValidJulyBasis(new(2028,8,6),new(2028,8,6)) &&
            !SpringDay.ValidJulyBasis(new(2028,8,2),new(2028,8,1)) &&
            !SpringDay.ValidJulyBasis(new(2028,6,19),new(2028,8,7)),
            "late normal play still verifies the keeper calendar within the active summer window");
        try {
            var gate=new IntakePause();
            var july=new DateTime(2027,7,14);
            ok(Cycle.TrialName("YIL - Leva 096 Luglio D.fm") &&
               !gate.Due(july.AddDays(-1),default,true,true) && !gate.Due(july.AddDays(8),default,true,true) &&
               !gate.Due(july,default,true,false) && !gate.Due(july,default,false,true) &&
               !gate.Due(july,july,true,true),"no manual dialog outside window, during holidays, duplicate or done");
            ok(!gate.Interrupt(july,true,false) && gate.Interrupt(july,true,true) &&
               !gate.Interrupt(july,true,true) && !gate.Open, "one break request while processing, no premature read");
            gate.Present(july,101);
            ok(gate.Open && gate.Result==null && !gate.Expired(200) && !gate.Interrupt(july,true,true),
               "native acknowledgement starts disabled");
            gate.Finish(default,78,0,false);
            ok(gate.Result!.Contains("15/07") && !gate.Expired(999999), "first day saved before OK");
            gate.Close();
            ok(!gate.Open && gate.Interrupt(july.AddDays(1),true,true), "next date can interrupt again");
            gate.Present(july.AddDays(3),102);
            gate.Finish(july,0,0,true);
            ok(gate.Result!.Contains("Manca la lettura"),"missed date disclosed");
            gate.Close();
            gate.Present(july.AddDays(3),103);
            gate.Finish(july.AddDays(2),0,1,true);
            ok(gate.Result!.Contains("Portieri inseriti oggi: 1") && !gate.Result.Contains("Prossimo"),"final acknowledgement");
            gate.Close();gate.Present(july,200);
            ok(gate.Expired(200+IntakePause.LimitMs),"guard cannot wait forever");
            gate.Fail();
            ok(gate.Result!.Contains("non ha potuto"),"failure visible");
            gate.Close();

            for(int y=2027;y<=2127;y++) {
                var s=new Season{Mode=Mode.Annual};
                HolidayLeg? Leg(DateTime d)=>HolidayLeg.Plan(d,new(y,8,10),20,1,null,1,s,true,_=>true,true);
                DateTime J(int d)=>new DateTime(y,7,d);
                var day=new DateTime(y,2,28);
                var stops=new List<int>();
                while(Leg(day) is {} leg) {
                    day=leg.Stop;
                    if(day.Month==3 || stops.Count>10)throw new Exception("unbounded stops");
                    if(day.Month==7)stops.Add(day.Day);
                    if(leg.Task==HolidayTask.PrepareIntake)s.Started(y,0);
                    if(leg.Task==HolidayTask.ReviewIntake)s.Restored();
                }
                if(!stops.SequenceEqual(new[]{2,13,14,15,16,17,18,19,20,21}) ||
                    Cycle.NewContract((y<<16)+J(14).DayOfYear,y) ||
                    !Cycle.NewContract((y<<16)+J(15).DayOfYear,y) || !SpringDay.Calendar(J(10),J(14)) ||
                    SpringDay.Calendar(J(15),J(16)) || SpringDay.Window(new(y,3,20)) ||
                    !SpringDay.Window(J(15)) || !Cycle.CanPrepare(J(14)) || Cycle.CanPrepare(J(15)))
                    throw new Exception($"Calendar drift {y} "+string.Join(",",stops));
            }
            ok(true,"101 calendars 2027-2127 with all July stops, no March intake");
            var no=Enumerable.Repeat(new Counts(0,0),4).ToArray();
            var yes=Enumerable.Repeat(new Counts(14,0),4).ToArray();
            ok(Cycle.Decide(new(2027,7,13),true,true,false,false,no)==Plan.Prepare &&
                Cycle.Decide(new(2027,7,19),true,false,true,false,no)==Plan.Observe &&
                Cycle.Decide(new(2027,7,21),true,false,true,false,yes)==Plan.Restore &&
                Cycle.Decide(new(2027,7,24),true,false,true,false,no)==Plan.Observe &&
                Cycle.Decide(new(2027,7,27),true,false,true,false,yes)==Plan.Restore &&
                Cycle.Decide(new(2027,8,2),true,false,true,false,no)==Plan.RestoreLate &&
                Cycle.Decide(new(2027,7,14),false,true,false,false,no)==Plan.Observe,"July only idle with hard restore");
            var delayed=new Season{Mode=Mode.Annual};
            delayed.Started(2027,0);
            var end=new DateTime(2027,8,10);
            var tick=new DateTime(2027,7,17);
            var reviews=new List<DateTime>();
            while(HolidayLeg.Plan(tick,end,12,2,null,1,delayed) is {} next) {
                if(reviews.Count>4 || next.Stop<=tick || next.Until!=end)throw new Exception("extra stop");
                tick=next.Stop;
                reviews.Add(tick);
                if(next.Task==HolidayTask.RestoreOrder)delayed.Restored();
                if(!next.IntakeReady(delayed,tick,delayed.Active?0:null))throw new Exception("stop not verified");
            }
            ok(reviews.SequenceEqual(new DateTime[]{new(2027,7,21),new(2027,7,24),new(2027,7,27),new(2027,7,30),new(2027,8,2)}),"bounded late assignment reviews preserve target and restore deadline");
            var step=HolidayLeg.Plan(new(2027,7,12),new(2027,8,12),12,2,null,1,new Season{Mode=Mode.Annual})!;
            ok(!step.UserTookOver(step.Started,true) && !step.UserTookOver(step.Stop,false) &&
                step.UserTookOver(step.Stop,true) && !step.TryResume(step.Stop,12,2,null,1,true,true,true),
                "takeover exactly at scheduled return blocks resume");
            var was=Enumerable.Repeat(18,50).ToArray();was[13]=17;
            var need=Enumerable.Repeat(18,50).ToArray();
            var gap=ClubLists.Shortfall(was,need);
            var id=ClubLists.Pressure(need[gap],Enumerable.Range(0,50).Select(i=>(1119+i,was[i],need[i])));
            ok(id==1132 && gap!=13,"49/50: attribute shortfall to actual extra entry, not rank");
            var moves=Enumerable.Range(0,50).Select(i=>new Promotion(
                new Registration(11+i,400+i,1119+i,2333+i,new(2001,1,1),new(2022,1,1),new(2031,1,1),true),1423+i)).ToList();
            var defer=new List<int>();int committed=0;
            ClubLists.FitYouth(moves, current=>{
                if(current.Length==50)throw new ClubLists.DeferredCapacity(id,18,17);
                committed++;
                return 0;
            },(i,reason)=>defer.Add(i));
            ok(committed==1 && moves.Count==49 && moves.All(m=>m.Player.Parent!=1132) &&
                defer.SequenceEqual(new[]{1132}),"49 intact and one capacity defer");
            bool failed=false;
            try {ClubLists.FitYouth(moves,m=>throw new InvalidDataException(),(i,reason)=>defer.Add(i));}
            catch(InvalidDataException){failed=true;}
            ok(failed && moves.Count==49 && defer.Count==1,"no retry on other faults");
            ok(YouthBalance.Recent(new(2027,3,3),new(2027,4,1)) &&
                !YouthBalance.Recent(new(2027,3,3),new(2027,4,10)), "recent quarterly save at April check");
            var fall=new DateTime(2031,9,20);
            var retry=YouthReturns.Retry(new(2031,8,10),fall,false);
            ok(retry==new DateTime(2031,10,18) && YouthBalance.Recent(new(2031,10,11),retry) &&
                YouthReturns.Retry(new(2031,8,10),retry,true)==default &&
                YouthReturns.Retry(fall,fall,false)==default && !YouthBalance.Recent(new(2031,8,10),fall),
                "catch up once after later autosave with no stale evidence");
            ok(YouthReturns.NextFollow(fall,1)==fall.AddDays(7) && YouthReturns.NextFollow(fall,0)==default &&
               YouthReturns.NextFollow(new(2031,10,28),12)==default,"follow inside same roster window only");
            Cycle.Dynamic=true;
            var restartDate=new DateTime(2027,7,19);
            ok(!SpringDay.Calendar(restartDate,restartDate) &&
                SpringDay.Restart(restartDate,restartDate,restartDate,true),"same day loaded reference only");
            ok(!SpringDay.Restart(restartDate,restartDate,restartDate,false) &&
                !SpringDay.Restart(restartDate,restartDate,restartDate.AddDays(-1),true) &&
                !SpringDay.Restart(restartDate.AddDays(1),restartDate,restartDate,true) &&
                !SpringDay.Restart(restartDate.AddDays(-1),restartDate,restartDate,true),"reject stale and future slots");
            ok(SpringDay.ValidBasis(restartDate,restartDate.AddDays(1)) &&
                !SpringDay.ValidBasis(restartDate.AddDays(1),restartDate) &&
                !SpringDay.ValidBasis(restartDate,restartDate.AddYears(1)) &&
                !SpringDay.ValidBasis(restartDate,restartDate.AddDays(3)),"carry reference only within active window");
            Cycle.Dynamic=false;
            ok(!SpringDay.Restart(restartDate,restartDate,restartDate,true) &&
                !SpringDay.ValidBasis(restartDate,restartDate),"no late reference in other trials");
            Cycle.Dynamic=true;
            var inputDir=Environment.GetEnvironmentVariable("YIL_E_SAMPLE");
            if(!string.IsNullOrEmpty(inputDir)) {
                string sample=Path.Combine(inputDir,"YIL - Leva 096 Luglio E.fm");
                var reference=SaveSummary.Load(sample,out var identity);
                var state=IntakeObservation.FromReview(Path.Combine(inputDir,"lettura"),sample,identity,reference.Club);
                ok(state.Day==restartDate && state.Snapshot.Families.Count==97 && Family.All.All(f=>state.Snapshot.Families.ContainsKey(f.Parent)) && state.Known.Count==63780,
                   $"loaded 19 July reference clubs={state.Snapshot.Families.Count} known={state.Known.Count}");
            }
            const string trial="YIL - Leva 096 Luglio E.fm";
            ok(Cycle.TrialName(trial) && Cycle.DynamicName(trial) && !Cycle.DynamicName("YIL - Leva 096 Luglio D.fm"),
                "independent trial isolated");
            var firstDate=new DateTime(2027,7,16);
            ok(!Cycle.CanPrepare(firstDate.AddDays(-1)) && Cycle.CanPrepare(firstDate) &&
                !Cycle.CanPrepare(firstDate.AddDays(2)), "dynamic preparation date and one fallback day");
            bool[] Flags(int mask)=>Enumerable.Range(0,4).Select(i=>(mask&(1<<i))!=0).ToArray();
            for(int excluded=-1;excluded<4;excluded++) {
                int protect=excluded<0?0:Family.All[excluded].Parent;
                int full=excluded<0?15:(15&~(1<<excluded));
                for(int part=1;part<=15;part++) {
                    if((part&~full)!=0)continue;
                    var record=new Ticket(trial,2027,protect,new[]{4,17},(1<<part)|(1<<full));
                    for(int other=0;other<16;other++)
                        ok((Ticket.Decode(record.Encode(),trial,2027,Flags(other))!=null)==(other==full||other==part),
                            "recover only recorded full or partial order");
                }
            }
            ok(Ticket.Decode(new Ticket(trial,2027,1135,new[]{7},(1<<14)|(1<<13)).Encode(),trial,2027,Flags(14))==null,
                "invalid mask for protected club rejected");
            var observed=new Counts[]{new(14,0),new(15,0),new(16,0),new(0,0)};
            var date=firstDate.AddDays(3);
            ok(Cycle.Decide(date,true,false,true,false,observed,0,2027,15)==Plan.Restore &&
                Cycle.ReadyMask(observed,15)==7 && Cycle.ReadyMask(observed,8)==0 &&
                Cycle.Decide(date,true,false,true,false,observed,0,2027,8)==Plan.Observe,"D three ready and fourth pending");
            ok(Cycle.ReadyMask(new Counts[]{new(4,0),new(5,1),new(5,0),new(0,15)},15)==4,
                "do not restore for too few or split youth arrivals");
            ok(Cycle.Decide(date,false,false,true,false,observed,0,2027,15)==Plan.Observe &&
                Cycle.Decide(date,true,false,true,true,observed,0,2027,8)==Plan.Cancel &&
                Cycle.Decide(new(2028,1,1),true,false,true,false,observed,0,2027,8)==Plan.RestoreLate &&
                Cycle.Decide(Cycle.RestoreBy(2027),true,false,true,false,observed,0,2027,8)==Plan.RestoreLate,
                "busy, cancelled, year change and deadline respect partial order");
            for(int y=2027;y<=2127;y++) {
                var season=new Season{Mode=Mode.Annual};
                var target=new DateTime(y,9,10);
                var cursor=new DateTime(y,7,13);
                int prepare=0,reviewCount=0;
                while(HolidayLeg.Plan(cursor,target,20,1,null,1,season,true,_=>true,true) is {} leg) {
                    if(leg.Stop<=cursor || leg.Until!=target || reviewCount>55)throw new Exception("infinite routing");
                    cursor=leg.Stop;
                    if(leg.Task==HolidayTask.PrepareIntake) {
                        if(cursor!=new DateTime(y,7,16))throw new Exception("unexpected preparation");
                        prepare++;season.Started(y,0);
                    }
                    if(leg.Task==HolidayTask.ReviewIntake)reviewCount++;
                    if(leg.Task==HolidayTask.RestoreOrder)season.Restored();
                    if(leg.Task is HolidayTask.PrepareIntake or HolidayTask.ReviewIntake or HolidayTask.RestoreOrder)
                        if(!leg.IntakeReady(season,cursor,season.Active?0:null))throw new Exception("unverified split");
                }
                ok(prepare==1 && season.CompletedYear==y && reviewCount==(Cycle.RestoreBy(y)-Cycle.Review(y)).Days,
                    "daily review and bounded holiday "+y);
            }
        } finally {Cycle.Dynamic=Cycle.JulyTrial=false;}
    }
}
