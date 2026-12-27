namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    bool CanVerifyCareer() => career && !blocked && initial!=null && managerKnown &&
        control!=null && !control.IsLoading && control.m_gameManagersOnClient.Value==1 &&
        tabs is {m_hasNoCurrentManager:false} && liveHuman.HasValue && sessionId.HasValue &&
        job!=Job.Country;

    // All changes stay off until the current manager, date and database agree.
    void BindCareerWhenIdle() {
        var now=Environment.TickCount64;
        if(!CanVerifyCareer() || !Idle() || initial is not {} saved ||
            control is not {} game || tabs is not {} world) {
            nextBind=0;
            reload?.Due(now,false);
            return;
        }
        if(reload!=null) {
            if(!reload.Due(now,true))return;
            Log.LogInfo("RELOAD verifying society identities once before OK.");
        } else {
            if(nextBind==0) {nextBind=now+1200;return;}
            if(now<nextBind) return;
            nextBind=now+3000;
        }
        if(calendarVerificationFailed)throw new InvalidDataException("Career database calendar was not verified");
        var actor=liveHuman; var token=sessionId; var started=day;
        var current=new ClubLists { Reloaded=reload!=null };
        var employer=CareerMap.Outside(saved,selected);
        var found=current.Schools(checkRecovery,employer);
        Log.LogInfo($"CAREER scan count={found.Count} beyond11MiB={current.BeyondOriginalRange} lastKiB={current.LargestOffset/1024} elapsedMs={Environment.TickCount64-now}.");
        if(found.Count!=Academy.All.Length) {
            var missing=Academy.All.Where(a=>!found.ContainsKey(a.Parent)).Select(a=>a.Name);
            throw new InvalidDataException($"Found {found.Count}/{Academy.All.Length}. Missing "+string.Join(", ",missing));
        }
        var mapping=current.BindCareer(found,employer);
        if (!mapping.Matches(saved,selected)) {
            if(reload!=null)throw new InvalidDataException("Reload manager does not match.");
            Warn("CAREER live manager differs from the save or belongs to an unsupported club.");
            return;
        }
        var anchor=found[1135].Address;
        var rows=current.Snapshot(anchor);
        if(!Idle() || !career || !managerKnown || job==Job.Country || world.m_hasNoCurrentManager ||
            game.m_gameManagersOnClient.Value!=1 || !mapping.Matches(saved,selected) ||
            actor!=liveHuman || token!=sessionId || day!=started) {
            if(reload!=null)throw new InvalidDataException("Reload changed during verification.");
            return;
        }
        if(rows.Any(r=>r.Temporary) && !Resume(rows))
            throw new InvalidDataException("Temporary intake order without a matching ticket");
        db=current;
        inter=anchor;
        cachedSchools=found;
        careerHuman=liveHuman; careerSession=sessionId;
        checkRecovery=false;
        season.Career=mapping;
        BindProfileTabs(found);
        season.Mode=Mode.Annual;
        holidayEnabled=julyTest=!ProcessingProbe;
        reload?.Finish(true,found.Count,found.Values.Sum(s=>s.Sides.Count-1),juneSession,careerPaused);
        Log.LogInfo($"CAREER ready {day:yyyy-MM-dd} schools={found.Count} protected={season.Protection(selected)} unemployed={selected is null or <0} recovery={active!=null}.");
    }

    bool CareerContext()=>!career || (!careerPaused && !saveAsUnverified && savedBranch==null && VerifiedCareerContext());
    bool VerifiedCareerContext()=>season.Career!=null && managerKnown && job!=Job.Country &&
        careerHuman!=null && careerHuman==liveHuman && careerSession!=null && careerSession==sessionId &&
        season.Career.KnownTeam(selected) && control!=null && control.m_gameManagersOnClient.Value==1 &&
        tabs!=null && !tabs.m_hasNoCurrentManager;
}
