namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    // All changes stay off until the current manager, date and database agree.
    void BindCareerWhenIdle() {
        var now=Environment.TickCount64;
        if(!career || blocked || initial==null || !Idle() || !managerKnown || control==null ||
            control.m_gameManagersOnClient.Value!=1 || tabs==null || tabs.m_hasNoCurrentManager ||
            liveHuman==null || sessionId==null || job==Job.Country) { nextBind=0;return; }
        if(nextBind==0) {nextBind=now+1200;return;}
        if(now<nextBind) return;
        nextBind=now+3000;
        var current=new ClubLists();
        var employer=CareerMap.Outside(initial,selected);
        var found=current.Schools(checkRecovery,employer);
        var mapping=current.BindCareer(found,employer);
        if (!mapping.Matches(initial,selected)) {
            Warn("CAREER live manager differs from the save or belongs to an unsupported club.");
            return;
        }
        var anchor=found[1135].Address;
        var rows=current.Snapshot(anchor);
        if(!Idle() || !career || !managerKnown || job==Job.Country || tabs.m_hasNoCurrentManager ||
            control.m_gameManagersOnClient.Value!=1 || !mapping.Matches(initial,selected)) return;
        if(rows.Any(r=>r.Temporary) && !Resume(rows))
            throw new InvalidDataException("Temporary March order without a matching ticket");
        db=current;
        inter=anchor;
        cachedSchools=found;
        careerHuman=liveHuman; careerSession=sessionId;
        checkRecovery=false;
        season.Career=mapping;
        BindProfileTabs(found);
        season.Mode=Mode.Annual;
        holidayEnabled=julyTest=true;
        Log.LogInfo($"CAREER ready {day:yyyy-MM-dd} schools={found.Count} protected={season.Protection(selected)} unemployed={selected is null or <0} recovery={active!=null}.");
    }

    bool CareerContext()=>!career || (season.Career!=null && managerKnown && job!=Job.Country &&
        careerHuman!=null && careerHuman==liveHuman && careerSession!=null && careerSession==sessionId &&
        season.Career.KnownTeam(selected) && control!=null && control.m_gameManagersOnClient.Value==1 &&
        tabs!=null && !tabs.m_hasNoCurrentManager);
}
