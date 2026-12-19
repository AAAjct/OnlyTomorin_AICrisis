using UnityEngine;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        RectTransform touchRoot;
        GameObject touchControls,touchMenu;
        Rect safeArea;
        void InitializeTouchControls(bool force=false)
        {
            if(!Application.isMobilePlatform && !force)return;
            if(touchRoot)return;
            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            touchRoot=Panel("Mobile safe area",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            touchRoot.pivot=new Vector2(.5f,.5f);
            touchControls=Panel("Touch gameplay",touchRoot,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear).gameObject;
            var holder=(RectTransform)touchControls.transform;holder.anchorMin=Vector2.zero;holder.anchorMax=Vector2.one;holder.offsetMin=holder.offsetMax=Vector2.zero;
            var lookPad=Panel("Drag to look",holder,new Vector2(.5f,0),Vector2.zero,Vector2.zero,Color.clear);
            lookPad.anchorMax=Vector2.one;lookPad.offsetMin=Vector2.zero;lookPad.offsetMax=Vector2.zero;
            var look=BindTouch(lookPad);look.Look=true;
            // A transparent left-side pad owns its finger until release, including
            // drags outside the visible stick. Right-side buttons stay on top.
            var movePad=Panel("Move touch area",holder,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            movePad.anchorMax=new Vector2(.5f,1);movePad.offsetMin=movePad.offsetMax=Vector2.zero;
            var atlas=Resources.Load<Texture2D>("Trial/Icons/Touch");
            RectTransform Disc(string label,RectTransform parent,Vector2 anchor,Vector2 center,float size,int tile)
            {
                var image=new GameObject(label,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                image.texture=atlas;
                image.uvRect=new Rect((tile%4)*.25f,(2-tile/4)/3f,.25f,1f/3);
                image.raycastTarget=false;
                var rect=image.rectTransform;
                rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=anchor;
                rect.anchoredPosition=center;rect.sizeDelta=Vector2.one*size;
                return rect;
            }
            var move=BindTouch(movePad);move.Stick=true;
            move.StickVisual=Disc("Move joystick",movePad,Vector2.zero,new Vector2(205,197),262,8);
            move.Knob=Disc("Thumb",move.StickVisual,new Vector2(.5f,.5f),Vector2.zero,99,9);

            TrialTouchControl ActionButton(string label,int tile,byte action,float x,float y,float size)
            {
                var anchor=x<0?Vector2.right:Vector2.zero;
                var control=BindTouch(Disc(label,holder,anchor,new Vector2(x,y),size,tile));
                control.Action=action;
                return control;
            }
            ActionButton("轻击",0,1,-160,182,194);
            ActionButton("重击",1,2,-260,373,158);
            ActionButton("闪避",2,4,-360,132,166);
            ActionButton("格挡",3,0,-430,318,152).Guard=true;
            if(TrialBindings.JumpEnabled)ActionButton("跳跃",4,64,-259,529,108);
            ActionButton("锁定",5,16,-98,569,118);
            var potion=ActionButton("药瓶",6,8,-98,407,136);
            flaskText.rectTransform.SetParent(potion.transform,false);
            flaskText.rectTransform.anchorMin=flaskText.rectTransform.anchorMax=Vector2.one;
            flaskText.rectTransform.anchoredPosition=new Vector2(-44,-86);flaskText.rectTransform.sizeDelta=new Vector2(40,40);
            flaskText.fontSize=28;flaskText.color=ivory;
            var pause=BindTouch(Disc("暂停",touchRoot,Vector2.one,new Vector2(-73,-69),88,7));
            pause.Action=128;touchMenu=pause.gameObject;
            skillStrip.SetActive(false);
            potionSlot.gameObject.SetActive(false);
            var vitals=(RectTransform)stats.transform;
            vitals.SetParent(touchRoot,false);
            vitals.anchorMin=vitals.anchorMax=Vector2.up;
            vitals.localScale=Vector3.one*1.35f;
            vitals.anchoredPosition=new Vector2(-70,-82);
            bossPanel.SetParent(touchRoot,false);
            bossPanel.anchorMin=bossPanel.anchorMax=new Vector2(.5f,1);
            bossPanel.anchoredPosition=new Vector2(-440,-38);
            arenaScore.rectTransform.anchoredPosition=new Vector2(-540,-37);
        }
        TrialTouchControl BindTouch(RectTransform rect)
        {
            rect.GetComponent<Graphic>().raycastTarget=true;
            var control=rect.gameObject.AddComponent<TrialTouchControl>();control.Input=game.Input;return control;
        }
        void UpdateTouchControls()
        {
            if(!touchRoot)return;
            if(safeArea!=Screen.safeArea || touchRoot.anchorMax==touchRoot.anchorMin)
            {
                safeArea=Screen.safeArea;
                touchRoot.anchorMin=new Vector2(safeArea.xMin/Screen.width,safeArea.yMin/Screen.height);
                touchRoot.anchorMax=new Vector2(safeArea.xMax/Screen.width,safeArea.yMax/Screen.height);
                touchRoot.offsetMin=touchRoot.offsetMax=Vector2.zero;
            }
            bool playing=game.Mode==TrialMode.Playing && game.Player.Alive && !game.Player.ChoosingBoon && !game.Finishing;
            if(touchControls.activeSelf!=playing){touchControls.SetActive(playing);game.Input.ClearTouch();}
            if(touchMenu.activeSelf!=playing)touchMenu.SetActive(playing);
        }
    }
}
