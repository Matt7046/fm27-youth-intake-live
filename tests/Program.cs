using ColorsDev.FM27.YouthIntakeLive;
if(args.Length==4 && args[0] is "--spring-reader" or "--summer-reader") {
    var save=SaveSummary.Load(args[1],out var identity);
    using var check=new ReviewRun(args[2],ReviewRun.Digest(args[2]),args[3],args[1],save.Date,identity,save.Club,true,true,summer:args[0]=="--summer-reader");
    if(!check.WaitForResult(90000))throw new Exception("Reader timeout");
    var snapshot=check.Spring();
    bool blocked=false;
    try{check.Result();}catch(InvalidDataException){blocked=true;}
    if(!blocked)throw new Exception("Spring authorized contract table");
    Console.WriteLine($"Spring {snapshot.Day:yyyy-MM-dd} teams={snapshot.Snapshot.Families.Count} known={snapshot.Known.Count} no-contracts={blocked}");
    return;
}
if(args.Length==2 && args[0]=="--trial-family") {
    var save=SaveSummary.Load(args[1],out var identity);
    if(!save.Unemployed)throw new InvalidDataException("This trial requires an unemployed manager");
    Console.WriteLine($"{save.Date:yyyyMMdd} {ReviewRun.Family(Path.GetFileName(args[1]),identity)}");
    return;
}
if(args.Length==6 && args[0]=="--keeper-reader") {
    var summary=SaveSummary.Load(args[1],out var career);
    if(!summary.Unemployed)throw new InvalidDataException("This replay requires an unemployed manager");
    var root=Path.Combine(args[5],ReviewRun.Family(Path.GetFileName(args[1]),career));
    foreach(var file in new[]{args[1],args[2]}) {
        var stamp=SaveSummary.Load(file,out var id);
        if(id!=career || !stamp.Unemployed || Path.GetFileName(file)!=Path.GetFileName(args[1]))
            throw new InvalidDataException("Different save family");
        using var run=new ReviewRun(args[3],args[4],root,file,stamp.Date,id,stamp.Club,true);
        if(!run.WaitForResult(90000))throw new Exception("Reader timeout");
        run.Result();
        var snap=run.Youth();
        snap.CheckCalendar(run.Scope);
        Console.WriteLine($"{stamp.Date:yyyy-MM-dd} teams={snap.Families.Count}");
        foreach(var hint in run.PreviewIntake(snap,-1))Console.WriteLine(hint.Line);
    }
    return;
}
if(args.Length==3 && args[0]=="--keeper-day") {
    KeeperChecks.LivePair(args[1],args[2]);
    return;
}
if(args.Length==3 && args[0]=="--keeper-preview") {
    var path=Path.Combine(args[1],"YIL - osservazione.fm");
    var job=SaveSummary.Load(path,out var career);
    if(!job.Unemployed)throw new InvalidDataException("This replay requires an unemployed manager");
    IntakeObservation Load(string dir)=>IntakeObservation.FromReview(Path.Combine(dir,"review"),
        Path.Combine(dir,"YIL - osservazione.fm"),career,job.Club);
    var earlier=Load(args[1]);
    var later=Load(args[2]);
    foreach(var hint in later.Preview(earlier,-1))Console.WriteLine(hint.Line);
    return;
}
if(args.Length==2 && args[0]=="--keeper-replay") {
    KeeperChecks.Replay(args[1]);
    return;
}
if(args.Length==4 && args[0]=="--youth") {
    YouthChecks.Replay(args[1],args[2],args[3]);
    return;
}
if (args.Length==7 && args[0]=="--reader") {
    var file=new FileInfo(args[1]);
    var summary=SaveSummary.Load(file.FullName,out var identity);
    SaveSummary.Load(args[6],out var baseline);
    if(identity!=baseline)throw new Exception("Different careers");
    string family=ReviewRun.Family(file.Name,identity);
    using var run=new ReviewRun(args[2],args[3],Path.Combine(args[4],family),file.FullName,
        summary.Date,identity,summary.Club);
    long started=Environment.TickCount64;
    while(run.Pending && Environment.TickCount64-started<165000)Thread.Sleep(250);
    var rows=run.Result();
    var reference=JuneReview.Read(args[5],summary.Date,run.Hash);
    var expected=reference.ToHashSet();
    var extra=rows.Count(x=>!expected.Contains(x));
    var skipped=expected.Except(rows).Count();
    Console.WriteLine($"{summary.Date:yyyy-MM-dd} qualified={rows.Length} extra={extra} skipped={skipped}");
    if(extra+skipped!=0)throw new Exception("Differences from audited log");
    return;
}
if (args.Length==3 && args[0]=="--june") {
    var file=new FileInfo(args[1]);
    var date=DateTime.ParseExact(Path.GetFileNameWithoutExtension(file.Name),"yyyyMMdd",null);
    var reviewBatch=JuneReview.Read(file.FullName,date,args[2].ToUpperInvariant());
    var pool=reviewBatch.Where(p=>Academy.All.Any(a=>JuneReview.Eligible(date,p,a,-1))).ToArray();
    if(pool.GroupBy(x=>x.Id).Any(x=>x.Count()!=1))throw new Exception("Duplicate player");
    foreach(var a in Academy.All)
        if(pool.Any(p=>p.Parent==a.Parent && JuneReview.Eligible(date,p,a,a.Parent)))throw new Exception("Human club");
    var summary=pool.GroupBy(x=>x.Current==x.Parent?"A":Academy.All.Any(a=>a.U20==x.Current)?"U20":Academy.All.Any(a=>a.U18==x.Current)?"U18":"U23");
    File.WriteAllLines(file.FullName+".ids",pool.Select(x=>x.Id.ToString()));
    Console.WriteLine($"{date:yyyy-MM-dd} reviewed={reviewBatch.Length} candidates={pool.Length} "+string.Join(" ",summary.Select(x=>x.Key+"="+x.Count())));
    return;
}
if (args.Length==3 && args[0]=="--rotation") {
    var file=new FileInfo(args[1]);
    var registry=File.ReadAllLines(args[2]);
    string root=file.DirectoryName!;
    string stem=Path.GetFileNameWithoutExtension(file.Name);
    for(int i=1;i<=3;i++) {
        string path=Path.Combine(root,i==1?file.Name:$"{stem} (v0{i}).fm");
        var slot=SaveRotation.Resolve(registry,new[]{path,Path.GetFileNameWithoutExtension(path)},root)
            ?? throw new Exception("Unregistered slot "+i);
        var summary=slot.ReadSummary(root);
        if (slot.Registered!=file.Name || slot.FileName!=Path.GetFileName(path) || slot.Slot!=i ||
            summary!=SaveSummary.Load(path)) throw new Exception("Wrong summary for slot "+i);
        Console.WriteLine($"Verified slot={i} date={summary.Date:yyyy-MM-dd} club={summary.Club}");
    }
    // Work on small local copies of the headers only. Never write into games.
    string scratch=Path.Combine(Path.GetTempPath(),"yil-slot-"+Guid.NewGuid().ToString("N"));
    string slotFile=Path.Combine(scratch,stem+" (v03).fm");
    string mainFile=Path.Combine(scratch,file.Name);
    Directory.CreateDirectory(scratch);
    try {
        void CopyHeader(string output) {
            using var input=File.OpenRead(Path.Combine(root,Path.GetFileName(output)));
            using var copy=new FileStream(output,FileMode.CreateNew);
            byte[] data=new byte[512*1024];
            input.ReadExactly(data);
            copy.Write(data);
        }
        CopyHeader(slotFile);
        var third=SaveRotation.Resolve(registry,new[]{slotFile},scratch) ?? throw new Exception("Slot not found");
        if (third.ReadSummary(scratch)!=SaveSummary.Load(Path.Combine(root,third.FileName)))
            throw new Exception("Slot requires the main save");
        CopyHeader(mainFile);
        File.WriteAllBytes(slotFile,new byte[]{0,1,2});
        try {third.ReadSummary(scratch);throw new Exception("Corrupt slot accepted");}
        catch(InvalidDataException){}
        File.Delete(slotFile);
        try {third.ReadSummary(scratch);throw new Exception("Missing slot accepted");}
        catch(FileNotFoundException){}
        Console.WriteLine("Verified independent slot and no fallback for missing/corrupt save.");
    } finally {
        File.Delete(slotFile);
        File.Delete(mainFile);
        Directory.Delete(scratch);
    }
    return;
}
if (args.Length==2 && args[0]=="--july") {
    var lines=File.ReadLines(args[1]).Select(s=>s.Split('\t')).ToArray();
    DateTime Parse(string v)=>v==""?default:DateTime.ParseExact(v,"yyyy-MM-dd",null);
    var regs=lines.Select(r=>new Registration(int.Parse(r[0]),int.Parse(r[1]),int.Parse(r[2]),int.Parse(r[3]),
        Parse(r[4]),Parse(r[5]),Parse(r[6]),r[7]=="1")).ToArray();
    var planned=Graduation.Plan(new(2027,7,2),regs);
    var wanted=lines.Where(r=>r[8]!="0").Select(r=>(int.Parse(r[0]),int.Parse(r[8]))).ToHashSet();
    if (planned.Length==0 || planned.Length!=wanted.Count || !wanted.SetEquals(planned.Select(p=>(p.Player.Person,p.Destination))))
        throw new Exception("July assignment differs from save");
    Console.WriteLine($"July 2 verified {planned.Length} players and destinations in {regs.Length} registrations.");
    return;
}
if (args.Length==2 && args[0]=="--compare") {
    int files=0;
    foreach(var line in File.ReadLines(args[1])) {
        var fields=line.Split('\t');
        var read=SaveSummary.Load(fields[0]);
        if (read.Date.ToString("yyyy-MM-dd")!=fields[1] || read.Club.ToString()!=fields[2])
            throw new Exception($"Summary {files} disagrees with reference");
        Console.WriteLine($"Verified {++files} {read.Date:yyyy-MM-dd} club={read.Club}");
    }
    if (files==0) throw new Exception("No reference saves");
    return;
}
var empty=Enumerable.Repeat(new Counts(0,0),4).ToArray();
var complete=new Counts[]{new(16,0),new(16,0),new(16,0),new(14,0)};
var missing=new Counts[]{new(0,0),new(16,0),new(16,0),new(14,0)};
int n=0;
void Confirm(bool pass,string name) {
    if (!pass) throw new Exception(name);
    Console.WriteLine("OK "+name); n++;
}
var march=new DateTime(2027,3,3);
var startMarch=new DateTime(2027,3,15);
Confirm(Cycle.Decide(startMarch,true,false,false,false,empty)==Plan.Observe,"unarmed");
Confirm(Cycle.Decide(startMarch,false,true,false,false,empty)==Plan.Observe,"busy");
Confirm(Cycle.Decide(startMarch,true,true,false,false,empty)==Plan.Prepare,"prepare once");
Confirm(Cycle.Decide(startMarch,true,true,false,false,complete)==Plan.Observe,"already signed");
Confirm(Cycle.Decide(startMarch,true,true,false,false,empty[..3])==Plan.Observe,"one club missing");
Confirm(Cycle.Decide(startMarch.AddYears(1),true,true,false,false,empty)==Plan.Prepare,"next year");
Confirm(Cycle.Decide(startMarch.AddYears(-1),true,true,false,false,empty)==Plan.Observe,"before supported season");
Confirm(Cycle.Decide(march.AddDays(19),true,true,false,false,empty)==Plan.Observe,"too late");
Confirm(Cycle.Decide(march.AddDays(19),true,false,true,false,complete)==Plan.Observe,"wait after Inter intake");
Confirm(Cycle.Decide(march.AddDays(25),true,false,true,false,missing)==Plan.Observe,"partial cohort");
Confirm(Cycle.Decide(march.AddDays(25),false,false,true,false,complete)==Plan.Observe,"holiday");
Confirm(Cycle.Decide(march.AddDays(25),true,false,true,false,complete)==Plan.Restore,"complete in March");
Confirm(Cycle.Decide(march.AddMonths(1),true,false,true,false,complete)==Plan.Restore,"complete in April");
Confirm(Cycle.Decide(march.AddMonths(1),true,false,true,false,empty)==Plan.RestoreLate,"safety restore");
Confirm(Cycle.ProtectedClub(907)==1135,"Inter manager");
Confirm(Cycle.ProtectedClub(28903)==1099,"Milan U18 manager");
Confirm(Cycle.ProtectedClub(-1)==0,"unemployed");
Confirm(Cycle.ProtectedClub(12345)==0,"another club");
Confirm(Cycle.Decide(new(2027,4,3),true,false,true,false,missing,1135)==Plan.Restore,"ignore Inter user contracts");
Confirm(Cycle.Decide(startMarch,true,false,true,true,empty)==Plan.Cancel,"manual stop");
var annual=new Season{Mode=Mode.Annual};
Confirm(!ManagerCheck.Ready(Job.Unknown,true,null,false),"no team without job signal");
Confirm(!ManagerCheck.Ready(Job.Unemployed,false,null,false),"job alone insufficient");
Confirm(ManagerCheck.Ready(Job.Unemployed,true,null,false),"unemployed without a command");
Confirm(ManagerCheck.Ready(Job.Unemployed,true,-1,false),"explicit negative team");
Confirm(!ManagerCheck.Ready(Job.Club,true,null,true),"missing club, even with manual command");
Confirm(!ManagerCheck.Ready(Job.Unemployed,true,907,true),"stale unemployed signal");
Confirm(ManagerCheck.Ready(Job.Club,true,907,false),"human club preserved");
Confirm(!ManagerCheck.Ready(Job.Country,true,null,false),"international manager not unemployed");
Confirm(!annual.Due(new(2028,2,29)) && annual.Due(startMarch),"season start boundary");
var route=new Season{Mode=Mode.Annual};
route.Started(2027,0);
Confirm(!route.Due(new(2027,3,25)) && route.Due(new(2027,3,26)) && route.Due(new(2027,4,3)),"restore boundary");
route.Restored();
Confirm(!route.Due(startMarch) && route.Due(startMarch.AddYears(1)),"no duplicate boundary");
Plan Run(DateTime date, Counts[] stats, int? actor=907,bool known=true,int managers=1,bool idle=true)
    =>annual.PlanFor(date,idle,false,managers,known,actor,stats);
