namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    // All references here expire with the current game. No live handles on disk.
    sealed record ReturnWatch(DateTime Began,int Actor,int Session,YouthSnapshot Snapshot,
        Dictionary<int,ClubLists.School> Schools,Dictionary<int,Promotion> Approved,HashSet<int> Excluded) {
        internal DateTime Observed=Began;
        internal long IdleSince;
    }
    ReturnWatch? returnWatch;

    void StartReturnWatch(YouthSnapshot snap,Dictionary<int,ClubLists.School> schools,
        List<Promotion> verified,HashSet<int> excluded,DateTime stamp,int actor,int session) {
        var watch=new Dictionary<int,Promotion>();
        if(returnWatch is {} previous && previous.Actor==actor && previous.Session==session &&
           YouthReturns.Window(previous.Began,stamp)) {
            // Carry forward only players still in the verified destination
            // under the very same contract. No recalls from a third team.
            foreach(var p in snap.Players) {
                if(!previous.Approved.TryGetValue(p.Id,out var prior) || excluded.Contains(p.Id) ||
                   !schools.ContainsKey(p.Parent) || !p.Available(stamp) || p.Current!=prior.Destination ||
                   !p.Matches(prior.Player with {Current=p.Current}))continue;
                var family=snap.Families[p.Parent];
                if(prior.Destination==family.Club.U18 && !YouthReturns.KeeperRoute(family,prior,p,stamp))continue;
                watch.Add(p.Id,prior);
            }
        }
        var byId=snap.Players.Where(p=>p.Id>0).ToDictionary(p=>p.Id);
        foreach(var move in verified) {
            var p=move.Player;
            var family=snap.Families[p.Parent];
            if(YouthReturns.Returned(family,move,p,stamp) ||
               YouthReturns.KeeperRoute(family,move,byId[p.Unique],stamp))
                watch[p.Unique]=move;
        }
        returnWatch=watch.Count==0?null:new(stamp,actor,session,snap,schools,watch,new(excluded));
        if(Cycle.JulyTrial && split?.Task==HolidayTask.YouthReview)
            pendingFollow=YouthReturns.NextFollow(stamp,watch.Count);
        Log.LogInfo($"U18 follow {stamp:yyyy-MM-dd} tracking={watch.Count} keepers={watch.Values.Count(m=>m.Destination==snap.Families[m.Player.Parent].Club.U18)}.");
    }

    void ObserveReturns() {
        if(returnWatch is not {} watch || day==watch.Observed)return;
        if(!YouthReturns.Window(watch.Began,day) || !juneSession || managerChanged ||
           !career || !CareerContext() || selected is >=0 || liveHuman!=watch.Actor ||
           sessionId!=watch.Session || initial?.Unemployed!=true) {
            returnWatch=null;
            return;
        }
        var when=day;
        bool Safe()=>returnWatch==watch && when==day && trip==null && Idle() &&
            (Cycle.JulyTrial ? YouthHolidayEnabled() && CheckTripContext() &&
                JuneReview.VerifiedJob(initial!,job,managerKnown,selected) : JuneContextForDispatch()) && selected is null or <0 &&
            watch.Actor==liveHuman && watch.Session==sessionId && db!=null &&
            YouthMode(false)=="follow" && (Cycle.JulyTrial || JuneReview.Completed(juneFolder,day));
        if(trip!=null || !Idle() || season.Active || checkRecovery) {watch.IdleSince=0;return;}
        long now=Environment.TickCount64;
        if(watch.IdleSince==0) { watch.IdleSince=now;return; }
        if(now-watch.IdleSince<1200)return;
        if(!Safe()){returnWatch=null;return;}
        watch.Observed=when;
        watch.IdleSince=0;
        var batch=new List<Promotion>();
        var schools=watch.Schools;
        var coverage=new HashSet<int>();
        var evidence=watch.Snapshot.Players.ToLookup(x=>x.Parent);
        int keepers=0;
        foreach(var group in watch.Approved.Values.GroupBy(p=>p.Player.Parent)) {
            var school=schools[group.Key];
            var roster=db!.Members(school);
            var live=roster.ToLookup(r=>r.Unique);
            var family=watch.Snapshot.Families[group.Key];
            foreach(var prior in group) {
                var rows=live[prior.Player.Unique];
                if(rows.Count()!=1)continue;
                var player=rows.Single();
                if(db.MissingYouthTarget(school,prior.Destination).Length!=0)continue;
                if(prior.Destination==family.Club.U18) {
                    var proof=YouthReturns.KeeperProof(family,prior,evidence[group.Key].ToArray(),
                        roster,when,watch.Actor,watch.Excluded);
                    if(proof.Length==0 || db.MissingYouthAssignment(school,player).Length!=0)continue;
                    coverage.UnionWith(proof);
                    keepers++;
                } else if(!YouthReturns.Returned(family,prior,player,when) ||
                   db.MissingYouthAssignment(school,player).Length!=0)continue;
                batch.Add(prior);
            }
        }
        if(batch.Count==0)return;
        if(!Safe())return;
        // The source can be the destination in a newer snapshot. Reconstruct
        // only verified returns, check the full live roster again in ApplyYouth.
        var byId=batch.ToDictionary(m=>m.Player.Unique);
        var snap=watch.Snapshot;
        var projected=snap.Players.Select(p=>byId.TryGetValue(p.Id,out var m)
            ? p with {Current=m.Player.Current}:p).ToArray();
        var blockedIds=projected.Where(p=>!byId.ContainsKey(p.Id) && !coverage.Contains(p.Id))
            .Select(p=>p.Id).ToHashSet();
        blockedIds.UnionWith(watch.Excluded);
        var included=new Dictionary<int,ClubLists.School>(schools);
        ClubLists.FitYouth(batch,
            moves=>db!.ApplyYouth(when,included,moves,Safe,snap with {Players=projected},watch.Actor,blockedIds),
            (parent,reason)=>{included.Remove(parent);Log.LogInfo("U18 follow deferred "+reason);});
        keepers=batch.Count(m=>m.Destination==schools[m.Player.Parent].A.U18);
        Log.LogInfo($"U18 follow {when:yyyy-MM-dd} restored={batch.Count} keepers={keepers} ids="+
            string.Join(",",batch.Select(m=>m.Player.Unique)));
    }
}
