using System.Text.Json;

namespace ColorsDev.FM27.YouthIntakeLive;

// Persist the inputs of the verified live comparison, without game addresses.
// Keep the reader's PA samples so reopening does not drop the calibration.
internal sealed record JulyReference(string Career, int Employer, DateTime Observed,
    DateTime Calendar, YouthFamily[] Families, int[] Known, Dictionary<int,int> Potentials,bool Partial=false) {
    internal static bool BeforeIntake(DateTime date) => date.Year>=2027 &&
        date.Month==7 && date.Day is >=10 and <=14;

    internal bool Matches(string career,int employer,DateTime loaded,DateTime today) =>
        Career==career && CareerMap.SameEmployer(Employer,employer) && BeforeIntake(Observed) &&
        loaded>=Observed && loaded<=today && Observed.Year==today.Year &&
        Calendar>=new DateTime(today.Year,4,1) && Calendar<=Observed &&
        (today.Month==7 || IntakeRouting.IsRunDate(today)) &&
        Families!=null && Known is {Length:>=1000 and <=1000000} &&
        Families.All(f=>f?.Club is {Parent:>0,U18:>0} a && f.Teams!=null &&
            f.Teams.ContainsKey(a.Parent) && f.Teams.ContainsKey(a.U18)) &&
        Families.Select(f=>f.Club.Parent).Distinct().Count()==Families.Length &&
        YouthSnapshot.ValidCoverage(Families.Length,
            Families.Any(f=>f.Club.Parent==YouthBalance.SanMarinoAcademy),Partial) &&
        Known.All(id=>id>0) && Known.Distinct().Count()==Known.Length &&
        Potentials is {Count:>=1000 and <=30000} &&
        Potentials.All(p=>p.Key>0 && p.Value is >=1 and <=200);

    internal static JulyReference? Read(string path) {
        if (!ReviewRun.Regular(path))return null;
        if (new FileInfo(path).Length>12_000_000)throw new InvalidDataException("Oversized July reference");
        using var stream=File.OpenRead(path);
        return JsonSerializer.Deserialize<JulyReference>(stream) ??
            throw new InvalidDataException("Incomplete July reference");
    }

    internal void Write(string path) {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using (var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                JsonSerializer.Serialize(stream,this);
            File.Move(pending,path,true);
        } finally {
            File.Delete(pending);
        }
    }
}