Confirm(Run(startMarch,empty,known:false)==Plan.Observe,"no human-team signal");
Confirm(Run(startMarch,empty,managers:2)==Plan.Observe,"multiple managers");
Confirm(Run(startMarch,empty,idle:false)==Plan.Observe,"processing");
Confirm(Run(startMarch,empty)==Plan.Prepare,"Inter annual");
annual.Started(2027,1135);
Confirm(Run(startMarch,empty,actor:881)==Plan.Cancel,"changes club");
Confirm(Run(startMarch,empty,managers:2)==Plan.Cancel,"manager joins");
Confirm(Run(startMarch,empty,known:false)==Plan.Cancel,"binding lost");
Confirm(Run(startMarch,empty)==Plan.Observe,"no second flip");
Confirm(Run(new(2027,3,26),missing)==Plan.Restore,"three CPU intakes enough");
annual.Restored();
Confirm(Run(startMarch,empty)==Plan.Observe,"no reactivation same season");
Confirm(Run(new(2028,2,29),empty)==Plan.Observe,"February 29");
Confirm(Run(new(2028,3,15),empty,actor:881)==Plan.Prepare,"second season new manager");
annual.Started(2028,1106);
Confirm(Run(new(2028,3,26),missing,actor:881)==Plan.Observe,"Inter now counted");
Confirm(Run(new(2028,4,1),missing,actor:881)==Plan.RestoreLate,"incomplete season");
Confirm(Run(new(2029,3,1),complete,actor:881)==Plan.RestoreLate,"holiday into next year");
annual.Restored();
Confirm(Run(new(2029,3,15),empty,actor:null)==Plan.Prepare,"confirmed unemployed");
Confirm(Run(new(2029,3,17),empty)==Plan.Observe,"late March lockout");
annual.Mode=Mode.Once;
annual.Started(2029,0);
annual.Restored();
Confirm(Run(new(2030,3,15),empty)==Plan.Observe,"once remains once");
annual.Mode=Mode.Annual;
for (int y=2030;y<=2104;y++) {
    if(Run(new(y,3,15),empty)!=Plan.Prepare) throw new Exception($"prepare {y}");
    annual.Started(y,1135);
    if(Run(new(y,4,3),missing)!=Plan.Restore) throw new Exception($"restore {y}");
    annual.Restored();
}
Confirm(annual.CompletedYear==2104 && !annual.Active,"75 annual cycles");
int Enc(int y,int m,int d)=>(y<<16)+new DateTime(y,m,d).DayOfYear;
foreach(int y in new[]{2027,2028,2100}) {
    Confirm(!Cycle.IsMarchContract(Enc(y,2,DateTime.DaysInMonth(y,2)),y),"February excluded "+y);
    Confirm(Cycle.IsMarchContract(Enc(y,3,1),y) && Cycle.IsMarchContract(Enc(y,3,31),y),"March included "+y);
    Confirm(!Cycle.IsMarchContract(Enc(y,4,1),y) && !Cycle.IsMarchContract(Enc(y-1,3,20),y),"April and old cohorts excluded "+y);
}
const string filename="Test.fm";
byte[] Summary(int club=-1,string clubName="",int managers=1,int year=2027,int day=63,string build=SaveSummary.Build) {
    using var stream=new MemoryStream();
    using var w=new BinaryWriter(stream);
    void Field(string text) { var b=System.Text.Encoding.UTF8.GetBytes(text); w.Write(b.Length); w.Write(b); }
    w.Write(new byte[]{3,1,116,97,100,46,31,0}); Field("settings"); Field(build);
    w.Write(1); Field("division"); w.Write(new byte[7]); w.Write((byte)managers);
    Field("coach"); Field(clubName); w.Write(club); w.Write(year<<16 | day | 9<<9);
    return stream.ToArray();
}
bool Reject(byte[] b) {
    try { SaveSummary.Decode(b); return false; } catch(InvalidDataException) { return true; }
}
var unemployed=SaveSummary.Decode(Summary());
var inter=SaveSummary.Decode(Summary(1135,"Inter",day:62));
Confirm(unemployed.Date==new DateTime(2027,3,4) && unemployed.Unemployed,"clock and unemployed marker");
Confirm(inter.Date==march && inter.Club==1135 && !inter.Unemployed,"actual club");
Confirm(SaveSummary.Decode(Summary(day:366,year:2028)).Date==new DateTime(2028,12,31),"leap day count");
Confirm(Reject(Summary(day:366)) && Reject(Summary(day:0)),"invalid day");
Confirm(Reject(Summary(build:"wrong")),"other build");
Confirm(Reject(Summary(managers:0)) && Reject(Summary(managers:2)),"one manager only");
Confirm(Reject(Summary(1135)) && Reject(Summary(-1,"Inter")) && Reject(Summary(0)),"ambiguous club");
Confirm(Enumerable.Range(0,Summary().Length).All(i=>Reject(Summary()[..i])),"all truncations rejected");
static byte[] Pack(byte[] summary) {
    using var c=new ZstdSharp.Compressor();
    c.SetParameter(ZstdSharp.Unsafe.ZSTD_cParameter.ZSTD_c_checksumFlag,1);
    byte[] header=new byte[26];
    new byte[]{2,1,102,109,102,46,8}.CopyTo(header,0);
    return header.Concat(c.Wrap(new byte[15]).ToArray()).Concat(c.Wrap(new byte[16]).ToArray())
        .Concat(c.Wrap(summary).ToArray()).ToArray();
}
bool RefuseFrame(byte[] bytes) {
    try { SaveSummary.FromFrames(bytes); return false; }
    catch(InvalidDataException) { return true; }
    catch(ZstdSharp.ZstdException) { return true; }
}
var packed=Pack(Summary());
Confirm(SaveSummary.FromFrames(packed)==unemployed,"three compressed frames");
Confirm(RefuseFrame(packed[..^3]),"truncated compressed summary");
Confirm(RefuseFrame(packed[1..]),"wrong container");
packed[^1]^=1;
Confirm(RefuseFrame(packed),"checksum mismatch");
Confirm(RefuseFrame(Pack(Summary(build:"old"))),"compressed previous build");
Confirm(ManagerCheck.Matches(unemployed,Job.Unknown,true,null),"file confirms unemployment");
Confirm(!ManagerCheck.Matches(unemployed,Job.Unknown,false,null),"empty team event required");
Confirm(!ManagerCheck.Matches(unemployed,Job.Country,true,null),"international job excluded");
Confirm(!ManagerCheck.Matches(unemployed,Job.Club,true,null),"missing team in club job");
Confirm(!ManagerCheck.Matches(unemployed,Job.Unknown,true,907),"new appointment");
Confirm(ManagerCheck.Matches(inter,Job.Club,true,907),"Inter matched");
Confirm(!ManagerCheck.Matches(inter,Job.Unknown,true,null),"missing team for Inter");
Confirm(!ManagerCheck.Matches(inter,Job.Unemployed,true,907),"live job changed");
Confirm(!ManagerCheck.Matches(inter,Job.Club,true,874),"another club active");
Confirm(!ManagerCheck.Matches(new(march,234567),Job.Club,true,907),"unrecognised club");
foreach(var f in Family.All) {
    Confirm(ManagerCheck.Matches(new(march,f.Parent),Job.Unknown,true,f.Senior) &&
        ManagerCheck.Matches(new(march,f.BUid),Job.Unknown,true,f.B) &&
        ManagerCheck.Matches(new(march,f.PrimaveraUid),Job.Unknown,true,f.Primavera) &&
        ManagerCheck.Matches(new(march,f.AllieviUid),Job.Unknown,true,f.Allievi),"family "+f.Name);
}
Confirm(Cycle.MatchesFile(filename,@"D:\games\test.FM") && Cycle.MatchesFile(filename,"Test"),"exact stem");
Confirm(!Cycle.MatchesFile(filename,"Test (2).fm") && !Cycle.MatchesFile("*.fm","Test.fm"),"no other saves or wildcard");
var ticket=new Ticket(filename,2028,1135,new[]{12,98});
var mask=new[]{false,true,true,true};
var resumed=Ticket.Decode(ticket.Encode(),filename,2028,mask);
Confirm(resumed?.Excluded==1135 && resumed.Present.SequenceEqual(ticket.Present),"recovery with manager");
Confirm(Ticket.Decode(ticket.Encode(),"Other.fm",2028,mask)==null,"no other career");
Confirm(Ticket.Decode(ticket.Encode(),filename,2027,mask)==null,"no future ticket");
Confirm(Ticket.Decode(ticket.Encode(),filename,2028,new[]{true,true,true,true})==null,"no other order");
Confirm(Ticket.Decode("broken",filename,2028,mask)==null,"no corrupt ticket");
Confirm(Ticket.Decode(new Ticket(filename,2027,0,Array.Empty<int>()).Encode(),filename,2027,new[]{true,true,true,true})!=null,"empty baseline");
var clubs=Enumerable.Range(0,4).ToArray();
var states=new bool[4];
void Flip(int i)=>states[i]=!states[i];
Cycle.Apply(clubs,i=>!states[i],Flip,i=>states[i]);
Confirm(states.All(v=>v),"four toggled");
Cycle.Apply(clubs,i=>states[i],Flip,i=>!states[i]);
Confirm(!states.Any(v=>v),"all restored");
for(int fail=0;fail<4;fail++) {
    bool rejected=false;
    try { Cycle.Apply(clubs,i=>!states[i],i=>{if(i==fail)throw new IOException();Flip(i);},i=>states[i]); }
    catch(IOException) { rejected=true; }
    Confirm(rejected && !states.Any(x=>x),"rollback "+fail);
}
var july=new DateTime(2027,7,2);
var youth=Academy.All.Single(a=>a.Name=="Inter");
var roma=Academy.All.Single(a=>a.Name=="Roma");
var one=new Registration(76543,789,youth.Parent,youth.U18,new(2009,12,31),new(2026,1,1),new(2028,6,30),true);
var two=one with {Person=76544,Unique=790,Current=youth.U20,Birth=new(2007,12,31)};
var three=one with {Person=76545,Unique=791,Parent=roma.Parent,Current=roma.U18};
var four=two with {Person=76546,Unique=792,Parent=roma.Parent,Current=roma.U20};
var batch=new[]{one,two,three,four};
Confirm(Academy.All.Length==37 && Academy.All.Count(a=>a.U23!=0)==4,"Italian pairs and B teams");
Confirm(Academy.All.SelectMany(a=>new[]{a.Parent,a.U23,a.U20,a.U18}).Where(uid=>uid!=0).Distinct().Count()==115,"no shared teams");
var routingJuventus=Academy.All.Single(a=>a.Parent==1139);
Confirm(!IntakeRouting.IsDue(new(2026,7,30),0) && !IntakeRouting.IsDue(new(2028,7,29),0),
    "summer routing never starts early");
