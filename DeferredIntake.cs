using System.Text.Json;

namespace ColorsDev.FM27.YouthIntakeLive;

internal sealed record DeferredIntake(string Career,int Employer,DateTime Observed,Registration[] Players) {
    internal bool Matches(string career,int employer,DateTime loaded,DateTime today) =>
        Career==career && CareerMap.SameEmployer(Employer,employer) && IntakeRouting.IsRunDate(Observed) &&
        loaded>=Observed && loaded<=today && Observed.Year==today.Year &&
        IntakeRouting.CanRecheck(today) && Players is {Length:<=160} &&
        Players.Select(p=>p.Unique).Distinct().Count()==Players.Length &&
        Players.All(p=>p.Attached && p.Unique>0 && p.Current==p.Parent &&
            Academy.All.Any(a=>a.Parent==p.Parent) &&
            p.Start>=new DateTime(today.Year,7,15) && p.Start<=new DateTime(today.Year,7,17) &&
            p.End>Observed && p.Birth>=Graduation.AllieviFrom(today.Year) && p.Birth<=Observed.AddYears(-14));

    internal static DeferredIntake? Read(string path) {
        if (!ReviewRun.Regular(path))return null;
        if (new FileInfo(path).Length>64_000)throw new InvalidDataException("Oversized deferred intake file");
        using var stream=File.OpenRead(path);
        return JsonSerializer.Deserialize<DeferredIntake>(stream);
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
