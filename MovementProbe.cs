using BepInEx;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Interop;
using HarmonyLib;
using TypedValue=SI.Core.TypedValue;
using Values=Il2CppSystem.Collections.Generic.List<SI.Core.TypedValue>;
using Pairs=Il2CppSystem.Collections.Generic.List<SI.Interop.InteropReference.Pair>;

namespace ColorsDev.FM27.YouthIntakeLive;

// Careers with a club use the normal FM action queue. The unemployed pilot
// requires an opt-in career or one of the two test saves and an idle UI thread.
public sealed partial class Plugin {
    static string JulyFile=>Path.Combine(Paths.ConfigPath,"YouthIntakeLive.july");
    bool julyTest;
    GameInteropSubsystem? channel;
    int? liveHuman;
    int? sessionId;
    const uint Entity=1685218662,Team=1416914273,People=1685218636,Actor=1214805357,Count=1886287213,
        Choices=1633774707,Choice=1633907817,Context=1313882977,Confirm=2003977071;
    const uint ScopeKey=825307168,SessionKey=1198877028,ActionKey=1633904996;
    const int Move=(int)ActionID.PersonMoveToChildTeamAffiliate;
    readonly List<Promotion> commands=new();
    bool julyDispatched,queuedOnHoliday;
    void WatchMovements(Harmony h) {
        try {
            h.Patch(AccessTools.Method(typeof(GameInteropSubsystem),"OpenChannel"),
                prefix:new HarmonyMethod(typeof(Plugin),nameof(ObservedChannel)));
            h.Patch(AccessTools.Method(typeof(GameWorldTabsAndBookmarksModule),"OnGameCurrentManagerChanged"),
                postfix:new HarmonyMethod(typeof(Plugin),nameof(HumanContext)));
        } catch(Exception e) { Log.LogWarning("No squad channel. "+e.Message); }
    }

    static void HumanContext(TypedValue __1) {
        if (plugin is not {} p) return;
        p.liveHuman=null;
        p.sessionId=null;
        try {
            var r=__1?.Get()?.TryCast<PersonReference>();
            if (r==null || r.Index<=0 || r.Index>=0xffffff || !r.TryGetValue(SessionKey,out int guid) ||
                !r.TryGetValue(Entity,out int actor) || actor!=0x1000000+r.Index || guid<=0) return;
            p.liveHuman=r.Index;
            p.sessionId=guid;
            if (p.julyTest || p.pending.Length>0) p.Log.LogInfo("JULY live manager and action session verified.");
        } catch(Exception e) { p.Warn("Human reference "+e.Message); }
    }
    static void ObservedChannel(GameInteropSubsystem __instance) {
        if (plugin is {} p && p.channel==null) p.channel=__instance;
    }

    static TypedValue DataRef(int value) {
        var record=new DynamicReference {IsInteroperable=true};
        record.Add(Entity,TypedValue.Create(value));
        return TypedValue.CreateFromBoxed(record);
    }
    static TypedValue Option(int index) {
        // FM 27.2.1 internal move, no loan. The four-byte team index starts at byte two.
        var b=Convert.FromHexString("0000000000000101000002FFFF66000200000000E8030000000000000100000000FF000004030302020304040403");
        if (index<=0 || index>=0xffffff || !BitConverter.IsLittleEndian) throw new InvalidDataException("Team not selectable");
        BitConverter.GetBytes(index).CopyTo(b,2);
        var message=new SI.Core.SmallMessage(b) {m_isLocal=false,m_byteOrdering=(SI.Core.ByteOrdering)1};
        return TypedValue.CreateFromBoxed(message);
    }

