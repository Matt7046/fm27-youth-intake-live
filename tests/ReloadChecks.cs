using ColorsDev.FM27.YouthIntakeLive;

internal static class ReloadChecks {
    internal static void Run(Action<bool,string> expect) {
        expect(ReloadCheck.ForLoad(false,false)==null && ReloadCheck.ForLoad(false,true)==null,
            "Unregistered saves have no activation message");
        expect(ReloadCheck.ForLoad(true,true)==null,"Disabled plugin has no activation message");
        string temp=Directory.CreateTempSubdirectory("YIL-initial-").FullName;
        try {
            var resigned=new SaveSummary(new DateTime(2026,7,27),-1);
            expect(FirstSave.MatchesJob(resigned,Job.Club,true,null,true),"first save after resignation with stale club event");
            expect(!FirstSave.MatchesJob(resigned,Job.Club,true,null,false),"no stale job fallback without both blank fields");
            expect(!FirstSave.MatchesJob(resigned,Job.Club,false,null,true),"unknown live team cannot activate");
            expect(!FirstSave.MatchesJob(resigned,Job.Club,true,102,true),"live team contradicts resignation");
            expect(!FirstSave.MatchesJob(resigned,Job.Country,true,null,true),"national job cannot activate as unemployed");
            FirstSave? Candidate(params string[] args)=>FirstSave.Resolve(temp,args);
            var backup=Path.Combine(temp,"last save overwrite backup.fm");
            File.WriteAllText(backup,"test source");
            var registrations=Path.Combine(temp,"loaded-registry");
            var fork=FirstSave.FromLoaded(temp,"last save overwrite backup",".fm","",registrations)!;
            File.WriteAllLines(registrations,new[]{"YIL - Backup FM (v02).fm"});
            var second=FirstSave.FromLoaded(temp,backup,".fm",temp,registrations);
            expect(fork.Source==backup && fork.Name=="YIL - Backup FM.fm" &&
                   !fork.Unused(registrations) && second?.Name=="YIL - Backup FM 2.fm",
                "FM backup gets a distinct YIL base name and never reuses a reserved rotation");
            expect(FirstSave.FromLoaded(temp,"last save overwrite backup",".fm","cloud",registrations)==null &&
                   FirstSave.FromLoaded(temp,"../last save overwrite backup",".fm","",registrations)==null &&
                   FirstSave.FromLoaded(temp,"YIL - Backup FM",".fm","",registrations)==null,
                "load offers only for an unregistered local original");
            var file=Candidate("L'anno 1 & 2.fm")!;
            expect(FirstSave.FromTitle(temp,"L'anno 1 & 2","","")==file,"First save uses the title before FM creates the file");
            foreach(string title in new[]{"","../escape","A.fm","YIL - existing","A (v02)","A (v03)","A."," A"})
                expect(FirstSave.FromTitle(temp,title,"","")==null,"Unsafe or ambiguous initial title "+title);
            expect(FirstSave.FromTitle(temp,"A","B.fm","")==null && FirstSave.FromTitle(temp,"A","","cloud")==null,
                "A previous filename or another folder is not a new local save");
            expect(file.Name=="YIL - L'anno 1 & 2.fm" && file.Unused(Path.Combine(temp,"registry")),
                "Original with spaces resolves to one new family");
            expect(Candidate("a.fm",Path.Combine(temp,"a.fm"))!=null && Candidate("a.fm","b.fm")==null,
                "Names require exactly one local career");
            expect(Candidate("../bad.fm")==null && Candidate("YIL - abc.fm")==null && Candidate("a (v03).fm")==null &&
                Candidate("a.fm.tmp")==null && Candidate("last save overwrite backup.fm")==null,
                "Never offer paths outside games, existing YIL files, rotations or backups");
            File.WriteAllText(Path.Combine(temp,"YIL - L'anno 1 & 2 (v02).fm"),"sample");
            expect(!file.Unused(Path.Combine(temp,"registry")),"Rotation cannot be overwritten");
            var reg=Path.Combine(temp,"registry");
            File.WriteAllText(reg,"YIL - A.fm");
            expect(!Candidate("a.fm")!.Unused(reg),"Orphan registration cannot be reused");
            var ps=Path.Combine(temp,"setup.ps1");
            File.WriteAllText(ps,"# test");
            var cmd=file.Prepare(ps,ReviewRun.Digest(ps),temp);
            expect(!cmd.UseShellExecute && cmd.ArgumentList.Count(a=>a==file.Source)==1 &&
                cmd.ArgumentList.Last()=="-SoloNuova","Pass the original as one argument without shell expansion");
        } finally {Directory.Delete(temp,true);}
        var gate=ReloadCheck.ForLoad(true,false)!;
        expect(gate is { Started:false,Result:null },"First load has a fresh activation dialog");
        expect(!gate.Due(0,false) && !gate.Started,"Reload while busy does not start clock");
        expect(!gate.Due(10000,true) && gate.Started,"Reload starts before verification");
        expect(!gate.Due(11799,true) && !gate.Reading,"Reload waits for steady context");
        expect(!gate.Due(11800,false) && !gate.Due(11801,true) && !gate.Due(13600,true),
            "Reload resets idle clock if manager not stable");
        expect(gate.Due(13601,true) && gate.Reading,"Reload exactly one verification");
        expect(!gate.Due(13602,true) && !gate.Due(14900,true),"Reload cannot re-enter");
        gate.Finish(true,37,78,true);
        expect(gate.Result!.Contains("37") && gate.Result.Contains("78") && !gate.Pending,
            "Reload success before OK, no expiry while waiting for OK");
        expect(!gate.Due(30000,true) && !gate.Due(31000,false) && !gate.Due(40000,true),
            "OK and Continue never run the scan again");
        var before=gate.Result;
        gate.Finish(false,0,0,false);
        expect(before==gate.Result,"Result is final for this session");
        foreach(var (ok,clubs,youth) in new[]{(false,37,78),(true,36,78),(true,37,77),(true,37,79),(true,0,0)}) {
            var invalid=new ReloadCheck();
            invalid.Due(0,true);
            invalid.Due(ReloadCheck.SettleMs,true);
            invalid.Finish(ok,clubs,youth,true);
            expect(invalid.Result==ReloadCheck.Failed && !invalid.Due(5000,true),
                $"Reload fail closed {ok} {clubs}/{youth}");
        }
        var slow=new ReloadCheck();
        slow.Due(0,true);
        slow.Due(100,false);
        expect(!slow.Due(45000,false) && slow.Pending && !slow.Reading,
            "An interruption in FM processing does not permanently deactivate YIL");
        expect(!slow.Due(45001,true) && !slow.Due(46800,true) && slow.Due(46801,true),
            "Reload retries once the next idle interval is stable");
        slow.Finish(true,37,78,true);
        expect(slow.Result!.Contains("37") && !slow.Pending,"Delayed verification still activates the career");
        var next=ReloadCheck.ForLoad(true,false)!;
        expect(!ReferenceEquals(next,gate) && !next.Started && next.Result==null,"Reload has its own dialog");
        next.Due(0,true);
        expect(next.Due(ReloadCheck.SettleMs,true) && next.Result==null,"Next load has an independent verification");
        next.Finish(true,37,78,false);
        expect(next.Result!.Contains("giugno disattivato"),"Notice discloses June feature status");
    }
}
