using DG.Tweening;
using DuelMove=TomorinTrial.TrialEnemy.DuelMove;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace TomorinTrial
{
    sealed class PracticeArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            mesh.AddVert(new Vector3(-3,5.196f),color,Vector2.zero);
            mesh.AddVert(new Vector3(6,0),color,Vector2.zero);
            mesh.AddVert(new Vector3(-3,-5.196f),color,Vector2.zero);
            mesh.AddTriangle(0,1,2);
        }
    }

    sealed class PracticeOption : Button
    {
        internal RectTransform caption;
        internal System.Action expand;

        public override void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right && IsInteractable())expand?.Invoke();
            else base.OnPointerClick(e);
        }

        protected override void DoStateTransition(SelectionState state,bool instant)
        {
            base.DoStateTransition(state,instant);
            if(!caption)return;
            bool hover=state==SelectionState.Highlighted || state==SelectionState.Pressed;
            float x=hover?15:9;
            DOTween.Kill(caption);
            if(instant)caption.anchoredPosition=new Vector2(x,0);
            else DOVirtual.Float(caption.anchoredPosition.x,x,.12f,v=>caption.anchoredPosition=new Vector2(v,0))
                .SetTarget(caption).SetUpdate(true).SetEase(Ease.OutQuad).SetLink(gameObject,LinkBehaviour.KillOnDisable);
        }
    }

    public sealed partial class TrialHud
    {
        const int MoveRowHeight=32;
        RectTransform practice,rows,phases;
        CanvasGroup practiceGroup;
        AudioSource practiceSound;
        TrialEnemy selectedBoss,lastLock;
        int selectedPhase;
        Text bossChoice;
        RectTransform fishArrow;
        bool fishOpen=true;

        RectTransform FoldArrow(PracticeOption parent,System.Action toggle)
        {
            var label=PracticeButton((RectTransform)parent.transform,"",0,()=>toggle());
            var button=label.GetComponentInParent<PracticeOption>();
            button.expand=toggle;
            button.caption=null;
            var rect=(RectTransform)button.transform;
            rect.anchoredPosition=new Vector2(212,0);rect.sizeDelta=new Vector2(44,34);
            label.enabled=false;
            var arrow=new GameObject("Arrow",typeof(RectTransform),typeof(CanvasRenderer)).AddComponent<PracticeArrow>();
            arrow.transform.SetParent(rect,false);
            arrow.color=gold;arrow.raycastTarget=false;
            var icon=arrow.rectTransform;
            icon.anchorMin=icon.anchorMax=icon.pivot=Vector2.one*.5f;
            icon.sizeDelta=new Vector2(12,12);icon.anchoredPosition=Vector2.zero;
            return icon;
        }
        readonly bool[] switches=new bool[6];
        internal bool FreezeBoss=>switches[2];
        internal bool Boxes=>switches[5];
        internal bool ShowMoves=>Boxes && categories[2] && boxes && boxes.isActiveAndEnabled;
        readonly bool[] categories={true,true,true,true};
        static readonly string[] groups={"建筑","人物","招式","物件"};
        internal TrialBoxes boxes;
        bool showing,pointer;
        float altHeld;
        static readonly string[] options={"Boss 锁血","Boss 无限耐力","冻结 Boss","主角锁血","主角无限耐力","显示碰撞箱"};

        Text PracticeButton(RectTransform parent,string title,int index,UnityEngine.Events.UnityAction click)
        {
            int pitch=parent==rows?MoveRowHeight:36;
            var r=Panel(title,parent,Vector2.up,new Vector2(5,-index*pitch),new Vector2(256,pitch-2),Color.clear);
            var img=r.GetComponent<Image>();img.raycastTarget=true;img.color=Color.white;
            var button=r.gameObject.AddComponent<PracticeOption>();button.targetGraphic=img;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=button.colors;colors.normalColor=colors.selectedColor=Color.clear;
            colors.highlightedColor=colors.pressedColor=new Color(.8f,.68f,.4f,.23f);colors.disabledColor=Color.clear;colors.fadeDuration=.1f;button.colors=colors;
            button.onClick.AddListener(()=>CyberMenu.Click(button,practiceSound));
            button.onClick.AddListener(click);
            var label=Label("Name",r,title,Vector2.up,new Vector2(9,0),new Vector2(240,pitch-2),18,ivory,TextAnchor.MiddleLeft);
            button.caption=label.rectTransform;
            return label;
        }
        void BuildPractice()
        {
            float height=Mathf.Min(266+16*MoveRowHeight,root.rect.height-32);
            practice=Panel("Practice",root,new Vector2(1,.5f),new Vector2(-285,0),new Vector2(270,height),new Color(.035f,.055f,.07f,.93f));
            practice.pivot=new Vector2(0,.5f);
            CyberMenu.Background(practice);
            var landscape=practice.GetComponentInChildren<RawImage>();
            landscape.color=new Color(.59f,.75f,.8f,.36f);
            landscape.uvRect=new Rect(.45f,0,.26f,1);
            var trim=new Color(.87f,.73f,.44f,.65f);
            Panel("Spine",practice,Vector2.up,Vector2.zero,new Vector2(2,height),trim);
            foreach(float y in new[]{0,height-2})
            {
                Panel("Rule",practice,Vector2.up,new Vector2(0,-y),new Vector2(270,1),trim);
                Panel("Cap",practice,Vector2.up,new Vector2(0,-y),new Vector2(39,2),gold);
            }
            Panel("Divider",practice,Vector2.up,new Vector2(12,-108),new Vector2(244,1),new Color(.9f,.8f,.6f,.22f));
            practiceGroup=practice.gameObject.AddComponent<CanvasGroup>();
            practiceGroup.alpha=0;
            practiceSound=CyberMenu.NavigationSound(gameObject,"HomeChime");
            var filters=Panel("Categories",practice,Vector2.up,new Vector2(0,-216),new Vector2(270,144),new Color(.01f,.05f,.08f,.5f));
            Panel("Inset",filters,Vector2.up,new Vector2(7,-4),new Vector2(2,136),trim);
            filters.gameObject.SetActive(false);
            for(int i=0;i<groups.Length;i++)
            {
                int k=i;Text item=null;
                item=PracticeButton(filters,"●     "+groups[k],k,()=>{
                    categories[k]=!categories[k];
                    item.text=(categories[k]?"●     ":"○     ")+groups[k];
                    item.color=categories[k]?gold:ivory;
                    EventSystem.current.SetSelectedGameObject(null);
                });
                item.color=gold;
            }
            PracticeOption master=null;
            for(int i=0;i<options.Length;i++)
            {
                int k=i;Text text=null;
                text=PracticeButton(practice,"○  "+options[i],i,()=>{
                    switches[k]=!switches[k];text.text=(switches[k]?"●  ":"○  ")+options[k];text.color=switches[k]?gold:ivory;
                    EventSystem.current.SetSelectedGameObject(null);
                });
                if(k==5)master=text.GetComponentInParent<PracticeOption>();
            }
            phases=Panel("Phases",practice,Vector2.up,new Vector2(0,-254),new Vector2(270,36),Color.clear);
            phases.gameObject.SetActive(false);
            for(int i=1;i<=3;i++)
            {
                int phase=i;
                var label=PracticeButton(phases,$"{phase}阶段",0,()=>{
                    if(selectedBoss && selectedBoss.Alive && game.GateOpen && !game.FishEntering && !game.Finishing)
                        selectedBoss.TestStage(phase);
                });
                var button=(RectTransform)label.transform.parent;
                button.anchoredPosition+=Vector2.right*((i-1)*85);
                button.sizeDelta=new Vector2(84,34);
                label.rectTransform.sizeDelta=new Vector2(66,34);
            }
            var clip=Panel("Moves",practice,Vector2.up,new Vector2(0,-258),new Vector2(270,height-266),Color.clear);
            bossChoice=PracticeButton(practice,"—",6,()=>{if(selectedBoss && selectedBoss.Boss)ToggleFish();else ChooseBoss(true);});bossChoice.color=gold;
            var band=Panel("Brush", (RectTransform)bossChoice.transform.parent,Vector2.up,new Vector2(0,-1),new Vector2(256,33),Color.white);
            CyberMenu.Stroke(band.GetComponent<Image>());band.SetAsFirstSibling();
            clip.GetComponent<Image>().raycastTarget=true;clip.gameObject.AddComponent<RectMask2D>();
            void ToggleFish()
            {
                fishOpen=!fishOpen;
                clip.gameObject.SetActive(fishOpen);
                fishArrow.localRotation=Quaternion.Euler(0,0,fishOpen?-90:0);
                EventSystem.current.SetSelectedGameObject(null);
            }
            fishArrow=FoldArrow(bossChoice.GetComponentInParent<PracticeOption>(),ToggleFish);
            fishArrow.parent.gameObject.SetActive(false);
            RectTransform arrow=null;
            void Expand()
            {
                bool open=!filters.gameObject.activeSelf;
                filters.gameObject.SetActive(open);
                arrow.localRotation=Quaternion.Euler(0,0,open?-90:0);
                float offset=open?144:0;
                ((RectTransform)bossChoice.transform.parent).anchoredPosition=new Vector2(5,-216-offset);
                phases.anchoredPosition=new Vector2(0,-254-offset);
                LayoutMoves();
                EventSystem.current.SetSelectedGameObject(null);
            }
            master.expand=Expand;
            arrow=FoldArrow(master,Expand);
            rows=Panel("Rows",clip,Vector2.up,Vector2.zero,new Vector2(270,0),Color.clear);
            var scroll=clip.gameObject.AddComponent<ScrollRect>();scroll.content=rows;scroll.viewport=clip;scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=32;
            var track=Panel("Track",clip,Vector2.one,new Vector2(-13,0),new Vector2(11,0),new Color(.02f,.04f,.06f,.62f));
            track.anchorMin=Vector2.right;
            track.GetComponent<Image>().raycastTarget=true;
            var handle=Panel("Handle",track,Vector2.zero,Vector2.zero,Vector2.zero,trim);
            handle.anchorMax=Vector2.one;handle.offsetMin=new Vector2(2,0);handle.offsetMax=new Vector2(-2,0);
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.navigation=new Navigation{mode=Navigation.Mode.None};
            bar.direction=Scrollbar.Direction.BottomToTop;
            bar.handleRect=handle;bar.targetGraphic=handle.GetComponent<Image>();
            bar.targetGraphic.raycastTarget=true;
            scroll.verticalScrollbar=bar;
            scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        }
        void TogglePractice()
        {
            if(!practice)BuildPractice();
            showing=!showing;
            DOTween.Kill(practiceGroup);
            practice.gameObject.SetActive(true);
            practiceGroup.interactable=practiceGroup.blocksRaycasts=showing;
            EventSystem.current.SetSelectedGameObject(null);
            if(!showing)practiceSound.PlayOneShot(practiceSound.clip,.65f*TrialPreferences.AudioLevel(0));
            void Apply(float t)
            {
                practiceGroup.alpha=t;
                practice.anchoredPosition=new Vector2(-285+24*(1-t),0);
            }
            Apply(practiceGroup.alpha);
            DOVirtual.Float(practiceGroup.alpha,showing?1:0,showing?.2f:.15f,Apply)
                .SetTarget(practiceGroup).SetUpdate(true).SetLink(practice.gameObject,LinkBehaviour.KillOnDisable)
                .SetEase(showing?Ease.OutCubic:Ease.InSine)
                .OnComplete(()=>{if(!showing)practice.gameObject.SetActive(false);});
        }
        static string PlainName(DeepFishSkill skill)=>skill switch
        {
            DeepFishSkill.TailSweep=>"甩尾",
            DeepFishSkill.DelayedSlam=>"假跳后砸地",
            DeepFishSkill.TailSpin=>"转圈甩尾",
            DeepFishSkill.TidalCharge=>"直线冲撞",
            DeepFishSkill.BellySlam=>"跳起压人",
            DeepFishSkill.BubbleBarrage=>"扇形喷水弹",
            DeepFishSkill.Maelstrom=>"连续放水波",
            DeepFishSkill.ReverseTail=>"左右甩尾",
            DeepFishSkill.RiptideRush=>"冲撞后回头再撞",
            DeepFishSkill.AbyssRain=>"两轮水弹从天而降",
            DeepFishSkill.TideRake=>"前方连炸三次",
            DeepFishSkill.Undertow=>"吸过来再用头撞",
            DeepFishSkill.Breach=>"潜水后跃出水面",
            DeepFishSkill.ReturningTide=>"连续甩尾三次",
            DeepFishSkill.DrunkenTide=>"连续甩尾五次",
            DeepFishSkill.WakeChase=>"后退再冲撞",
            DeepFishSkill.Backwash=>"回身甩尾",
            DeepFishSkill.Capsize=>"潜水追人再跳起砸地",
            DeepFishSkill.FlipTide=>"顶飞后用尾巴砸",
            DeepFishSkill.RushTail=>"冲撞后甩尾",
            DeepFishSkill.SpinFan=>"转圈喷水弹再冲撞",
            DeepFishSkill.RainHunt=>"水弹追人再潜水突袭",
            _=>TrialBoss.NameOf(skill)
        };

        void LayoutMoves()
        {
            var clip=(RectTransform)rows.parent;
            float top=4-phases.anchoredPosition.y+(phases.gameObject.activeSelf?36:0);
            clip.anchoredPosition=new Vector2(0,-top);
            clip.sizeDelta=new Vector2(270,practice.rect.height-top-8);
        }

        void ChooseBoss(bool cycle)
        {
            var locked=game.Player.Target;
            TrialEnemy first=null,next=null;bool passed=false;
            foreach(var e in game.Enemies)
            {
                if(!e || !e.IsBoss || !e.Alive || !e.isActiveAndEnabled || !game.GateOpen)continue;
                if(!first)first=e;
                if(passed && !next)next=e;
                if(e==selectedBoss)passed=true;
            }
            var choice=cycle?(next?next:first):locked && locked.IsBoss && locked.Alive && locked.isActiveAndEnabled && game.GateOpen && locked!=lastLock?locked:passed?selectedBoss:first;
            lastLock=locked;
            if(choice==selectedBoss && !cycle && selectedPhase==(choice?choice.QuayPhase:0))return;
            selectedBoss=choice;
            selectedPhase=choice?choice.QuayPhase:0;
            foreach(Transform row in rows)Destroy(row.gameObject);
            bool fish=choice && choice.Boss;
            bossChoice.text=fish?(game.QuayDuel?$"大肥鱼   {selectedPhase} 阶段":"大肥鱼"):choice?choice.DisplayName+"   ›":"—";
            fishArrow.parent.gameObject.SetActive(fish);
            fishArrow.localRotation=Quaternion.Euler(0,0,fishOpen?-90:0);
            rows.parent.gameObject.SetActive(!fish || fishOpen);
            int index=0,phase=selectedPhase;
            void Add(string name,int id)=>PracticeButton(rows,name,index++,()=>{
                if(choice && choice.Alive && choice.QuayPhase==phase && !choice.ChangingStage && game.GateOpen && !game.FishEntering && !game.Finishing)choice.TestMove(id,0);
            });
            phases.gameObject.SetActive(fish && game.QuayDuel);
            LayoutMoves();
            if(fish && choice.HumanPhase)
            {
                bool axe=selectedPhase==2;
                void Cut(string name,DuelMove move)=>Add(name,(int)move);
                Cut(axe?"横扫斧":"横斩",DuelMove.Sweep);
                Cut(axe?"上挑斧":"上挑斩",DuelMove.Rise);
                Cut(axe?"突进横劈":"突刺",DuelMove.Drive);
                Cut(axe?"回旋斧":"回旋斩",DuelMove.Wheel);
                Cut(axe?"重劈斧":"下劈",DuelMove.Drop);
                Cut(axe?"跳劈斧":"跳斩",DuelMove.Leap);
                if(axe)
                {
                    Cut("低扫斧",DuelMove.Low);
                    Cut("退步挑斧",DuelMove.YieldRise);
                    Cut("低扫撤步",DuelMove.PressLow);
                    Cut("三连斧",DuelMove.Cascade);
                    Cut("上勾拳",DuelMove.Uppercut);
                    Cut("肘击",DuelMove.Elbow);
                    Cut("扫腿",DuelMove.Reap);
                }
                else
                {
                    Cut("滑刺",DuelMove.Slide);
                    Cut("反击斩",DuelMove.Riposte);
                    Cut("穿身斩",DuelMove.Cross);
                    Cut("后撤回斩",DuelMove.BackCut);
                    Cut("侧身上挑",DuelMove.FlankRise);
                    Cut("回身突刺",DuelMove.ReturnThrust);
                    Cut("撤步反撩",DuelMove.YieldRiposte);
                    Cut("进劈抽身",DuelMove.PressChop);
                    Cut("飞刀",DuelMove.Knife);
                    Cut("侧闪",DuelMove.StepAside);
                    Cut("后撤步",DuelMove.StepBack);
                    Cut("勾拳",DuelMove.Hook);
                    Cut("回旋踢",DuelMove.Roundhouse);
                    Cut("脚跟下劈",DuelMove.Heel);
                }
                Cut("假动作",DuelMove.Fake);
                Cut("膝撞",DuelMove.Knee);
                Cut("正踢",DuelMove.Kick);
            }
            else if(fish)
            {
                foreach(DeepFishSkill skill in System.Enum.GetValues(typeof(DeepFishSkill)))
                {
                    if(skill==DeepFishSkill.Enrage || !TrialBoss.Available(skill,game.QuayDuel) || !game.QuayDuel && skill>=DeepFishSkill.WakeChase && skill!=DeepFishSkill.RushTail)continue;
                    Add(PlainName(skill),(int)skill);
                }
            }
            else if(choice && choice.Champion)
                for(int i=0;i<choice.Champion.TestCount;i++)Add(choice.Champion.TestName(i),i);
            rows.anchoredPosition=Vector2.zero;rows.sizeDelta=new Vector2(270,index*MoveRowHeight);
        }
        internal bool SoloControls()
        {
            var key=Keyboard.current;
            if(key!=null && key.f1Key.wasPressedThisFrame && !game.Finishing && !game.FishEntering)
                TogglePractice();
            if(showing)ChooseBoss(false);
            if(game.Finishing){game.TickKick();return true;}
            if(game.FishEntering){foreach(var boss in game.Enemies)boss.Frozen=false;return false;}
            if(Boxes && !boxes)
            {
                boxes=gameObject.AddComponent<TrialBoxes>();
                boxes.game=game;boxes.categories=categories;
            }
            if(boxes)boxes.enabled=Boxes;
            foreach(var e in game.Enemies)
            {
                if(!e || !e.IsBoss)continue;
                e.PinHealth=switches[0];e.PinEnergy=switches[1];
                if(e.SingleMove)
                {
                    bool active=e.HumanPhase?e.DuelMoveActive:e.Boss?e.Boss.Skill!=DeepFishSkill.None || e.Boss.ActiveHazards>0:
                        e.Champion && (e.Champion.Attacking || e.Champion.ActiveHazards>0);
                    e.SingleMove=FreezeBoss && active;
                }
                e.Frozen=FreezeBoss && !e.SingleMove && e.Alive;
            }
            game.Player.PinHealth=switches[3];game.Player.PinEnergy=switches[4];
            altHeld=showing && key!=null && key.altKey.isPressed?altHeld+Time.unscaledDeltaTime:0;
            bool inspect=altHeld>=.18f;
            bool menu=showing && !inspect;
            if(showing)practiceGroup.blocksRaycasts=menu;
            if(inspect)game.CameraRig.InspectFrame=Time.frameCount;
            if(!game.FishEntering && !game.Player.ChoosingBoon)
            {
                if(menu!=pointer || Cursor.visible!=menu){pointer=menu;game.SetCursor(!menu);}
                if(menu)game.Input.PointerMode();
                else if(Mouse.current!=null)game.CameraRig.Zoom(Mouse.current.scroll.ReadValue().y);
            }
            return false;
        }
    }
}