Confirm(IntakeRouting.IsDue(new(2028,7,30),0) && IntakeRouting.IsDue(new(2028,7,31),0) &&
    IntakeRouting.IsDue(new(2028,8,6),0) && !IntakeRouting.IsDue(new(2028,8,7),0),
    "summer routing catches up after a normal Continue but expires after a week");
Confirm(!IntakeRouting.IsDue(new(2028,7,31),2028) && !IntakeRouting.IsDue(new(2028,8,1),2028) &&
    IntakeRouting.IsDue(new(2029,7,30),2028), "one summer update attempt per season");
var routingStart=new DateTime(2035,7,17);
var routingCohort=Enumerable.Range(1,14).Select(id=>new Registration(id,id+1000,routingJuventus.Parent,
    routingJuventus.Parent,new(2019,2,1),routingStart,routingStart.AddYears(2),true)).ToArray();
Confirm(IntakeRouting.VerifiedCohort(routingCohort),"Juventus 2035 cohort is signed");
Confirm(routingCohort.All(row=>!IntakeRouting.VerifiedYouthSource(routingJuventus,row,1000)),
    "Juventus 2035 senior-only registrations do not enter the youth transaction");
var routingInter=Academy.All.Single(a=>a.Parent==1135);
var routingYouth=routingCohort[0] with {Parent=routingInter.Parent,Current=routingInter.U20};
Confirm(IntakeRouting.VerifiedYouthSource(routingInter,routingYouth,1000),"verified Inter youth route remains eligible");
Confirm(!IntakeRouting.VerifiedYouthSource(routingInter,routingCohort[0],1000),"intake cannot move across clubs");
Confirm(IntakeRouting.VerifiedYouthSource(routingInter,routingYouth with {Current=routingInter.U23},1000) &&
    !IntakeRouting.VerifiedYouthSource(routingInter,routingYouth with {Current=routingInter.U23,Unique=999},1000),
    "only a newly verified U23 player can enter the intake route");
