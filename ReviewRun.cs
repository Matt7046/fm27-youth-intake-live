using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace ColorsDev.FM27.YouthIntakeLive;

// The reader gets its own immutable input copy, never the active FM save.
// Its only output used by the game is a bounded table of statistical evidence.
internal sealed class ReviewRun : IDisposable {
    readonly Process process;
    readonly Task<string> readerError;
    readonly bool academyOnly,transientInput,summer;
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
    internal static string Family(string registered,string identity,bool localAlias=false) {
        if (!(localAlias?CareerMap.ValidLocalName(registered):CareerMap.ValidName(registered)) ||
            identity.Length!=16 || !identity.All(Uri.IsHexDigit)
            || identity.All(c=>c=='0'))throw new InvalidDataException("Unknown career");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            registered.ToUpperInvariant()+"\n"+identity)))[..24];
    }
    internal ReviewRun(string exe,string expected,string root,string file,DateTime day,string identity,int employer,bool youth=false,bool spring=false,bool transientInput=false,bool summer=false) {
        academyOnly=spring;
        this.summer=summer;
        if (summer && !spring)throw new ArgumentException("A summer reference cannot authorize contract reviews");
        this.transientInput=transientInput;
        if ((spring ? !youth || day<new DateTime(2026,8,1) || day.Year>2400 : !JuneReview.Due(day)) || !Trusted(exe,expected) || !Regular(file) ||
            !CareerMap.ValidLocalName(Path.GetFileName(file)))throw new InvalidDataException("June reader unavailable");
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
            WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardError=true
        };
        start.ArgumentList.Add(backup);
        start.ArgumentList.Add(day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
        start.ArgumentList.Add(folder);
        start.ArgumentList.Add(Hash);
        if (youth)start.ArgumentList.Add(summer?"--summer":spring?"--spring":"--youth");
        process=Process.Start(start)??throw new InvalidOperationException("Could not start YILReview");
        readerError=process.StandardError.ReadToEndAsync();
    }
    internal Dictionary<int,Academy> Scope {get; private set;}=new();
    internal bool WaitForResult(int ms)=>process.WaitForExit(ms);
    internal bool Pending=>!process.HasExited;
    internal JunePlayer[] Result() {
        if(academyOnly)throw new InvalidDataException("A spring calendar cannot authorize a contract action");
        return Validate();
    }
    internal IntakeObservation Spring() {
        if(!academyOnly)throw new InvalidDataException("Not a spring calendar");
        Validate();
        return Observation();
    }
    JunePlayer[] Validate() {
        var complete=Path.Combine(folder,"complete");
        var table=Path.Combine(folder,Day.ToString("yyyyMMdd")+".tsv");
        var teams=Path.Combine(folder,"teams.tsv");
        if (Pending)throw new InvalidDataException("Review is still running");
        if (process.ExitCode!=0) {
            var message=readerError.GetAwaiter().GetResult().Trim();
            if (message.Length>240)message=message[..240];
            throw new InvalidDataException($"Reader exited with code {process.ExitCode}. {message}");
        }
        if (!Regular(complete) || new FileInfo(complete).Length!=128 ||
            !Regular(teams) || new FileInfo(teams).Length>60000 ||
            !Regular(table) || new FileInfo(table).Length>6000000 || Digest(table)+Digest(teams)!=File.ReadAllText(complete) ||
            !Regular(Source) || !Regular(backup) || Digest(Source)!=Hash || Digest(backup)!=Hash)
            throw new InvalidDataException("Incomplete review or changed save");
        if(academyOnly && File.ReadAllText(table)!=$"YIL16S\t{Day:yyyyMMdd}\t{Hash}\nEND\t0\n")
            throw new InvalidDataException("Unexpected contract evidence in spring review");
        var rows=academyOnly ? Array.Empty<JunePlayer>() : JuneReview.Read(table,Day,Hash);
        if (rows.Length>4000 || rows.Select(x=>x.Id).Distinct().Count()!=rows.Length)
            throw new InvalidDataException("Unexpected review volume or duplicate player");
        Scope=JuneReview.ReadTeams(teams,rows);
        return rows;
    }
    internal IntakeObservation Observation() {
        var snap=Youth();
        snap.CheckCalendar(Scope);
        return IntakeObservation.Read(folder,Day,Hash,snap);
    }
    internal IntakeRatings Technical()=>IntakeRatings.Read(Observation(),folder,Hash);
    internal YouthSnapshot Youth()=>YouthSnapshot.Read(folder,Day,Hash,allowPartial:summer);
    // Only the registered career's own validated observations are eligible.
    // The marker is written after the companion and calendar checks, never
    // inferred from a similar filename in another user's games directory.
    internal IntakeHint[] PreviewIntake(YouthSnapshot snap,int protect) {
        var now=IntakeObservation.Read(folder,Day,Hash,snap);
        string here=Path.GetDirectoryName(backup)!;
        string root=Path.GetDirectoryName(here)!;
        var current=SaveSummary.Load(backup,out var career);
        using (File.Open(Path.Combine(here,"keeper.preview"),FileMode.CreateNew,FileAccess.Write)) {}
        if(Day.Month is <3 or >5)return Array.Empty<IntakeHint>();
        foreach(string other in Directory.EnumerateDirectories(root,"????????-????????????")
                                             .OrderByDescending(x=>x,StringComparer.Ordinal)) {
            var name=Path.GetFileName(other);
            if(name.Length!=21 || !name[9..].All(Uri.IsHexDigit) ||
               !DateTime.TryParseExact(name[..8],"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,
                   System.Globalization.DateTimeStyles.None,out var date) ||
               date>=Day || YouthBalance.Season(date)!=YouthBalance.Season(Day) ||
               (File.GetAttributes(other)&FileAttributes.ReparsePoint)!=0 ||
               !Regular(Path.Combine(other,"keeper.preview")))continue;
            var previous=Path.Combine(other,"review");
            if((File.GetAttributes(previous)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Invalid intake directory");
            var earlier=IntakeObservation.FromReview(previous,Path.Combine(other,"YIL - backup.fm"),career,current.Club);
            if(earlier.Day!=date)throw new InvalidDataException("Different observation day");
            return now.Preview(earlier,protect);
        }
        return Array.Empty<IntakeHint>();
    }
    public void Dispose() {
        try {
            if (transientInput && process.HasExited && Regular(backup))
                File.Delete(backup);
        } catch (IOException) {
            // The archive remains available if another reader is using the copy.
        } catch (UnauthorizedAccessException) {
            // The completed review is still valid when its input cannot be removed.
        } finally {
            process.Dispose();
        }
    }
}
