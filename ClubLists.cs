using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ColorsDev.FM27.YouthIntakeLive;

// Layout of the four observed club data rows in FM27 27.2.1, Windows x64.
// The July trial validates youth registrations separately in JulyRoster.cs.
internal sealed partial class ClubLists
{
    internal record Entry(Family F,long Club,long List,long First,long B,long U20,long U18,bool Temporary)
    {
        internal long Second=>Temporary?U18:U20;
        internal long Third=>Temporary?U20:U18;
        internal Entry Inverse=>this with {Temporary=!Temporary};
    }
    const string Digest="56F41570FC37EF339E31FA95646B5247C1C3D7FE2AEA69F701A43D17783EB0E5";
    readonly long clubTag,teamTag,squadTag,contractTag,assignmentTag;
    [StructLayout(LayoutKind.Sequential)]
    struct Region { public long Start,Allocation; public uint BaseProtection,Alignment; public long Size; public uint State,Protection,Type,Reserved; }
    [DllImport("kernel32.dll")]
    static extern nuint VirtualQuery(long address, out Region region, nuint length);
    [DllImport("kernel32.dll")]
    static extern bool ReadProcessMemory(nint self,long position,[Out] byte[] buffer,nuint length,out nuint done);
    static bool Copy(long a,byte[] buf,int count)
        => a>=65536 && ReadProcessMemory(-1,a,buf,(nuint)count,out var done) && done==(nuint)count;
    static byte[] Read(long a,int count) {
        var b=new byte[count];
        if (!Copy(a,b,count)) throw new InvalidOperationException("Unavailable FM data row");
        return b;
    }
    static long L(byte[] b,int at)=>BitConverter.ToInt64(b,at);
    static int I(byte[] b,int at)=>BitConverter.ToInt32(b,at);
    static void Check(bool ok,string msg) { if (!ok) throw new InvalidOperationException(msg); }

#if FM_FIXTURES
    internal ClubLists(long club,long team) { clubTag=club; teamTag=team; squadTag=3; contractTag=4; assignmentTag=5; }
#endif
    internal ClubLists()
    {
        using var host=Process.GetCurrentProcess();
        Check(host.ProcessName.Equals("fm",StringComparison.OrdinalIgnoreCase) && IntPtr.Size==8,"Only FM27 x64");
        var m=host.Modules.Cast<ProcessModule>().Single(x=>string.Equals(x.ModuleName,"game_plugin.dll",StringComparison.OrdinalIgnoreCase));
        using var stream=File.OpenRead(m.FileName!);
        using var digest=SHA256.Create();
        Check(m.FileVersionInfo.ProductVersion=="27.2.1+2536568" &&
              Convert.ToHexString(digest.ComputeHash(stream))==Digest,"Unrecognised FM27 build");
        long start=m.BaseAddress.ToInt64();
        clubTag=start+0x4e97948; teamTag=start+0x4e9e6b8;
        squadTag=start+0x4ee6638; contractTag=start+0x4cb6e48;
        assignmentTag=start+0x5129d58;
    }

    // Only search the club table part of candidate game data allocations. Keep the
    // addresses only for this load. The actual four families must be contiguous.
    internal long Locate()
    {
        byte[] block=new byte[512*1024];
        byte[] header=BitConverter.GetBytes(clubTag).Concat(BitConverter.GetBytes(724))
            .Concat(BitConverter.GetBytes(1135)).ToArray();
        long result=0;
        for(long a=65536;VirtualQuery(a,out var r,48)==48 && r.Size>0 && r.Start+r.Size>a;a=r.Start+r.Size) {
            if(r.State!=0x1000 || r.Type!=0x20000 || r.Protection!=4) continue;
            long lo=r.Start;
            long hi=Math.Min(r.Start+r.Size,r.Allocation+11*1024*1024);
            for(long x=lo;x<hi;x+=block.Length) {
                if (x>=r.Allocation+1024*1024 && x+block.Length<r.Allocation+8*1024*1024) continue;
                int count=(int)Math.Min(block.Length,hi-x);
                if (!Copy(x,block,count)) continue;
                int found=block.AsSpan(0,count).IndexOf(header);
                if (found<0 || found%8!=0) continue;
                long candidate=x+found;
                try { Snapshot(candidate); } catch(InvalidOperationException) { continue; }
                Check(result==0,"Ambiguous active club table");
                result=candidate;
            }
        }
        Check(result!=0,"Waiting for test database");
        return result;
    }

