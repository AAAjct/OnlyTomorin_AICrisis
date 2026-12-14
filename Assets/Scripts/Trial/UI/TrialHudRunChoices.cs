using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        GameObject boonPanel;
        UnityEngine.UI.Text boonDescription;
        readonly UnityEngine.UI.Button[] boonButtons=new UnityEngine.UI.Button[3];
        readonly Dictionary<TrialPlayer,RectTransform> nameplates=new Dictionary<TrialPlayer,RectTransform>();
        readonly List<TrialPlayer> expiredNameplates=new List<TrialPlayer>();
        bool boonWasOpen;
        UnityEngine.UI.Text partyWaiting;
        TrialBoon shownOfferA,shownOfferB,shownOfferC;
        readonly UnityEngine.UI.Text[] boonLabels=new UnityEngine.UI.Text[3];
        UnityEngine.UI.Image impactFlash;
        Color flashTint;
        float flashUntil;
        bool choiceNavigation;

        void UpdateChoiceInput()
        {
            var mouse=Mouse.current;
            if(mouse!=null && (mouse.delta.ReadValue().sqrMagnitude>.1f || mouse.leftButton.wasPressedThisFrame))
                choiceNavigation=false;
            var keys=Keyboard.current;
            var pad=Gamepad.current;
            bool choosing=game.Player.ChoosingBoon && game.Mode==TrialMode.Playing;
            if((keys!=null && (keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame ||
                keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                choosing && (keys.wKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame))) ||
               (pad!=null && (pad.dpad.ReadValue().sqrMagnitude>.1f || pad.leftStick.ReadValue().sqrMagnitude>.25f || pad.buttonSouth.wasPressedThisFrame)))
                choiceNavigation=true;
        }

        void UpdateChoiceFocus(UnityEngine.UI.Button[] buttons)
        {
            var selected=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            bool hasSelection=false;
            foreach(var button in buttons)
            {
                button.GetComponent<TrialMenuFocus>().ShowSelection(choiceNavigation);
                hasSelection|=selected==button.gameObject;
            }
            if(choiceNavigation && !hasSelection && EventSystem.current)buttons[0].Select();
        }
        void InitializeImpactFlash()
        {
            var rect=Panel("Impact flash",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            impactFlash=rect.GetComponent<UnityEngine.UI.Image>();impactFlash.raycastTarget=false;
        }

        public void Flash(Color color)
        {
            if(InkMainMenu.ReducedMotion)return;
            if(!impactFlash)InitializeImpactFlash();
            flashTint=color;flashUntil=Time.unscaledTime+.16f;impactFlash.transform.SetAsLastSibling();
        }

        void UpdateRunChoices()
        {
            if(impactFlash)
            {
                if(InkMainMenu.ReducedMotion){flashUntil=0;impactFlash.color=Color.clear;}
                else {var color=flashTint;color.a*=Mathf.Clamp01((flashUntil-Time.unscaledTime)/.16f);impactFlash.color=color;}
            }
            bool choosing=!game.Player.ChoosingRunAffix && game.Player.ChoosingBoon && game.Mode==TrialMode.Playing;
            bool waiting=TrialNetworkManager.SessionActive && TrialNetworkManager.Current.WaitingForBoons && !game.Player.ChoosingBoon && game.Mode==TrialMode.Playing;
            if(waiting && !partyWaiting)partyWaiting=Label("Party boon waiting",root,"等待同伴选择祝福…",new Vector2(.5f,.5f),new Vector2(-260,80),new Vector2(520,50),25,gold,TextAnchor.MiddleCenter);
            if(partyWaiting)partyWaiting.gameObject.SetActive(waiting);
            if(choosing && !boonPanel)
            {
                var overlay=Panel("Choose a run boon",root,Vector2.zero,Vector2.zero,Vector2.zero,new Color(.015f,.025f,.035f,.62f));
                overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;boonPanel=overlay.gameObject;
                var card=Panel("Three choices",overlay,new Vector2(0,.5f),new Vector2(0,450),new Vector2(664,900),black);
                card.pivot=new Vector2(0,.5f);card.anchoredPosition=Vector2.zero;
                card.localScale=Vector3.one*Mathf.Min(1,root.rect.width/690,root.rect.height/780);
                Panel("Seal",card,new Vector2(0,1),new Vector2(76,-166),new Vector2(7,44),new Color(.76f,.15f,.08f));
                Label("Boon heading",card,"入庭择一",new Vector2(0,1),new Vector2(106,-153),new Vector2(410,70),41,ivory,TextAnchor.MiddleLeft);
                boonDescription=Label("Boss boon",card,"",new Vector2(0,1),new Vector2(78,-242),new Vector2(520,76),18,gold);
                for(int i=0;i<3;i++)
                {
                    int slot=i;
                    boonButtons[i]=Button("Boon "+i,card,new Vector2(72,-347-i*128),new Vector2(524,128),"",()=>{
                        var player=game.Player;game.SelectRunBoon(slot==0?player.OfferA:slot==1?player.OfferB:player.OfferC);
                    });
                    var label=boonButtons[i].GetComponentInChildren<UnityEngine.UI.Text>();boonLabels[i]=label;label.fontSize=22;label.alignment=TextAnchor.MiddleLeft;
                }
            }
            if(boonPanel)
            {
                boonPanel.SetActive(choosing);
                if(choosing)
                {
                    Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                    if(!boonWasOpen)
                    {
                        choiceNavigation=false;
                        if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
                    }
                    UpdateChoiceFocus(boonButtons);
                    var p=game.Player;
                    if(!boonWasOpen || p.OfferA!=shownOfferA || p.OfferB!=shownOfferB || p.OfferC!=shownOfferC)
                    {
                        shownOfferA=p.OfferA;shownOfferB=p.OfferB;shownOfferC=p.OfferC;
                        for(int i=0;i<3;i++){var offer=i==0?p.OfferA:i==1?p.OfferB:p.OfferC;boonLabels[i].text=TrialRunBoons.Name(offer)+"\n<size=17>"+TrialRunBoons.Description(offer)+"</size>";}
                        var lastEnemy=game.Enemies.Count>0?game.Enemies[game.Enemies.Count-1]:null;
                        var fish=lastEnemy?lastEnemy.Boss:null;
                        boonDescription.text=game.IsChampionStage?TrialChampionCatalog.Lesson(game.Level):fish?"大肥鱼　"+TrialRunBoons.BossName(fish.Boon):"";
                    }
                }
            }
            boonWasOpen=choosing;
        }

        void UpdatePlayerNameplates()
        {
            if(!TrialNetworkManager.SessionActive)return;
            var network=TrialNetworkManager.Current;
            expiredNameplates.Clear();
            foreach(var pair in nameplates)if(!pair.Key){if(pair.Value)Destroy(pair.Value.gameObject);expiredNameplates.Add(pair.Key);}
            foreach(var player in expiredNameplates)nameplates.Remove(player);
            foreach(var actor in network.Players)
            {
                if(!actor || actor==game.Player)continue;
                if(!nameplates.TryGetValue(actor,out var plate))
                {
                    plate=Panel("Player nameplate",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(170,42),Color.clear);
                    plate.pivot=new Vector2(.5f,0);
                    Label("Name",plate,"",new Vector2(0,1),Vector2.zero,new Vector2(170,24),14,ivory,TextAnchor.MiddleCenter);
                    Bar("Health",plate,new Vector2(0,-29),new Vector2(170,5),game.IsArena?new Color(.9f,.23f,.12f):new Color(.45f,.8f,.55f));
                    nameplates[actor]=plate;
                }
                plate.gameObject.SetActive(actor.Alive && game.Mode==TrialMode.Playing);
                if(!plate.gameObject.activeSelf)continue;
                ScreenPosition(plate,actor.transform.position+Vector3.up*2.2f);
                plate.GetComponentInChildren<UnityEngine.UI.Text>().text=network.NameOf(actor);
                plate.Find("Health background/Health").GetComponent<UnityEngine.UI.Image>().fillAmount=actor.Health/actor.MaxHealth;
            }
        }
    }
}
