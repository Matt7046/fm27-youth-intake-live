using ColorsDev.FM27.YouthIntakeLive;
using System.Text.Json;

internal static class KeeperChecks {
    internal static void LivePair(string first,string second) {
        string FileAt(string path)=>Path.Combine(path,"YIL - osservazione.fm");
        var save=SaveSummary.Load(FileAt(second),out var career);
        if(!save.Unemployed)throw new InvalidDataException("Test requires CPU clubs");
        IntakeObservation Read(string folder)=>IntakeObservation.FromReview(Path.Combine(folder,"review"),
            FileAt(folder),career,save.Club);
        var before=Read(first);
        var today=Read(second);
        var profile=IntakeRatings.Read(today,Path.Combine(second,"review"),ReviewRun.Digest(FileAt(second)));
        var candidates=0;
        foreach(var c in today.Snapshot.Families.Keys) {
            var members=today.Snapshot.Players.Where(p=>p.Parent==c)
                .Select(p=>new Registration(p.Id,p.Id,c,p.Current,p.Birth,p.Start,p.End,p.Owned)).ToArray();
            var group=IntakeDay.Compare(before,today,c,-1,members);
            if(group==null)continue;
            foreach(var pending in new[]{ExtraPlace.NotRequested,ExtraPlace.Unknown,ExtraPlace.Pending,ExtraPlace.Added})
                if(profile.Fallback(group,pending).Length!=0)throw new InvalidOperationException("Fallback denied");
            foreach(var product in profile.Fallback(group,ExtraPlace.Unavailable)) {
                candidates++;
                Console.WriteLine($"candidate {c} count={group.Arrivals.Length} id={product.Id} CA={product.CA} PA={product.PA} ratings={Convert.ToHexString(product.Result.Skills)}");
            }
        }
        Console.WriteLine($"clubs={today.Snapshot.Families.Count} proposed={candidates}");
    }
    internal static void Replay(string source) {
        // Historical replay deliberately assumes an open batch and evaluates both
        // branches. These observations cannot enable a change in a running FM.
        foreach(var line in File.ReadLines(source)) {
            var row=JsonSerializer.Deserialize<Scenario>(line)!;
            var b=new IntakeBatch(row.Parent,row.Day,row.Complete,true,true,row.Cover,false,
                row.Before.ToHashSet(),row.Intake);
            var first=IntakeKeeper.Choose(b,ExtraPlace.NotRequested);
            var second=IntakeKeeper.Choose(b,ExtraPlace.Unavailable);
            if(second.Slot!=0 && first.Choice!=KeeperChoice.Add)throw new Exception("Invalid second branch");
            Console.WriteLine($"{row.Day.Year}\t{row.Parent}\t{first.Choice}\t{second.Choice}\t{second.Slot}");
        }
    }
    sealed record Scenario(int Parent,DateTime Day,bool Complete,bool Cover,int[] Before,NewPlace[] Intake);
    internal static void Run(Action<bool,string> expect) {
        var day=new DateTime(2031,3,22);
        var weak=new NewPlace(1,100,new(2015,2,1),day,10,106,1,true,true);
        var strong=weak with{Id=2,Ability=20,Potential=125};
        var b=new IntakeBatch(100,day,true,true,true,false,false,new HashSet<int>{8,9},new[]{strong,weak});
        void Check(IntakeBatch item,ExtraPlace state,KeeperChoice choice,int id=0)=>
            expect(IntakeKeeper.Choose(item,state)==new KeeperPlan(choice,id),"Keeper "+state+" "+choice+" "+id);
        var smr=b with {Parent=YouthBalance.SanMarinoAcademy,
            Intake=b.Intake.Select(x=>x with{Owner=YouthBalance.SanMarinoAcademy}).ToArray()};
        Check(smr,ExtraPlace.NotRequested,KeeperChoice.Hold);
        Check(smr,ExtraPlace.Unavailable,KeeperChoice.Hold);
        Check(b,ExtraPlace.NotRequested,KeeperChoice.Add);
        Check(b,ExtraPlace.Pending,KeeperChoice.Hold);
        Check(b,ExtraPlace.Unknown,KeeperChoice.Hold);
        Check(b,ExtraPlace.Added,KeeperChoice.Hold);
        Check(b,ExtraPlace.RefusedNoChange,KeeperChoice.UseIntakeSlot,1);
        Check(b,ExtraPlace.Unavailable,KeeperChoice.UseIntakeSlot,1);
        var younger=weak with{Born=new(2015,10,1),Ability=10,Potential=130};
        var older=strong with{Born=new(2015,1,1),Ability=55,Potential=90};
        foreach(var pair in new[]{new[]{younger,older},new[]{older,younger}})
            Check(b with{Intake=pair},ExtraPlace.Unavailable,KeeperChoice.UseIntakeSlot,2);
        Check(b with{Intake=new[]{younger,older with{Potential=130}}},ExtraPlace.Unavailable,KeeperChoice.UseIntakeSlot,1);
        Check(b with{Intake=new[]{younger with{Potential=0},older}},ExtraPlace.Unavailable,KeeperChoice.Hold);
        Check(b with{Intake=new[]{weak with{Id=2},weak}},ExtraPlace.Unavailable,KeeperChoice.UseIntakeSlot,1);
        Check(b with{KeeperInAge=true},ExtraPlace.Unavailable,KeeperChoice.Covered);
        Check(b with{Intake=new[]{weak,strong with{Goalkeeping=20}}},ExtraPlace.Unavailable,KeeperChoice.Covered);
        foreach(var p in new[]{weak with{Id=8},weak with{Own=false},weak with{Owner=33},
                  weak with{Id=2},weak with{Id=0},weak with{NativeIntake=false},weak with{Ability=0},
                  weak with{Potential=9},weak with{FirstDay=day.AddDays(-1)},weak with{Goalkeeping=0},
                  weak with{Born=new(2013,12,31)}})
            Check(b with{Intake=new[]{p,strong}},ExtraPlace.Unavailable,KeeperChoice.Hold);
        foreach(var item in new[]{b with{Cpu=false},b with{Complete=false},b with{AlreadyHandled=true},
                b with{Open=false},b with{Before=new HashSet<int>()},b with{Intake=Array.Empty<NewPlace>()}})
            Check(item,ExtraPlace.RefusedNoChange,KeeperChoice.Hold);
        // Regression from the March trial. The better prospect has lower CA.
        var team=new Academy("Example",100,110,120,0);
        YouthPlayer P(NewPlace p)=>new(100,110,p.Id,p.Born,p.FirstDay,day.AddYears(2),1,true);
        var kid=P(younger);
        var teen=P(older);
        var incumbent=kid with{Id=8,Start=day.AddYears(-1),Birth=new(2014,5,1)};
        var map=new Dictionary<int,YouthFamily>{{100,new(team,true,new(){{100,1},{110,2},{120,3}})}};
        var prior=new IntakeObservation(day.AddDays(-8),new(map,new[]{incumbent}),new(){8,9},new(){{8,(3,6)}});
        var now=new IntakeObservation(day.AddDays(1),new(map,new[]{kid,teen,incumbent}),new(){1,2,8,9},
            new(){{1,(27,67)},{2,(30,49)},{8,(3,6)}});
        IntakeObservation With(params YouthPlayer[] members)=>now with{Snapshot=new(map,members)};
        void Skip(IntakeObservation next,string name)=>expect(next.Preview(prior,-1).Length==0,"Preview "+name);
        var yesterday=prior with {Day=day.AddDays(-1)};
        var morning=now with {Day=day};
        Registration R(YouthPlayer x)=>new(x.Id,x.Id,x.Parent,x.Current,x.Birth,x.Start,x.End,x.Owned);
        IntakeDay? Club(IntakeObservation a,IntakeObservation z,int protect=-1,Registration[]? people=null)=>
            IntakeDay.Compare(a,z,100,protect,people??z.Snapshot.Players.Select(R).ToArray());
        // Without consecutive observations no holiday replacement is authorized.
        var oldIds=Enumerable.Range(1,1000).ToHashSet();
        SpringDay Daily(IntakeObservation d) => new(new(d,new()),
            new(){{100,d.Snapshot.Players.Select(R).ToArray()}});
        var firstDay=Daily(yesterday with {Known=oldIds});
        var bornToday=Daily(morning with {
            Known=new(oldIds.Concat(new[]{1001,1002})),
            Snapshot=new(map,new[]{kid with{Id=1001},teen with{Id=1002},incumbent}),
            Levels=new(){{1001,(27,67)},{1002,(30,49)},{8,(3,6)}}});
        expect(firstDay.NeedsVisit(100) && !bornToday.NeedsVisit(100),"Spring stops at intake");
        // Interleaved identifiers and potential from Benevento on 22 March 2029.
        int[] offsets={0,1,2,8,10,11,12,18,20,21,24,27,28,29,34,36};
        int[] potentials={76,91,109,109,110,112,116,108,109,71,111,98,92,84,54,80};
        var benevento=offsets.Select(offset=>kid with {Id=2002095178+offset}).ToArray();
        SpringDay GroupTest(YouthPlayer[] fresh)=>Daily(morning with {
            Known=new(oldIds.Concat(fresh.Select(r=>r.Id))),
            Snapshot=new(map,fresh.Append(incumbent).ToArray()),
            Levels=fresh.Select((r,i)=>(r.Id,PA:potentials[i])).ToDictionary(q=>q.Id,q=>(27,q.PA))});
        var firstGroup=GroupTest(benevento).Fresh(firstDay,100,-1);
        expect(firstGroup?.Arrivals.Length==16 &&
            IntakeKeeper.LowestPotential(firstGroup.Arrivals.Select(v=>(v.Id,v.Ability,v.Potential)).ToArray())==2002095212,
            "Full dispersed intake, lowest PA only");
        var outlier=benevento.ToArray();outlier[^1]=outlier[^1] with {Id=2002095223};
        expect(GroupTest(outlier).Fresh(firstDay,100,-1)==null,"Separated late signing");
        expect(GroupTest(benevento[..4]).Fresh(firstDay,100,100)==null,"Exclude managed club");
        expect(GroupTest(benevento).Fresh(Daily(yesterday with {Known=new(oldIds.Append(2002095212))}),100,-1)==null,
            "Even an interleaved full intake cannot include a previously known player");
        expect(bornToday.Fresh(firstDay,100,-1)?.Arrivals.Length==2,"Spring adjacent days");
        expect(bornToday.Fresh(firstDay,100,100)==null && bornToday.Fresh(firstDay,100,110)==null,"Spring protected school");
        expect(bornToday.Fresh(Daily(prior with {Known=oldIds}),100,-1)==null,"Spring skipped date");
        expect(bornToday.Fresh(Daily(yesterday with {Known=new(oldIds.Append(1003))}),100,-1)==null,"Spring older global ID");
        expect(bornToday.Fresh(Daily(yesterday with {Known=new(oldIds.Append(1001))}),100,-1)==null,"Spring pre-existing person");
        expect(bornToday.Fresh(firstDay,YouthBalance.SanMarinoAcademy,-1)==null,"Spring no Academy");
        var borrowed=firstDay.Teams[100][0] with{Person=1001};
        var reuse=firstDay with{Teams=new(){{100,new[]{borrowed}}}};
        expect(bornToday.Fresh(reuse,100,-1)==null,"Spring reused person rejected");
        HolidayLeg? Auto(DateTime start,DateTime end,bool enabled)=>HolidayLeg.Plan(start,end,10,20,null,1,null,false,_=>enabled);
        expect(Auto(day.AddDays(-6),day,true)?.Stop==new DateTime(2031,3,18),"First spring checkpoint");
        expect(Auto(day,day.AddDays(3),true)?.Stop==day.AddDays(1),"Spring next day");
        expect(Auto(day,day.AddDays(1),true)==null && Auto(day,day.AddDays(6),false)==null,"No extra return on user date or without opt-in");
        expect(Auto(new(2031,5,31),new(2031,7,5),true)==null,"Spring window closes");
        var plain=new byte[828];
        plain[612]=32;plain[614]=34;
        expect(ClubLists.AbilityPair(plain)==(32,34),"Live CA / PA order");
        var group=Club(yesterday,morning);
        expect(group!=null && group.Arrivals.Length==2 && group.Arrivals.All(a=>!a.NativeIntake),
            "No fabricated game event from two snapshots");
        IntakeObservation Team(params YouthPlayer[] members)=>morning with {Snapshot=new(map,members)};
        expect(Club(yesterday,Team(incumbent,kid with{Current=100},teen with{Current=100}))!=null,
            "FM can put a whole intake at parent on day one");
        expect(Club(yesterday,Team(incumbent,kid,teen with{Current=100}))==null,"Mixed intake");
        expect(Club(yesterday,Team(incumbent,kid))==null,"Do not infer intake from signing");
        foreach(var job in new[]{-2,0,100,110,120})expect(Club(yesterday,morning,job)==null,"Unknown or coached");
        expect(Club(prior,morning)==null && Club(yesterday,now)==null,"Day gap");
        expect(Club(yesterday with{Known=new(){8,9,2}},morning)==null,"Existing id at other club");
        expect(group!.ConversionSlots().SequenceEqual(new[]{2,1}),"Empty U18 receives two different lowest-PA slots");
        expect(Club(yesterday,Team(incumbent with{Gk=20},kid,teen))?.ConversionSlots().SequenceEqual(new[]{2})==true,
            "One existing keeper in the U18 leaves one slot");
        expect(Club(yesterday,Team(incumbent with{Gk=20,Current=100},kid,teen))?.ConversionSlots().Length==2,
            "A first-team incumbent is not an assigned U18 keeper");
        expect(Club(yesterday,Team(incumbent,kid,teen with{Gk=20}))?.ConversionSlots().SequenceEqual(new[]{1})==true,
            "Natural intake goalkeeper is retained and leaves one slot");
        expect(Club(yesterday,Team(incumbent with{Gk=20},kid,teen with{Gk=20}))==null,
            "Existing keeper and natural arrival cover both slots");
        expect(Club(yesterday,Team(incumbent,kid,teen with{Owned=false}))==null,"Loan not a slot");
        expect(Club(yesterday,Team(incumbent,kid,teen with{Start=day.AddDays(-1)}))==null,"Backdated contract");
        expect(Club(yesterday,morning,-1,new[]{R(kid),R(incumbent)})==null,"Missing live arrival");
        expect(Club(yesterday,morning,-1,new[]{R(kid),R(incumbent),R(teen) with{Attached=false}})==null,
            "No live contract");
        expect(Club(yesterday,morning with{Levels=new(){{1,(27,67)}}})==null,"Incomplete PA");
        var raw=new RoleRatings(new byte[]{1,1,1,20,1,1,1,1,1,1,1,1,1,1,1},Enumerable.Repeat((byte)9,52).ToArray());
        var skills=new Dictionary<int,RoleRatings>{{2,raw}};
        var pool=new List<YouthPlayer>(morning.Snapshot.Players);
        var abilities=new Dictionary<int,(int CA,int PA)>(morning.Levels);
        for(int i=1;i<=11;i++){
            int id=20+i;
            pool.Add(kid with{Parent=101+i,Id=id,Gk=20});
            abilities[id]=(30+i,80);
            var positions=Enumerable.Repeat((byte)1,15).ToArray();
            positions[0]=20;
            skills.Add(id,new(positions,Enumerable.Repeat((byte)(30+i),52).ToArray()));
        }
        var observed=morning with{Snapshot=new(map,pool.ToArray()),Levels=abilities};
        var built=KeeperProfile.Generate(group!,observed,2,skills);
        expect(built!=null && built.Id==2 && built.CA==30 && built.PA==49 && built.Sample.Length==11,"PA and CA respected");
        expect(built!.Result.Positions[0]==20 && built.Result.Positions.Skip(1).All(v=>v==1),"Natural GK only");
        expect(Enumerable.Range(0,52).All(i=>built.Result.Skills[i]==(KeeperProfile.Specific.Contains(i)?36:9)) &&
            raw.Skills.All(v=>v==9) && raw.Positions[0]==1,"Only eight goalkeeper ratings from peer medians");
        skills[1]=raw;
        var single=group! with {CoveredKeepers=1};
        expect(KeeperProfile.Generate(single,observed,1,skills)==null,"Higher PA cannot replace lowest PA for a single place");
        var two=new IntakeRatings(observed,skills).Fallback(group!,ExtraPlace.Unavailable);
        expect(two.Select(p=>p.Id).SequenceEqual(new[]{2,1}),"Two verified profiles in one batch");
        expect(new IntakeRatings(observed,skills).Fallback(single,ExtraPlace.Unavailable).Single().Id==2,
            "One profile uses the lowest potential");
        expect(new IntakeRatings(observed,skills).Fallback(group!,ExtraPlace.Pending).Length==0,
            "A pending extra place never authorizes conversion");
        var early=observed with { Snapshot=new(map,pool.Select(x=>x.Gk==20 ?
            x with{Start=day.AddYears(-1), Birth=teen.Birth.AddYears(-1)} : x).ToArray()) };
        var firstWeek=KeeperProfile.Generate(group!,early,2,skills);
        expect(firstWeek is {Id:2} && firstWeek.Sample.Length==11 &&
            firstWeek.Sample.All(id=>id>=21),"Early intake references use comparable younger keepers for medians only");
        var tooOld=early with { Snapshot=new(map,early.Snapshot.Players.Select(x=>x.Gk==20 ?
            x with{Birth=teen.Birth.AddYears(-3)} : x).ToArray()) };
        expect(KeeperProfile.Generate(group!,tooOld,2,skills)==null,"No older keeper as a reference");
        skills.Remove(21);
        expect(KeeperProfile.Generate(group!,observed,2,skills)==null,"Do not invent missing references");
        expect(now.Preview(prior,-1).SequenceEqual(new[]{new IntakeHint(100,day,2,2,30,49),
            new IntakeHint(100,day,2,1,27,67)}),"PA ahead of CA for both slots, excludes incumbents");
        expect(With(teen,kid,incumbent).Preview(prior,-1).Select(h=>h.Id).SequenceEqual(new[]{2,1}),
            "Order invariant");
        expect(now.Preview(prior with{Known=new(){8,9,2}},-1).Length==0,"One fresh player cannot fill two places");
        expect(With(kid,teen,incumbent with{Gk=20}).Preview(prior,-1).Single().Id==2,
            "One eligible U18 keeper leaves one preview slot");
        expect(now.Preview(prior with{Known=new(){8,9,1,2}},-1).Length==0,"No repeat");
        foreach(int job in new[]{0,100,110,120,-2})
            expect(now.Preview(prior,job).Length==0,"Coach protected "+job);
        expect(With(kid,teen with{Gk=20}).Preview(prior,-1).Single().Id==1,"Keep the natural arrival");
        expect(With(kid,teen,incumbent with{Gk=20,Current=100}).Preview(prior,-1).Length==2,
            "First-team goalkeeper is outside the U18 roster");
        Skip(With(kid,teen with{Gk=20},incumbent with{Gk=20}),"Already two keepers");
        Skip(With(kid,teen with{Owned=false}),"Loan");
        Skip(With(kid,teen with{Start=day.AddDays(-1)}),"Multiple contract dates");
        Skip(With(kid,teen with{Birth=default}),"Unknown age");
        Skip(With(kid,teen with{Id=0}),"Unknown ID");
        Skip(With(kid,teen with{Gk=-1}),"Unknown position");
        Skip(With(kid,teen with{End=day.AddDays(3)}),"Expired before new season");
        Skip(now with{Levels=new(){{1,(27,67)},{2,(30,-8)}}},"Unresolved PA");
        Skip(now with{Levels=new(){{1,(27,67)}}},"Missing PA");
        Skip(now with{Day=prior.Day},"Same save");
        Skip(now with{Day=day.AddYears(1)},"Different season");
        Skip(now with{Day=day.AddMonths(3)},"Outside intake");
        expect(IntakeKeeper.LowestPotential(new[]{(1,7,100),(2,20,100)})==1,"CA only on equal PA");
        expect(IntakeKeeper.LowestPotential(new[]{(1,7,100),(1,20,100)})==0,"No duplicated ID");
        foreach(var state in new[]{ExtraPlace.Unavailable,ExtraPlace.RefusedNoChange})
            Check(b with{Intake=new[]{younger,older}},state,KeeperChoice.UseIntakeSlot,2);
    }
}
