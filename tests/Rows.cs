using System.Runtime.InteropServices;
using ColorsDev.FM27.YouthIntakeLive;

internal static class Rows
{
    internal static void VerifyCareer(Action<bool,string> expect) {
        const string name="YIL - Inter 2028.fm",root=@"C:\Users\Test\games";
        expect(CareerMap.ValidName(name) && CareerMap.ValidName("yil - Città.FM") &&
            !CareerMap.ValidName("Inter 2028.fm") && !CareerMap.ValidName("YIL - .fm") &&
            !CareerMap.ValidName(@"YIL - ..\Inter.fm"),"strict career filename");
        const string two="YIL - Inter 2028 (v02).fm", three="YIL - Inter 2028 (v03).fm";
        SaveRotation? Find(params string[] values)=>SaveRotation.Resolve(new[]{name},values,root);
        bool Refused(string[] registry,params string[] values) {
            try {SaveRotation.Resolve(registry,values,root);return false;}
            catch(InvalidDataException){return true;}
        }
        expect(Find(Path.Combine(root,name),"YIL - Inter 2028")==new SaveRotation(name,name,1),"registered slot one");
        var second=Find("metadata",Path.Combine(root,two).Replace('\\','/'),"yil - inter 2028 (V02)");
        expect(second==new SaveRotation(name,two,2) && Find(three)==new SaveRotation(name,three,3),
            "FM rotates the selected file but retains one registered career");
        foreach (var other in new[]{"Inter 2028.fm","YIL - Inter 2028 (v01).fm","YIL - Inter 2028 (v04).fm",
            "YIL - Inter 2028 (v2).fm","YIL - Inter 2028 (v02) (v03).fm",two+".bak","YIL - Inter 20280.fm"})
            expect(Find(other)==null,"unregistered file "+other);
        expect(Refused(new[]{name},two,@"D:\Other\"+two) && Refused(new[]{name},@"..\"+name) &&
            Refused(new[]{name},@"sub\"+three) && Refused(new[]{name},root+@"\..\"+three),"local games only");
        expect(Refused(new[]{name},two,three) && Refused(new[]{name,name},two) &&
            Refused(new[]{name,two},two),"ambiguous slots, duplicate or overlapping registrations");
        expect(SaveRotation.Resolve(new[]{two},new[]{two},root)==new SaveRotation(two,two,1) &&
            SaveRotation.Resolve(new[]{two},new[]{"YIL - Inter 2028 (v02) (v03).fm"},root)==null,
            "legacy registration is exact");
        const string branch="Inter Under 18.fm", branchSlot="Inter Under 18 (v02).fm";
        expect(SaveRotation.Resolve(new[]{branch},new[]{branch},root)==null &&
            SaveRotation.Resolve(new[]{branch},new[]{branchSlot},root,localAliases:true)==new SaveRotation(branch,branchSlot,2),
            "only a separate Save As registration accepts a normal filename and its rotation");
        var schools=new Dictionary<int,ClubLists.School>();
        int index=80001;
        foreach(var a in Academy.All) {
            var sides=new Dictionary<int,ClubLists.Side>();
            foreach(int id in new[]{a.Parent,a.U23,a.U20,a.U18}.Where(uid=>uid>0))
                sides.Add(id,new(index++,index*8L));
            schools.Add(a.Parent,new(a,index*100L,sides));
        }
        CareerMap Map()=>new(schools,x=>(int)(x/100));
        var map=Map();
        int next=5000;
        foreach(var s in schools.Values) foreach(int uid in s.Sides.Keys) s.ProfileRows.Add(uid,next++);
        var nav=new ProfileIndex(schools);
        expect(nav.Count==78 && !nav.TryParent(99,out _),"profile table independent of team indexes");
        foreach(var school in schools.Values) {
            int senior=school.ProfileRows[school.A.Parent];
            expect(!nav.TryParent(senior,out _),"keep parent "+school.A.Name);
            foreach(var pair in school.ProfileRows.Where(x=>x.Key!=school.A.Parent))
                expect(nav.TryParent(pair.Value,out var route) && route.ParentIndex==senior &&
                    route.ParentUid==school.A.Parent && route.ChildUid==pair.Key &&
                    !nav.TryParent(school.Sides[pair.Key].Id,out _),"direct profile "+pair.Key);
        }
        bool BadProfile() {try {new ProfileIndex(schools);return false;}catch(InvalidDataException){return true;}}
        var lazio=schools[1140];
        int young=lazio.ProfileRows[lazio.A.U20];
        lazio.ProfileRows[lazio.A.U20]=lazio.ProfileRows[1140];
        expect(BadProfile(),"duplicate profile rejected");
        lazio.ProfileRows.Remove(lazio.A.U20);
        expect(BadProfile(),"missing profile rejected");
        lazio.ProfileRows.Add(lazio.A.U20,94002);
        var fresh=new ProfileIndex(schools);
        expect(!fresh.TryParent(young,out _) && fresh.TryParent(94002,out var found) && found.ParentUid==1140,"new session direct Lazio");
        var season=new Season{Career=map,Mode=Mode.Annual};
        var day=new DateTime(2029,3,15);
        foreach(var a in Academy.All) {
            foreach(var pair in schools[a.Parent].Sides) {
                expect(map.Matches(new(day,pair.Key),pair.Value.Id) &&
                    season.Protection(pair.Value.Id)==(a.U23==0?0:a.Parent),"career index "+pair.Key);
            }
        }
        var inter=map.Families.Single(f=>f.Parent==1135);
        expect(season.Protection(907)==0 && !map.Matches(new(day,1135),907),"no stale Inter slot");
        var external=CareerMap.Outside(new(day,999999),907);
        var outside=new CareerMap(schools,x=>(int)(x/100),external);
        expect(external==(999999,907) && outside.Matches(new(day,999999),907) &&
            !outside.Matches(new(day,999999),inter.Senior),"confirmed outside club can be protected separately");
        expect(CareerMap.Outside(new(day,1135),907)==null && CareerMap.Outside(new(day,-1),null)==null,
            "outside lookup never overrides a project club or unemployment");
        expect(map.Matches(new(day,-1),null) && !map.Matches(new(day,-1),inter.Senior),"unemployed player verified");
        expect(season.PlanFor(day,true,false,1,true,inter.Primavera,new Counts[]{new(6,0),new(),new(),new()})==Plan.Prepare,
            "March excludes managed club using dynamic ID");
        season.Started(2029,1135);
        var leg=new HolidayLeg(day.AddDays(-20),day.AddMonths(5),25,17,inter.Allievi,day,HolidayTask.PrepareIntake);
        expect(leg.IntakeReady(season,day,1135) && !leg.IntakeReady(season,day,0),"dynamic protected club through holiday");
        var ticket=new Ticket(name,2029,1135,new[]{101,102});
        var original=Ticket.Decode(ticket.Encode(),name,2029,new[]{false,true,true,true});
        expect(Ticket.Decode(ticket.Encode(),second.Value.Registered,2029,new[]{false,true,true,true})?.Excluded==1135 &&
            Ticket.Decode(ticket.Encode(),second.Value.FileName,2029,new[]{false,true,true,true})==null &&
            Ticket.Decode(ticket.Encode(),second.Value.Registered,2028,new[]{false,true,true,true})==null,
            "March ticket follows the registered career and rejects a future season");
        expect(original?.Excluded==1135 && Ticket.Decode(ticket.Encode(),"YIL - Altro.fm",2029,
            new[]{false,true,true,true})==null,"recovery isolated by name and order");
        bool Fails() { try { Map();return false; } catch(InvalidDataException){return true;} }
        var keep=schools[1135];
        schools.Remove(1135);
        expect(Fails(),"missing academy refused");
        schools.Add(1135,keep);
        keep.Sides[inter.AllieviUid]=keep.Sides[inter.PrimaveraUid];
        expect(Fails(),"duplicate dynamic slots refused");
    }
    internal static void VerifyJuly(Action<bool,string> expect,bool withoutB=false,bool coldLoad=false) {
        const int size=64000;
        var arena=Marshal.AllocHGlobal(size);
        long cursor=(long)arena;
        long Alloc(int n) { long a=cursor;cursor+=n;if(cursor>(long)arena+size) throw new Exception();return a; }
        static void Set(long p,long value)=>Marshal.WriteInt64((IntPtr)p,value);
        static void Number(long p,int value)=>Marshal.WriteInt32((IntPtr)p,value);
        static long Get(long p)=>Marshal.ReadInt64((IntPtr)p);
        byte[] Bytes() { var b=new byte[size]; Marshal.Copy(arena,b,0,size);return b;}
        static bool Refused(Action run) {try { run();return false; } catch(InvalidOperationException) { return true; } }
        try {
            Marshal.Copy(new byte[size],0,arena,size);
            var reader=new ClubLists(1,2);
            var a=Academy.All.Single(x=>x.Parent==(withoutB?1100:1135));
            var date=new DateTime(2027,7,2);
            var clubs=new Dictionary<int,ClubLists.School>();
            var sides=new Dictionary<int,ClubLists.Side>();
            long parent=0;
            void Team(int uid,int id,int capacity) {
                long t=Alloc(96),club=Alloc(96),own=Alloc(8),list=Alloc(8*capacity);
                Set(t,2);Number(t+8,id);Number(t+12,uid);Set(t+48,club);
                Set(club,1);Number(club+12,uid);Set(club+24,own);Set(club+32,own+8);Set(own,t);
                Set(t+56,list);Set(t+64,list);Set(t+72,list+8L*capacity);
                if(uid==a.Parent)parent=club;
                sides[uid]=new(id,t);
            }
            Team(a.Parent,10,withoutB && !coldLoad?4:1);
            if (!withoutB) Team(a.U23,20,4);
            Team(a.U20,30,1);Team(a.U18,40,4);
            var youth=Alloc(24);
            Set(parent+48,youth);Set(parent+56,youth+(withoutB?16:24));
            if (!withoutB) {Set(youth,sides[a.U23].Address);youth+=8;}
            Set(youth,sides[a.U20].Address);Set(youth+8,sides[a.U18].Address);
            var school=new ClubLists.School(a,parent,sides);clubs.Add(a.Parent,school);
            long Add(int id,int uid,int year) {
                var team=sides[uid].Address;
                long p=Alloc(968),c=Alloc(200),node=Alloc(32),assignment=Alloc(104);
                Set(p,3);Set(p+304,team);Set(p+312,team);Set(p+648,3+0x530);
                Number(p+0x290,id);Number(p+0x294,10000+id);Number(p+0x310,(year<<16)+1);
                Set(p+816,c);Set(c,4);Set(c+8,p+648);Set(c+16,sides[a.Parent].Address);Set(c+24,sides[a.Parent].Address);
                Number(c+68,(2026<<16)+10);Number(c+72,(2029<<16)+10);
                Set(p+824,node); Set(node+8,assignment);Set(assignment,5);Set(assignment+8,p+648);
                Set(assignment+16,team);Set(assignment+24,team);
                var end=Get(team+64);Set(end,p);Set(team+64,end+8);
                return p;
            }
            var seniorPlayer=Add(1,a.Parent,1998);
            var firstMember=reader.Members(school).Single();
            var existingNode=Get(seniorPlayer+824);
            var existingLink=Get(existingNode+8);
            expect(reader.MissingYouthAssignment(school,firstMember)=="","existing secondary registration");
            Set(seniorPlayer+824,0);
            expect(reader.MissingYouthAssignment(school,firstMember)=="no-assignment-row","defer missing secondary row");
            Set(seniorPlayer+824,existingNode);
            Set(existingNode+8,0);
            expect(reader.MissingYouthAssignment(school,firstMember)=="no-assignment-link","defer missing secondary link");
            Set(existingNode+8,existingLink);
            if(coldLoad) {
                Add(2,a.U20,2007);
                Add(3,a.U18,2010);
                var pending=Graduation.Plan(date,reader.Members(school));
                expect(pending.Length==1 && pending[0].Destination==a.Parent,"cold reload sole graduation");
                long header=sides[a.U18].Address;
                long upper=Get(header+72);
                Set(header+72,Get(header+64));
                var unchanged=Bytes();
                expect(Refused(()=>reader.ApplyJuly(date,clubs,pending,()=>true,true)) &&
                    unchanged.SequenceEqual(Bytes()),"cold reload insufficient capacity no writes");
                Set(header+72,upper);
                var prior=Bytes();
                int step=0;
                expect(Refused(()=>reader.ApplyJuly(date,clubs,pending,()=>true)) &&
                    prior.SequenceEqual(Bytes()),"unchanged youth list requires pilot");
                expect(Refused(()=>reader.ApplyJuly(date,clubs,pending,()=>++step<3,true)) &&
                    prior.SequenceEqual(Bytes()),"cold reload rollback including unchanged youth list");
                expect(reader.ApplyJuly(date,clubs,pending,()=>true,true)==2 &&
                    reader.PersonList(sides[a.Parent]).SequenceEqual(new[]{1,2}) &&
                    !reader.PersonList(sides[a.U20]).Any() &&
                    reader.PersonList(sides[a.U18]).SequenceEqual(new[]{3}),"cold reload preserve unchanged U18");
                return;
            }
            if (withoutB) {
                var grad=Add(2,a.U20,2007);
                Add(3,a.U18,2009); Add(4,a.U18,2010);
                var moves=Graduation.Plan(date,reader.Members(school));
                expect(moves.Length==2 && moves[0].Destination==a.Parent && moves[1].Destination==a.U20,"Rome destinations");
                var image=Bytes();
                var denied=new[]{moves[0],moves[1] with {Destination=a.Parent}};
                expect(Refused(()=>reader.ApplyJuly(date,clubs,denied,()=>true)) && image.SequenceEqual(Bytes()),"no U18 straight to first team");
                int calls=0;
                expect(Refused(()=>reader.ApplyJuly(date,clubs,moves,()=>++calls<3)) && calls==3 && image.SequenceEqual(Bytes()),
                    "senior promotion rollback");
                reader.ApplyJuly(date,clubs,moves,()=>true);
                var head=sides[a.Parent].Address;
                var mirror=Get(Get(grad+824)+8);
                expect(Get(grad+304)==head && Get(mirror+16)==head && Get(mirror+24)==head &&
                    Get(Get(grad+816)+16)==head && Get(grad+312)==sides[a.U20].Address,"preserve parent contract and prior reference");
                expect(reader.PersonList(sides[a.Parent]).SequenceEqual(new[]{1,2}) &&
                    reader.PersonList(sides[a.U20]).SequenceEqual(new[]{3}) &&
                    reader.PersonList(sides[a.U18]).SequenceEqual(new[]{4}),"first team and youth lists");
                expect(JulyRun.Observe(moves,reader.Members(school))==(2,0) &&
                    Graduation.Plan(date,reader.Members(school)).Length==0,"no repeated promotion to seniors");
                return;
            }
            var retained=Add(2,a.U23,2005);
            var other=Add(7,a.U23,2006);
            Set(other+304,sides[a.Parent].Address);
            var guest=Add(8,a.U23,2006);
            Set(guest,9);Number(guest+0x290,4); // unrelated object, overlapping numeric field
            var up=Add(3,a.U20,2007); var first=Add(4,a.U18,2008);
            Add(5,a.U18,2009); Add(6,a.U18,2010);
            var plan=Graduation.Plan(date,reader.Members(school));
            expect(plan.Length==3,"July fixture covers both cohorts");
            expect(JulyRun.Observe(plan,reader.Members(school))==(0,3),"July report before promotions");
            var baseline=Bytes();
            var extra=Get(sides[a.U23].Address+56);
            Set(extra+16,first);
            var duplicate=Bytes();
            expect(Refused(()=>Run(()=>true)) && duplicate.SequenceEqual(Bytes()),"candidate also in another list rejected");
            Set(extra+16,guest);
            int Run(Func<bool> idle)=>reader.ApplyJuly(date,clubs,plan,idle);
            expect(Refused(()=>Run(()=>false)) && baseline.SequenceEqual(Bytes()),"never write during processing");
            expect(Refused(()=>reader.ApplyJuly(date,clubs,plan[..2],()=>true)) && baseline.SequenceEqual(Bytes()),"partial plan rejected");
            var entry=Get(Get(first+824)+8);
            Set(entry+24,sides[a.U20].Address);
            var linked=Bytes();
            expect(Refused(()=>Run(()=>true)) && linked.SequenceEqual(Bytes()),"incorrect youth assignment refused");
            Set(entry+24,sides[a.U18].Address);
            int steps=0;
            expect(Refused(()=>Run(()=>++steps<3)) && steps==3 && baseline.SequenceEqual(Bytes()),"July byte-for-byte rollback");
            expect(Run(()=>true)==2,"reuse two whole existing blocks");
            var arrivals=reader.Members(school);
            expect(JulyRun.Observe(plan,arrivals)==(3,0),"July all arrived");
            var later=arrivals.Where(x=>x.Person!=4).Select(x=>x.Person==3?x with{Current=a.U20}:x).ToArray();
            expect(JulyRun.Observe(plan,later)==(1,1),"July different, returned and missing");
            expect(JulyRun.Observe(plan,arrivals.Concat(arrivals).ToArray())==(0,0),"July ambiguous records excluded");
            expect(reader.PersonList(sides[a.U20]).SequenceEqual(new[]{4,5}) &&
                Enumerable.Range(0,4).Select(n=>Get(Get(sides[a.U23].Address+56)+n*8)).SequenceEqual(new[]{retained,other,guest,up}) &&
                reader.PersonList(sides[a.U18]).SequenceEqual(new[]{6}) &&
                reader.PersonList(sides[a.Parent]).SequenceEqual(new[]{1}),"expected rosters in stable order");
            expect(Get(guest)==9 && Get(other+304)==sides[a.Parent].Address,"guest and outside player untouched");
            expect(Get(first+304)==sides[a.U20].Address && Get(entry+16)==Get(first+304) &&
                Get(entry+24)==Get(first+304) && Get(first+312)==sides[a.U18].Address &&
                Get(up+304)==sides[a.U23].Address && Get(Get(up+816)+16)==sides[a.Parent].Address,"affiliation mirrors and main contract");
            var after=Bytes();
            expect(Graduation.Plan(date,reader.Members(school)).Length==0 && Refused(()=>Run(()=>true)) &&
                after.SequenceEqual(Bytes()),"duplicate July rejected");
            expect(Refused(()=>ClubLists.ChooseStorage(new[]{20,30},new[]{21,26})),"inadequate capacity refused");
            var random=new Random(27);
            for(int j=0;j<1000;j++) {
                int n=random.Next(2,79);
                var sizes=Enumerable.Range(0,n).Select(_=>random.Next(10,65)).ToArray();
                var need=sizes.OrderBy(_=>random.Next()).Select(x=>x-random.Next(0,8)).ToArray();
                if(j%2==0)need[0]=random.Next(12,75);
                bool feasible=sizes.OrderBy(x=>x).Zip(need.OrderBy(x=>x)).All(v=>v.First>=v.Second);
                bool valid=false;
                bool rejected=Refused(()=>{
                    var map=ClubLists.ChooseStorage(sizes,need);
                    valid=map.Distinct().Count()==n && map.Select((x,i)=>sizes[x]>=need[i]).All(x=>x);
                });
                if (rejected==feasible || feasible!=valid || (ClubLists.Shortfall(sizes,need)<0)!=feasible)
                    throw new Exception("July allocation "+j);
            }
            expect(true,"1000 youth roster capacity combinations");
        } finally { Marshal.FreeHGlobal(arena); }
    }
    internal static void Verify(int stride, Action<bool,string> expect) {
        const int size=64000;
        var arena=Marshal.AllocHGlobal(size);
        var inter=(long)arena+16000;
        long cursor=(long)arena+32000;
        long Allocate(int bytes) { long a=cursor; cursor+=bytes; return a; }
        static void Set(long p,long value)=>Marshal.WriteInt64((IntPtr)p,value);
        static void Number(long p,int value)=>Marshal.WriteInt32((IntPtr)p,value);
        byte[] Bytes() { var b=new byte[size]; Marshal.Copy(arena,b,0,size);return b;}
        try {
            Marshal.Copy(new byte[size],0,arena,size);
            foreach (var f in Family.All) {
                var club=inter+(f.Row-724)*stride;
                Set(club,1); Number(club+8,f.Row); Number(club+12,f.Parent);
                long Team(int id,int uid,int age) {
                    var p=Allocate(96); var owner=id==f.Senior?club:Allocate(96);
                    Set(owner,1); Number(owner+12,uid);
                    Set(p,2); Number(p+8,id); Number(p+12,uid); Number(p+44,age); Set(p+48,owner);
                    return p;
                }
                var own=Allocate(8);var list=Allocate(24);
                Set(club+24,own); Set(club+32,own+8); Set(club+40,own+8);
                Set(club+48,list); Set(club+56,list+24); Set(club+64,list+24);
                Set(own,Team(f.Senior,f.Parent,100));
                Set(list,Team(f.B,f.BUid,100)); Set(list+8,Team(f.Primavera,f.PrimaveraUid,f.Parent==1135?100:20));
                Set(list+16,Team(f.Allievi,f.AllieviUid,18));
            }
            var reader=new ClubLists(1,2);
            var original=Bytes();
            var rows=reader.Snapshot(inter);
            expect(rows.All(r=>!r.Temporary),"normal order "+stride);
            reader.Exchange(rows);
            var temp=reader.Snapshot(inter);
            expect(temp.All(r=>r.Temporary),"temporary order "+stride);
            reader.Exchange(temp);
            Cycle.JulyTrial=Cycle.Dynamic=true;
            try {
                for(int protectedIndex=-1;protectedIndex<4;protectedIndex++) {
                    int excluded=protectedIndex<0?0:Family.All[protectedIndex].Parent;
                    int first=Cycle.Mask(rows.Select(r=>r.F.Parent!=excluded));
                    for(int subset=1;subset<=15;subset++) {
                        if((subset&~first)!=0)continue;
                        var before=reader.Exchange(rows,excluded);
                        var after=reader.Exchange(before,excluded,subset);
                        int rest=first & ~subset;
                        expect(Cycle.Mask(after.Select(r=>r.Temporary))==rest && reader.Snapshot(inter).SequenceEqual(after),"independent order "+stride+"/"+excluded+"/"+subset);
                        if(rest!=0) {
                            bool rejected=false;
                            try{reader.Exchange(after,excluded,subset);}catch(InvalidOperationException){rejected=true;}
                            expect(rejected && after.SequenceEqual(reader.Snapshot(inter)),"cannot re-invert restored families");
                            reader.Exchange(after,excluded,rest);
                        }
                        expect(Bytes().SequenceEqual(original),"all restored byte for byte including protected club");
                    }
                }
            } finally {Cycle.JulyTrial=Cycle.Dynamic=false;}
            expect(Bytes().SequenceEqual(original),"all bytes restored "+stride);
            foreach(var family in Family.All) {
                var partial=reader.Exchange(rows,family.Parent);
                expect(reader.Snapshot(inter).All(r=>r.Temporary==(r.F.Parent!=family.Parent)),"excluded "+family.Name);
                reader.Exchange(partial,family.Parent);
                expect(Bytes().SequenceEqual(original),"restore excluding "+family.Name);
            }
            // Recreate one U18 roster with a renewal, a duplicate, a loanee, a
            // different year and a day other than March 20 of a leap year.
            var sample=rows[1];
            var players=Allocate(6*8);
            Set(sample.U18+56,players);
            void Add(int slot,int id,DateTime date,long parent,int birth=2012) {
                var p=Allocate(0x338);
                var contract=Allocate(72);
                Set(players+8*slot,p);
                Set(p,3); Set(p+304,sample.U18); Number(p+0x294,id);
                Number(p+0x310,birth<<16); Set(p+0x330,contract);
                Set(contract,4); Set(contract+16,parent); Number(contract+68,(date.Year<<16)+date.DayOfYear);
                Set(sample.U18+64,players+8*(slot+1));
            }
            Add(0,777,new(2027,7,1),sample.First);
            var initial=reader.RosterIds(rows);
            expect(reader.Count(sample,2028)==new Counts(0,0) && initial.SetEquals(new[]{777}),"prior contract in baseline");
            Add(0,777,new(2028,3,25),sample.First);
            expect(reader.Count(sample,2028)==new Counts(1,0) && reader.Count(sample,2028,initial)==new Counts(0,0),"renewal excluded");
            Add(1,778,new(2028,3,23),sample.First);
            Add(2,778,new(2028,3,23),sample.First);
            Add(3,779,new(2028,3,23),rows[2].First);
            Add(4,780,new(2027,3,20),sample.First);
            Add(5,781,new(2028,3,23),sample.First,1997);
            expect(reader.Count(sample,2028,initial)==new Counts(1,0),"new U18 IDs only "+stride);
            expect(reader.RosterIds(rows).SetEquals(new[]{777,778,779,780,781}),"all players including loans, unique IDs");
            Number(rows[3].U20+12,100);
            var corrupted=Bytes();
            bool failed=false;
            try { reader.Exchange(rows); } catch(InvalidOperationException) { failed=true; }
            expect(failed && Bytes().SequenceEqual(corrupted),"stale child rejected "+stride);
            // Reuse the synthetic club records with completely different indices,
            // an ordinary Inter U20 and a fresh reader after the March swap.
            Number(rows[3].U20+12,rows[3].F.PrimaveraUid);
            var maps=new Dictionary<int,ClubLists.School>();
            int seq=90000;
            foreach(var a in Academy.All) {
                var sides=new Dictionary<int,ClubLists.Side>();
                var record=rows.SingleOrDefault(r=>r.F.Parent==a.Parent);
                var pointers=record!=null?new[]{record.First,record.B,record.U20,record.U18}:new long[4];
                int idx=0;
                foreach(int uid in new[]{a.Parent,a.U23,a.U20,a.U18}) {
                    var ptr=pointers[idx++];
                    if(uid==0)continue;
                    sides.Add(uid,new(++seq,ptr));
                    if(ptr!=0)Number(ptr+8,seq);
                }
                if(record!=null){
                    Number(record.Club+8,record.F.Row+2300);
                    Number(record.U20+44,20);
                }
                maps[a.Parent]=new(a,record?.Club??0,sides);
            }
            var normal=Bytes();
            var live=new ClubLists(1,2);
            var map=live.BindCareer(maps);
            var loaded=live.Snapshot(inter);
            expect(loaded.All(r=>r.F.Row>2300 && r.F.Allievi>90000 && !r.Temporary),
                "read live dynamic career "+stride);
            var protectedClub=Cycle.ProtectedClub(maps[1135].Sides[2000778270].Id,map.Families);
            live.Exchange(loaded,protectedClub);
            var resumed=new ClubLists(1,2);
            resumed.BindCareer(maps);
            var replay=resumed.Snapshot(inter);
            expect(protectedClub==1135 && replay.All(r=>r.Temporary==(r.F.Parent!=1135)),
                "fresh career reader preserves protected club "+stride);
            resumed.Exchange(replay,protectedClub);
            expect(normal.SequenceEqual(Bytes()),"dynamic career restored with new session "+stride);
        } finally { Marshal.FreeHGlobal(arena); }
    }
}
