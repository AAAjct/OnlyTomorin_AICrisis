using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        CanvasGroup pauseGroup;
        RectTransform pauseCard;
        TrialSettingsPanel settingsView;
        public bool SettingsOpen => settingsView && settingsView.IsOpen;
        void InitializeSettings()
        {
            bool online=TrialNetworkManager.SessionActive;
            var card=Panel("Pause",pauseBackdrop,new Vector2(.5f,.5f),Vector2.zero,new Vector2(420,online?362:320),CyberMenu.Glass);
            pauseCard=card;
            pauseGroup=pauseBackdrop.gameObject.AddComponent<CanvasGroup>();
            card.pivot=new Vector2(.5f,.5f);
            TrialModalBackdrop.Bind(pauseBackdrop,card,()=>{game.Resume();game.Input.SuppressCombat();});
            Label("Title",card,"暂停",new Vector2(0,1),new Vector2(0,-26),new Vector2(420,66),44,ivory,TextAnchor.MiddleCenter).font=CyberMenu.Brush;
            Panel("Divider",card,new Vector2(0,1),new Vector2(48,-95),new Vector2(324,2),Color.white);
            resumeButton=PauseButton("继续游戏",0,game.Resume);
            PauseButton("设置",1,OpenSettings);
            PauseButton("返回至主菜单",2,game.ReturnToTitle);
            if(online)Label("Online",card,"联机时游戏仍在运行。",new Vector2(0,1),new Vector2(0,-309),new Vector2(420,32),17,muted,TextAnchor.MiddleCenter);
            UnityEngine.UI.Button PauseButton(string text,int index,UnityEngine.Events.UnityAction action)
            {
                var button=Button(text,card,new Vector2(48,-101-index*67),new Vector2(324,58),text,null,edge:false);
                button.onClick.AddListener(()=>
                {
                    if(!pauseGroup.interactable || game.Mode!=TrialMode.Paused)return;
                    pauseGroup.interactable=false;
                    CyberMenu.Press(button,()=>
                    {
                        if(pauseGroup.interactable || !pauseGroup.blocksRaycasts || game.Mode!=TrialMode.Paused || SettingsOpen)return;
                        pauseGroup.interactable=true;
                        action();
                    });
                });
                var label=button.GetComponentInChildren<UnityEngine.UI.Text>();
                label.alignment=TextAnchor.MiddleCenter;
                label.rectTransform.anchoredPosition=Vector2.zero;
                label.rectTransform.sizeDelta=new Vector2(324,58);
                label.font=CyberMenu.Brush;
                label.fontSize=28;
                return button;
            }
            settingsView=TrialSettingsPanel.Create(root,font,CloseSettings);
        }
        static void Navigate(UnityEngine.UI.Selectable control,UnityEngine.UI.Selectable up,UnityEngine.UI.Selectable down)
        {control.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.Explicit,selectOnUp=up,selectOnDown=down};}
        public void OpenSettings()
        {
            if(game.Mode!=TrialMode.Paused)return;
            game.Input.ResetSprint();menu.gameObject.SetActive(false);CyberMenu.SlidePanel(pauseGroup,pauseCard,false);settingsView.Show();
        }
        public void CloseSettings()
        {
            if(!SettingsOpen)return;settingsView.Hide();
            if(game.Mode==TrialMode.Paused)RefreshMenu();
        }
    }
}
