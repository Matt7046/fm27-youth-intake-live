using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string StatusId="ColorsDev.YIL.Status";
    SI.Bindable.Panel? statusPanel;
    VisualElement? statusDrawer;
    Button? statusDetails;
    Button? statusToggle;
    Label? statusLabel;
    Label? statusToggleLabel;
    bool statusExpanded;
    bool statusFontSet;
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
        statusLabel=null;
        statusToggleLabel=null;
        statusExpanded=false;
        statusFontSet=false;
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

            if (!statusFontSet) {
                int budget=320;
                var text=StatusFontSource(statusPanel,ref budget);
                if (text!=null) {
                    var font=text.resolvedStyle.unityFontDefinition;
                    statusLabel!.style.unityFontDefinition=font;
                    statusToggleLabel!.style.unityFontDefinition=font;
                    statusFontSet=true;
                }
            }

            bool active=StatusActive();
            bool checking=StatusChecking();
            string label=active?"YIL · Attivo":checking?"YIL · Verifica":"YIL · Non attivo";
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

    private static TextElement? StatusFontSource(VisualElement? element,ref int budget) {
        if(element==null || budget--<=0 || !element.visible || element.resolvedStyle.display==DisplayStyle.None)
            return null;
        if(element.TryCast<TextElement>() is {} text && text.text is {Length:>2} &&
            text.worldBound.width>8 && text.resolvedStyle.fontSize>=10)
            return text;
        for(int i=0;i<element.childCount && budget>0;i++)
            if(StatusFontSource(element.ElementAt(i),ref budget) is {} source)return source;
        return null;
    }

    VisualElement MakeStatusDrawer() {
        var drawer=new VisualElement {name="colorsdev-yil-status",pickingMode=PickingMode.Ignore};
        var style=drawer.style;
        style.position=Position.Absolute;
        style.right=24;
        style.bottom=24;
        style.flexDirection=FlexDirection.Row;

        statusDetails=MakeStatusButton(OpenStatus,138,out statusLabel);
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
        statusToggle!.tooltip=expanded?"Nascondi lo stato di Youth Intake Live":
            "Mostra lo stato di Youth Intake Live";
    }

    static Button MakeStatusButton(Action action,int width,out Label label) {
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
