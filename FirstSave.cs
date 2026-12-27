using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ColorsDev.FM27.YouthIntakeLive;

// A request from FM can only name a direct child in the local games folder.
// Never derive a command line from the filename. In particular %, &, and
// apostrophes in a career title do not pass through cmd.exe.
internal sealed record FirstSave(string Source,string Destination) {
    internal string Name=>Path.GetFileName(Destination);
    internal static bool MatchesJob(SaveSummary saved,Job job,bool known,int? team,bool blankLiveJob) {
        // FM can clear the live team without emitting another job event after resignation.
        if (saved.Unemployed && job==Job.Club && blankLiveJob && team is null or <0)
            job=Job.Unknown;
        return JuneReview.VerifiedJob(saved,job,known,team);
    }
    internal static FirstSave? FromTitle(string games,string? title,string? selected,string? folder) {
        if(string.IsNullOrWhiteSpace(title) || title!=title.Trim() || selected!="" || folder!="" ||
           title.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || title.EndsWith('.') ||
           title.EndsWith(".fm",StringComparison.OrdinalIgnoreCase))return null;
        return Resolve(games,new[]{title+".fm"});
    }
    internal static FirstSave? Resolve(string games,IEnumerable<string> names) {
        var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var value in names) {
            if(string.IsNullOrWhiteSpace(value) || !value.EndsWith(".fm",StringComparison.OrdinalIgnoreCase))continue;
            var leaf=Path.GetFileName(value);
            if(value!=leaf && (!Path.IsPathFullyQualified(value) ||
                !string.Equals(Path.GetDirectoryName(Path.GetFullPath(value)),games,StringComparison.OrdinalIgnoreCase)))return null;
            if(leaf.StartsWith(CareerMap.Prefix,StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("last save overwrite backup",StringComparison.OrdinalIgnoreCase) ||
                leaf.Trim()!=leaf || Regex.IsMatch(leaf,@" \(v[0-9]{2}\)\.fm$",RegexOptions.IgnoreCase) ||
                !CareerMap.ValidName(CareerMap.Prefix+leaf))return null;
            unique.Add(leaf);
        }
        if(unique.Count!=1)return null;
        string original=Path.Combine(games,unique.Single());
        var target=Path.Combine(games,CareerMap.Prefix+unique.Single());
        return target.Length<=245?new(original,target):null;
    }
    internal static FirstSave? FromLoaded(string games,string? title,string? extension,string? folder,string registry) {
        if (extension!=".fm" || string.IsNullOrWhiteSpace(title) || title!=title.Trim() ||
            folder==null || folder!="" && (!Path.IsPathFullyQualified(folder) ||
                !string.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar),
                    games.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)))return null;
        var name=title.EndsWith(".fm",StringComparison.OrdinalIgnoreCase)?title:title+".fm";
        var leaf=Path.GetFileName(name);
        if (leaf!=name && (!Path.IsPathFullyQualified(name) ||
            !string.Equals(Path.GetDirectoryName(Path.GetFullPath(name)),games,StringComparison.OrdinalIgnoreCase)))return null;
        if (leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            leaf.StartsWith(CareerMap.Prefix,StringComparison.OrdinalIgnoreCase))return null;
        var source=Path.Combine(games,leaf);
        if (!ReviewRun.Regular(source))return null;
        bool backup=leaf.Equals("last save overwrite backup.fm",StringComparison.OrdinalIgnoreCase);
        var original=backup?null:Resolve(games,new[]{leaf});
        if (!backup && original==null)return null;
        var stem=backup?"Backup FM":Path.GetFileNameWithoutExtension(original!.Name)[CareerMap.Prefix.Length..];
        for (int copy=1;copy<=20;copy++) {
            var nameCopy=CareerMap.Prefix+stem+(copy==1?"":$" {copy}")+".fm";
            var target=Path.Combine(games,nameCopy);
            if (!CareerMap.ValidName(nameCopy) || target.Length>245)return null;
            var candidate=new FirstSave(source,target);
            if (candidate.Unused(registry))return candidate;
        }
        return null;
    }

    internal bool Unused(string registry) {
        var slots=SaveRotation.Slots(Name).Select(s=>s.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var slot in slots) {
            var f=Path.Combine(Path.GetDirectoryName(Destination)!,slot);
            if(File.Exists(f)||Directory.Exists(f) || File.Exists(registry+"."+slot+".season"))return false;
        }
        return !File.Exists(registry) || ReviewRun.Regular(registry) &&
            !File.ReadLines(registry).Take(129).Any(n=>slots.Contains(n.Trim()));
    }
    internal ProcessStartInfo Prepare(string script,string digest,string root) {
        if(!ReviewRun.Trusted(script,digest))throw new InvalidDataException("Setup file mismatch");
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe")){
            WorkingDirectory=Path.GetDirectoryName(script)!, UseShellExecute=false, CreateNoWindow=true,
            WindowStyle=ProcessWindowStyle.Hidden
        };
        start.Environment["PSModulePath"]=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","Modules");
        var title=Path.GetFileNameWithoutExtension(Name)[CareerMap.Prefix.Length..];
        foreach(var arg in new[]{"-NoLogo","-NoProfile","-NonInteractive","-ExecutionPolicy","RemoteSigned",
            "-File",script,"-Partita",Source,"-NomeCopia",title,"-BepInEx",root,
            "-CartellaPartite",Path.GetDirectoryName(Source)!,"-SoloNuova"})
            start.ArgumentList.Add(arg);
        return start;
    }
}
