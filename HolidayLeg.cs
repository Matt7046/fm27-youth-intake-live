namespace ColorsDev.FM27.YouthIntakeLive;

internal enum HolidayTask { PrepareIntake, ReviewIntake, RestoreOrder, JulyPromotions, SpringIntake, YouthReview, YouthFollow, IntakeRouting }

// Only the next stop is scheduled. Re-evaluate after FM has processed the
// current stop, keeping the manager's original return date across all legs.
internal sealed record HolidayLeg(DateTime Started, DateTime Until, int Actor, int Session,
                                  int? Club, DateTime Stop, HolidayTask Task) {
    internal const int MaximumYears=10;

    internal static DateTime ReturnAfterDays(DateTime day, int days) =>
        day.Year is >=2026 and <=2399 && days>0 && days<=MaximumYears*366
            ? day.Date.AddDays(days) : default;

    internal static HolidayLeg? Plan(DateTime day,DateTime until,int actor,int session,int? club,int managers,
                                     Season? season=null,bool july=true, Func<int,bool>? spring=null,bool youth=false,DateTime retry=default,DateTime follow=default,
                                     bool processingReview=false) {
        day=day.Date;
        until=until.Date;
        if (actor<=0 || session<=0 || managers!=1 || day.Year<2026 || day.Year>2399 ||
            until<=day || until.Year>2400 || until>day.AddYears(MaximumYears)) return null;
        HolidayLeg? next=null;
        void Consider(DateTime when,HolidayTask task) {
            if (when>day && when<until && (next==null || when<next.Stop))
                next=new(day,until,actor,session,club,when,task);
        }
        if(youth) {
            if(follow>day)Consider(follow,HolidayTask.YouthFollow);
            if(retry>day)Consider(retry,HolidayTask.YouthReview);
        }
        for (int year=day.Year;year<=until.Year;year++) {
            if (youth) {
                if(year>=2027)Consider(Cycle.JulyTrial?new(year,4,1):new(year,3,13),HolidayTask.YouthReview);
                Consider(new(year,9,20),HolidayTask.YouthReview);
                Consider(new(year,12,20),HolidayTask.YouthReview);
            }
            if (year<2027) continue;
            if (season?.Mode==Mode.Annual) {
                if (season.ActiveYear==year) {
                    var deadline=Cycle.RestoreBy(year);
                    if (!(processingReview && Cycle.Dynamic && deadline<until))
                        foreach(var check in Cycle.Reviews(year)) Consider(check,HolidayTask.ReviewIntake);
                    Consider(deadline,HolidayTask.RestoreOrder);
                } else if (!season.Active) {
                    var prepare=new DateTime(year,Cycle.IntakeMonth,Cycle.FirstPreparationDay);
                    if (prepare<=day) prepare=day.AddDays(1);
                    if (prepare.Year==year && season.Window(prepare))
                        Consider(prepare,HolidayTask.PrepareIntake);
                }
            }
            // The hierarchy checks win ties. Their stop also observes the intake.
            if (spring!=null && spring(year) && day<SpringDay.Last(year)) {
                var first=SpringDay.First(year);
                Consider(day<first?first:day.AddDays(1),HolidayTask.SpringIntake);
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

    internal bool ConfirmsUnemployment(SaveSummary saved,string identity,string career,DateTime observed,
        DateTime day,Job job,bool known,int? team) =>
        Task==HolidayTask.IntakeRouting && Club is >0 && observed>=Started && day<=Until &&
        identity==career && saved.Unemployed && observed<=saved.Date && saved.Date<=day &&
        ManagerCheck.Matches(saved,job==Job.Club?Job.Unknown:job,known,team);

    internal bool ProtectFormerEmployer(DateTime day,Job job,bool known,int? team) =>
        Task==HolidayTask.IntakeRouting && Club is >0 && day>=Stop && day<=Until &&
        known && job!=Job.Country && team is null or <0;

    internal bool CanRequestReviewReturn(DateTime day, int? actor, int? session, int? club, DateTime currentReturn) =>
        !finished && Task==HolidayTask.RestoreOrder && day>Started && day<Stop &&
        actor==Actor && session==Session && club==Club && currentReturn==Stop;

    internal HolidayLeg? AtProcessingReviewReturn(DateTime requested,DateTime actual) =>
        !finished && Task==HolidayTask.RestoreOrder && requested>Started && requested<=actual &&
        actual<Stop && (actual-requested).Days<=1
            ? this with {Stop=actual,Task=HolidayTask.ReviewIntake} : null;

    bool finished;
    internal bool UserTookOver(DateTime today,bool input) {
        if(!input || today!=Stop)return false;
        finished=true;
        return true;
    }
    internal bool TryResume(DateTime day,int? actor,int? session,int? club,int managers,bool enabled,bool idle,bool verified) {
        if (finished || day<Stop) return false;
        if (day.Date!=Stop || day>=Until || actor!=Actor || session!=Session || club!=Club ||
            managers!=1 || !enabled) { finished=true; return false; }
        if (!idle || !verified) return false;
        finished=true;
        return true;
    }
}