var seniorProspect=routingCohort[0];
var refiledProspect=seniorProspect with {Current=routingJuventus.U20};
var seniorRequestDay=new DateTime(2035,8,2);
Confirm(IntakeRouting.CanRequestSeniorIntake(routingJuventus,routingJuventus.U18,seniorRequestDay,
        seniorProspect,seniorProspect with {Person=12345}) &&
    !IntakeRouting.CanRequestSeniorIntake(routingJuventus,routingJuventus.Parent,seniorRequestDay,seniorProspect,seniorProspect) &&
    !IntakeRouting.CanRequestSeniorIntake(routingJuventus,routingInter.U18,seniorRequestDay,seniorProspect,seniorProspect) &&
    !IntakeRouting.CanRequestSeniorIntake(routingJuventus,routingJuventus.U18,seniorRequestDay,seniorProspect,refiledProspect),
    "native move is restricted to the manager's own verified senior intake");
Confirm(IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,refiledProspect) &&
    IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,refiledProspect with {Person=12345}) &&
    IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,refiledProspect with {Current=routingJuventus.U18}) &&
    !IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,seniorProspect) &&
    !IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,refiledProspect with {Parent=routingInter.Parent}) &&
    !IntakeRouting.SameIntakeAfterSenior(routingJuventus,seniorProspect,refiledProspect with {End=refiledProspect.End.AddYears(1)}),
    "late intake routing requires the same tesserato and his now-active youth assignment");
