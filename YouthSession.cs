namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    // Resolve the per-career profile even when the holiday starts in June.
    string? YouthProfile() {
        try {
            var flag=Path.Combine(juneFolder,"rose-096.test");
            if (!ReviewRun.Regular(flag) || new FileInfo(flag).Length>16)return null;
            var mode=File.ReadAllText(flag).Trim();
            if (mode is not ("preview" or "moves" or "follow"))return null;
            if (mode=="follow" && selected is >=0)return null;
            return mode;
        } catch(IOException) {return null;}
        catch(UnauthorizedAccessException) {return null;}
    }
    string? YouthMode(bool checkReceipt=true) {
        if(YouthBalance.Checkpoint(day) is not {} slot || YouthProfile() is not {} mode)return null;
        return checkReceipt && File.Exists(YouthRecord(slot,mode))?null:mode;
    }
    string YouthRecord(string slot,string mode) {
        slot=YouthReturns.Slot(slot,mode,day);
        return Path.Combine(juneFolder,$"U18-{slot}-{mode}.tsv");
    }

    void ReviewYouthTeams(ReviewRun review,JunePlayer[] rows,int protect,int actor,int session,
                          string mode,Func<bool> current,YouthSnapshot? evidence=null) {
        var stamp=day;
        if (YouthBalance.Checkpoint(day) is not {} slot || YouthMode()!=mode || !current() ||
            actor<=0 || session<=0 || db==null || channel==null)return;
        if(evidence==null) {
            if(day!=review.Day)return;
        } else if(mode!="follow" || rows.Length!=0 || !YouthBalance.Recent(review.Day,day) ||
                  split?.Task!=HolidayTask.YouthReview)return;
        var snap=evidence??review.Youth();
        snap.CheckCalendar(review.Scope);
        var excluded=rows.SelectMany(r=>new[]{r.Id,r.Keep1,r.Keep2,r.Keep3}).ToHashSet();
        excluded.UnionWith(JuneReview.AlreadySent(juneFolder,day));
        var plans=YouthBalance.Plan(snap,day,protect,excluded);
        if (plans.Length==0)return;
        var wanted=plans.Where(x=>x.Moves.Length>0).ToDictionary(x=>x.Family.Club.Parent,x=>x.Family.Club);

        // In the unemployed test the FM action queue accepted requests but
        // left all 10 keepers in place. Never use that queue for this job.
        bool local=mode is "moves" or "follow";
        if(local && protect!=-1)return;
        var participating=plans.ToDictionary(x=>x.Family.Club.Parent,x=>x.Family.Club);
        var schools=local && (wanted.Count>0 || mode=="follow")?db.Schools(calendar:participating):null;
        if(local && schools!=null && schools.Any(kv=>snap.Families[kv.Key].Teams.Any(t=>
            !kv.Value.Sides.TryGetValue(t.Key,out var side) || side.Id!=t.Value)))
            throw new InvalidDataException("Mismatched youth group");
        bool Safe()=>local && current() && day==stamp && selected is null or <0 &&
            managerKnown && job!=Job.Country && career && trip==null && Idle() &&
            !File.Exists(StopFile) && CareerMap.ValidLocalName(approved) && liveHuman==actor && sessionId==session;
        if (YouthMode()!=mode || !current() || local && !Safe())return;
        var batch=new List<Promotion>();
        var deferred=new HashSet<int>();
        var held=new HashSet<int>();
        using var ledger=new StreamWriter(new FileStream(YouthRecord(slot,mode),
            FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        ledger.WriteLine($"YIR96\t{day:yyyyMMdd}\t{review.Hash}\t{protect}\t{mode}");
        if(mode=="preview") {
            try {
                var hints=review.PreviewIntake(snap,protect);
                foreach(var h in hints)ledger.WriteLine(h.Line);
                Log.LogInfo($"U18 intake preview only, hypothetical fallback slots={hints.Length}.");
            } catch(Exception e) {Warn("U18 intake preview omitted: "+e.Message);}
        }
        foreach(var plan in plans) {
            var f=plan.Family;
            var a=f.Club;
            ledger.WriteLine($"CLUB\t{a.Parent}\t{plan.Overage}\t{plan.Status}\t{plan.IntakeYear}");
            foreach(var m in plan.Moves)ledger.WriteLine($"PLAN\t{a.Parent}\t{m.Player.Id}\t{m.Player.Current}\t{m.Destination}");
            if (schools==null || plan.Moves.Length==0)continue;
            if (!Safe())throw new InvalidDataException("Youth context changed");
            if (!schools.TryGetValue(a.Parent,out var school)) {
                deferred.Add(a.Parent);
                ledger.WriteLine($"DEFER\t{a.Parent}\t0\tmissing-team");
                continue;
            }
            if (JuneReview.InScope(a,protect) || f.Teams.Any(kv=>
                !school.Sides.TryGetValue(kv.Key,out var side) || kv.Value!=side.Id) ||
                school.Sides.Values.Any(v=>v.Id==selected))
                throw new InvalidDataException("Youth club identity changed");
            var live=db.Members(school);
            var eligible=YouthBalance.HoldDateConflicts(plan,day,actor,live,excluded);
            foreach(var m in plan.Moves.Except(eligible.Moves)) {
                var p=m.Player;
                var r=live.Single(x=>x.Unique==p.Id);
                if(!held.Add(p.Id))throw new InvalidDataException("Duplicate youth hold");
                ledger.WriteLine($"HOLD\t{a.Parent}\t{p.Id}\tcontract-dates\t{p.Start:yyyyMMdd}\t{p.End:yyyyMMdd}\t{r.Start:yyyyMMdd}\t{r.End:yyyyMMdd}");
            }
            var club=YouthBalance.CompleteClub(snap,eligible,day,actor,live,excluded,out var reason);
            foreach(var m in club) {
                var issue=db.MissingYouthTarget(school,m.Destination);
                if(issue.Length==0)issue=db.MissingYouthAssignment(school,m.Player);
                if(issue.Length==0)continue;
                reason=$"{m.Player.Unique}\t{issue}";
                break;
            }
            if (reason.Length!=0) {
                deferred.Add(a.Parent);
                ledger.WriteLine($"DEFER\t{a.Parent}\t{reason}");
                foreach(var m in plan.Moves) {
                    var p=m.Player;
                    var match=live.Where(r=>r.Unique==p.Id).ToArray();
                    ledger.WriteLine($"CHECK\t{a.Parent}\t{p.Id}\t{match.Length}\t{match.Length==1 && p.Matches(match[0])}");
                    if(match is [var r] && !p.Matches(r))ledger.WriteLine($"DETAIL\t{p.Id}\t{r.Parent}\t{r.Current}\t{r.Birth:yyyyMMdd}\t{r.Start:yyyyMMdd}\t{r.End:yyyyMMdd}");
                }
                continue;
            }
            batch.AddRange(club);
        }
        if(local && batch.Count>0 && schools!=null) {
            foreach(int id in deferred)schools.Remove(id);
            if (!Safe() || wanted.Keys.Any(id=>!deferred.Contains(id) && !schools.ContainsKey(id)) ||
                batch.Count!=plans.Where(p=>!deferred.Contains(p.Family.Club.Parent))
                    .Sum(p=>p.Moves.Count(x=>!held.Contains(x.Player.Id))))
                throw new InvalidDataException("Incomplete idle plan. No changes.");
            int resized=ClubLists.FitYouth(batch,
                moves=>db.ApplyYouth(day,schools,moves,Safe,snap,actor,excluded),
                (parent,reason)=>{
                    if(!schools.Remove(parent) || !deferred.Add(parent))throw new InvalidDataException("Duplicate capacity hold");
                    ledger.WriteLine($"DEFER\t{parent}\t0\tcapacity");
                    Log.LogInfo("U18 deferred "+reason);
                });
            foreach(var m in batch)
                ledger.WriteLine($"ASSIGNED\t{m.Player.Parent}\t{m.Player.Unique}\t{m.Player.Current}\t{m.Destination}");
            Log.LogInfo($"U18 verified live={batch.Count} rearranged={resized}. Verify persistence in FM.");
        }
        ledger.WriteLine($"END\t{batch.Count}");
        if(mode=="follow" && Safe() && schools!=null) {
            foreach(int id in deferred)schools.Remove(id);
            StartReturnWatch(snap,schools,batch,excluded,day,actor,session);
        }
        Log.LogInfo($"U18 {mode} plans={plans.Sum(x=>x.Moves.Length)} assigned={batch.Count} deferredClubs={deferred.Count} held={held.Count} "+
            $"unfilled={plans.Count(x=>x.IntakeYear>0)}. Verify arrivals on the next save.");
    }
}
