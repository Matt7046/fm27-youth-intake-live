namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    ReviewRun? youthReader;
    DateTime pendingYouth,pendingFollow;
    long youthReadStart;
    void ClearHolidayReview() {
        youthReader?.Dispose();
        youthReader=null;
        youthReadStart=0;
    }
    bool YouthHolidayEnabled()=>career && juneSession && !managerChanged && !blocked &&
        initial?.Unemployed==true && selected is null or <0 &&
        juneSlot is {Slot:1} slot && slot.FileName==approved && slot.Registered==approved &&
        YouthProfile()=="follow";

    // Read only a natural FM save of this branch. A review has no contract table
    // and cannot generate a contract request. Each move still needs a matching
    // live registration, club, assignment, contract interval and manager.
    bool ReviewAtStop(HolidayLeg stop) {
        bool Current()=>stop==split && day==stop.Stop && stop.Actor==liveHuman &&
            stop.Session==sessionId && stop.Club==selected && trip==null && Idle() &&
            !season.Active && active==null && CheckTripContext() && YouthHolidayEnabled() &&
            JuneReview.VerifiedJob(initial!,job,managerKnown,selected);
        try {
            if(!Current() || YouthMode()!="follow") {ClearHolidayReview();return true;}
            if(youthReader==null) {
                var file=Path.Combine(Games,approved);
                if(!ReviewRun.Regular(file))return true;
                var save=SaveSummary.Load(file,out var id);
                bool retry=day==pendingYouth;
                pendingYouth=default;
                if(id!=juneId || !save.Unemployed || save.Club!=initial!.Club ||
                   !YouthBalance.Recent(save.Date,day)) {
                    if(Cycle.JulyTrial && id==juneId && save.Unemployed && save.Club==initial!.Club &&
                       save.Date<day && season.Career?.Matches(save,selected)==true)
                        pendingYouth=YouthReturns.Retry(save.Date,day,retry);
                    if(pendingYouth!=default)
                        Log.LogInfo($"U18 catch-up planned for {pendingYouth:yyyy-MM-dd} using a later natural save.");
                    Log.LogInfo($"U18 no recent matching save {save.Date:yyyy-MM-dd} at {day:yyyy-MM-dd}.");
                    return true;
                }
                youthReader=new ReviewRun(ReaderPath,ReaderSHA,Path.Combine(juneFolder,"rosters"),
                    file,save.Date,id,save.Club,true,true);
                youthReadStart=Environment.TickCount64;
                Log.LogInfo($"U18 holiday calendar {save.Date:yyyy-MM-dd} at {day:yyyy-MM-dd}.");
                return false;
            }
            if(youthReader.Pending) {
                if(Environment.TickCount64-youthReadStart>90000)throw new TimeoutException("Youth reader");
                return false;
            }
            var facts=youthReader.Spring();
            if(Current())ReviewYouthTeams(youthReader,Array.Empty<JunePlayer>(),-1,
                stop.Actor,stop.Session,"follow",Current,facts.Snapshot);
            ClearHolidayReview();
            return true;
        } catch(Exception e) {
            ClearHolidayReview();
            Log.LogWarning($"U18 holiday review held {day:yyyy-MM-dd} {e.Message}");
            return true;
        }
    }
}