var routingReview=new DateTime(2035,9,30);
var routingObserved=new DateTime(2035,7,30);
var pendingRouting=new DeferredIntake("routing-career",-1,routingObserved,routingCohort);
Confirm(!IntakeRouting.IsRunDate(routingReview) && IntakeRouting.CanRecheck(routingReview) &&
    !IntakeRouting.CanRecheck(routingReview.AddDays(1)),"the late review does not replay the summer update");
Confirm(pendingRouting.Matches("routing-career",-1,routingObserved,routingReview) &&
    !pendingRouting.Matches("routing-career",-1,routingObserved.AddDays(-1),routingReview) &&
    !pendingRouting.Matches("another-career",-1,routingObserved,routingReview) &&
    !pendingRouting.Matches("routing-career",1135,routingObserved,routingReview) &&
    !(pendingRouting with {Players=routingCohort.Append(seniorProspect).ToArray()})
        .Matches("routing-career",-1,routingObserved,routingReview),"late review requires the same career, manager and unique players");
Confirm(!IntakeRouting.VerifiedCohort(routingCohort.Take(4).ToArray()) &&
    !IntakeRouting.VerifiedCohort(routingCohort.Append(routingCohort[0] with {Start=routingStart.AddDays(1)}).ToArray()),
    "small and mixed-date intake cohorts are deferred independently");
Confirm(Graduation.Plan(july,batch).Length==4 && Graduation.Plan(july,new[]{four}).Single().Destination==roma.Parent,
    "without U23 an over-age U20 goes to the first team");
var summerRollover=new DateTime(2027,7,30);
var interSeniorPlan=Graduation.PlanSeasonRollover(summerRollover,
    new[]{one,two,two with {Person=76547,Unique=793,Current=youth.U23}}
        .Where(_=>Graduation.AllowsRollover(youth,youth.Parent,youth.Parent)));
Confirm(interSeniorPlan.SequenceEqual(new[]{new Promotion(one,youth.U20),new Promotion(two,youth.U23)}) &&
    !IntakeRouting.RoutesIntake(youth,youth.Parent,youth.Parent),
    "Inter senior manager gets both age-based youth moves and retains U23 and intake decisions");
Confirm(Graduation.AllowsRollover(roma,roma.Parent,roma.Parent) &&
    Graduation.PlanSeasonRollover(summerRollover,new[]{four}).Single().Destination==roma.Parent &&
    !Graduation.AllowsRollover(roma,roma.Parent,null) &&
    !Graduation.AllowsRollover(roma,roma.Parent,youth.Parent),
    "senior manager without a U23 gets the over-age U20 move only with a verified job");
Confirm(Graduation.Plan(july.AddDays(-1),batch).Length==0 && Graduation.Plan(july.AddDays(1),batch).Length==0,"July 2 only");
Confirm(Graduation.Plan(july,new[]{one}).Single().Destination==youth.U20,"December Allievi");
Confirm(Graduation.Plan(july,new[]{two}).Single().Destination==youth.U23,"December Primavera");
Confirm(Graduation.Plan(july,new[]{one with {Birth=new(2010,1,1)},two with {Birth=new(2008,1,1)}}).Length==0,"January remains eligible");
Confirm(Graduation.Plan(july,new[]{one with {Current=youth.Parent},two with {Current=youth.U23}}).Length==0,"senior and B excluded");
Confirm(Graduation.Plan(july,new[]{one with {Attached=false},two with {End=july.AddDays(-1)},three with {Start=july.AddDays(1)}}).Length==0,"external or inactive contracts");
Confirm(Graduation.Plan(july,new[]{one,one,two,two with {Unique=792}}).Length==0,"duplicates and conflicting person references");
Confirm(Graduation.Plan(july,new[]{one with {Birth=new(2007,2,3)}}).Single().Destination==youth.U23,"no double promotion or ineligible intermediate squad");
Confirm(ClubLists.ParseDate(2008<<16|60)==new DateTime(2008,2,29) && ClubLists.ParseDate(2007<<16|366)==default,"birth dates");
foreach(int yr in Enumerable.Range(2027,75)) {
    var d=new DateTime(yr,7,2);
    Confirm(Graduation.Due(d) && Graduation.AllieviFrom(yr)==new DateTime(yr-17,1,1)
        && Graduation.PrimaveraFrom(yr)==new DateTime(yr-19,1,1),"cutoffs "+yr);
}
var cycleJuly=new JulyRun();
foreach(var a in Academy.All) {
    var network=a.U23!=0?new[]{1,2,3,4}:new[]{1,3,4};
    Confirm(JulyRun.ValidRoute(114321,75563,network,4,3) &&
        JulyRun.ValidRoute(114321,75563,network,3,2)==(a.U23!=0) &&
        JulyRun.ValidRoute(114321,75563,network,3,1)==(a.U23==0) &&
        !JulyRun.ValidRoute(114321,75563,network,4,1) &&
        !JulyRun.ValidRoute(114321,75563,network,3,4) &&
        !JulyRun.ValidRoute(114321,75563,network,4,4),"routes "+a.Name);
}
Confirm(!JulyRun.ValidRoute(0,20,new[]{1,2,3},3,2) && !JulyRun.ValidRoute(44,55,new[]{1,2,2},2,2)
    && !JulyRun.ValidRoute(44,55,new[]{1,2,3},3,6),"invalid session, repeated or external destination");
var item=new Promotion(one,youth.U20);
Confirm(JulyRun.Verify(july,item,batch)==CheckMove.Ready,"registration and move confirmed");
Confirm(JulyRun.Verify(july,item,new[]{one with {Current=youth.U20}})==CheckMove.Arrived,"registration changed to planned team");
Confirm(JulyRun.Verify(july,item,new[]{one with {Current=youth.U23}})==CheckMove.Conflict,"unplanned destination");
Confirm(JulyRun.Verify(july,item,new[]{one with {Unique=9788}})==CheckMove.Conflict,"reused person index");
Confirm(JulyRun.Verify(july,item,new[]{one with {End=july}})==CheckMove.Conflict,"changed contract");
Confirm(JulyRun.Verify(july,item,new[]{one,one with {Current=youth.U20}})==CheckMove.Conflict,"still present twice");
Confirm(JulyRun.Verify(july,item with {Destination=roma.U20},batch)==CheckMove.Conflict,"unrelated club");
Confirm(JulyRun.Verify(july.AddDays(1),item,batch)==CheckMove.Conflict,"never catch up on July 3");
Confirm(!cycleJuly.Claim(july,item,false,true,false,1) && !cycleJuly.Claim(july,item,true,false,false,1)
    && !cycleJuly.Claim(july,item,true,true,true,1) && !cycleJuly.Claim(july,item,true,true,false,2),"inactive, busy, stop and multiple managers");
Confirm(cycleJuly.Claim(july,item,true,true,false,1) && !cycleJuly.Claim(july,item,true,true,false,1),"one command regardless of manager club");
Confirm(cycleJuly.Claim(july.AddYears(1),item,true,true,false,1),"repeat next season");
var trip=new HolidayStart(8,345,907,july.AddDays(-2));
Confirm(trip.CanQueue(july,8,345,907,true,true,false,1),"holiday spans July 2");
Confirm(!trip.CanQueue(july.AddDays(-1),8,345,907,true,true,false,1) &&
    !trip.CanQueue(july.AddDays(1),8,345,907,true,true,false,1),"holiday never on adjacent days");
