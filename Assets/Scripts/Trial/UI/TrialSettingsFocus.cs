using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed class TrialSettingsFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler
    {
        Selectable control;
        TrialSettingsPanel panel;
        Image background;
        InkFocusOutline outline;
        Color idle;
        bool hover, wasFocused;
        internal AudioSource PanelSound { get; set; }
        Graphic handle;
        internal bool CoolFocus { get; set; }

        void Awake()
        {
            control=GetComponent<Selectable>();background=GetComponent<Image>();idle=background.color;
            panel=GetComponentInParent<TrialSettingsPanel>();
            control.transition=Selectable.Transition.None;
            if(control is Slider slider){handle=slider.targetGraphic;return;}
            outline=gameObject.AddComponent<InkFocusOutline>();
            outline.effectDistance=new Vector2(2,-2);outline.useGraphicAlpha=false;outline.enabled=false;
        }
        void LateUpdate()
        {
            bool usable=control.IsInteractable();
            bool selected=EventSystem.current && EventSystem.current.currentSelectedGameObject==gameObject;
            bool pointer=panel ? panel.PointerFocus : !InkMainMenu.NavigationActive;
            bool focused=usable && (pointer ? hover : selected);
            if(focused && !wasFocused && PanelSound)PanelSound.PlayOneShot(PanelSound.clip,.48f*TrialPreferences.AudioLevel(0));
            if(focused && !wasFocused && PanelSound && outline)outline.BeginSpread();
            wasFocused=focused;
            if(handle){handle.color=focused?Color.white:CyberMenu.Cyan;return;}
            background.color=!usable?new Color(.15f,.14f,.12f,.035f):hover && pointer?
                (CoolFocus?new Color(.77f,.88f,.96f):CyberMenu.Hover):idle;
            outline.effectColor=CoolFocus?new Color(.08f,.36f,.68f):PanelSound?new Color32(157,12,34,255):CyberMenu.Cyan;
            outline.enabled=focused;
        }
        void OnDisable(){hover=wasFocused=false;if(handle)handle.color=CyberMenu.Cyan;if(background)background.color=idle;if(outline)outline.enabled=false;}
        public void OnPointerEnter(PointerEventData e){hover=true;}
        public void OnPointerExit(PointerEventData e){hover=false;}
        public void OnSelect(BaseEventData e)
        {
            if(panel && !(e is PointerEventData))panel.RevealBinding((RectTransform)transform);
        }
    }
}
