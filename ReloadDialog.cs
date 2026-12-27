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

    bool HoldReloadContinue()=>reload is {Pending:true} && CanVerifyCareer();

    bool HoldReloadOk()=>HoldReloadContinue() && DialogManager.Instance is {} dm &&
        dm.IsDialogVisible(ReloadId) && dm.m_currentDialog.Value.Type==ReloadId;

    // Let verification resume when FM next returns to idle. The dialog's
    // display timeout has no bearing on whether a valid career can activate.
    void UpdateReload() {
        if(reload is not { Started:true } check)return;
        long now=Environment.TickCount64;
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
                if(check.Pending && (!CanVerifyCareer() || !Idle()))return;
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
                if(check.Result is not {} result) {
                    var enabled=!HoldReloadContinue();
                    if(ui.m_primaryButton is {} button && button.enabledSelf!=enabled)
                        button.SetEnabled(enabled);
                    return;
                }
                ui.m_primaryButton?.SetEnabled(true);
                if(ReplaceStatus(ui.m_dialogRoot,result)) {
                    noticeUpdated=true;
                    Log.LogInfo("RELOAD dialog updated. "+result);
                } else if(now-noticeTime>ReloadCheck.LimitMs) {
                    // A skin with a different tree can still display the final status.
                    dm.CloseDialog(ReloadId);
                    ui.CreateOkDialog(ReloadId,"Youth Intake Live",result,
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
