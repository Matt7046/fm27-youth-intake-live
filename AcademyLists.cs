namespace ColorsDev.FM27.YouthIntakeLive;

// Resolve the current database's indices afresh. Do not retain native addresses across loads.
internal sealed partial class ClubLists {
    internal record Side(int Id,long Address);
    internal sealed record School(Academy A,long Address,Dictionary<int,Side> Sides) {
        internal bool Calendar {get;init;}
        internal Dictionary<int,int> ProfileRows {get;init;}=new();
    }
    long PersonTag => squadTag+0x530;
    internal bool Reloaded {get;init;}
    internal int BeyondOriginalRange {get;private set;}
    internal long LargestOffset {get;private set;}
    internal Dictionary<int,School> Schools(bool recoverOrder=false,(int Club,int Team)? employer=null,Dictionary<int,Academy>? calendar=null) {
        var wanted=calendar??Academy.All.ToDictionary(a=>a.Parent);
        int outsideMatches=0;
        BeyondOriginalRange=0;
        LargestOffset=0;
        var found=new Dictionary<int,School>();
        var pattern=BitConverter.GetBytes(clubTag);
        byte[] block=new byte[512*1024];
        for(long a=65536;VirtualQuery(a,out var r,48)==48 && r.Size>0 && r.Start+r.Size>a;a=r.Start+r.Size) {
            if (r.State!=0x1000 || r.Type!=0x20000 || r.Protection!=4) continue;
            // Reloads can place club records beyond the first-load window.
            // Still do one pass and check uniqueness over the entire range.
            long hi=Math.Min(r.Start+r.Size,r.Allocation+(Reloaded?64L:11L)*1024*1024);
            for(long x=r.Start;x<hi;x+=block.Length) {
                int count=(int)Math.Min(block.Length,hi-x);
                if (!Copy(x,block,count)) continue;
                for(int at=0;at<=count-8;) {
                    int hit=block.AsSpan(at,count-at).IndexOf(pattern);
                    if (hit<0) break;
                    int i=hit+at;
                    at=i+8;
                    if ((x+i)%8!=0) continue;
                    int uid=i<=count-16?I(block,i+12):I(Read(x+i,16),12);
                    if (employer is {} extra && uid==extra.Club) {
                        try {
                            var club=Read(x+i,40);
                            var team=Read(L(Read(L(club,24),8),0),56);
                            if (L(club,32)>L(club,24) && L(team,0)==teamTag && I(team,8)==extra.Team &&
                                I(team,12)==uid && L(team,48)==x+i) outsideMatches++;
                        } catch(InvalidOperationException) { }
                    }
                    if (!wanted.TryGetValue(uid,out var academy)) continue;
                    School school;
                    try { school=Resolve(academy,x+i,recoverOrder,calendar!=null); }
                    catch(InvalidOperationException) { continue; }
                    Check(found.TryAdd(uid,school),"Ambiguous academy "+academy.Name);
                    long offset=x+i-r.Allocation;
                    if(offset>=11*1024*1024)BeyondOriginalRange++;
                    LargestOffset=Math.Max(LargestOffset,offset);
                }
            }
        }
        Check(employer==null || outsideMatches==1,"Cannot confirm current employer");
        Check(found.Count>0 && found.Values.SelectMany(s=>s.Sides.Values).Select(t=>t.Id).Distinct().Count()
            ==found.Values.Sum(s=>s.Sides.Count),"Invalid academy references");
        return found;
    }
    School Resolve(Academy a,long club,bool recoverOrder=false,bool calendar=false) {
        var b=Read(club,72);
        int[] affiliates=a.U23>0 ? new[]{a.U23,a.U20,a.U18}:new[]{a.U20,a.U18};
        var span=L(b,56)-L(b,48);
        Check(L(b,0)==clubTag && I(b,12)==a.Parent &&
            (calendar ? L(b,32)-L(b,24)>=8 && span is >=0 and <=256 && span%8==0 :
                L(b,32)-L(b,24)==8 && span==8*affiliates.Length),"Confirm academy for "+a.Name);
        var sides=new Dictionary<int,Side>();
        var profiles=new Dictionary<int,int>();
        void Verify(long team,int uid) {
            var t=Read(team,56);
            Check(L(t,0)==teamTag && I(t,8)>0 && I(t,12)==uid,"Expected team "+uid);
            var owner=Read(L(t,48),40);
            Check(L(owner,0)==clubTag && I(owner,12)==uid && L(owner,32)-L(owner,24)>=8 &&
                L(Read(L(owner,24),8),0)==team && (uid!=a.Parent || L(t,48)==club),"Invalid team owner");
            sides.Add(uid,new Side(I(t,8),team));
            profiles.Add(uid,I(owner,8));
        }
        Verify(L(Read(L(b,24),8),0),a.Parent);
        if (calendar) {
            // Validate the requested subset only. Some Serie D clubs have
            // internal reserves or no separate U18. Never infer a slot by order.
            var needed=affiliates.Where(id=>id>0).ToHashSet();
            if (needed.Count>0 && span>0) {
                var links=Read(L(b,48),(int)span);
                for(int i=0;i<span;i+=8) {
                    var team=L(links,i);
                    int id=I(Read(team,16),12);
                    if (needed.Remove(id))Verify(team,id);
                }
            }
            Check(needed.Count==0,"Missing calendar affiliate");
            return new School(a,club,sides){ProfileRows=profiles,Calendar=true};
        }
        var list=Read(L(b,48),8*affiliates.Length);
        // Accept an existing March swap only when loading a career with a ticket.
        // Always return seats in B / U20 / U18 order for July.
        if (recoverOrder && a.U23>0 && I(Read(L(list,8),16),12)==a.U18) {
            Verify(L(list,0),a.U23); Verify(L(list,16),a.U20); Verify(L(list,8),a.U18);
            return new School(a,club,sides){ProfileRows=profiles};
        }
        for(int i=0;i<affiliates.Length;i++) Verify(L(list,8*i),affiliates[i]);
        return new School(a,club,sides){ProfileRows=profiles};
    }
    internal static DateTime ParseDate(int packed) {
        int y=packed>>16,n=packed&511;
        if (y<1900 || y>9999 || n<1 || n>(DateTime.IsLeapYear(y)?366:365)) return default;
        return new DateTime(y,1,1).AddDays(n-1);
    }
    internal Registration[] Members(School school) {
        var current=Resolve(school.A,school.Address,calendar:school.Calendar);
        Check(current.Sides.All(kv=>school.Sides[kv.Key]==kv.Value),"Team indices changed");
        var players=new List<Registration>();
        foreach(var (uid,side) in current.Sides) {
            foreach(var p in Players(side.Address)) {
                if (L(p,304)!=side.Address || L(p,648)!=PersonTag) continue;
                long contract=L(p,0x330);
                byte[] c=contract==0?Array.Empty<byte>():Read(contract,76);
                bool attached=c.Length!=0 && L(c,0)==contractTag && L(c,16)==current.Sides[school.A.Parent].Address;
                players.Add(new Registration(I(p,0x290),I(p,0x294),school.A.Parent,uid,ParseDate(I(p,0x310)),
                    attached?ParseDate(I(c,68)):default,attached?ParseDate(I(c,72)):default,attached));
            }
        }
        return players.ToArray();
    }
    internal int[] PersonList(Side side) {
        var players=Players(side.Address).Select(p=>{
            Check(L(p,648)==PersonTag,"Unexpected person type");
            return I(p,0x290);
        }).ToArray();
        var raw=Read(side.Address,72);
        Check(I(raw,8)==side.Id && L(raw,64)-L(raw,56)==players.Length*8L &&
            players.Distinct().Count()==players.Length,"Incomplete roster");
        return players;
    }
}
