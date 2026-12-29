using FM.UI;
using FM.GamePlugin;
using SI.Bindable;
using SI.Interop;
using HarmonyLib;
using TypedValue=SI.Core.TypedValue;
using Key=SI.Bindable.Bindings.Key;
using Flags=FM.UI.ContinueManagerModule.ContinueFlowFlags;

namespace ColorsDev.FM27.YouthIntakeLive;

// Keep the manager's own holiday reference and the original return date
// while scheduling the short stops needed for the July operations.
public sealed partial class Plugin {
    const string Options="GoOnHoliday.";
    const string ReturnNumberDays="ReturnNumberDays";
    const int AfterDays=3;
    const int SpecificDate=4;
    const uint DateId=1651533169, TypeId=1751937652;
    static readonly string[] preferences={"ApplyForJobs","ApplyForJobsDropdownSelectedOption",
        "TransferOffersType","OnlySellTransferListedPlayers","UseCurrentTactics","UseTeamSelection"};
    Bindings.ValueChangedCallback? readTrip;
    Bindings? tripBindings;
    readonly Dictionary<string,Key> tripNodes=new();
    HolidayLeg? split,nextLeg,unemploymentLeg;
    DateTime intakeVerified;
    int[] originalSettings=Array.Empty<int>();
    DateTime acceptedReturn, unemploymentObserved, unemploymentSaveScanned;
    bool restarting,confirmedAway;
    long backSince,stepAt,unemploymentPoll;
    int step;
    bool awaitingStart, awaitingSpecificType;
    DateTime observedDate;
    long changedAt;
    DateTime processingReturnRequested;
    bool processingReviewReturn;

    void WatchHolidayOptions(Harmony h) {
        try {
            h.Patch(AccessTools.Method(typeof(ContinueManagerModule),"GoingOrReturningFromHolidayEvent"),
                prefix:new HarmonyMethod(typeof(Plugin),nameof(InspectHoliday)));
        } catch(Exception e) { Log.LogWarning("Holiday split unavailable "+e.Message); }
    }

    void AttachTripBindings() {
        if (tripBindings!=null || tabs?.m_bindings is not {} b || !holidayEnabled || !Idle()) return;
        tripBindings=b;
        readTrip=(Action<Key,TypedValue>)OnTripField;
        var fields=new[]{"ReturnDateType","ReturnDate",ReturnNumberDays,"CanConfirm","EarliestReturnDate","LatestReturnDate"};
        foreach (var prop in fields.Concat(preferences).Select(f=>Options+f).Append("ReturnFromHolidayDate")) {
            var path=(Il2CppSystem.ReadOnlySpan<char>)new BindingPath("game.GameCurrentManager."+prop);
            var key=b.Bind(ref path,b,readTrip);
            if (key.IsValid()) tripNodes[prop]=key;
        }
        Log.LogInfo($"TRIP observing {tripNodes.Count} holiday properties.");
    }
    void OnTripField(Key key,TypedValue value) {
        if (!holidayEnabled) return;
        try {
            if (split!=null && tripNodes.TryGetValue(Options+"ReturnDate",out var dateKey) && dateKey.Equals(key)) {
                observedDate=ReadDate(value);
                changedAt=Environment.TickCount64;
                Log.LogInfo($"TRIP date notification={observedDate:yyyy-MM-dd}.");
            }
            if (split!=null && tripNodes.TryGetValue(Options+"ReturnDateType",out var typeKey) && typeKey.Equals(key))
                Log.LogInfo($"TRIP type notification={ValueOf("ReturnDateType")}.");
            if (tripNodes.TryGetValue("ReturnFromHolidayDate",out var watch) && watch.Equals(key)) {
                var until=ReadDate(value);
                if (split!=null && until>=day) acceptedReturn=until;
                Log.LogInfo($"TRIP active return={until:yyyy-MM-dd}.");
            }
        } catch(Exception e) { Warn("Holiday update "+e.Message); }
    }
    void ClearTripBindings() {
        CancelBreak("session ended");
        if (tripBindings!=null && readTrip!=null)
            foreach (var k in tripNodes.Values.ToArray()) {
                var key=k;
                try {
                    if (tripBindings.TryGetNode(ref key,out _)) tripBindings.Unbind(ref key,readTrip);
                } catch(Exception e) { Warn("Holiday cleanup "+e.Message); }
            }
        tripNodes.Clear(); tripBindings=null; readTrip=null;
    }
    bool CheckTripContext()=>holidayEnabled && (trial || career) && CareerContext() && !blocked && season.Mode==Mode.Annual &&
        managerKnown && initial!=null && !managerChanged && !checkRecovery && !File.Exists(StopFile) &&
        (season.Active==(active!=null)) && (!season.Active || season.Excluded==season.Protection(selected)) &&
        control!=null && !control.IsLoading && control.m_gameManagersOnClient.Value==1 &&
        (control.m_gameStateFlags & (Flags.Saving|Flags.Match|Flags.MatchLoading|Flags.AddingHumanManager|Flags.NeedHumanManager))==0 &&
        tabs!=null && !tabs.m_hasNoCurrentManager && liveHuman>0 && sessionId>0 &&
        channel!=null && tripBindings!=null;