Confirm(!(trip with {Start=july}).CanQueue(july,8,345,907,true,true,false,1),"departing today is not a continuous holiday");
Confirm(!trip.CanQueue(july,8,345,907,false,true,false,1) && !trip.CanQueue(july,8,345,907,true,false,false,1)
    && !trip.CanQueue(july,8,345,907,true,true,true,1) && !trip.CanQueue(july,8,345,907,true,true,false,2),
    "holiday off, interrupted, saving or multiplayer");
Confirm(!trip.CanQueue(july,9,345,907,true,true,false,1) && !trip.CanQueue(july,8,456,907,true,true,false,1)
    && !trip.CanQueue(july,8,345,null,true,true,false,1),"no holiday after manager or session change");
Confirm((trip with {Club=null}).CanQueue(july,8,345,null,true,true,false,1),"unemployed holiday");
Confirm(HolidayStart.SameRoster(new[]{one,two},new[]{two,one}) && !HolidayStart.SameRoster(new[]{one,two},new[]{two,one with {End=july}}),
    "holiday list order ignored but changed contract detected");
Confirm(!HolidayStart.SameRoster(new[]{one,two},new[]{two}) && !HolidayStart.SameRoster(new[]{one},new[]{one with {Current=youth.U20}})
    && !HolidayStart.SameRoster(Array.Empty<Registration>(),Array.Empty<Registration>()),"incomplete or changed roster rejected");
var receipts=new JulyRun();
var back=july.AddDays(1);
Confirm(receipts.CheckDue(back) && receipts.AwaitSettlement(back,true,0,63),"holiday receipt not settled on return");
Confirm(!receipts.CheckDue(back.AddHours(5)) && receipts.CheckDue(back.AddDays(1)),"no repeated reads until another day");
Confirm(!receipts.AwaitSettlement(back.AddDays(1),true,63,63),"all confirmed after Continue");
Confirm(!receipts.AwaitSettlement(back.AddDays(1),true,61,63),"report partial settlement after next day");
Confirm(!new JulyRun().AwaitSettlement(back,false,0,63) && !new JulyRun().AwaitSettlement(back,true,63,63),
    "no wait for normal dispatch or completed holiday moves");
var leave=july.AddDays(-2);
HolidayLeg Scheduled()=>HolidayLeg.Plan(leave,july.AddDays(4),345,8,907,1)!;
var firstTrip=Scheduled();
Confirm(firstTrip.Confirmed(july,july,600,300) && firstTrip.Confirmed(july.AddDays(4),july.AddDays(4),800,750),"both legs wait for the requested date");
Confirm(!firstTrip.Confirmed(july,july,0,0) && !firstTrip.Confirmed(july,july,1000,30) &&
    !firstTrip.Confirmed(july,july,1000,1010),"same frame, unsettled, and stale notifications ignored");
Confirm(!firstTrip.Confirmed(july,firstTrip.Until,900,450) && !firstTrip.Confirmed(firstTrip.Until,july,900,450)
    && !firstTrip.Confirmed(july.AddDays(1),july.AddDays(1),900,450),"neither leg accepts another date");
Confirm(firstTrip.Stop==july && firstTrip.Until==july.AddDays(4),"split holiday on July 2, original absolute date");
Confirm(!firstTrip.TryResume(leave,345,8,907,1,true,true,true) &&
        !firstTrip.TryResume(july,345,8,907,1,true,false,true) &&
        !firstTrip.TryResume(july,345,8,907,1,true,true,false),"wait for July 2, idle and submitted batch");
Confirm(firstTrip.TryResume(july,345,8,907,1,true,true,true) &&
        !firstTrip.TryResume(july,345,8,907,1,true,true,true),"one resumption only");
Confirm(HolidayLeg.Plan(leave,july,345,8,907,1)==null &&
        HolidayLeg.Plan(july,july.AddDays(4),345,8,907,1)==null &&
        HolidayLeg.Plan(leave,leave.AddDays(1),345,8,907,1)==null,"never extend or split an unrelated trip");
Confirm(!Scheduled().TryResume(july,456,8,907,1,true,true,true) &&
        !Scheduled().TryResume(july,345,9,907,1,true,true,true) &&
        !Scheduled().TryResume(july,345,8,null,1,true,true,true) &&
        !Scheduled().TryResume(july,345,8,907,2,true,true,true),"manager, session, club and network guards");
var intakeHoliday=Scheduled() with {Task=HolidayTask.IntakeRouting};
var unemployedSave=new SaveSummary(leave.AddDays(1),-1);
Confirm(intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july,Job.Club,true,null),
    "ordinary save and absent live team can supersede a stale job label on the same holiday");
Confirm(!intakeHoliday.ConfirmsUnemployment(unemployedSave,"copy","same",leave.AddDays(1),july,Job.Club,true,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july,Job.Country,true,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july,Job.Club,false,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july,Job.Club,true,881),
    "a different career, national post, absent signal or new live club cannot renew the holiday");
Confirm(!intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",july,july,Job.Unknown,true,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave with {Club=1135},"same","same",leave.AddDays(1),july,Job.Unknown,true,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave with {Date=july.AddDays(1)},"same","same",leave.AddDays(1),july,Job.Unknown,true,null) &&
    !Scheduled().ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july,Job.Unknown,true,null),
    "only a completed current-career unemployment save from within the July routing leg can renew it");
Confirm(intakeHoliday.ProtectFormerEmployer(july,Job.Club,true,null) &&
    !intakeHoliday.ProtectFormerEmployer(leave,Job.Club,true,null) &&
    !intakeHoliday.ProtectFormerEmployer(july,Job.Club,true,881) &&
    !intakeHoliday.ProtectFormerEmployer(july,Job.Country,true,null) &&
    !intakeHoliday.ProtectFormerEmployer(july,Job.Unknown,false,null),
    "an observably unassigned manager can continue a July stop with the former club protected");
Confirm(intakeHoliday.ConfirmsUnemployment(unemployedSave with {Date=july.AddDays(1)},"same","same",
    leave.AddDays(1),july.AddDays(2),Job.Club,true,null) &&
    !intakeHoliday.ConfirmsUnemployment(unemployedSave,"same","same",leave.AddDays(1),july.AddDays(5),Job.Club,true,null),
    "a late ordinary autosave may confirm employment on the same holiday but cannot extend it");
var canceledTrip=Scheduled();
Confirm(!canceledTrip.TryResume(july,345,8,907,1,false,true,true) &&
        !canceledTrip.TryResume(july,345,8,907,1,true,true,true) &&
        !Scheduled().TryResume(july.AddDays(1),345,8,907,1,true,true,true),"cancel and stale trip guards");
Confirm(HolidayLeg.Plan(new(2026,12,4),july.AddDays(4),345,8,null,1)?.Stop==july &&
        HolidayLeg.Plan(leave,DateTime.MaxValue,345,8,907,1)==null &&
        HolidayLeg.Plan(leave,july.AddDays(4),345,8,907,2)==null,"new year supported, indefinite and multiplayer holidays excluded");
