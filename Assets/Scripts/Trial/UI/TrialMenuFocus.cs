using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed class TrialMenuFocus : MonoBehaviour,ISelectHandler,IDeselectHandler,IPointerEnterHandler,IPointerExitHandler
    {
        Image background;Text caption;bool selected,hover,showSelection=true;
        void Awake(){background=GetComponent<Image>();caption=GetComponentInChildren<Text>();}
        public void ShowSelection(bool value)
        {
            if(showSelection==value)return;
            showSelection=value;Paint();
        }
        void Paint()
        {
            if(!background)return;bool active=(selected && showSelection)||hover;
            background.color=hover?new Color(.57f,.115f,.068f,.92f):Color.clear;
            if(caption)caption.color=hover?Color.white:active?new Color(1,.73f,.39f):new Color(.93f,.89f,.79f);
        }
        void OnEnable(){Paint();}
        void OnDisable(){selected=hover=false;Paint();}
        public void OnSelect(BaseEventData e){selected=true;Paint();}
        public void OnDeselect(BaseEventData e){selected=false;Paint();}
        public void OnPointerEnter(PointerEventData e){hover=true;Paint();}
        public void OnPointerExit(PointerEventData e){hover=false;Paint();}
    }
}