    HolidayLeg? NextLeg(DateTime until,int actor,int session)=>SingleIntakeTrial
        ? SingleIntakeLeg(until,actor,session) : HolidayLeg.Plan(day,until,actor,session,selected,1,
        season,julyTest && cachedSchools?.Count==Academy.All.Length,SpringStop,YouthHolidayEnabled(),pendingYouth,pendingFollow,
        ProcessingReviewTrial);

    bool WorkVerified(HolidayLeg s) {
        if (s.Task is HolidayTask.YouthReview or HolidayTask.YouthFollow)return day==s.Stop && !checkRecovery && !season.Active && active==null;
        if (s.Task==HolidayTask.SpringIntake)return day==s.Stop && !checkRecovery && season.Active==(active!=null);
        if (s.Task==HolidayTask.IntakeRouting) return singleIntakeComplete==day;
        if (s.Task==HolidayTask.JulyPromotions)
            return julyTest && !season.Active && julyDispatched && julyChecked && plan.Length==commands.Count;
        if (!s.IntakeReady(season,intakeVerified,active==null?null:season.Excluded) || db==null || inter==0) return false;
        // Re-read the live order after the exchange and just before resuming.
        var rows=db.Snapshot(inter);
        if (active!=null && !active.SequenceEqual(rows)) return false;
        if (Cycle.Dynamic) return season.Active
            ? rows.Any(r=>r.Temporary) && rows.All(r=>r.F.Parent!=season.Excluded || !r.Temporary)
            : rows.All(r=>!r.Temporary);
        return rows.All(r=>r.Temporary==(season.Active && r.F.Parent!=season.Excluded));
    }
    bool OwnReference(GoOnHolidayReference? r)=>r!=null &&
        r.TryGetValue(SessionKey,out int s) && s==sessionId &&
        r.TryGetValue(Entity,out int actor) && actor==0x1000000+liveHuman;

