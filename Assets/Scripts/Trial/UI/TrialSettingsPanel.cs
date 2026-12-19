using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomorinTrial
{
    // Both menus create this same view: one layout, one rebinding and preference flow.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class TrialSettingsPanel : MonoBehaviour
    {
        Font font;
        AudioSource tick;
        RectTransform card;
        ScrollRect bindingScroll;
        CanvasGroup panelGroup;
        Action back;
        UnityEngine.UI.Slider volume,sensitivity;
        Slider editingVolume;
        Navigation volumeNavigation;
        readonly UnityEngine.UI.Slider[] soundVolumes=new UnityEngine.UI.Slider[4];
        UnityEngine.UI.Text sprintLabel,frameLabel,syncLabel,vibrationLabel;
        UnityEngine.UI.Button first;
        readonly List<UnityEngine.UI.Selectable> navigation=new List<UnityEngine.UI.Selectable>();
        readonly List<(TrialBindings.Entry entry,int slot,Text label)> bindingLabels=new();
        InputAction captureAction;
        InputActionRebindingExtensions.RebindingOperation operation;
        UnityEngine.UI.Button captureButton;
        bool rebinding;
        int openedFrame,armFrame;
        float captureDeadline;
        TrialBindings.Entry pendingEntry;
        int pendingSlot;
        static TrialSettingsPanel active;
        static int suppressFrame=-1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInputState(){active=null;suppressFrame=-1;}
        public static bool InputBlocked => active || Time.frameCount<=suppressFrame;
        public bool IsOpen=>gameObject.activeSelf;
        public bool IsRebinding=>rebinding;
        internal bool PointerFocus { get; private set; }
        public static TrialSettingsPanel Create(RectTransform parent,Font font,Action back)
        {
            var obj=new GameObject("Shared settings",typeof(RectTransform),typeof(TrialSettingsPanel));
            var rect=obj.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var panel=obj.GetComponent<TrialSettingsPanel>();panel.font=font;panel.panelGroup=obj.AddComponent<CanvasGroup>();
            panel.back=()=>{if(panel.panelGroup.interactable)CyberMenu.SlidePanel(panel.panelGroup,panel.card,false,back);};
            panel.Build();obj.SetActive(false);return panel;
        }
        void Build()
        {
            gameObject.AddComponent<Image>().color=CyberMenu.Veil;
            card=Box("Settings card",transform,0,0,1120,726,CyberMenu.Glass);
            tick=CyberMenu.NavigationSound(gameObject,"PanelTick");
            Label("设置",card,36,20,1040,52,44,CyberMenu.White).font=CyberMenu.Brush;
            Box("Header rule",card,36,84,1036,2,CyberMenu.Tile);
            Box("Divider",card,356,105,1,593,CyberMenu.Tile);
            Label("声音",card,36,103,300,32,28,CyberMenu.Cyan).font=CyberMenu.Brush;
            Label("主音量",card,36,141,300,25,18,CyberMenu.White);
            var track=Box("Master volume",card,36,170,300,20,CyberMenu.Tile);
            volume=track.gameObject.AddComponent<UnityEngine.UI.Slider>();volume.minValue=0;volume.maxValue=1;
            StyleVolume(volume,track);
            volume.onValueChanged.AddListener(v=>{AudioListener.volume=v;TrialSave.SetFloat("Ink.Volume",v);});navigation.Add(volume);
            string[] soundNames={"音效音量","攻击与命中","格挡与弹刀","Boss 技能与预警"};
            for(int i=0;i<soundVolumes.Length;i++){int category=i;soundVolumes[i]=SettingsSlider(soundNames[i],193+i*52,TrialPreferences.AudioLevel(i),v=>TrialPreferences.SetAudioLevel(category,v));}
            Label("操作与显示",card,36,405,300,32,28,CyberMenu.Cyan).font=CyberMenu.Brush;
            sensitivity=SettingsSlider("鼠标灵敏度",446,TrialPreferences.MouseSensitivity,v=>TrialPreferences.MouseSensitivity=v,.25f,3f);
            first=Button("Sprint mode",card,36,512,300,42,"",()=>{TrialPreferences.ToggleSprint=!TrialPreferences.ToggleSprint;Refresh();});sprintLabel=first.GetComponentInChildren<UnityEngine.UI.Text>();

            frameLabel=Button("Frame rate limit",card,36,560,300,42,"",()=>{TrialPreferences.CycleMobileFrameRate();Refresh();}).GetComponentInChildren<UnityEngine.UI.Text>();
            syncLabel=Button("VSync",card,36,608,300,42,"",()=>{TrialPreferences.VSyncEnabled=!TrialPreferences.VSyncEnabled;Refresh();}).GetComponentInChildren<UnityEngine.UI.Text>();
            vibrationLabel=Button("Controller vibration",card,36,656,300,42,"",()=>{TrialPreferences.VibrationEnabled=!TrialPreferences.VibrationEnabled;Refresh();}).GetComponentInChildren<UnityEngine.UI.Text>();
            Label("按键设置",card,380,103,135,32,28,CyberMenu.Cyan).font=CyberMenu.Brush;
            Label("操作",card,380,145,138,25,16,CyberMenu.Muted);
            Label("键鼠主键",card,538,145,124,25,16,CyberMenu.Muted);
            Label("键鼠备用键",card,674,145,124,25,16,CyberMenu.Muted);
            Label("手柄操作",card,810,145,262,25,16,CyberMenu.Muted);
            const float rowHeight=32,viewportHeight=448;
            var bindings=Array.FindAll(TrialBindings.Entries,e=>e.Id!="Spell1" && e.Id!="Spell2");
            float contentHeight=bindings.Length*rowHeight;
            var viewport=Box("Binding viewport",card,380,182,674,viewportHeight,Color.clear);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content=Box("Binding rows",viewport,0,0,674,contentHeight,Color.clear);
            content.GetComponent<Image>().raycastTarget=false;
            bindingScroll=viewport.gameObject.AddComponent<ScrollRect>();
            bindingScroll.viewport=viewport;
            bindingScroll.content=content;
            bindingScroll.horizontal=false;
            bindingScroll.movementType=ScrollRect.MovementType.Clamped;
            bindingScroll.scrollSensitivity=48;
            if(contentHeight>viewportHeight)bindingScroll.verticalScrollbar=BuildBindingScrollbar(viewportHeight);
            int row=0;
            foreach(var entry in bindings)
            {
                float y=row++*rowHeight;Label(entry.Label,content,0,y,138,30,18,entry.Enabled?CyberMenu.White:CyberMenu.Muted);
                for(int slot=0;slot<3;slot++)
                {
                    int captured=slot;float x=148+slot*136;float width=slot==2?254:124;
                    if(entry.Defaults[slot]==null)
                    {
                        Label(BindingCaption(entry,slot),content,x+10,y,width-20,30,16,CyberMenu.Muted);
                        continue;
                    }
                    UnityEngine.UI.Button button=null;button=Button("Bind "+entry.Id+" "+slot,content,x,y,width,30,"",()=>BeginRebind(entry,captured,button));
                    if(!entry.Enabled)
                    {
                        button.interactable=false;
                        button.navigation=new Navigation{mode=Navigation.Mode.None};
                        navigation.Remove(button);
                    }
                    bindingLabels.Add((entry,slot,button.GetComponentInChildren<Text>()));
                }
            }
            var restore=Button("Restore bindings",card,380,650,300,48,"恢复默认键位",()=>{TrialBindings.ResetDefaults();Refresh();});
            var close=Button("Back",card,772,650,300,48,"返回",()=>back());
            // Order the footer after every row when linking keyboard and controller navigation.
            var overflow=Vector2.down*Mathf.Max(0,contentHeight-viewportHeight);
            var restoreRect=(RectTransform)restore.transform;
            var closeRect=(RectTransform)close.transform;
            restoreRect.anchoredPosition+=overflow;
            closeRect.anchoredPosition+=overflow;
            foreach(var control in navigation)
            {
                control.navigation=new Navigation
                {
                    mode=Navigation.Mode.Explicit,
                    selectOnUp=FindNeighbor(control,Vector2.up),
                    selectOnDown=FindNeighbor(control,Vector2.down),
                    selectOnLeft=FindNeighbor(control,Vector2.left),
                    selectOnRight=FindNeighbor(control,Vector2.right)
                };
                if(control is Slider slider)BindVolumeEditing(slider);
            }
            restoreRect.anchoredPosition-=overflow;
            closeRect.anchoredPosition-=overflow;
            TrialMenuLayout.StretchContents(content);
            content.anchorMin=new Vector2(0,1-contentHeight/viewportHeight);
            content.anchorMax=Vector2.one;
            content.offsetMin=content.offsetMax=Vector2.zero;
            card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,.5f);
            OnRectTransformDimensionsChange();
        }

        void OnRectTransformDimensionsChange()
        {
            if(!card)return;
            var bounds=((RectTransform)transform).rect;
            card.localScale=Vector3.one*Mathf.Min(1f,bounds.width/1140f,bounds.height/746f);
        }

        Scrollbar BuildBindingScrollbar(float height)
        {
            var track=Box("Binding scrollbar",card,1062,182,10,height,CyberMenu.Tile);
            var handleArea=new GameObject("Sliding area",typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(track,false);
            handleArea.anchorMin=Vector2.zero;
            handleArea.anchorMax=Vector2.one;
            handleArea.offsetMin=handleArea.offsetMax=Vector2.zero;
            var handle=Box("Handle",handleArea,0,0,10,30,CyberMenu.Cyan);
            handle.offsetMin=handle.offsetMax=Vector2.zero;
            var scrollbar=track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction=Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect=handle;
            scrollbar.targetGraphic=handle.GetComponent<Image>();
            scrollbar.navigation=new Navigation{mode=Navigation.Mode.None};
            return scrollbar;
        }

        internal void RevealBinding(RectTransform row)
        {
            if(!bindingScroll || row.parent!=bindingScroll.content)return;
            var viewport=bindingScroll.viewport;
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,row);
            float delta=bounds.max.y>viewport.rect.yMax?viewport.rect.yMax-bounds.max.y:
                Mathf.Max(0,viewport.rect.yMin-bounds.min.y);
            if(Mathf.Approximately(delta,0))return;
            bindingScroll.StopMovement();
            bindingScroll.content.anchoredPosition+=Vector2.up*delta;
        }

        Selectable FindNeighbor(Selectable control,Vector2 direction)
        {
            var origin=(RectTransform)control.transform;
            Vector2 center=card.InverseTransformPoint(origin.TransformPoint(origin.rect.center));
            bool vertical=direction.x==0;
            Selectable nearest=null;
            Selectable wrap=null;
            Selectable diagonal=null;
            float best=float.PositiveInfinity;
            float wrapScore=float.PositiveInfinity;
            float diagonalScore=float.PositiveInfinity;
            foreach(var candidate in navigation)
            {
                var target=(RectTransform)candidate.transform;
                Vector2 delta=(Vector2)card.InverseTransformPoint(target.TransformPoint(target.rect.center))-center;
                float forward=Vector2.Dot(delta,direction);
                float offset=Mathf.Abs(vertical?delta.x:delta.y);
                float halfWidths=(origin.rect.width+target.rect.width)*.5f;
                if(vertical ? offset>=halfWidths || Mathf.Abs(forward)<=1 : Mathf.Abs(forward)<halfWidths)continue;
                bool aligned=vertical || offset<(origin.rect.height+target.rect.height)*.5f;
                float score=forward+2*offset;
                if(forward>0 && aligned && score<best){nearest=candidate;best=score;}
                float edgeScore=forward+.001f*offset;
                if(forward<0 && aligned && edgeScore<wrapScore){wrap=candidate;wrapScore=edgeScore;}
                if(forward>0 && !aligned && score<diagonalScore){diagonal=candidate;diagonalScore=score;}
            }
            return nearest?nearest:wrap?wrap:diagonal;
        }

        void BindVolumeEditing(Slider slider)
        {
            // A slider changes value when a horizontal move has no navigation target.
            var links=slider.navigation;
            if(!links.selectOnLeft)links.selectOnLeft=slider;
            if(!links.selectOnRight)links.selectOnRight=slider;
            slider.navigation=links;
            var trigger=slider.gameObject.AddComponent<EventTrigger>();
            var submit=new EventTrigger.Entry{eventID=EventTriggerType.Submit};
            submit.callback.AddListener(_=>
            {
                if(editingVolume==slider){EndVolumeEditing();return;}
                editingVolume=slider;
                volumeNavigation=slider.navigation;
                slider.navigation=new Navigation{mode=Navigation.Mode.Explicit};
            });
            var deselect=new EventTrigger.Entry{eventID=EventTriggerType.Deselect};
            deselect.callback.AddListener(_=>EndVolumeEditing());
            trigger.triggers.Add(submit);
            trigger.triggers.Add(deselect);
        }

        void EndVolumeEditing()
        {
            if(!editingVolume)return;
            editingVolume.navigation=volumeNavigation;
            editingVolume=null;
        }
        static string BindingCaption(TrialBindings.Entry entry,int slot)
        {
            var path=TrialBindings.Path(entry,slot);
            if(path==null && slot==2)
            {
                return entry.Id switch
                {
                    "Up" => "左摇杆向上",
                    "Down" => "左摇杆向下",
                    "Left" => "左摇杆向左",
                    "Right" => "左摇杆向右",
                    _ => "—"
                };
            }
            return path switch
            {
                "<Keyboard>/upArrow" => "方向键 ↑",
                "<Keyboard>/downArrow" => "方向键 ↓",
                "<Keyboard>/leftArrow" => "方向键 ←",
                "<Keyboard>/rightArrow" => "方向键 →",
                "<Gamepad>/buttonWest" => "左侧面键 · X / □",
                "<Gamepad>/buttonEast" => "右侧面键 · B / ○",
                "<Gamepad>/buttonSouth" => "下方键 · A / ×",
                "<Gamepad>/buttonNorth" => "上方键 · Y / △",
                "<Gamepad>/leftShoulder" => "左肩键 · LB / L1",
                "<Gamepad>/rightShoulder" => "右肩键 · RB / R1",
                "<Gamepad>/leftTrigger" => "左扳机 · LT / L2",
                "<Gamepad>/rightTrigger" => "右扳机 · RT / R2",
                "<Gamepad>/leftStickPress" => "按下左摇杆 · L3",
                "<Gamepad>/rightStickPress" => "按下右摇杆 · R3",
                "<Gamepad>/dpad/up" => "十字键 ↑",
                "<Gamepad>/dpad/down" => "十字键 ↓",
                "<Gamepad>/dpad/left" => "十字键 ←",
                "<Gamepad>/dpad/right" => "十字键 →",
                "<Gamepad>/start" => "菜单键 · Menu / Options",
                _ => TrialBindings.Display(entry,slot)
            };
        }
        void StyleVolume(Slider slider,RectTransform track)
        {
            var fill=Box("Fill",track,0,0,0,0,new Color32(37,136,137,255));
            fill.pivot=new Vector2(0,.5f);
            fill.sizeDelta=new Vector2(0,-12);
            slider.fillRect=fill;
            var handle=Box("Handle",track,0,0,8,0,CyberMenu.Cyan);
            handle.pivot=new Vector2(.5f,.5f);
            slider.handleRect=handle;
            slider.targetGraphic=handle.GetComponent<Image>();
            track.gameObject.AddComponent<TrialSettingsFocus>().PanelSound=tick;
        }

        UnityEngine.UI.Slider SettingsSlider(string caption,float y,float value,UnityEngine.Events.UnityAction<float> change,float min=0,float max=1)
        {
            Label(caption,card,36,y,300,25,18,CyberMenu.White);
            var track=Box(caption,card,36,y+29,300,20,CyberMenu.Tile);
            var slider=track.gameObject.AddComponent<UnityEngine.UI.Slider>();slider.minValue=min;slider.maxValue=max;
            StyleVolume(slider,track);slider.SetValueWithoutNotify(value);slider.onValueChanged.AddListener(change);navigation.Add(slider);return slider;
        }
        public void Show()
        {CyberMenu.SlidePanel(panelGroup,card,true);transform.SetAsLastSibling();active=this;openedFrame=Time.frameCount;bindingScroll.StopMovement();bindingScroll.content.anchoredPosition=Vector2.zero;volume.SetValueWithoutNotify(AudioListener.volume);sensitivity.SetValueWithoutNotify(TrialPreferences.MouseSensitivity);for(int i=0;i<soundVolumes.Length;i++)soundVolumes[i].SetValueWithoutNotify(TrialPreferences.AudioLevel(i));Refresh();PointerFocus=true;if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);}
        public void Hide(){gameObject.SetActive(false);}
        void Refresh()
        {
            sprintLabel.text=TrialPreferences.SprintCaption;frameLabel.text=TrialPreferences.MobileFrameCaption;
            syncLabel.text="垂直同步："+(TrialPreferences.VSyncEnabled?"开启":"关闭");
            vibrationLabel.text="手柄震动："+(TrialPreferences.VibrationEnabled?"开启":"关闭");
            var firstLabel=new Dictionary<string,Text>(StringComparer.OrdinalIgnoreCase);
            foreach(var (entry,slot,label) in bindingLabels)
            {
                label.text=BindingCaption(entry,slot);
                if(!entry.Enabled){label.color=CyberMenu.Muted;continue;}
                label.color=CyberMenu.White;
                var path=TrialBindings.Path(entry,slot);
                if(string.IsNullOrEmpty(path))continue;
                if(firstLabel.TryGetValue(path,out var other))other.color=label.color=Color.red;
                else firstLabel.Add(path,label);
            }
        }
        public void BeginRebind(TrialBindings.Entry entry,int slot,UnityEngine.UI.Button button)
        {
            if(rebinding || !entry.Enabled)return;pendingEntry=entry;pendingSlot=slot;captureButton=button;rebinding=true;armFrame=Time.frameCount+1;captureDeadline=Time.unscaledTime+12;
            foreach(var item in navigation)item.interactable=false;
            captureButton.GetComponentInChildren<UnityEngine.UI.Text>().color=CyberMenu.Cyan;
        }
        void ArmCapture()
        {
            captureAction=new InputAction("Rebind",InputActionType.Button);captureAction.AddBinding(pendingEntry.Defaults[pendingSlot]);
            operation=captureAction.PerformInteractiveRebinding(0).WithExpectedControlType("Button").WithCancelingThrough("<Keyboard>/escape").WithMatchingEventsBeingSuppressed().WithTimeout(12).OnMatchWaitForAnother(.08f);
            if(pendingSlot==2)operation.WithControlsHavingToMatchPath("<Gamepad>/*");
            else operation.WithControlsExcluding("<Gamepad>").WithControlsExcluding("<Touchscreen>").WithControlsExcluding("<Joystick>").WithControlsExcluding("<XRController>");
            // Matching mouse events are suppressed before Update can see the click.
            operation.OnPotentialMatch(op=>
            {
                if(op.selectedControl?.device is not Mouse mouse || op.selectedControl!=mouse.leftButton)return;
                if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)captureButton.transform,mouse.position.ReadValue()))op.Complete();
                else op.Cancel();
            });
            operation.OnApplyBinding((op,path)=>TrialBindings.TrySet(pendingEntry,pendingSlot,path,out _))
                .OnCancel(op=>FinishCapture())
                .OnComplete(op=>FinishCapture()).Start();
        }
        void FinishCapture()
        {
            var current=operation;operation=null;current?.Dispose();captureAction?.Dispose();captureAction=null;rebinding=false;
            suppressFrame=Time.frameCount+1;foreach(var item in navigation)item.interactable=true;Refresh();
            if(captureButton && gameObject.activeInHierarchy)
            {
                RevealBinding((RectTransform)captureButton.transform);
                captureButton.Select();
            }
        }
        void Update()
        {
            var mouse=Mouse.current;var keys=Keyboard.current;var pad=Gamepad.current;
            if(mouse!=null && (mouse.delta.ReadValue().sqrMagnitude>.1f || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))PointerFocus=true;
            if((keys!=null && (keys.wKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)) ||
                (pad!=null && (pad.dpad.ReadValue().sqrMagnitude>.1f || pad.leftStick.ReadValue().sqrMagnitude>.25f || pad.buttonSouth.wasPressedThisFrame)))PointerFocus=false;
            if(Time.frameCount<=openedFrame)return;
            if(!PointerFocus && !rebinding && EventSystem.current && !EventSystem.current.currentSelectedGameObject)first.Select();
            if(rebinding)
            {
                bool cancelClick=Time.frameCount>=armFrame && mouse?.leftButton.wasPressedThisFrame==true && (operation==null || pendingSlot==2);
                if(cancelClick || (Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)||(Gamepad.current!=null && Gamepad.current.startButton.wasPressedThisFrame)||Time.unscaledTime>=captureDeadline)
                {if(operation!=null)operation.Cancel();else FinishCapture();return;}
                // Wait for the activating click/confirm to release before accepting a replacement.
                bool held=(Mouse.current!=null && Mouse.current.leftButton.isPressed)||(Keyboard.current!=null && Keyboard.current.enterKey.isPressed)||(Gamepad.current!=null && Gamepad.current.buttonSouth.isPressed);
                if(operation==null && Time.frameCount>armFrame && !held)ArmCapture();return;
            }
            if(Time.frameCount<=suppressFrame)return;
            if(editingVolume)
            {
                if(keys?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true ||
                    pad?.startButton.wasPressedThisFrame==true)EndVolumeEditing();
                return;
            }
            if((Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame)||pad?.startButton.wasPressedThisFrame==true||pad?.buttonEast.wasPressedThisFrame==true)back();
        }
        void OnDisable(){EndVolumeEditing();if(operation!=null)operation.Cancel();else if(rebinding)FinishCapture();if(active==this)active=null;suppressFrame=Time.frameCount+1;TrialSave.Save();}
        void OnApplicationFocus(bool focus){if(!focus && rebinding){if(operation!=null)operation.Cancel();else FinishCapture();}}
        RectTransform Box(string name,Transform parent,float x,float y,float w,float h,Color color)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image));var rect=obj.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);obj.GetComponent<UnityEngine.UI.Image>().color=color;return rect;
        }
        UnityEngine.UI.Text Label(string text,Transform parent,float x,float y,float w,float h,int size,Color color)
        {
            var obj=new GameObject(text,typeof(RectTransform));var rect=obj.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);
            var label=rect.gameObject.AddComponent<UnityEngine.UI.Text>();label.font=font;label.fontSize=size;label.color=color;label.text=text;label.raycastTarget=false;label.alignment=TextAnchor.MiddleLeft;label.horizontalOverflow=HorizontalWrapMode.Wrap;return label;
        }
        UnityEngine.UI.Button Button(string name,Transform parent,float x,float y,float w,float h,string text,UnityEngine.Events.UnityAction click)
        {
            var rect=Box(name,parent,x,y,w,h,CyberMenu.Tile);var button=rect.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=rect.GetComponent<UnityEngine.UI.Image>();
            if(h==48)CyberMenu.Stroke(button.image);
            rect.gameObject.AddComponent<TrialSettingsFocus>().PanelSound=tick;
            var caption=Label(text,rect,10,0,w-20,h,h<40?16:20,CyberMenu.White);
            if(h==48){caption.font=CyberMenu.Brush;caption.fontSize=26;caption.alignment=TextAnchor.MiddleCenter;}
            if(h<40){caption.resizeTextForBestFit=true;caption.resizeTextMinSize=10;caption.resizeTextMaxSize=16;}
            button.onClick.AddListener(()=>CyberMenu.Click(button,tick));button.onClick.AddListener(click);navigation.Add(button);return button;
        }
    }
}
