using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string StatusId="ColorsDev.YIL.Status";
    static readonly Version InstalledYilVersion=typeof(Plugin).Assembly.GetName().Version!;
    static readonly string InstalledYilLabel=InstalledYilVersion.ToString(InstalledYilVersion.Build==0?2:3);
    SI.Bindable.Panel? statusPanel;
    VisualElement? statusDrawer;
    Button? statusDetails;
    Button? statusToggle;
    Button? updateDetails;
    Label? statusLabel;
    Label? statusToggleLabel;
    Label? updateLabel;
    bool statusExpanded;
    Font? statusFont;
    long nextStatusUpdate;
    bool statusFailureLogged;

    bool StatusActive() => career && juneSession && db!=null && !blocked && !checkRecovery &&
        !managerChanged && CareerContext() && !File.Exists(StopFile);
    bool StatusChecking() => !blocked && (pendingRotation.HasValue || savedBranch!=null ||
        career && season.Career==null);

    void ClearStatusButton() {
        statusPanel=null;
        statusDrawer?.RemoveFromHierarchy();
        statusDrawer=null;
        statusDetails=null;
        statusToggle=null;
        updateDetails=null;
        statusLabel=null;
        statusToggleLabel=null;
        updateLabel=null;
        statusExpanded=false;
        nextStatusUpdate=0;
        statusFailureLogged=false;
    }

    void UpdateStatusButton() {
        long now=Environment.TickCount64;
        if(now<nextStatusUpdate)return;
        nextStatusUpdate=now+250;

        try {
            var dm=DialogManager.Instance;
            bool show=control!=null && !control.IsLoading && tabs is {m_hasNoCurrentManager:false} &&
                managerKnown && dm!=null && !dm.m_isDialogVisible && !dm.m_isPanelOpening && !dm.m_isPanelOpen;
            var root=tabs?.m_homeRibbonPanel?.Document?.Root?.panel?.visualTree ??
                statusPanel?.Document?.Root?.panel?.visualTree;
            if (!show || root==null || root.resolvedStyle.width<600 || root.resolvedStyle.height<340) {
                if(statusDrawer!=null)statusDrawer.style.display=DisplayStyle.None;
                return;
            }

            statusDrawer ??= MakeStatusDrawer();
            if(statusDrawer.parent?.Pointer!=root.Pointer) {
                statusDrawer.RemoveFromHierarchy();
                root.Add(statusDrawer);
                Log.LogInfo("STATUS button attached to the in-game HUD.");
            }

            bool active=StatusActive();
            bool checking=StatusChecking();
            string? update=PendingUpdateVersion;
            string toggleText=update==null?"YIL":"YIL ↑";
            if(statusToggleLabel!.text!=toggleText) {
                statusToggleLabel.text=toggleText;
                SetStatusExpanded(statusExpanded);
            }
            string state=active?"Attivo":checking?"Verifica":"Non attivo";
            string label=$"YIL {InstalledYilLabel} · {state}";
            if(statusLabel!.text!=label) {
                statusLabel.text=label;
                var color=active?new Color(0.06f,0.31f,0.25f):
                    checking?new Color(0.37f,0.25f,0.08f):new Color(0.21f,0.24f,0.31f);
                statusDetails!.style.backgroundColor=color;
                statusToggle!.style.backgroundColor=color;
                statusDetails.tooltip=active?"Disattiva Youth Intake Live":
                    checking?"Verifica in corso":"Attiva Youth Intake Live";
            }
            statusDrawer.style.display=DisplayStyle.Flex;
        } catch(Exception error) {
            if(!statusFailureLogged)Log.LogWarning("STATUS button unavailable: "+error.Message);
            statusFailureLogged=true;
            nextStatusUpdate=now+2000;
        }
    }

    VisualElement MakeStatusDrawer() {
        var drawer=new VisualElement {name="colorsdev-yil-status",pickingMode=PickingMode.Ignore};
        var style=drawer.style;
        style.position=Position.Absolute;
        style.right=24;
        style.bottom=8;
        style.flexDirection=FlexDirection.Row;

        updateDetails=MakeStatusButton(OpenUpdateDetails,170,out updateLabel);
        updateDetails.style.marginRight=4;
        updateDetails.style.backgroundColor=new Color(0.13f,0.27f,0.42f);
        updateLabel.text="Aggiornamento pronto";
        drawer.Add(updateDetails);

        statusDetails=MakeStatusButton(OpenStatus,184,out statusLabel);
        statusDetails.name="colorsdev-yil-status-details";
        statusDetails.tooltip="Dettagli sullo stato di Youth Intake Live";
        statusDetails.style.marginRight=4;
        drawer.Add(statusDetails);

        statusToggle=MakeStatusButton(ToggleStatusDrawer,48,out statusToggleLabel);
        statusToggle.name="colorsdev-yil-status-toggle";
        statusToggleLabel.text="YIL";
        drawer.Add(statusToggle);
        SetStatusExpanded(false);
        return drawer;
    }

    void ToggleStatusDrawer() => SetStatusExpanded(!statusExpanded);

    void SetStatusExpanded(bool expanded) {
        statusExpanded=expanded;
        statusDetails!.style.display=expanded?DisplayStyle.Flex:DisplayStyle.None;
        updateDetails!.style.display=expanded && PendingUpdateVersion!=null?DisplayStyle.Flex:DisplayStyle.None;
        statusToggle!.tooltip=PendingUpdateVersion is {} version
            ? $"Aggiornamento {version} pronto. Verrà installato al prossimo avvio di Football Manager."
            : expanded?"Nascondi lo stato di Youth Intake Live":"Mostra lo stato di Youth Intake Live";
    }

    void OpenUpdateDetails() {
        if(PendingUpdateVersion is {} version)
            ShowStatusMessage($"Youth Intake Live {version} è pronto. Verrà installato al prossimo avvio di Football Manager.");
    }

    Button MakeStatusButton(Action action,int width,out Label label) {
        var button=new Button((Il2CppSystem.Action)action);
        var style=button.style;
        style.marginTop=0;
        style.marginBottom=0;
        style.marginRight=0;
        style.marginLeft=0;
        style.paddingLeft=8;
        style.paddingRight=8;
        style.height=32;
        style.width=width;
        style.alignItems=Align.Center;
        style.justifyContent=Justify.Center;
        label=new Label {pickingMode=PickingMode.Ignore};
        statusFont ??= Font.CreateDynamicFontFromOSFont("Segoe UI",14);
        if(statusFont!=null) {
            label.style.unityFont=statusFont;
            label.style.unityFontDefinition=FontDefinition.FromFont(statusFont);
        }
        label.style.color=Color.white;
        label.style.fontSize=14;
        button.Add(label);
        style.borderTopLeftRadius=7;
        style.borderTopRightRadius=7;
        style.borderBottomLeftRadius=7;
        style.borderBottomRightRadius=7;
        return button;
    }

    void OpenStatus() {
        try {
            var dm=DialogManager.Instance;
            if(dm==null || dm.m_isDialogVisible || dm.m_isPanelOpening || dm.m_isPanelOpen)return;
            if(StatusChecking())return;
            if(juneSession && !blocked && !checkRecovery && !managerChanged &&
               !File.Exists(StopFile) && VerifiedCareerContext()) {
                if(!Idle() || active!=null || season.Active || split!=null || restarting) {
                    ShowStatusMessage("Attendi la fine dell’elaborazione prima di cambiare lo stato di YIL.");
                    return;
                }
                SetCareerPauseFile(CareerPauseFile,!careerPaused);
                careerPaused=!careerPaused;
                if(careerPaused)CloseIntake();
                nextStatusUpdate=0;
                Log.LogInfo("CAREER YIL "+(careerPaused?"paused":"resumed")+" by the player.");
                return;
            }
            if(!RequestSetupFromStatus())
                ShowStatusMessage("YIL non è attivo. Salva la carriera in locale e ricaricala per avviare la verifica.");
        } catch(Exception error) {Log.LogWarning("STATUS dialog unavailable: "+error.Message);}
    }

    static void ShowStatusMessage(string detail) =>
        FMDialogHandler.Instance?.CreateOkDialog(StatusId,"Youth Intake Live",detail,
            new Il2CppSystem.Nullable<DoNotShowAgainDialogID>());
}