    IReadOnlyNode Field(string field) {
        if (tripBindings==null || !tripNodes.TryGetValue(Options+field,out var key) ||
            !tripBindings.TryGetNode(ref key,out var n) || n.Name!=field ||
            !OwnReference(n.Parent?.Value?.Get()?.TryCast<GoOnHolidayReference>()))
            throw new InvalidDataException("Stale holiday property "+field);
        return n;
    }
    static DateTime ReadDate(TypedValue? value) {
        if (value==null || value.IsNull || value.DataType?.FullName!="FM.GamePlugin.GameDate") return default;
        var d=GameDate.ToDateTime(value.Get<GameDate>());
        if(d.Year<1900 || d.Year>2500) return default;
        return new DateTime(d.Year,d.Month,d.Day);
    }
    static TypedValue AsDate(DateTime day) {
        var date=new GameDate(new Il2CppSystem.DateTime(day.Year,day.Month,day.Day));
        var result=TypedValue.CreateFromBoxed(date.BoxIl2CppObject());
        if (ReadDate(result)!=day) throw new InvalidDataException("Date conversion failed");
        return result;
    }
    int ValueOf(string field) {
        var v=Field(field).Value;
        if(v!=null && !v.IsNull) {
            if (v.DataType?.FullName=="System.Boolean") return v.Get<bool>()?1:0;
            if (v.TryCast<SI.Core.NumericTypedValue>() is {} n)
                return n.Value.GetInt((SI.Core.DynamicNumber.FloatToWholeConversion)0);
        }
        throw new InvalidDataException("No holiday value for "+field);
    }
    void ChangeDateField(string field,uint property,TypedValue value) {
        var node=Field(field);
        if (node.PropID.ID!=property || channel==null) throw new InvalidDataException("Holiday binding changed");
        var key=node.Key;
        tripBindings!.Set(ref key,value,Bindings.SetFlags.Default);
    }
    void CancelBreak(string reason) {
        ClearHolidayReview();
        ReleaseRestorationCard("holiday cancelled");
        if(split!=null) Log.LogInfo($"TRIP cancel {reason}");
        processingReturnRequested=default; processingReviewReturn=false;
        awaitingStart=awaitingSpecificType=confirmedAway=false; observedDate=default; changedAt=0;
        ClearHolidayUnemployment();
        split=nextLeg=null; step=0; backSince=stepAt=0; acceptedReturn=default;
        originalSettings=Array.Empty<int>();
    }
    static bool InspectHoliday(GoOnHolidayEvent __0) {
        if (plugin is not {} p || !p.holidayEnabled || p.restarting || __0==null) return true;
        try {
            p.CancelBreak("new user action");
            if (__0.ReturnFromHoliday || !p.CheckTripContext() || !p.OwnReference(__0.HolidayReference) ||
                p.liveHuman is not int actor || p.sessionId is not int session || !p.Idle()) return true;
            int mode=p.ValueOf("ReturnDateType");
            var until=mode==AfterDays ? HolidayLeg.ReturnAfterDays(p.day,p.ValueOf(ReturnNumberDays))
                                      : ReadDate(p.Field("ReturnDate").Value);
            p.Log.LogInfo($"TRIP selected mode={mode} start={p.day:yyyy-MM-dd} until={until:yyyy-MM-dd}");
            if (p.HolidayBoundaryTrial || p.HolidayMoveTrial) {
                if (mode==SpecificDate && until>p.day)
                    p.ArmHolidayBoundary(until,actor,session);
                return true;
            }
            if(mode is not (SpecificDate or AfterDays) || p.NextLeg(until,actor,session) is not {} candidate ||
                p.ValueOf("CanConfirm")!=1 || ReadDate(p.Field("EarliestReturnDate").Value)>candidate.Stop ||
                ReadDate(p.Field("LatestReturnDate").Value)<candidate.Until) return true;
            p.originalSettings=preferences.Select(p.ValueOf).ToArray();
            // Wait for the binding update in a later frame. Sending FM's event
            // in the same frame uses the previously selected return date.
            p.split=candidate;
            p.awaitingStart=true;
            p.awaitingSpecificType=mode==AfterDays;
            var now=Environment.TickCount64;
            if (p.awaitingSpecificType) {
                p.stepAt=now;
                p.ChangeDateField("ReturnDateType",TypeId,TypedValue.Create(SpecificDate));
            } else p.RequestFirstStop(candidate.Stop,now);
            p.Log.LogInfo($"TRIP first leg requested {candidate.Stop:yyyy-MM-dd}. Saved {candidate.Until:yyyy-MM-dd}. Task={candidate.Task}.");
            return false;
        } catch(Exception e) {
            var untouched=!p.awaitingStart;
            p.CancelBreak("could not split"); p.Warn("Holiday start "+e.Message);
            return untouched;
        }
    }

