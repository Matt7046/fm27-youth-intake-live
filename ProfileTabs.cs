using BepInEx;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using Nav=GameWorldTabsAndBookmarksModule;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    ProfileIndex? profileIndex;
    int profileLog;
    static string ProfileOff=>Path.Combine(Paths.ConfigPath,"FirstTeamNavigation.off");

    void BindProfileTabs(Dictionary<int,ClubLists.School> schools)
    {
        profileLog=0;
        profileIndex=null;
        try {
            profileIndex=new ProfileIndex(schools);
            Log.LogInfo($"PROFILE clubs={schools.Count} youth={profileIndex.Count}.");
        }catch(Exception e){Log.LogWarning("Profile tabs inactive. "+e.Message);}
    }
    void WatchProfileTabs(Harmony h)
    {
        try {
            h.Patch(AccessTools.Method(typeof(Nav),"SetCurrentViewedEntity")??throw new MissingMethodException(),
                prefix:new HarmonyMethod(typeof(Plugin),nameof(ProfileClub)));
            h.Patch(AccessTools.Method(typeof(Nav),"OnOpenSubtabEvent")??throw new MissingMethodException(),
                prefix:new HarmonyMethod(typeof(Plugin),nameof(ProfileClick)));
        }catch(Exception e){Log.LogWarning("Profile tabs unavailable. "+e.Message);}
    }

    // Only the header's current entity changes. Preserve the original panel
    // arguments, e.g. a direct search must still display the U20 profile.
    static void ProfileClub(Nav __instance,ref TypedValue __1)
    {
        var p=plugin;
        if(p?.profileIndex==null || !p.career || p.tabs?.Pointer!=__instance.Pointer || p.blocked)return;
        try {
            if(__1==null || __1.IsNull || __1.Get()?.TryCast<ClubReference>() is not {} child ||
               !p.profileIndex.TryParent(child.Index,out var route) || !p.CareerContext() ||
               File.Exists(StopFile)||File.Exists(ProfileOff))return;
            var parent=ParentReference(child,route.ParentIndex);
            if(parent==null) {
                if(p.profileLog++<160)p.Log.LogWarning($"PROFILE invalid reference for {route.ChildUid}. No change.");
                return;
            }
            var boxed=TypedValue.CreateFromBoxed(parent);
            if(boxed==null || boxed.IsNull || boxed.Get()?.TryCast<ClubReference>()?.Index!=route.ParentIndex)return;
            __1=boxed;
            if(p.profileLog++<160)p.Log.LogInfo($"PROFILE youth={route.ChildUid} club={child.Index} -> parent={route.ParentUid} club={parent.Index}.");
        }catch(Exception e){if(p.profileLog++<160)p.Log.LogWarning("Profile lookup "+e.Message);}
    }

    // Carry only the source session's keys. No club or team object is mutated.
    static ClubReference? ParentReference(ClubReference child,int index)
    {
        const uint dref=0x64726566;
        var source=child.m_id;
        int original=child.CombinedIndexAndType;
        if(index<0 || index>=0xffffff || (original&0xffffff)!=child.Index ||
           source==null || source.Count is <1 or >16)return null;
        int packed=(original&~0xffffff)|index;
        var pairs=new Il2CppSystem.Collections.Generic.List<InteropReference.Pair>();
        int changes=0;
        for(int i=0;i<source.Count;i++){
            var pair=source[i];
            if(pair.ID==dref){
                if(pair.Value!=original)return null;
                pairs.Add(new InteropReference.Pair(dref,packed));changes++;
            }else pairs.Add(pair);
        }
        if(changes!=1)return null;
        var result=new ClubReference(pairs);
        if(result.Index!=index || result.CombinedIndexAndType!=packed || result.Type!=child.Type ||
            result.ID.ID!=child.ID.ID || result.m_id?.Count!=source.Count)return null;
        for(int i=0;i<source.Count;i++){
            var a=source[i];var b=result.m_id[i];
            if(a.ID!=b.ID || b.Value!=(a.ID==dref?packed:a.Value))return null;
        }
        return result;
    }

    static void ProfileClick(Nav __instance,OpenSubtabEvent __0)
    {
        var p=plugin;
        if(p?.profileIndex==null || p.profileLog>=160 || p.tabs?.Pointer!=__instance.Pointer)return;
        try{
            if(__0?.SubtabPanelID?.ID!=1381513472)return;
            var list=__instance.m_currentSubtabsList?.SubMenus;
            if(list==null || list.Count>80)return;
            const string root="gameworldsubtabsandbookmarks.CurrentViewedClub.";
            int main=-1,menu=-1,profile=-1;
            var kids=new List<int>();
            for(int i=0;i<list.Count;i++){
                var row=list[i];
                var info=row?.PropertyValue;
                string? path=info?.m_objectUniqueIDBindingPath?.Path;
                if(info==null || path==null || !path.StartsWith(root,StringComparison.OrdinalIgnoreCase))continue;
                if(info.PanelUID==3146487296)profile=info.ObjectUniqueID;
                if(info.PanelUID!=1381513472)continue;
                if(path.Equals(root+"MainTeam.UniqueId",StringComparison.OrdinalIgnoreCase)){
                    main=info.ObjectUniqueID;
                    if(row!.ChildList is {Count:>0} child)menu=child[0]?.PropertyValue?.ObjectUniqueID??-1;
                }else if(info.ObjectUniqueID>0)kids.Add(info.ObjectUniqueID);
            }
            if(main<=0)return;
            p.profileLog++;
            p.Log.LogInfo($"PROFILE click={__0.ObjectUniqueID} profile={profile} main={main} dropdown={menu} youth={string.Join(",",kids)}.");
        }catch(Exception e){if(p.profileLog++<160)p.Log.LogWarning("Profile menu "+e.Message);}
    }
}
