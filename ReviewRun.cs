using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace ColorsDev.FM27.YouthIntakeLive;

// The reader gets its own immutable input copy, never the active FM save.
// Its only output used by the game is a bounded table of statistical evidence.
internal sealed class ReviewRun : IDisposable {
    readonly Process process;
    readonly string folder,backup;
    internal readonly string Source,Hash;
    internal readonly DateTime Day;
    internal static string Digest(string file) {
        using var s=File.OpenRead(file);
        using var sha=SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(s));
    }
    internal static bool Regular(string path)=>File.Exists(path) &&
        (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0;
    internal static bool Trusted(string path,string expected)=>expected.Length==64 &&
        Path.IsPathFullyQualified(path) && Regular(path) && Digest(path)==expected;
    internal static string Family(string registered,string identity) {
        if (!CareerMap.ValidName(registered) || identity.Length!=16 || !identity.All(Uri.IsHexDigit)
            || identity.All(c=>c=='0'))throw new InvalidDataException("Unknown career");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            registered.ToUpperInvariant()+"\n"+identity)))[..24];
    }
    internal ReviewRun(string exe,string expected,string root,string file,DateTime day,string identity,int employer) {
        if (!JuneReview.Due(day) || !Trusted(exe,expected) || !Regular(file) ||
            !CareerMap.ValidName(Path.GetFileName(file)))throw new InvalidDataException("June reader unavailable");
        var save=SaveSummary.Load(file,out var id);
        if (save.Date!=day || id!=identity || save.Club!=employer)
            throw new InvalidDataException("Wrong save, date or job");
        Source=file;
        Day=day;
        var run=Path.Combine(root,day.ToString("yyyyMMdd")+"-"+Guid.NewGuid().ToString("N")[..12]);
        folder=Path.Combine(run,"review");
        Directory.CreateDirectory(folder);
        backup=Path.Combine(run,"YIL - backup.fm");
        File.Copy(Source,backup,false);
        Hash=Digest(backup);
        if (SaveSummary.Load(backup,out var other)!=save || id!=other || Hash!=Digest(Source))
            throw new InvalidDataException("The save changed during review");
        var start=new ProcessStartInfo(exe) {
            WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true,
            WindowStyle=ProcessWindowStyle.Hidden
        };
        start.ArgumentList.Add(backup);
        start.ArgumentList.Add(day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
        start.ArgumentList.Add(folder);
        start.ArgumentList.Add(Hash);
        process=Process.Start(start)??throw new InvalidOperationException("Could not start YILReview");
    }
    internal Dictionary<int,Academy> Scope {get; private set;}=new();
    internal bool WaitForResult(int ms)=>process.WaitForExit(ms);
    internal bool Pending=>!process.HasExited;
    internal JunePlayer[] Result() {
        var complete=Path.Combine(folder,"complete");
        var table=Path.Combine(folder,Day.ToString("yyyyMMdd")+".tsv");
        var teams=Path.Combine(folder,"teams.tsv");
        if (Pending || process.ExitCode!=0 || !Regular(complete) || new FileInfo(complete).Length!=128 ||
            !Regular(teams) || new FileInfo(teams).Length>60000 ||
            !Regular(table) || new FileInfo(table).Length>6000000 || Digest(table)+Digest(teams)!=File.ReadAllText(complete) ||
            !Regular(Source) || !Regular(backup) || Digest(Source)!=Hash || Digest(backup)!=Hash)
            throw new InvalidDataException("Incomplete review or changed save");
        var rows=JuneReview.Read(table,Day,Hash);
        if (rows.Length>4000 || rows.Select(x=>x.Id).Distinct().Count()!=rows.Length)
            throw new InvalidDataException("Unexpected review volume or duplicate player");
        Scope=JuneReview.ReadTeams(teams,rows);
        return rows;
    }
    public void Dispose()=>process.Dispose();
}