    void RequestFirstStop(DateTime stop,long now) {
        stepAt=now;
        observedDate=default;
        changedAt=0;
        // When FM already holds this date it need not send a new notification.
        if (ReadDate(Field("ReturnDate").Value)==stop) {
            observedDate=stop;
            changedAt=now;
        } else ChangeDateField("ReturnDate",DateId,AsDate(stop));
    }

    bool SamePreferences() {
        var current=preferences.Select(ValueOf).ToArray();
        if (originalSettings.SequenceEqual(current)) return true;
        Log.LogInfo($"TRIP settings changed [{string.Join(",",originalSettings)}] -> [{string.Join(",",current)}].");
        return false;
    }

    void Depart(HolidayLeg s,bool resume) {
        var r=control!.m_goOnHolidayReference;
        if(!OwnReference(r)) {CancelBreak("manager reference changed");return;}
        var evt=new GoOnHolidayEvent {ReturnFromHoliday=false,HolidayReference=r};
        awaitingStart=confirmedAway=false;
        var target=resume ? nextLeg?.Stop??s.Until : s.Stop;
        if (resume) {
            // Arm the new leg before the native event so a synchronous notification
            // can only acknowledge that leg. Never carry the previous return date.
            split=nextLeg; nextLeg=null; acceptedReturn=observedDate=default;
            processingReturnRequested=default; processingReviewReturn=false;
            step=0; backSince=stepAt=changedAt=0;
            BeginRestorationCardHandoff();
        }
        restarting=true;
        try {
            Log.LogInfo(resume ? $"TRIP resuming to {target:yyyy-MM-dd} settings unchanged, completed={s.Task}, original={s.Until:yyyy-MM-dd}."
                : $"TRIP departing to confirmed stop {s.Stop:yyyy-MM-dd}.");
            control.GoingOrReturningFromHolidayEvent(evt);
            // Some interop builds invoke the original handler without its postfix.
            if(trip==null) BeginHoliday();
        } finally {restarting=false;}
    }

    DateTime CurrentReturn() {
        const string field="ReturnFromHolidayDate";
        if (tripBindings==null || !tripNodes.TryGetValue(field,out var key) ||
            !tripBindings.TryGetNode(ref key,out var node) || node.Name!=field) return default;
        return ReadDate(node.Value);
    }

    static bool StopInput() {
        // Only observe input on the game's own focused window at a scheduled
        // return. No keys are sent, no user input is consumed or recorded.
        if(!UnityEngine.Application.isFocused)return false;
        var mouse=UnityEngine.InputSystem.Mouse.current;
        var keys=UnityEngine.InputSystem.Keyboard.current;
        return mouse?.leftButton.wasPressedThisFrame==true || mouse?.rightButton.wasPressedThisFrame==true ||
            keys?.anyKey.wasPressedThisFrame==true;
    }

    void ClearHolidayUnemployment() {
        unemploymentLeg=null;
        unemploymentObserved=unemploymentSaveScanned=default;
        unemploymentPoll=0;
    }

    // A missing managed team can arrive before the first normal autosave.
    // Keep the itinerary of the same human only when job hunting was off.
    bool TrackHolidayUnemployment(HolidayLeg current) {
        if(!SingleIntakeTrial || current.Task!=HolidayTask.IntakeRouting || !confirmedAway ||
            current.Club is not >0 || selected is >0 || job==Job.Country ||
            originalSettings.Length!=preferences.Length || originalSettings[0]!=0 ||
            initial is not {Club:>0} || !juneSession ||
            (day<current.Stop && (trip==null || Idle()))) return false;
        if(unemploymentLeg==null) {
            unemploymentLeg=current;
            unemploymentObserved=day;
            Log.LogInfo($"TRIP manager left club on {day:yyyy-MM-dd}; awaiting an ordinary FM save.");
        }
        if(current.ProtectFormerEmployer(day,job,managerKnown,selected) && CareerContext()) {
            split=current with {Club=selected};
            Log.LogInfo("TRIP reached the intake stop before an ordinary save; the former club stays protected.");
        } else if(day==current.Stop) {
            long now=Environment.TickCount64;
            if(backSince==0)backSince=now;
            if(now-backSince>100000)return false;
        }
        return true;
    }

