using FM.UI;
using SI.Bindable;
using UnityEngine.UIElements;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string ReloadId="ColorsDev.YIL.Reload";
    ReloadCheck? reload;
    bool noticeSent,noticeUpdated,noticeSeen,noticeUnavailable;
    long noticeTime;

    static bool ReplaceStatus(VisualElement? root,string text,string previous=ReloadCheck.Waiting,int depth=0) {
        if(root==null || depth>24)return false;
        if(root.TryCast<TextElement>() is {} label && label.text==previous) {
            label.text=text;
            return true;
        }
        for(int i=0;i<root.childCount;i++)
            if(ReplaceStatus(root.ElementAt(i),text,previous,depth+1))return true;
        return false;
    }

    void ClearReload() {
        reload=null;
        if(noticeSent)try {
            var dm=DialogManager.Instance;
            if(dm!=null && dm.IsDialogVisibleOrQueued(ReloadId)) {
                if(dm.IsDialogVisible(ReloadId))FMDialogHandler.Instance?.m_primaryButton?.SetEnabled(true);
                dm.CloseDialog(ReloadId);
            }
        } catch(Exception e){Log.LogWarning("YIL dialog cleanup "+e.Message);}
        noticeSent=noticeSeen=noticeUpdated=noticeUnavailable=false;
        noticeTime=0;
    }

    // Only FM's own modal handles OK. Never send a continue event, change
    // the date, persist an inbox item or react to another dialog's buttons.
    void UpdateReload() {
        if(reload is not { Started:true } check)return;
        long now=Environment.TickCount64;
        if(check.Expired(now)) {
            blocked=true;
            Warn("CAREER inactive. Reload did not settle.");
        }
        if(blocked)check.Finish(false,0,0,false);
        try {
            if(noticeUnavailable) {
                if(check.Result!=null)ClearReload();
                return;
            }
            var dm=DialogManager.Instance;
            var ui=FMDialogHandler.Instance;
            if(dm==null || ui==null) {
                if(check.Result!=null)ClearReload();
                return;
            }
            if(!noticeSent) {
                if(dm.m_isDialogVisible || dm.m_isPanelOpening || dm.m_isPanelOpen) {
                    if(check.Result!=null && noticeTime!=0 && now-noticeTime>ReloadCheck.LimitMs)ClearReload();
                    else if(noticeTime==0)noticeTime=now;
                    return;
                }
                if(noticeTime==0)noticeTime=now;
                if(now-noticeTime<400)return;
                noticeSent=true;
                noticeTime=now;
                // The optional interop argument must be a boxed empty Nullable.
                ui.CreateOkDialog(ReloadId,"Youth Intake Live",check.Result??ReloadCheck.Waiting,
                    new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
                noticeUpdated=check.Result!=null;
                Log.LogInfo("RELOAD native dialog requested.");
                return;
            }
            if(dm.IsDialogVisible(ReloadId) && dm.m_currentDialog.Value.Type==ReloadId) {
                if(!noticeSeen)Log.LogInfo("RELOAD native dialog open.");
                noticeSeen=true;
                if(noticeUpdated)return;
                if(check.Result==null) {
                    if(ui.m_primaryButton is {} button && button.enabledSelf)button.SetEnabled(false);
                    return;
                }
                ui.m_primaryButton?.SetEnabled(true);
                if(ReplaceStatus(ui.m_dialogRoot,check.Result)) {
                    noticeUpdated=true;
                    Log.LogInfo("RELOAD dialog updated. "+check.Result);
                } else if(now-noticeTime>ReloadCheck.LimitMs) {
                    // A skin with a different tree can still display the final status.
                    dm.CloseDialog(ReloadId);
                    ui.CreateOkDialog(ReloadId,"Youth Intake Live",check.Result,
                        new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
                    noticeUpdated=true;
                }
            } else if(!dm.IsDialogVisibleOrQueued(ReloadId) && (noticeSeen || now-noticeTime>ReloadCheck.LimitMs)) {
                if(check.Result==null)return;
                Log.LogInfo("RELOAD dialog closed. No activation requested by the button.");
                ClearReload();
            }
        } catch(Exception e) {
            Log.LogWarning("RELOAD dialog unavailable. "+e);
            if(check.Result!=null)ClearReload();
            else noticeUnavailable=true;
        }
    }
}
