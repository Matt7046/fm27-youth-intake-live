using BepInEx;
using Record=SI.Core.Record;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    static string AliasFolder=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.SaveAs");
    sealed record SavedBranch(string Name,DateTime Began,DateTime PreviousWrite,DateTime Day,int? Actor,int? Session);
    SavedBranch? savedBranch;
    bool careerPaused,saveAsUnverified;
    string CareerPauseFile=>Path.Combine(juneFolder,"paused");

    static SaveRotation? ResolveSavedBranch(List<string> names) {
        if(!Directory.Exists(AliasFolder))return null;
        var candidates=Directory.EnumerateFiles(AliasFolder,"*.fm.id").Take(512)
            .Select(path=>Path.GetFileNameWithoutExtension(path));
        var rotation=SaveRotation.Resolve(candidates,names,Games,localAliases:true);
        if(rotation is not {} branch)return null;
        var proof=Path.Combine(AliasFolder,branch.Registered+".id");
        var file=Path.Combine(Games,branch.FileName);
        if(!ReviewRun.Regular(proof) || new FileInfo(proof).Length!=16 || !ReviewRun.Regular(file))
            throw new InvalidDataException("Save As registration is incomplete");
        SaveSummary.Load(file,out var identity);
        if(File.ReadAllText(proof)!=identity)throw new InvalidDataException("Save As file belongs to another career");
        return branch;
    }

    static string? SavedBranchName(Record record) {
        if(record==null || !record.ContainsKey(SaveTitle) || !record.ContainsKey(Folder) ||
            !record.ContainsKey(Extension))return null;
        string? Read(uint key)=>record[key]?.DataType?.Name=="String"?record[key].AsString():null;
        var title=Read(SaveTitle);
        var folder=Read(Folder);
        if(string.IsNullOrWhiteSpace(title) || folder==null || Read(Extension) is not ("" or ".fm") ||
           folder!="" && (!Path.IsPathFullyQualified(folder) ||
             !string.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar),
                 Games.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)))return null;
        var name=title.EndsWith(".fm",StringComparison.OrdinalIgnoreCase)?title:title+".fm";
        return CareerMap.ValidLocalName(name) &&
            !name.StartsWith("last save overwrite backup",StringComparison.OrdinalIgnoreCase)?name:null;
    }

    void CaptureSavedBranch(Record record) {
        if(!career || juneSlot==null || blocked || checkRecovery || season.Active || active!=null ||
            !VerifiedCareerContext() || File.Exists(StopFile))return;
        var name=SavedBranchName(record);
        if(name==null || SaveRotation.Slots(approved).Any(slot=>Cycle.MatchesFile(slot.FileName,name)) ||
            string.Equals(savedBranch?.Name,name,StringComparison.OrdinalIgnoreCase))return;
        var path=Path.Combine(Games,name);
        savedBranch=new(name,DateTime.UtcNow,File.GetLastWriteTimeUtc(path),day,liveHuman,sessionId);
        Log.LogInfo("CAREER waiting for the new local save.");
    }

    void CompleteSavedBranch() {
        if(savedBranch is not {} branch)return;
        if(DateTime.UtcNow-branch.Began>TimeSpan.FromMinutes(2) || branch.Day!=day ||
            branch.Actor!=liveHuman || branch.Session!=sessionId || !VerifiedCareerContext()) {
            savedBranch=null;
            juneSession=false;
            saveAsUnverified=true;
            Warn("CAREER new save was not verified. Reopen it before activating YIL.");
            return;
        }
        if(!Idle())return;
        var file=Path.Combine(Games,branch.Name);
        if(!ReviewRun.Regular(file))return;
        var written=File.GetLastWriteTimeUtc(file);
        if(written<=branch.PreviousWrite || written<branch.Began.AddSeconds(-1))return;
        SaveSummary summary;
        string identity;
        try {summary=SaveSummary.Load(file,out identity);}
        catch(IOException) {return;}
        if(identity!=juneId || summary.Date!=day || season.Career?.Matches(summary,selected)!=true ||
           !VerifySetupJob(summary) || written!=File.GetLastWriteTimeUtc(file))
            throw new InvalidDataException("New save does not match the live career");

        var folder=Path.Combine(Paths.ConfigPath,"YouthIntakeLive.June",ReviewRun.Family(branch.Name,juneId,localAlias:true));
        if(File.Exists(CareersFile) && SaveRotation.Resolve(File.ReadLines(CareersFile).Take(128),
            new[]{branch.Name},Games) is {} owner &&
            (owner.Slot!=1 || !string.Equals(owner.Registered,branch.Name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("New save is a rotation slot of another career");
        Directory.CreateDirectory(AliasFolder);
        var proof=Path.Combine(AliasFolder,branch.Name+".id");
        if(File.Exists(proof) && (!ReviewRun.Regular(proof) || File.ReadAllText(proof)!=identity))
            throw new InvalidDataException("New filename is already registered to another career");
        Directory.CreateDirectory(folder);
        SetCareerPauseFile(Path.Combine(folder,"paused"),careerPaused);
        CopyIntakeEvidence(folder,summary);
        if(!File.Exists(proof)) {
            var temp=proof+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(temp,identity);
                File.Move(temp,proof);
            } finally {File.Delete(temp);}
        }
        approved=branch.Name;
        initial=summary;
        juneSlot=new(branch.Name,branch.Name,1);
        juneFolder=folder;
        juneSnapshotWritten=written;
        juneLoaded=branch.Began;
        juneSession=true;
        saveAsUnverified=false;
        savedBranch=null;
        Log.LogInfo("CAREER new local save verified. YIL "+(careerPaused?"paused.":"active."));
    }

    void CopyIntakeEvidence(string destination,SaveSummary saved) {
        try {
            var referenceName=$"july-reference-{saved.Date.Year}.json";
            var referenceDestination=Path.Combine(destination,referenceName);
            if(!File.Exists(referenceDestination)) {
                var reference=JulyReference.Read(Path.Combine(juneFolder,referenceName));
                if(reference?.Matches(juneId,saved.Club,saved.Date,saved.Date)==true)
                    reference.Write(referenceDestination);
            }
            var deferredName=$"july-deferred-{saved.Date.Year}.json";
            var deferredDestination=Path.Combine(destination,deferredName);
            if(!File.Exists(deferredDestination)) {
                var deferred=DeferredIntake.Read(Path.Combine(juneFolder,deferredName));
                if(deferred?.Matches(juneId,saved.Club,saved.Date,saved.Date)==true)
                    deferred.Write(deferredDestination);
            }
        } catch(Exception error) when(error is IOException or UnauthorizedAccessException or
            InvalidDataException or System.Text.Json.JsonException) {
            Warn("CAREER intake evidence could not be carried to the new save. "+error.Message);
        }
    }

    static void SetCareerPauseFile(string file,bool pause) {
        if(pause) {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var marker=File.Open(file,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read);
        } else if(File.Exists(file))File.Delete(file);
    }
}