    int? FormerHolidayTeam(DateTime date) => unemploymentLeg is {} previous &&
        previous.ProtectFormerEmployer(date,job,managerKnown,selected) &&
        previous.Actor==liveHuman && previous.Session==sessionId ? previous.Club : null;

    void ObserveHolidayUnemployment() {
        if(unemploymentLeg is not {} current)return;
        if(day>current.Until || current.Actor!=liveHuman || current.Session!=sessionId ||
            selected is >0 || job==Job.Country) {
            ClearHolidayUnemployment();
            return;
        }
        const Flags busy=Flags.Saving|Flags.Match|Flags.MatchLoading|Flags.AddingHumanManager|Flags.NeedHumanManager;
        long now=Environment.TickCount64;
        if(initial is not {Club:>0} loaded || !juneSession || !CareerContext() ||
            control!.IsLoading || (control.m_gameStateFlags & busy)!=0 || now<unemploymentPoll)return;
        unemploymentPoll=now+1000;
        string path=Path.Combine(Games,approved);
        if(!ReviewRun.Regular(path))return;
        var written=File.GetLastWriteTimeUtc(path);
        if(written<=juneSnapshotWritten || written==unemploymentSaveScanned)return;
        try {
            var saved=SaveSummary.Load(path,out var identity);
            if(File.GetLastWriteTimeUtc(path)!=written)return;
            unemploymentSaveScanned=written;
            if(!current.ConfirmsUnemployment(saved,identity,juneId,unemploymentObserved,day,job,managerKnown,selected))return;
        } catch(IOException) {return;}
          catch(InvalidDataException) {return;}
        // Keep the original load date for receipt replay and renew only the verified employer.
        initial=loaded with {Club=-1};
        job=Job.Unemployed;
        if(trip is {} away)trip=away with {Club=selected};
        if(split is {} next)split=next with {Club=selected};
        ClearHolidayUnemployment();
        Log.LogInfo($"TRIP confirmed unemployment from a normal save; destination {current.Until:yyyy-MM-dd} retained.");
    }

