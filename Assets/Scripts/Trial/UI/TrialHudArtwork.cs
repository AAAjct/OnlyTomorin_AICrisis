using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        GameObject skillStrip,gameEmblem;
        RectTransform potionSlot;
        int artworkBindingVersion=-1;
        bool artworkPad;
        UnityEngine.UI.Text[] skillKeys=new UnityEngine.UI.Text[6];
        UnityEngine.UI.Image[] skillImages=new UnityEngine.UI.Image[6];
        UnityEngine.UI.Image[] skillMarks=new UnityEngine.UI.Image[6];

        void InitializeArtwork()
        {
            gameEmblem=Icon("Game emblem",menu,"GameIcon",new Vector2(0,1),new Vector2(526,-195),new Vector2(88,88)).gameObject;
            menuTitle.rectTransform.sizeDelta=new Vector2(455,110);
            skillStrip=Panel("Skills",root,new Vector2(1,0),new Vector2(-382,120),new Vector2(340,88),Color.clear).gameObject;
            skillStrip.SetActive(false);
            string[] assets={"LightSlash","HeavySlash","Parry","Dodge","MoonDew","TargetLock"};
            string[] keys={"Attack","Heavy","Guard","Dodge","Heal","Lock"};
            for(int i=0;i<assets.Length;i++)
            {
                bool potion=i==4;
                int column=i>4?i-1:i;
                var slot=Panel(assets[i]+" slot",potion?stats.GetComponent<RectTransform>():skillStrip.GetComponent<RectTransform>(),new Vector2(0,1),potion?new Vector2(24,-18):new Vector2(column*68,0),new Vector2(56,84),Color.clear);
                if(potion)
                {
                    potionSlot=slot;
                    Icon("Jade setting",slot,"DewSeal",new Vector2(0,1),new Vector2(-24,24),new Vector2(104,104));
                }
                skillImages[i]=Icon(assets[i],slot,assets[i],new Vector2(0,1),potion?new Vector2(-6,10):Vector2.zero,potion?new Vector2(68,68):new Vector2(56,56));
                skillMarks[i]=Panel("Active",slot,new Vector2(0,1),new Vector2(14,-57),new Vector2(28,2),Color.clear).GetComponent<UnityEngine.UI.Image>();
                skillKeys[i]=Label("Key",slot,TrialBindings.Display(keys[i]),new Vector2(0,1),new Vector2(0,-64),new Vector2(56,20),11,muted,TextAnchor.MiddleCenter);
                if(potion)
                {
                    flaskText.rectTransform.SetParent(slot,false);flaskText.rectTransform.anchorMin=flaskText.rectTransform.anchorMax=new Vector2(0,1);
                    flaskText.rectTransform.anchoredPosition=new Vector2(50,-61);flaskText.rectTransform.sizeDelta=new Vector2(32,30);flaskText.fontSize=23;flaskText.alignment=TextAnchor.MiddleCenter;flaskText.color=ivory;
                    flaskText.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor=black;
                    skillKeys[i].rectTransform.anchoredPosition=new Vector2(0,-82);
                    skillKeys[i].fontSize=15;skillKeys[i].color=ivory;
                    skillKeys[i].gameObject.AddComponent<UnityEngine.UI.Shadow>().effectColor=black;
                }
            }
        }

        UnityEngine.UI.Image Icon(string label,RectTransform parent,string asset,Vector2 anchor,Vector2 pos,Vector2 size)
        {
            var image=Panel(label,parent,anchor,pos,size,Color.white).GetComponent<UnityEngine.UI.Image>();
            image.sprite=Resources.Load<Sprite>("Trial/Icons/"+asset);image.preserveAspect=true;
            if(!image.sprite){image.color=Color.clear;Debug.LogError("Missing UI icon: "+asset,this);}
            return image;
        }

        void UpdateArtwork()
        {
            // Also hide strips created before a Play Mode script reload.
            if(skillStrip.activeSelf)skillStrip.SetActive(false);
            if(artworkBindingVersion!=TrialBindings.Version || artworkPad!=game.Input.UsingGamepad)
            {
                artworkBindingVersion=TrialBindings.Version;
                artworkPad=game.Input.UsingGamepad;
                string[] ids={"Attack","Heavy","Guard","Dodge","Heal","Lock"};
                for(int i=0;i<ids.Length;i++)skillKeys[i].text=TrialBindings.Display(ids[i],artworkPad?2:0);
            }
            gameEmblem.SetActive(game.Mode==TrialMode.Title);
            bool playing=game.Mode==TrialMode.Playing;
            if(!playing)return;
            var player=game.Player;
            SkillState(4,player.Alive&&player.Flasks>0&&(player.Health<player.MaxHealth||player.Stamina<player.MaxStamina),player.Action==FighterAction.Heal);
        }

        void SkillState(int index,bool available,bool active)
        {
            var tint=available||active||index==4&&game.Player.Flasks>0?Color.white:new Color(.48f,.48f,.48f,1);
            if(skillImages[index].sprite&&skillImages[index].color!=tint)skillImages[index].color=tint;
            var mark=active?gold:Color.clear;if(skillMarks[index].color!=mark)skillMarks[index].color=mark;
        }
    }
}