    static ActionReference Reference(int session) {
        var pair=new Pairs();
        pair.Add(new(ScopeKey,1));
        pair.Add(new(SessionKey,session));
        pair.Add(new(ActionKey,Move));
        return new ActionReference(pair);
    }
    static TypedValue MakeMove(int human,int person,int[] sides,int source,int target) {
        if (!JulyRun.ValidRoute(human,person,sides,source,target))
            throw new InvalidDataException("Invalid affiliate move");
        return BuildAffiliateRequest(human,person,sides,source,target);
    }
    static TypedValue BuildAffiliateRequest(int human,int person,int[] sides,int source,int target) {
        var data=new DynamicReference {IsInteroperable=true};
        var choices=new Values();
        foreach(var side in sides) if (side!=source) choices.Add(Option(side));
        var who=new Values();
        who.Add(DataRef(0x1000000+person));
        data.Add(Team,DataRef(0x18000000+sides[0]));
        data.Add(Context,DataRef(16782616));
        data.Add(Choices,TypedValue.CreateFromBoxed(choices));
        data.Add(Count,TypedValue.Create(1u));
        data.Add(Actor,DataRef(0x1000000+human));
        data.Add(Entity,DataRef(0x1000000+person));
        data.Add(People,TypedValue.CreateFromBoxed(who));
        data.Add(Choice,Option(target));
        data.Add(Confirm,TypedValue.Create(true));
        return TypedValue.CreateFromBoxed(data);
    }
    void CheckLiveCommands(bool holiday) {
        bool Ready()=>holiday?HolidayQueue():JulyIdle();
        if (julyDispatched || schools==null || channel==null || db==null || !Ready() || !julyChecked) return;
        if (sessionId is not int session || liveHuman is not int human) {
            Warn("JULY waiting for a verified manager reference."); return;
        }
        julyDispatched=true;
        queuedOnHoliday=holiday;
        if (selected is null or <0) {
            var today=day;
            bool Safe()=>!holiday && holidayEnabled && !blocked && !checkRecovery && trip==null &&
                job!=Job.Country && (selected is null or <0) && day==today && liveHuman==human &&
                sessionId==session && schools.Count==Academy.All.Length && JulyIdle() &&
                (career ? CareerMap.ValidName(approved) && CareerContext() :
                 trial && (Cycle.MatchesFile("TEST VACANZA 30 GIUGNO.fm",approved) ||
                 Cycle.MatchesFile("TEST VACANZA INVERNO.fm",approved)));
            if (!Safe()) { Warn("JULY unemployed outside the idle local trial. No change.");return; }
            if (plan.Length==0) return;
            int reassigned=db.ApplyJuly(today,schools,plan,Safe,career && CareerMap.ValidName(approved));
            Log.LogInfo($"JULY idle roster update verified {plan.Length} players, {reassigned} resized squad lists. No FM requests.");
            commands.AddRange(plan);
            foreach(var move in plan) {
                var ids=schools[move.Player.Parent].Sides;
                Log.LogInfo($"JULY registered {move.Player.Person} {ids[move.Player.Current].Id} -> {ids[move.Destination].Id} on {today:yyyy-MM-dd}.");
            }
            return;
        }
        var reference=Reference(session);
        foreach(var group in plan.GroupBy(m=>m.Player.Parent)) {
            var academy=schools[group.Key];
            var roster=db.Members(academy);
            var ids=academy.Sides;
            var a=academy.A;
            int[] sides=new[]{a.Parent,a.U23,a.U20,a.U18}.Where(uid=>uid>0).Select(uid=>ids[uid].Id).ToArray();
            foreach (var move in group) {
                if (!Ready() || liveHuman!=human || sessionId!=session) {
                    Log.LogWarning("JULY paused before completion. Check registrations at the next idle day.");
                    return;
                }
                int dest=ids[move.Destination].Id;
                int from=ids[move.Player.Current].Id;
                if (JulyRun.Verify(day,move,roster)!=CheckMove.Ready) {
                    Log.LogWarning($"JULY changed registration, skipped {move.Player.Person}");continue;
                }
                var data=MakeMove(human,move.Player.Person,sides,from,dest);
                if (!julyRun.Claim(day,move,true,Ready(),File.Exists(StopFile),control!.m_gameManagersOnClient.Value)) continue;
                channel.SendEvent((uint)InteropEventIDs.EventFmxDoAction,reference,data);
                commands.Add(move);
                Log.LogInfo($"JULY requested {move.Player.Person} {from} -> {dest} on {day:yyyy-MM-dd}.");
            }
        }
        Log.LogInfo($"JULY submitted {commands.Count}/{plan.Length}. Pending simulation.");
    }
    void VerifyCommands() {
        if (schools==null || db==null || commands.Count==0 || !julyRun.CheckDue(day) || !Idle()) return;
        int target=0;
        var counts=new List<string>();
        foreach(var group in commands.GroupBy(c=>c.Player.Parent)) {
            var school=schools[group.Key];
            var rows=db.Members(school);
            int matched=JulyRun.Observe(group,rows).Arrived;
            target+=matched;
            counts.Add($"JULY result {school.A.Name} {matched}/{group.Count()}");
        }
        if (julyRun.AwaitSettlement(day,queuedOnHoliday,target,commands.Count)) {
            Log.LogInfo($"JULY pending {day:yyyy-MM-dd} destinations={target}/{commands.Count}. Recheck after the next simulation without resubmitting.");
            return;
        }
        foreach (var line in counts) Log.LogInfo(line);
        Log.LogInfo($"JULY checked {day:yyyy-MM-dd} destinations={target}/{commands.Count}");
        commands.Clear();
    }
}