    void ContinueBreak() {
        if(split is not {} s || restarting || control==null) return;
        if (s.Actor!=liveHuman || s.Session!=sessionId || day>s.Stop || day<s.Started ||
            control.IsLoading || control.m_gameManagersOnClient.Value!=1 || File.Exists(StopFile)) {
            CancelBreak("context or date changed");return;
        }
        if(Cycle.JulyTrial && s.UserTookOver(day,day==s.Stop && StopInput())) {
            CancelBreak("user input at scheduled return");return;
        }
        if(s.Club!=selected) {
            if(!TrackHolidayUnemployment(s))CancelBreak("manager club changed");
            return;
        }
        var now=Environment.TickCount64;
        if(awaitingStart) {
            if (day!=s.Started || now-stepAt>6000 || !CheckTripContext() || !Idle()) {
                CancelBreak("first leg not confirmed, leaving FM idle");return;
            }
            if (awaitingSpecificType) {
                if (ValueOf("ReturnDateType")!=SpecificDate) return;
                awaitingSpecificType=false;
                RequestFirstStop(s.Stop,now);
                return;
            }
            if (!s.Confirmed(s.Stop,observedDate,now-stepAt,now-changedAt)) return;
            if (ValueOf("ReturnDateType")!=SpecificDate || ReadDate(Field("ReturnDate").Value)!=s.Stop ||
                ValueOf("CanConfirm")!=1 || !SamePreferences()) {CancelBreak("first leg options changed");return;}
            Depart(s,false);
            return;
        }
        if(!Idle()) {
            // When the loaded save already holds exactly this return date, FM
            // may not publish a change. Read the bound date during the trip.
            if (!confirmedAway && trip!=null && trip.Start==s.Started && control.IsProcessing &&
                !control.IsLoading && day<s.Stop && trip.Session==s.Session && trip.Actor==s.Actor &&
                CurrentReturn()==s.Stop) {
                confirmedAway=true;
                Log.LogInfo($"TRIP active date read back during processing {s.Stop:yyyy-MM-dd}.");
            }
            backSince=0; return;
        }
        if (processingReturnRequested!=default && day<s.Stop &&
            s.AtProcessingReviewReturn(processingReturnRequested,day) is {} early) {
            split=s=early;
            processingReturnRequested=default;
            processingReviewReturn=true;
            Log.LogInfo($"TRIP review return {day:yyyy-MM-dd} original={s.Until:yyyy-MM-dd}.");
        }
        if(day<s.Stop) {
            if (day>s.Started) CancelBreak("early return");
            return;
        }
        if (backSince==0) backSince=now;
        if (now-backSince>(s.Task==HolidayTask.IntakeRouting || springReader!=null || youthReader!=null?100000:12000)) {CancelBreak("timeout, leave FM idle");return;}
        if (now-backSince<1800 || !CheckTripContext() || trip!=null || now-stepAt<300 || !WorkVerified(s)) return;
        var readBack=CurrentReturn();
        if (!processingReviewReturn && !s.ConfirmedStop(day,acceptedReturn,confirmedAway,readBack)) {
            CancelBreak($"unconfirmed stop, event={acceptedReturn:yyyy-MM-dd} read={readBack:yyyy-MM-dd} away={confirmedAway}");return;
        }
        if (!processingReviewReturn && acceptedReturn==default && step==0)
            Log.LogInfo($"TRIP verified unchanged date {readBack:yyyy-MM-dd} at return.");
        if(!SamePreferences()) {
            CancelBreak("other holiday choices changed");return;
        }
        if (step==0) {
            bool waiting=springReader!=null || youthReader!=null;
            if(s.Task==HolidayTask.YouthReview && !ReviewAtStop(s))return;
            if(s.Task==HolidayTask.YouthFollow) {
                pendingFollow=default;
                ObserveReturns();
            }
            if(!ObserveSpringBreak())return;
            if(waiting)backSince=Environment.TickCount64;
            if(!Idle() || !CheckTripContext() || !SamePreferences()){CancelBreak("changed after observation");return;}
            nextLeg=NextLeg(s.Until,s.Actor,s.Session);
            if (ReadDate(Field("EarliestReturnDate").Value)>(nextLeg?.Stop??s.Until) ||
                ReadDate(Field("LatestReturnDate").Value)<s.Until) {CancelBreak("outside allowed dates");return;}
            ChangeDateField("ReturnDateType",TypeId,TypedValue.Create(SpecificDate));
            step=1;stepAt=now; Log.LogInfo("TRIP restoring specific date type.");return;
        }
        if (ValueOf("ReturnDateType")!=SpecificDate) return;
        var target=nextLeg?.Stop??s.Until;
        if (step==1) {
            ChangeDateField("ReturnDate",DateId,AsDate(target));
            step=2;stepAt=now;Log.LogInfo($"TRIP requesting {target:yyyy-MM-dd} next={nextLeg?.Task.ToString()??"finish"}.");return;
        }
        if (!(nextLeg??s).Confirmed(target,observedDate,now-stepAt,now-changedAt) ||
            ReadDate(Field("ReturnDate").Value)!=target || ValueOf("CanConfirm")!=1) return;
        if (!s.TryResume(day,liveHuman,sessionId,selected,1,true,Idle(),true)) return;
        Depart(s,true);
    }
}
