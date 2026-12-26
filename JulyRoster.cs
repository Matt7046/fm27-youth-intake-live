using System.Runtime.InteropServices;

namespace ColorsDev.FM27.YouthIntakeLive;

// Single-player test only, called on the idle UI thread. No team list allocation,
// player contract, job, club affiliation or save-file edits. The contract that
// carries terms always remains attached to the parent. Verify both sides of
// the separate youth assignment before changing roster membership.
internal sealed partial class ClubLists {
    sealed record Lineup(Side Team,long Begin,int Capacity,long[] Present,List<long> Final);
    sealed record Change(long At,long[] Old,long[] Next);
    internal int ApplyJuly(DateTime date,Dictionary<int,School> schools,Promotion[] moves,Func<bool> idle,
                           bool includeUnchangedYouth=false) {
        Check(Graduation.Due(date) && idle() && moves.Length>0,"July idle window");
        var before=schools.Values.SelectMany(Members).OrderBy(r=>r.Person).ToArray();
        Check(Graduation.Plan(date,before).SequenceEqual(moves),"July plan changed");
        return ApplyVerifiedRoster(schools,moves,idle,includeUnchangedYouth,before,false);
    }

    // Only the isolated, opt-in, idle single-player review reaches this path.
    // Rebuild every proposed route from this checkpoint before using the same
    // transactional roster update as July. Do not retry a rejected batch.
    internal sealed class DeferredCapacity : InvalidOperationException {
        internal readonly int Parent;
        internal DeferredCapacity(int parent,int needed,int available)
            :base($"Capacity for {parent}: {needed} needed, {available} available. No writes.") => Parent=parent;
    }
    // A row at the failing rank may itself be unchanged. Only defer a club
    // whose moves actually increased demand across the failing threshold.
    internal static int Pressure(int threshold,IEnumerable<(int Parent,int Was,int Need)> rows) =>
        rows.Where(x=>x.Parent>0 && x.Was<threshold && x.Need>=threshold)
            .GroupBy(x=>x.Parent)
            .OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).Select(g=>g.Key).FirstOrDefault();

    // Only the preflight can throw DeferredCapacity. Any validation or commit
    // error still aborts the entire operation. Retry with whole clubs removed.
    internal static int FitYouth(List<Promotion> batch,Func<Promotion[],int> apply,Action<int,string> defer) {
        while(batch.Count>0) {
            try { return apply(batch.ToArray()); }
            catch(DeferredCapacity full) {
                if(batch.RemoveAll(m=>m.Player.Parent==full.Parent)==0)throw;
                defer(full.Parent,full.Message);
            }
        }
        return 0;
    }
    internal int ApplyYouth(DateTime day,Dictionary<int,School> schools,Promotion[] moves,
            Func<bool> idle,YouthSnapshot snap,int actor,HashSet<int> excluded) {
        Check(YouthBalance.Checkpoint(day)!=null && idle() && moves.Length>0 &&
            schools.Values.All(x=>x.Calendar),"Not an idle follow-up");
        var before=schools.Values.SelectMany(Members).OrderBy(r=>r.Person).ToArray();
        Check(YouthBalance.ValidateMoves(snap,day,actor,excluded,before,moves),"Changed youth plan");
        Check(idle(),"Youth session changed");
        return ApplyVerifiedRoster(schools,moves,idle,true,before,true);
    }

    internal int ApplyVerifiedRoster(Dictionary<int,School> schools,Promotion[] moves,Func<bool> idle,
                            bool includeUnchangedYouth,Registration[] before,bool followUp,bool allowOtherYouthBuffers=false) {
        var destination=moves.ToDictionary(m=>m.Player.Person,m=>m.Destination);
        var expected=before.Select(r=>destination.TryGetValue(r.Person,out int next)?r with {Current=next}:r).ToArray();
        var buffers=new Dictionary<int,Lineup>();
        var players=new Dictionary<int,(long Address,int Uid)>();
        var changes=new List<Change>();
        var assignments=new List<(long Player,long Link,long Parent,long Target)>();
        foreach(var group in moves.GroupBy(m=>m.Player.Parent)) {
            var school=schools[group.Key];
            var sides=school.Sides;
            foreach(int uid in group.SelectMany(m=>new[]{m.Player.Current,m.Destination}).Distinct()) {
                Check(uid>0 && (uid!=school.A.Parent || (followUp && group.All(m=>
                    (m.Player.Current!=uid || m.Destination==school.A.U18) &&
                    (m.Destination!=uid || school.A.U23==0 && m.Player.Current==school.A.U18))) ||
                    (school.A.U23==0 && group.All(m=>m.Player.Current!=uid &&
                        (m.Destination!=uid || m.Player.Current==school.A.U20)))),
                    "Senior side only accepts its own over-age U20s without a U23");
                var side=sides[uid];
                var b=Read(side.Address,80);
                long begin=L(b,56),end=L(b,64),cap=L(b,72);
                Check(L(b,0)==teamTag && I(b,8)==side.Id && I(b,12)==uid &&
                    begin>=65536 && begin%8==0 && end>=begin && cap>=end && cap-begin<=4096 &&
                    (end-begin)%8==0 && (cap-begin)%8==0,"Invalid July roster for "+school.A.Name);
                var list=Words(begin,(int)((end-begin)/8));
                // FM also lists guests and other types of entries. Preserve them in
                // place relative to the remaining entries. Decode only candidates.
                foreach(var ptr in list) {
                    if (ptr==0 || L(Read(ptr,8),0)!=squadTag) continue;
                    int person=I(Read(ptr+0x290,4),0);
                    if (!destination.ContainsKey(person)) continue;
                    var p=Read(ptr,0x338);
                    Check(L(p,648)==PersonTag && L(p,304)==side.Address &&
                        players.TryAdd(person,(ptr,uid)),"Ambiguous candidate for "+school.A.Name);
                }
                buffers.Add(uid,new(side,begin,(int)((cap-begin)/8),list,list.ToList()));
            }
            foreach(var m in group) {
                var old=m.Player;
                Check(players.ContainsKey(old.Person),"Missing July candidate");
                var (ptr,uid)=players[old.Person];
                long parent=sides[school.A.Parent].Address;
                long from=sides[old.Current].Address,to=sides[m.Destination].Address;
                Check(uid==old.Current && buffers[uid].Final.Remove(ptr),"Missing source player");
                buffers[m.Destination].Final.Add(ptr);
                var p=Read(ptr,0x338);
                var link=CheckAssignment(ptr,parent,from);
                Check(I(p,0x294)==old.Unique && ParseDate(I(p,0x310))==old.Birth,"July identity mismatch");
                assignments.Add((ptr,link,parent,to));
                changes.Add(new(ptr+304,new[]{from},new[]{to}));
                changes.Add(new(link+16,new[]{from,from},new[]{to,to}));
            }
        }
        // A newly loaded game can have less spare capacity than an uninterrupted
        // season. First try only the squads that are changing, as before. If that
        // fails, consider unchanged youth lists in the same participating schools.
        // No other senior sides, no allocations and no partial set of promotions.
        int required=buffers.Count;
        if (includeUnchangedYouth && Shortfall(buffers.Values.Select(r=>r.Capacity).ToArray(),
                      buffers.Values.Select(r=>r.Final.Count).ToArray())>=0) {
            var moving=moves.Select(x=>x.Player.Parent).Distinct().ToArray();
            // The follow-up can include other verified U18/Primavera sides in
            // this season. Use only their spare capacity, never a senior squad.
            // Stop as soon as every roster fits. No extra registrations move.
            bool expandScope=followUp || allowOtherYouthBuffers;
            var scope=expandScope?moving.Concat(schools.Keys.Except(moving)):moving;
            foreach(int parent in scope) {
                if (expandScope && Shortfall(buffers.Values.Select(r=>r.Capacity).ToArray(),
                        buffers.Values.Select(r=>r.Final.Count).ToArray())<0)break;
                var school=schools[parent];
                foreach(int uid in new[]{school.A.U18,school.A.U20,moving.Contains(parent)?school.A.U23:0}) {
                    if(uid<=0 || buffers.ContainsKey(uid))continue;
                    var side=school.Sides[uid];
                    var b=Read(side.Address,80);
                    long begin=L(b,56),end=L(b,64),cap=L(b,72);
                    if(L(b,0)!=teamTag || I(b,8)!=side.Id || I(b,12)!=uid ||
                       begin<65536 || begin%8!=0 || end<=begin || cap<=end ||
                       cap-begin>4096 || (end-begin)%8!=0 || (cap-begin)%8!=0)continue;
                    var list=Words(begin,(int)((end-begin)/8));
                    if(list.Length>256 || list.Any(x=>x==0) || list.Distinct().Count()!=list.Length)continue;
                    buffers.Add(uid,new(side,begin,(int)((cap-begin)/8),list,list.ToList()));
                }
            }
        }
        var rows=buffers.Values.ToArray();
        Check(players.Count==moves.Length,"July roster count");
        var outgoing=players.Values.Select(x=>x.Address).ToHashSet();
        foreach(var (clubId,row) in buffers) {
            var incoming=moves.Where(m=>m.Destination==clubId)
                .Select(m=>players[m.Player.Person].Address);
            var retained=row.Present.Where(p=>!outgoing.Contains(p));
            Check(retained.Concat(incoming).SequenceEqual(row.Final),"Unexpected change to retained entries");
        }
        int[] sizes=rows.Select(x=>x.Capacity).ToArray(), needs=rows.Select(x=>x.Final.Count).ToArray();
        int gap=Shortfall(sizes,needs);
        if(gap>=0) {
            int threshold=needs[gap];
            int available=sizes.Count(n=>n>=threshold), requested=needs.Count(n=>n>=threshold);
            int rank=Array.IndexOf(Enumerable.Range(0,rows.Length).OrderByDescending(i=>needs[i]).ToArray(),gap);
            int best=sizes.OrderByDescending(n=>n).ElementAt(rank);
            if((followUp || allowOtherYouthBuffers) && Cycle.JulyTrial) {
                var cause=Pressure(threshold,rows.Select(row=>
                    (schools.Values.Single(s=>s.Sides.Values.Contains(row.Team)).A.Parent,
                     row.Present.Length,row.Final.Count)));
                if(cause>0)throw new DeferredCapacity(cause,threshold,best);
            }
            var club=schools.Values.Single(s=>s.Sides.Values.Contains(rows[gap].Team));
            int uid=club.Sides.Single(s=>s.Value==rows[gap].Team).Key;
            throw new InvalidOperationException($"July capacity at {club.A.Name} ({uid}): need {threshold}, available at rank {best}, short {threshold-best}. {requested} lists need at least {threshold}, {available} fit. No moves applied.");
        }
        int[] storage=ChooseStorage(sizes,needs);
        var blocks=rows.OrderBy(r=>r.Begin).ToArray();
        for(int i=1;i<blocks.Length;i++)
            Check(blocks[i-1].Begin+8L*blocks[i-1].Capacity<=blocks[i].Begin,"Overlapping July rosters");
        for(int i=0;i<rows.Length;i++) {
            var row=rows[i]; var data=rows[storage[i]];
            if(i>=required && storage[i]==i)continue;
            Check(row.Final.Count<=data.Capacity && row.Final.Count<=256 &&
                row.Final.Distinct().Count()==row.Final.Count,"Invalid final roster");
            // Only buffers from the verified participating squads can be reused.
            // Keep each roster in order, and keep each whole allocation exactly once.
            int n=Math.Max(data.Present.Length,row.Final.Count);
            var prior=Words(data.Begin,n);
            Check(prior.Take(data.Present.Length).SequenceEqual(data.Present),"July roster changed");
            var updated=new long[n];
            row.Final.CopyTo(updated);
            changes.Add(new(data.Begin,prior,updated));
            changes.Add(new(row.Team.Address+56,
                new[]{row.Begin,row.Begin+8L*row.Present.Length,row.Begin+8L*row.Capacity},
                new[]{data.Begin,data.Begin+8L*row.Final.Count,data.Begin+8L*data.Capacity}));
        }
        bool Matches(Registration[] reference)=>schools.Values.SelectMany(Members)
            .OrderBy(x=>x.Person).SequenceEqual(reference);
        Check(Matches(before),"Registrations changed before July update");
        CommitJuly(changes,idle,()=>{
            Check(Matches(expected),"July registration mismatch");
            foreach(var a in assignments)
                Check(CheckAssignment(a.Player,a.Parent,a.Target)==a.Link,"Incorrect youth link");
        });
        return storage.Where((x,i)=>x!=i).Count();
    }

    // Never manufacture a youth link for a player registered only with the
    // senior side. A missing assignment defers that club before any changes.
    // The full identity and contract checks still run at commit.
    internal static bool UninitializedTarget(long start,long end,long capacity) =>
        start==0 && end==0 && capacity==0;
    internal string MissingYouthTarget(School school,int destination) {
        var side=school.Sides[destination];
        var b=Read(side.Address,80);
        Check(L(b,0)==teamTag && I(b,8)==side.Id && I(b,12)==destination,"Youth destination changed");
        // FM can leave an empty youth squad with no storage at all. Never
        // allocate a new list or use this squad in a transaction for another club.
        return UninitializedTarget(L(b,56),L(b,64),L(b,72)) ? "uninitialized-destination" : "";
    }
    internal string MissingYouthAssignment(School school,Registration player) {
        var side=school.Sides[player.Current].Address;
        var rows=Players(side,includeAssignment:true).Where(p=>I(p,0x290)==player.Person).ToArray();
        if(rows is not [var row] || I(row,0x294)!=player.Unique || L(row,304)!=side ||
           player.Parent!=school.A.Parent || L(row,648)!=PersonTag)
            throw new InvalidDataException("Youth candidate changed before assignment check");
        var node=L(row,824);
        if(node==0)return "no-assignment-row";
        var link=L(Read(node,16),8);
        if(link==0)return "no-assignment-link";
        return "";
    }

    long CheckAssignment(long player,long parent,long team) {
        var p=Read(player,840);
        Check(L(p,0)==squadTag && L(p,648)==PersonTag && L(p,304)==team,"Unexpected July player");
        var contract=Read(L(p,816),32);
        Check(L(contract,0)==contractTag && L(contract,8)==player+648 &&
            L(contract,16)==parent && L(contract,24)==parent,"Unverified parent contract");
        var link=L(Read(L(p,824),16),8);
        var assigned=Read(link,32);
        Check(L(assigned,0)==assignmentTag && L(assigned,8)==player+648 &&
            L(assigned,16)==team && L(assigned,24)==team,"Unverified youth assignment");
        return link;
    }

    // Sorted matching is a necessary and sufficient capacity test. Return the
    // first unsatisfied roster index without modifying any live registration.
    internal static int Shortfall(int[] sizes,int[] needs) {
        Check(sizes.Length>0 && sizes.Length==needs.Length && sizes.All(v=>v>0) && needs.All(v=>v>=0),
            "Invalid July lengths");
        var available=sizes.OrderByDescending(x=>x).ToArray();
        int rank=0;
        foreach(int i in Enumerable.Range(0,needs.Length).OrderByDescending(i=>needs[i]))
            if(needs[i]>available[rank++])return i;
        return -1;
    }

    // Match the final sizes to existing buffers. First keep every buffer that
    // fits. An augmenting path changes the fewest assignments for a shortfall.
    internal static int[] ChooseStorage(int[] sizes,int[] needs) {
        int n=sizes.Length;
        Check(n>0 && n==needs.Length && sizes.All(v=>v>0) && needs.All(v=>v>=0),"Invalid July lengths");
        var owners=Enumerable.Range(0,n).Select(i=>sizes[i]>=needs[i]?i:-1).ToArray();
        foreach(int start in Enumerable.Range(0,n).Where(i=>sizes[i]<needs[i]).OrderByDescending(i=>needs[i])) {
            var pending=new Queue<int>();
            var prev=Enumerable.Repeat(-1,n).ToArray();
            pending.Enqueue(start);
            int free=-1;
            while(pending.Count>0 && free<0) {
                int row=pending.Dequeue();
                for(int j=0;j<n;j++) {
                    if (prev[j]>=0 || sizes[j]<needs[row] || owners[j]==row) continue;
                    prev[j]=row;
                    if (owners[j]<0) {free=j;break;}
                    pending.Enqueue(owners[j]);
                }
            }
            Check(free>=0,"No matching July roster capacity");
            while(true) {
                int row=prev[free];
                int prior=Array.IndexOf(owners,row);
                owners[free]=row;
                if(row==start) break;
                Check(prior>=0,"Missing roster block");
                free=prior;
            }
        }
        Check(owners.OrderBy(x=>x).SequenceEqual(Enumerable.Range(0,n)),"Roster buffer ownership");
        return Enumerable.Range(0,n).Select(row=>Array.IndexOf(owners,row)).ToArray();
    }
    static long[] Words(long address,int n) {
        var result=new long[n];
        if(n!=0) Buffer.BlockCopy(Read(address,n*8),0,result,0,n*8);
        return result;
    }
    static void CommitJuly(List<Change> changes,Func<bool> idle,Action validate) {
        changes=changes.Where(x=>!x.Old.SequenceEqual(x.Next)).OrderBy(x=>x.At).ToList();
        bool Same(Change x,long[] values)=>Words(x.At,values.Length).SequenceEqual(values);
        long limit=65536;
        foreach(var x in changes) {
            Check(x.At>=limit && x.At%8==0 && x.Old.Length==x.Next.Length && x.Old.Length>0,"July overlapping edit");
            limit=checked(x.At+x.Old.Length*8L);
            Check(VirtualQuery(x.At,out var r,48)==48 && r.State==0x1000 && r.Type==0x20000 &&
                r.Protection==4 && limit<=r.Start+r.Size && Same(x,x.Old),"July roster unavailable");
        }
        Check(changes.Count>0 && idle(),"July simulation resumed");
        int written=0;
        try {
            foreach(var x in changes) {
                written++;
                Marshal.Copy(x.Next,0,(IntPtr)x.At,x.Next.Length);
            }
            Check(changes.All(x=>Same(x,x.Next)),"July update did not persist");
            validate();
            Check(idle(),"July no longer idle");
        } catch {
            while(written>0) {
                var x=changes[--written];
                Marshal.Copy(x.Old,0,(IntPtr)x.At,x.Old.Length);
            }
            Check(changes.All(x=>Same(x,x.Old)),"July rollback failed. Discard this test without saving.");
            throw;
        }
    }
}