var afterDays=HolidayLeg.ReturnAfterDays(new(2027,7,24,18,0,0),12);
Confirm(afterDays==new DateTime(2027,8,5) &&
        HolidayLeg.ReturnAfterDays(new(2028,2,28),2)==new DateTime(2028,3,1) &&
        HolidayLeg.ReturnAfterDays(new(2027,7,24),0)==default &&
        HolidayLeg.ReturnAfterDays(new(2027,7,24),int.MaxValue)==default,
        "numbered holidays retain the native return date and reject invalid durations");
var december=new DateTime(2027,12,4);
var endWinter=new DateTime(2028,4,3);
var prepareDay=new DateTime(2028,3,15);
var reviewDay=new DateTime(2028,3,26);
var restoreDay=new DateTime(2028,4,1);
var julyStop=new DateTime(2028,7,2);
var cpuSeason=new Season{Mode=Mode.Annual};
HolidayLeg? Next(DateTime start, DateTime end,Season state,int? team=null,bool julyEnabled=false)=>
    HolidayLeg.Plan(start,end,345,8,team,1,state,julyEnabled);
// Exercise the real holiday planner and the idle gate with one continuing
// season state. These are calendar tests, not predictions of FM's intake.
var centuries=new Season{Mode=Mode.Annual};
for(int yr=2027;yr<=2399;yr++) {
    var start=new DateTime(yr,3,15);
    var reviewDate=new DateTime(yr,3,26);
    var end=new DateTime(yr,4,3);
    var leg=Next(new(yr-1,12,1),end,centuries);
    if(leg?.Stop!=start || leg.Task!=HolidayTask.PrepareIntake ||
        centuries.Due(start.AddDays(-1)) || !centuries.Due(start) ||
        !centuries.Due(start.AddDays(1)) || centuries.Due(start.AddDays(2)))
        throw new Exception($"March window {yr}");
    for(int i=1;i<=31;i++) {
        var day=new DateTime(yr,3,i);
        var expected=i is 15 or 16 ? Plan.Prepare : Plan.Observe;
        if(centuries.PlanFor(day,true,false,1,true,null,empty)!=expected ||
           Cycle.Decide(day,true,true,false,false,empty)!=expected)
            throw new Exception($"manual March gate {day}");
    }
    if(Next(start,end,centuries)?.Stop!=start.AddDays(1) ||
        Next(start.AddDays(1),end,centuries)!=null ||
        centuries.PlanFor(start.AddDays(1),true,false,1,true,null,complete)!=Plan.Observe)
        throw new Exception($"missed or late preparation {yr}");
    centuries.Started(yr,0);
    if(Next(start,end,centuries)?.Stop!=reviewDate ||
        centuries.PlanFor(reviewDate,true,false,1,true,null,complete)!=Plan.Restore ||
        centuries.PlanFor(reviewDate,true,false,1,true,null,missing)!=Plan.Observe ||
        Next(reviewDate,end,centuries)?.Stop!=new DateTime(yr,4,1) ||
        centuries.PlanFor(new(yr,4,1),true,false,1,true,null,missing)!=Plan.RestoreLate)
        throw new Exception($"March recovery {yr}");
    centuries.Restored();
    if(centuries.Due(start) || Next(start,end,centuries)!=null)
        throw new Exception($"repeated March {yr}");
}
Confirm(centuries.CompletedYear==2399,"373 seasons from 2027, manual and holiday March windows");
var legacy=new Season{Mode=Mode.Annual};
legacy.Started(2027,0);
Confirm(legacy.PlanFor(new(2027,3,4),true,false,1,true,null,empty)==Plan.Observe &&
    legacy.PlanFor(new(2027,3,26),true,false,1,true,null,complete)==Plan.Restore,
    "recover an earlier build's active March 4 exchange");
var winter=Next(december,endWinter,cpuSeason)!;
Confirm(winter.Stop==prepareDay && winter.Task==HolidayTask.PrepareIntake && winter.Until==endWinter,
    "Dec to Apr schedules only March 15 at first");
Confirm(!winter.IntakeReady(cpuSeason,prepareDay,null) && !winter.IntakeReady(cpuSeason,default,0),
    "no vacation restart on an unverified intake");
Confirm(Next(december,prepareDay,cpuSeason)==null && Next(december,prepareDay.AddDays(-1),cpuSeason)==null &&
    Next(december,endWinter,new Season())==null,"do not extend a short holiday or interrupt monitor mode");
Confirm(Next(prepareDay,reviewDay,cpuSeason)?.Stop==prepareDay.AddDays(1) &&
    Next(new(2028,3,14),endWinter,cpuSeason)?.Stop==new DateTime(2028,3,15) &&
    Next(new(2028,3,16),endWinter,cpuSeason)==null,"honour March activation window");
Confirm(cpuSeason.PlanFor(prepareDay,true,false,1,true,null,empty)==Plan.Prepare,"unemployed intake before resuming");
cpuSeason.Started(2028,0);
Confirm(winter.IntakeReady(cpuSeason,prepareDay,0) && !winter.IntakeReady(cpuSeason,prepareDay.AddDays(-1),0) &&
    !winter.IntakeReady(cpuSeason,prepareDay,1135),"must confirm expected protected club and exact date");
Confirm(winter.TryResume(prepareDay,345,8,null,1,true,true,true) &&
    !winter.TryResume(prepareDay,345,8,null,1,true,true,true),"one resumption at intake only");
var review=Next(prepareDay,endWinter,cpuSeason)!;
Confirm(review.Task==HolidayTask.ReviewIntake && review.Stop==reviewDay && review.Until==endWinter &&
    Next(prepareDay,reviewDay,cpuSeason)==null,"March 26 review only before requested end date");
Confirm(cpuSeason.PlanFor(reviewDay,true,false,1,true,null,missing)==Plan.Observe &&
    !review.IntakeReady(cpuSeason,prepareDay,0) && review.IntakeReady(cpuSeason,reviewDay,0),
    "incomplete review requires fresh verification");
var late=Next(reviewDay,endWinter,cpuSeason)!;
Confirm(late.Task==HolidayTask.RestoreOrder && late.Stop==restoreDay && !late.IntakeReady(cpuSeason,restoreDay,0)
    && Next(reviewDay,restoreDay,cpuSeason)==null,"no crossing April 1 with temporary order");
Confirm(cpuSeason.PlanFor(restoreDay,true,false,1,true,null,missing)==Plan.RestoreLate,"late intake restores by April 1");
cpuSeason.Restored();
Confirm(late.IntakeReady(cpuSeason,restoreDay,null) && Next(restoreDay,endWinter,cpuSeason)==null,
    "after late restore go to the requested end date");
Confirm(Next(reviewDay,julyStop.AddDays(4),cpuSeason)==null &&
    Next(reviewDay,julyStop.AddDays(4),cpuSeason,null,true)?.Stop==julyStop,"July opt-in remains independent");
var coachedSeason=new Season{Mode=Mode.Annual};
var coachedPrep=Next(december,julyStop.AddDays(3),coachedSeason,907,true)!;
coachedSeason.Started(2028,1135);
Confirm(coachedPrep.Stop==prepareDay && coachedPrep.IntakeReady(coachedSeason,prepareDay,1135) &&
    !coachedPrep.IntakeReady(coachedSeason,prepareDay,0) && !winter.IntakeReady(coachedSeason,prepareDay,1135),
    "keep Inter unaffected for March only");
