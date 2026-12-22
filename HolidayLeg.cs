namespace ColorsDev.FM27.YouthIntakeLive;

internal enum HolidayTask { PrepareIntake, ReviewIntake, RestoreOrder, JulyPromotions }

// Only the next stop is scheduled. Re-evaluate after FM has processed the
// current stop, keeping the manager's original return date across all legs.
internal sealed record HolidayLeg(DateTime Started, DateTime Until, int Actor, int Session,
                                  int? Club, DateTime Stop, HolidayTask Task) {
    internal const int MaximumYears=10;
    internal static HolidayLeg? Plan(DateTime day,DateTime until,int actor,int session,int? club,int managers,
                                     Season? season=null,bool july=true) {
        day=day.Date;
        until=until.Date;
        if (actor<=0 || session<=0 || managers!=1 || day.Year<2026 || day.Year>2399 ||
            until<=day || until.Year>2400 || until>day.AddYears(MaximumYears)) return null;
        HolidayLeg? next=null;
        void Consider(DateTime when,HolidayTask task) {
            if (when>day && when<until && (next==null || when<next.Stop))
                next=new(day,until,actor,session,club,when,task);
        }
        for (int year=day.Year;year<=until.Year;year++) {
            if (year<2027) continue;
            if (season?.Mode==Mode.Annual) {
                if (season.ActiveYear==year) {
                    Consider(new(year,3,26),HolidayTask.ReviewIntake);
                    Consider(new(year,4,1),HolidayTask.RestoreOrder);
                } else if (!season.Active) {
                    var prepare=new DateTime(year,3,4);
                    if (prepare<=day) prepare=day.AddDays(1);
                    if (prepare.Year==year && season.Window(prepare))
                        Consider(prepare,HolidayTask.PrepareIntake);
                }
            }
            if (july) Consider(new(year,7,2),HolidayTask.JulyPromotions);
        }
        return next;
    }

    internal bool IntakeReady(Season season,DateTime verified,int? protectedClub) {
        if (verified!=Stop || season.Mode!=Mode.Annual) return false;
        bool active=season.ActiveYear==Stop.Year && season.Excluded==season.Protection(Club) &&
            season.Excluded==protectedClub;
        bool restored=!season.Active && season.CompletedYear==Stop.Year && protectedClub==null;
        return Task switch {
            HolidayTask.PrepareIntake=>active,
            HolidayTask.ReviewIntake=>active || restored,
            HolidayTask.RestoreOrder=>restored,
            _=>false
        };
    }

    internal bool Confirmed(DateTime target,DateTime observed,long requestedMs,long stableMs) =>
        (target==Stop || target==Until) && observed==target &&
        requestedMs>=600 && stableMs>=300 && stableMs<=requestedMs;
    internal bool ConfirmedStop(DateTime day,DateTime notified,bool verifiedWhileAway,DateTime current) =>
        day==Stop && (notified==Stop || (notified==default && verifiedWhileAway && current==Stop));

    bool finished;
    internal bool TryResume(DateTime day,int? actor,int? session,int? club,int managers,bool enabled,bool idle,bool verified) {
        if (finished || day<Stop) return false;
        if (day.Date!=Stop || day>=Until || actor!=Actor || session!=Session || club!=Club ||
            managers!=1 || !enabled) { finished=true; return false; }
        if (!idle || !verified) return false;
        finished=true;
        return true;
    }
}