    internal Entry[] Snapshot(long inter) {
        if (map!=null && liveClubs!=null) {
            Check(inter==liveClubs[1135],"Career has changed");
            return map.Families.Select(f=>Inspect(f,liveClubs[f.Parent])).ToArray();
        }
        // FM can populate the club table in either direction on load. The neighbour
        // must be Juventus in one direction, then check all four complete families.
        foreach (long stride in new long[]{368,-368}) {
            long juve=inter+3*stride;
            var header=new byte[16];
            if (!Copy(juve,header,16) || L(header,0)!=clubTag || I(header,8)!=727 || I(header,12)!=1139) continue;
            return Family.All.Select(f=>Inspect(f,inter+(f.Row-724)*stride)).ToArray();
        }
        throw new InvalidOperationException("Unrecognised club allocation");
    }
    Entry Inspect(Family f,long club) {
        var b=Read(club,72);
        Check(L(b,0)==clubTag && I(b,8)==f.Row && I(b,12)==f.Parent,"Club identity");
        long first=L(b,24),list=L(b,48);
        Check(L(b,32)-first==8 && L(b,40)==L(b,32) && L(b,56)-list==24 && L(b,64)==L(b,56),"Family size");
        Check(list%8==0 && VirtualQuery(list,out var page,48)==48 && page.State==0x1000 &&
            page.Type==0x20000 && page.Protection==4 && list+24<=page.Start+page.Size,"Club list unavailable");
        long senior=L(Read(first,8),0);
        var cells=Read(list,24);
        long bTeam=L(cells,0),second=L(cells,8),third=L(cells,16);
        bool temporary=I(Read(second,16),8)==f.Allievi;
        var row=new Entry(f,club,list,senior,bTeam,temporary?third:second,temporary?second:third,temporary);
        void Validate(long address,int id,int uid,int age) {
            var team=Read(address,56);
            Check(L(team,0)==teamTag && I(team,8)==id && I(team,12)==uid && team[44]==age,"Team identity "+f.Name);
            long owner=L(team,48);
            var child=Read(owner,16);
            Check(L(child,0)==clubTag && I(child,12)==uid && (id!=f.Senior || owner==club),"Club owner");
        }
        Validate(senior,f.Senior,f.Parent,100);
        Validate(bTeam,f.B,f.BUid,100);
        // The early Inter test used age 100. The normal Primavera uses 20.
        Validate(row.U20,f.Primavera,f.PrimaveraUid,
            f.Parent==1135 && Read(row.U20,45)[44]==100?100:20);
        Validate(row.U18,f.Allievi,f.AllieviUid,18);
        return row;
    }

    IEnumerable<byte[]> Players(long team,bool includeAssignment=false) {
        byte[] v=Read(team+56,16);
        long length=L(v,8)-L(v,0);
        Check(length>=0 && length<=2048 && length%8==0,"Roster size");
        if (length==0) yield break;
        byte[] list=Read(L(v,0),(int)length);
        for (int i=0;i<list.Length;i+=8) {
            long player=L(list,i);
            if (player==0) continue;
            var p=Read(player,0x338);
            if (L(p,0)==squadTag) yield return includeAssignment ? Read(player,832) : p;
        }
    }

    // Include all pre-existing players, regardless of age, contract, loan or
    // registration date. A renewal later in March must not become a new intake.
    internal HashSet<int> RosterIds(IEnumerable<Entry> rows) {
        var seen=new HashSet<int>();
        foreach (var e in rows)
            foreach (long team in new[]{e.First,e.B,e.U20,e.U18})
                foreach (var p in Players(team)) {
                    int id=I(p,0x294);
                    if (id>0) seen.Add(id);
                }
        return seen;
    }

    internal Counts Count(Entry e,int year,IReadOnlySet<int>? before=null)
    {
        int CountIn(long team) {
            var fresh=new HashSet<int>();
            foreach(var p in Players(team)) {
                if (L(p,304)!=team) continue;
                int birth=I(p,0x310)>>16;
                if (birth<year-17 || birth>year-14) continue;
                if (L(p,0x330)==0) continue;
                var c=Read(L(p,0x330),72);
                if (L(c,0)!=contractTag || L(c,16)!=e.First) continue;
                int date=I(c,68);
                if (!Cycle.NewContract(date,year)) continue;
                int id=I(p,0x294);
                if (id<=0 || before?.Contains(id)==true) continue;
                fresh.Add(id);
            }
            return fresh.Count;
        }
        return new Counts(CountIn(e.U18),CountIn(e.U20));
    }

    // Called synchronously only during idle UI, after a fresh four-family validation.
    // Swap the two entries of the existing list. Never change its allocation or size.
    internal Entry[] Exchange(Entry[] rows,int exclude=0,int restoreMask=0)
    {
        bool Current(Entry r)=>Inspect(r.F,r.Club)==r;
        bool Skip(Entry r)=>r.F.Parent==exclude || (restoreMask!=0 &&
            (restoreMask&(1<<Array.FindIndex(Family.All,f=>f.Parent==r.F.Parent)))==0);
        Entry Next(Entry r)=>Skip(r)?r:r.Inverse;
        void Switch(Entry row) {
            if (Skip(row)) return;
            long[] reversed={row.Third,row.Second};
            Marshal.Copy(reversed,0,(IntPtr)(row.List+8),2);
        }
        Check(rows.Select(e=>e.F).SequenceEqual(map?.Families??Family.All) &&
              rows.Select(e=>e.List).Distinct().Count()==4 &&
              (exclude==0 || rows.Any(e=>e.F.Parent==exclude && !e.Temporary)) &&
              (restoreMask==0 ? rows.Where(e=>e.F.Parent!=exclude).Select(e=>e.Temporary).Distinct().Count()==1 :
                Cycle.Dynamic && restoreMask is >=1 and <=15 &&
                (restoreMask & ~Cycle.Mask(rows.Select(e=>e.Temporary)))==0),"Inconsistent input");
        Cycle.Apply(rows,Current,Switch,r=>Current(Next(r)));
        return rows.Select(Next).ToArray();
    }
}