var coachedReview=Next(prepareDay,coachedPrep.Until,coachedSeason,907,true)!;
Confirm(coachedReview.Stop==reviewDay && coachedSeason.PlanFor(reviewDay,true,false,1,true,907,missing)==Plan.Restore,
    "three CPU families suffice on March 26");
coachedSeason.Restored();
Confirm(coachedReview.IntakeReady(coachedSeason,reviewDay,null) &&
    Next(reviewDay,coachedPrep.Until,coachedSeason,907,true)?.Stop==julyStop,
    "skip April after successful restore, include coached club in July");
Confirm(Next(julyStop,coachedPrep.Until,coachedSeason,907,true)==null &&
    Next(julyStop,new(2029,4,3),coachedSeason,907,true)?.Stop==new DateTime(2029,3,15),
    "original end and another March in the next season");
Confirm(Next(december,endWinter,coachedSeason)==null && Next(december,endWinter.AddYears(1),cpuSeason)?.Stop==new DateTime(2029,3,15),
    "skip completed season and continue in the next one");
VerifyExtendedSeasons(Confirm);
foreach (int teamIndex in new[]{-1,907,27494,28871,28900,874,881,910}) {
    int? team=teamIndex<0?null:teamIndex;
    var yearPlan=new Season{Mode=Mode.Annual};
    int protect=Cycle.ProtectedClub(teamIndex);
    var firstStop=Next(december,endWinter,yearPlan,team)!;
    yearPlan.Started(2028,protect);
    var lastStop=Next(firstStop.Stop,endWinter,yearPlan,team)!;
    Confirm(firstStop.IntakeReady(yearPlan,prepareDay,protect) &&
        !lastStop.TryResume(reviewDay,345,8,team,2,true,true,true),"holiday respects manager "+teamIndex);
}
Confirm(winter.ConfirmedStop(prepareDay,default,true,prepareDay),"unchanged active date read twice in this holiday");
Confirm(!winter.ConfirmedStop(prepareDay,default,false,prepareDay) &&
    !winter.ConfirmedStop(prepareDay,default,true,default) &&
    !winter.ConfirmedStop(prepareDay,default,true,endWinter),"missing or mismatched live date");
Confirm(!winter.ConfirmedStop(prepareDay,endWinter,true,prepareDay) &&
    !winter.ConfirmedStop(prepareDay.AddDays(-1),prepareDay,true,prepareDay),"conflicting notification and early return");
Confirm(winter.ConfirmedStop(prepareDay,prepareDay,false,default),"normal FM notification preserved");
Rows.Verify(368,Confirm);
Rows.Verify(-368,Confirm);
Rows.VerifyJuly(Confirm);
Rows.VerifyJuly(Confirm,true);
Rows.VerifyJuly(Confirm,true,true);
Rows.VerifyCareer(Confirm);
JuneChecks.Verify(Confirm);
YouthChecks.Run(Confirm);
KeeperChecks.Run(Confirm);
ReloadChecks.Run(Confirm);
TrialJuly.Run(Confirm);
UpdateChecks.Run(Confirm);
Console.WriteLine($"{n} tests passed");

static void VerifyExtendedSeasons(Action<bool,string> expect) {
    var start=new DateTime(2026,8,10);
    var until=start.AddYears(5);
    foreach(int? club in new int?[]{null,907}) foreach(bool lateRestore in new[]{false,true}) {
        var season=new Season{Mode=Mode.Annual};
        RunHoliday(start,until,season);
        RunHoliday(until,until.AddYears(5),season);
        RunHoliday(until,until.AddYears(5),new Season{Mode=Mode.Annual});
        RunHoliday(start,start.AddYears(10),new Season{Mode=Mode.Annual});
        var split=new Season{Mode=Mode.Annual};
        RunHoliday(start,new DateTime(2031,1,10),split);
        RunHoliday(new DateTime(2031,1,10),until,split);

        void RunHoliday(DateTime first, DateTime target, Season state) {
            var current=first;
            expect(HolidayLeg.Plan(first,first.AddYears(10).AddDays(1),345,8,club,1,state,true)==null,
                   "reject more than ten calendar years from "+first);
            var due=new List<(DateTime When,HolidayTask Task)>();
            for (int year=first.Year;year<=target.Year;year++) {
                due.Add((new(year,3,15),HolidayTask.PrepareIntake));
                due.Add((new(year,3,26),HolidayTask.ReviewIntake));
                if(lateRestore) due.Add((new(year,4,1),HolidayTask.RestoreOrder));
                due.Add((new(year,7,2),HolidayTask.JulyPromotions));
            }
            foreach(var (date,task) in due.Where(d=>d.When>first && d.When<target)) {
                var leg=HolidayLeg.Plan(current,target,345,8,club,1,state,true)!;
                expect(leg!=null && leg.Started==current && leg.Until==target && leg.Stop==date && leg.Task==task,
                    "holiday stop "+date);
                int protect=state.Protection(club);
                if(task==HolidayTask.PrepareIntake) state.Started(date.Year,protect);
                if(task==HolidayTask.RestoreOrder || task==HolidayTask.ReviewIntake && !lateRestore) state.Restored();
                bool done=task is HolidayTask.JulyPromotions ? !state.Active && state.CompletedYear==date.Year :
                    leg!.IntakeReady(state,date,state.Active?protect:null);
                expect(done && leg!.TryResume(date,345,8,club,1,true,true,done) &&
                    !leg.TryResume(date,345,8,club,1,true,true,done),"only one restart "+date);
                current=date;
            }
            expect(HolidayLeg.Plan(current,target,345,8,club,1,state,true)==null &&
                   state.CompletedYear==(target.Month==1 ? target.Year-1 : target.Year),
                "last leg ends on the requested date "+target);
        }
    }
    var fresh=new Season{Mode=Mode.Annual};
    var leap=new DateTime(2028,2,29);
    expect(HolidayLeg.Plan(start,start.AddYears(10).AddDays(1),345,8,null,1,fresh)==null &&
        HolidayLeg.Plan(leap,new(2038,2,28),345,8,null,1,fresh)?.Stop==new DateTime(2028,3,15) &&
        HolidayLeg.Plan(leap,new(2038,3,1),345,8,null,1,fresh)==null,"ten calendar years including leap day");
    foreach (var a in Academy.All) {
        var date=new DateTime(2027,7,2);
        var limit=Graduation.PrimaveraFrom(date.Year);
        var reg=new Registration(12,21,a.Parent,a.U20,limit.AddDays(-1),start,until,true);
        int goal=a.U23>0?a.U23:a.Parent;
        expect(Graduation.Plan(date,new[]{reg}).Single().Destination==goal &&
            Graduation.Plan(date,new[]{reg with {Birth=limit}}).Length==0 &&
            Graduation.Plan(date,new[]{reg with {Current=goal}}).Length==0 &&
            Graduation.Plan(date,new[]{reg with {Attached=false}}).Length==0,"eligible first-team routes "+a.Name);
    }
}
