namespace ColorsDev.FM27.YouthIntakeLive;

// A new date permits a fresh review from a normal save. An idle observation
// between saves may only restore a verified move after validating the live registration.
internal static class YouthReturns {
    internal static string Slot(string slot,string mode,DateTime day) {
        if(mode=="follow")return slot+"-"+day.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        if(mode=="preview" && day.Month is >=3 and <=5)
            return slot+$"-{day:MM}-"+(day.Month==3 && day.Day<=15?"early":"regular");
        return slot;
    }
    internal static DateTime NextFollow(DateTime day,int assigned) =>
        assigned>0 && Window(day,day.AddDays(7)) ? day.AddDays(7) : default;

    // One catch-up per missed stop. Target a normal quarterly autosave plus
    // slack for calendar drift. Never relax the season, date or identity checks.
    internal static DateTime Retry(DateTime saved,DateTime day,bool retried) {
        if(retried || saved<new DateTime(2026,8,1) || saved>=day ||
            YouthBalance.Recent(saved,day) || YouthBalance.Checkpoint(day)==null)return default;
        var target=saved.AddMonths(3).AddDays(6);
        if(target<=day)target=day.AddDays(8);
        if(target>day.AddDays(32))target=day.AddDays(28);
        return Window(day,target)?target:default;
    }
    internal static bool Window(DateTime evidence,DateTime today) =>
        today>=evidence && (today-evidence).Days<=35 && YouthBalance.Checkpoint(evidence) is {} slot &&
        slot==YouthBalance.Checkpoint(today);

    // Only a previously verified goalkeeper returning to his original side
    // can be restored. All spare keepers must still be there, and a new or
    // unidentifiable U18 arrival forces a fresh save-based check instead.
    internal static bool KeeperRoute(YouthFamily family,Promotion prior,YouthPlayer evidence,DateTime day) {
        var p=prior.Player;
        return prior.Destination==family.Club.U18 && p.Current!=prior.Destination &&
            p.Parent==family.Club.Parent && family.Teams.ContainsKey(p.Current) &&
            (evidence.Current==p.Current || evidence.Current==prior.Destination) &&
            evidence.Gk==20 && evidence.Available(day) &&
            evidence.Matches(p with {Current=evidence.Current}) &&
            p.Birth>=Graduation.AllieviFrom(YouthBalance.Season(day));
    }

    internal static int[] KeeperProof(YouthFamily family,Promotion prior,YouthPlayer[] rows,
        Registration[] live,DateTime day,int actor,HashSet<int> excluded) {
        var p=prior.Player;
        int target=family.Club.U18;
        if(YouthBalance.Checkpoint(day)==null || excluded.Contains(p.Unique) ||
            rows.Any(r=>r.Parent!=p.Parent || r.Gk<0) ||
            rows.Where(r=>r.Id==p.Unique).ToArray() is not [var subject] ||
            !KeeperRoute(family,prior,subject,day) ||
            live.Where(r=>r.Unique==p.Unique).ToArray() is not [var back] || back!=p)
            return Array.Empty<int>();
        var cut=Graduation.AllieviFrom(YouthBalance.Season(day));
        foreach(var r in live.Where(x=>x.Current==target)) {
            if(r.Birth==default || r.Birth>=cut && (r.Unique<=0 ||
                !rows.Any(x=>x.Id==r.Unique && x.Current==target && x.Birth==r.Birth && x.Gk is >=1 and <20)))
                return Array.Empty<int>();
        }
        var evidence=rows.Select(x=>x.Id==p.Unique?x with{Current=p.Current}:x).ToArray();
        var permitted=evidence.Where(x=>x.Gk==20 && x.Current==p.Current && x.Available(day) &&
            !excluded.Contains(x.Id) && live.Where(r=>r.Unique==x.Id).ToArray() is [var match] &&
            x.Matches(match) && match.Person!=actor && live.Count(r=>r.Person==match.Person)==1)
            .Select(x=>x.Id).ToHashSet();
        var blocked=evidence.Select(x=>x.Id).Except(permitted).ToHashSet();
        var snap=new YouthSnapshot(new(){{p.Parent,family}},evidence);
        var plan=YouthBalance.Plan(snap,day,-1,blocked).Single();
        if(plan.Moves is not [var action] || !action.Keeper || action.Player.Id!=p.Unique ||
           YouthBalance.LivePerson(snap,plan,action,day,-1,actor,live,blocked)!=p.Person)
            return Array.Empty<int>();
        return permitted.ToArray();
    }

    internal static bool Returned(YouthFamily family,Promotion prior,Registration live,DateTime today) =>
        prior.Player==live && live.Attached && live.Unique>0 && live.Birth!=default &&
        live.Parent==family.Club.Parent && live.Current==family.Club.U18 && live.Start!=default &&
        live.Start<=today && live.End>today && prior.Destination>0 &&
        YouthBalance.Destination(family,live.Birth,YouthBalance.Season(today))==prior.Destination;
}
