using UnityEngine;
using UnityEngine.EventSystems;

namespace TomorinTrial
{
    public sealed class TrialTouchControl : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IDragHandler
    {
        public TrialInput Input;
        public byte Action;
        public bool Stick,Look,Guard;
        public RectTransform Knob;
        public RectTransform StickVisual;
        Vector2 stickCenter,stickHome;
        Vector2 lastTap;
        float pressTime,lastTapTime=-1;
        int pointer=int.MinValue;
        UnityEngine.UI.Graphic surface;
        Color idleTint;
        void Awake(){surface=GetComponent<UnityEngine.UI.Graphic>();if(surface)idleTint=surface.color;}
        public void OnPointerDown(PointerEventData e)
        {
            if(pointer!=int.MinValue)return;pointer=e.pointerId;
            if(Look)pressTime=Time.unscaledTime;
            if(surface&&!Stick&&!Look)
            {
                surface.color=new Color(1,.82f,.47f);
                transform.localScale=Vector3.one*.91f;
            }
            if(Guard)Input.PressTouchGuard();
            else if(!Stick&&!Look){if(Action==2)Input.TouchHeavy=true;if(Action==1)Input.TouchLight=true;Input.PressTouch(Action);}
            if(Stick)
            {
                if(StickVisual)
                {
                    var rect=(RectTransform)transform;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out stickCenter);
                    stickHome=StickVisual.anchoredPosition;
                    StickVisual.anchoredPosition=stickCenter-rect.rect.min;
                }
                OnDrag(e);
            }
        }
        public void OnDrag(PointerEventData e)
        {
            if(pointer!=e.pointerId)return;
            if(Look){Input.TouchLook+=e.delta*(117f/Screen.height);return;}
            if(!Stick)return;
            var rect=(RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var local);
            float width=StickVisual?StickVisual.rect.width:rect.rect.width;
            var value=Vector2.ClampMagnitude((local-(StickVisual?stickCenter:rect.rect.center))/(width*.38f),1);
            Input.TouchMove=value.sqrMagnitude<.0081f?Vector2.zero:value;
            // A small release margin keeps a finger near the rim from flickering sprint.
            Input.TouchSprint=value.sqrMagnitude>=(Input.TouchSprint?.85f*.85f:.95f*.95f);
            if(Knob)Knob.anchoredPosition=value*width*.30f;
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(pointer!=e.pointerId)return;
            Release();
            if(!Look || e.dragging || Time.unscaledTime-pressTime>.25f)return;
            if(Time.unscaledTime-lastTapTime<.3f && Vector2.Distance(e.position,lastTap)<Screen.height*.08f)
            {
                Input.PressTouch(32);
                lastTapTime=-1;
                return;
            }
            lastTap=e.position;lastTapTime=Time.unscaledTime;
        }
        void Release()
        {
            if(pointer==int.MinValue)return;
            pointer=int.MinValue;
            if(surface){surface.color=idleTint;transform.localScale=Vector3.one;}
            if(Knob)Knob.anchoredPosition=Vector2.zero;
            if(StickVisual)StickVisual.anchoredPosition=stickHome;
            if(!Input)return;
            if(Guard)Input.TouchGuard=false;
            if(Action==2)Input.TouchHeavy=false;
            if(Action==1)Input.TouchLight=false;
            if(Stick){Input.TouchSprint=false;Input.TouchMove=Vector2.zero;}
        }
        void OnDisable(){lastTapTime=-1;Release();}
        void OnApplicationFocus(bool focused){if(!focused)Release();}
    }
}
