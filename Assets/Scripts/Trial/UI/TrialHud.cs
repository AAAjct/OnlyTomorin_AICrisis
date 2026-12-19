using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace TomorinTrial
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class TrialHud : MonoBehaviour
    {
        readonly Color ivory=new Color(.90f,.87f,.78f),gold=new Color(.76f,.58f,.31f),muted=new Color(.52f,.58f,.59f),black=new Color(.018f,.027f,.032f,.94f);
        TrialGame game;
        Canvas canvas;
        Font font;
        bool ownsFont;
        Sprite barSprite;
        RectTransform root,menu,pauseBackdrop,bossPanel,lockMarker,enemyPanel;
        UnityEngine.UI.Image health,stamina,bossHealth,enemyHealth,posture;
        UnityEngine.UI.Text flaskText,arenaScore,promptText,noticeText,bossName,menuTitle,menuSubtitle,menuCaption,mainButtonLabel,enemyName;
        UnityEngine.UI.Button mainButton,secondaryButton,resumeButton;
        UnityEngine.UI.Text dangerText;
        UnityEngine.UI.Text respawnText;
        UnityEngine.UI.Text playerName;
        UnityEngine.UI.Text bossSkill;
        UnityEngine.UI.Image markerImage;
        Camera view;
        int shownRespawn=-1,shownFlasks=-1;
        string shownBossName,shownSkill;
        GameObject titleBrand,footer,stats;
        CanvasGroup vitalsGroup;
        float vitalsVisibleUntil,lastHealth,lastStamina;
        float noticeUntil;
        UnityEngine.UI.Image healthBuffer;
        float bufferStart;
        string notice="";
        TrialMode lastMode=(TrialMode)(-1);
        bool lastResultInProgress;
        InputSystemUIInputModule uiModule;

        public void Initialize(TrialGame owner)
        {
            game=owner;view=owner.CameraRig.View;
            ownsFont=!owner.UiFont;
            font=owner.UiFont?owner.UiFont:Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},32);
            if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            barSprite=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),new Vector2(.5f,.5f),1);
            var obj=new GameObject("雾庭 · Interface",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler),typeof(UnityEngine.UI.GraphicRaycaster));obj.transform.SetParent(transform,false);
            canvas=obj.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=20;
            var scaler=obj.GetComponent<UnityEngine.UI.CanvasScaler>();scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=Application.isMobilePlatform?1:.5f;
            root=obj.GetComponent<RectTransform>();
            if(!FindAnyObjectByType<EventSystem>())new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)).transform.SetParent(transform,false);

            stats=Panel("Vitals",root,Vector2.zero,new Vector2(52,174),new Vector2(480,120),Color.clear).gameObject;
            vitalsGroup=stats.AddComponent<CanvasGroup>();
            vitalsGroup.alpha=0;
            vitalsGroup.blocksRaycasts=false;
            var s=stats.GetComponent<RectTransform>();
            playerName=Label("Name",s,"凑企鹅",new Vector2(0,1),new Vector2(106,-12),new Vector2(175,26),16,ivory);
            // The diamond's lower right edge runs from (103,-46) to (52,-97).
            health=CombatBar("Vitality",s,95,-48,310,12,true);
            healthBuffer=Instantiate(health,health.transform.parent,false);
            healthBuffer.name="Recent damage";
            healthBuffer.sprite=barSprite;
            healthBuffer.color=new Color(.97f,.58f,.55f);
            healthBuffer.transform.SetAsFirstSibling();
            stamina=CombatBar("Resolve",s,79,-65,262,10,false);
            arenaScore=Label("Arena scoreboard",root,"",new Vector2(1,1),new Vector2(-400,-37),new Vector2(350,45),16,ivory,TextAnchor.UpperRight);

            flaskText=Label("Spirit dew",root,"",new Vector2(0,0),new Vector2(50,99),new Vector2(310,34),23,gold);
            promptText=Label("Combat prompt",root,"",new Vector2(.5f,0),new Vector2(-320,119),new Vector2(640,40),20,ivory,TextAnchor.MiddleCenter);
            noticeText=Label("Announcement",root,"",new Vector2(.5f,.67f),new Vector2(-260,0),new Vector2(520,32),19,gold,TextAnchor.MiddleCenter);
            promptText.gameObject.SetActive(false);noticeText.gameObject.SetActive(false);
            respawnText=Label("Respawn countdown",root,"",new Vector2(.5f,.5f),new Vector2(-240,30),new Vector2(480,54),34,ivory,TextAnchor.MiddleCenter);
            respawnText.gameObject.SetActive(false);

            bossPanel=Panel("Boss",root,new Vector2(.5f,1),new Vector2(-440,-38),new Vector2(880,116),Color.clear);
            bossName=Label("Boss name",bossPanel,"大肥鱼",new Vector2(.5f,1),new Vector2(-400,-30),new Vector2(800,35),24,ivory,TextAnchor.MiddleCenter);
            bossSkill=Label("Boss move",bossPanel,"",new Vector2(.5f,1),new Vector2(-330,-66),new Vector2(660,28),18,gold,TextAnchor.MiddleCenter);
            bossSkill.gameObject.SetActive(false);
            bossHealth=CombatBar("Boss vitality",bossPanel,176,-2,528,12,true);
            posture=CombatBar("Boss posture",bossPanel,246,-18,388,10,false);
            bossName.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor=black;
            foreach(var label in new[]{bossSkill,playerName,arenaScore})
            {
                var shadow=label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor=new Color(0,0,0,.92f);shadow.effectDistance=new Vector2(1,-2);
            }
            lockMarker=Panel("Lock diamond",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(12,12),gold);lockMarker.localRotation=Quaternion.Euler(0,0,45);
            markerImage=lockMarker.GetComponent<UnityEngine.UI.Image>();
            dangerText=Label("Peril warning",root,"危",new Vector2(.5f,.5f),Vector2.zero,new Vector2(110,90),52,new Color(1,.12f,.055f),TextAnchor.MiddleCenter);
            enemyPanel=Panel("Enemy vitality",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(160,32),Color.clear);
            enemyName=Label("Enemy name",enemyPanel,"蚀影剑卫",new Vector2(0,1),Vector2.zero,new Vector2(160,23),13,ivory,TextAnchor.MiddleCenter);
            enemyHealth=Bar("Enemy health",enemyPanel,new Vector2(0,-26),new Vector2(160,4),new Color(.70f,.23f,.13f));

            pauseBackdrop=Panel("Pause backdrop",root,Vector2.zero,Vector2.zero,Vector2.zero,new Color(0,.02f,.04f,.56f));
            pauseBackdrop.anchorMax=Vector2.one;pauseBackdrop.offsetMin=pauseBackdrop.offsetMax=Vector2.zero;
            pauseBackdrop.gameObject.SetActive(false);
            menu=Panel("Menu scrim",root,new Vector2(0,1),Vector2.zero,new Vector2(675,900),black);
            menu.anchorMax=new Vector2(0,1);menu.sizeDelta=new Vector2(675,900);
            titleBrand=Label("Brand",menu,"只鹅",new Vector2(0,1),new Vector2(65,-88),new Vector2(550,30),17,gold).gameObject;
            Panel("Gold rule",menu,new Vector2(0,1),new Vector2(66,-135),new Vector2(96,4),new Color(.72f,.15f,.09f));
            menuTitle=Label("Title",menu,"残火 · 雾庭",new Vector2(0,1),new Vector2(60,-193),new Vector2(550,110),62,ivory);
            menuSubtitle=Label("Subtitle",menu,"",new Vector2(0,1),new Vector2(66,-324),new Vector2(540,55),23,ivory);
            menuCaption=Label("Description",menu,"踏水迎战大肥鱼。",new Vector2(0,1),new Vector2(66,-380),new Vector2(530,210),18,muted);
            mainButton=Button("Begin",menu,new Vector2(66,-647),new Vector2(420,61),"踏入雾庭   →",()=>PrimaryAction());mainButtonLabel=mainButton.GetComponentInChildren<UnityEngine.UI.Text>();
            secondaryButton=Button("Boss challenge or title",menu,new Vector2(66,-722),new Vector2(420,47),"直接挑战大肥鱼",()=>{if(game.Mode==TrialMode.Title)game.StartBossChallenge();else game.ReturnToTitle();});
            roomButton=Button("Return to room",menu,new Vector2(66,-785),new Vector2(420,47),"返回联机房间",()=>TrialNetworkManager.Current.ReturnToRoom());roomButton.gameObject.SetActive(false);
            footer=Label("Menu footer",menu,"Enter / A",new Vector2(0,1),new Vector2(66,-800),new Vector2(550,30),13,muted).gameObject;
            uiModule=FindAnyObjectByType<InputSystemUIInputModule>();
            if(uiModule && uiModule.actionsAsset==null)uiModule.AssignDefaultActions();
            var nav=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.Explicit,selectOnDown=secondaryButton};mainButton.navigation=nav;
            nav.selectOnDown=null;nav.selectOnUp=mainButton;secondaryButton.navigation=nav;
            InitializeSettings();InitializeArtwork();InitializeTouchControls();InitializeDamageFeedback();InitializeInkResult();InitializeSpellHud();
        }

        UnityEngine.UI.Button roomButton;
        void PrimaryAction()
        {
            switch(game.Mode)
            {case TrialMode.Title:game.StartTrial();break;case TrialMode.Paused:game.Resume();break;case TrialMode.Dead:case TrialMode.Victory:game.RetryChallenge();break;}
        }

        void Update()
        {
            if(!game || !game.Ready)return;
            if(game.Level==TrialLevel.BigFish)
            {
                bool hide=game.FishEntering && game.Mode==TrialMode.Playing;
                if(root.gameObject.activeSelf==hide)root.gameObject.SetActive(!hide);
                if(hide)return;
            }
            UpdateArtwork();UpdateTouchControls();UpdateSpellHud();
            UpdateChoiceInput();
            UpdateRunChoices();UpdatePlayerNameplates();
            playerName.gameObject.SetActive(TrialNetworkManager.SessionActive);
            if(TrialNetworkManager.SessionActive)playerName.text=TrialNetworkManager.Current.NameOf(game.Player);
            health.fillAmount=game.Player.Health/game.Player.MaxHealth;stamina.fillAmount=game.Player.Stamina/game.Player.MaxStamina;
            UpdateDamageFeedback();UpdateInkResult();
            if(game.Player.Flasks!=shownFlasks){shownFlasks=game.Player.Flasks;flaskText.text=shownFlasks.ToString();}
            if(game.IsArena)arenaScore.text=TrialNetworkManager.Current.ArenaScoreboard();
            string prompt=game.IsArena && game.Player.SpawnProtected?"重生保护 · 主动攻击后解除":"";
            noticeText.text=game.Mode==TrialMode.Playing && Time.unscaledTime<noticeUntil?notice:"";
            if(game.Mode==TrialMode.Playing)
            {
                if(game.Player.ParryEmpowered)prompt="格挡强化 · 轻击三连刺 / 重击雷吼炮·雷龙（可蓄力）/ 闪避远闪";
                else if(game.Player.ParryDodgeFollowup)prompt="远闪追击 · 轻击闪至背后 / 重击螺旋回旋刀";
                else if(game.Player.Action==FighterAction.Charge && game.Player.Combo==TrialPlayer.ThunderDragon)prompt=$"雷吼炮·雷龙蓄力 {game.Player.ChargeAmount*100:0}% · 松开重击释放";
            }
            promptText.text=prompt;
            // An empty enemy list must not interrupt the rest of the HUD update.
            TrialEnemy boss=game.Enemies.Count>0?game.Enemies[^1]:null;
            if(game.IsChampionStage || game.IsRunStage)foreach(var e in game.Enemies)if(e && e.IsBoss && e.Alive && (!boss || !boss.IsBoss || !boss.Alive || (e.Champion && e.Champion.WindingUp)))boss=e;
            bool showBoss=!game.Finishing && !game.IsArena && boss && boss.IsBoss && boss.Alive && boss.Awakened && game.Mode==TrialMode.Playing;
            bossPanel.gameObject.SetActive(showBoss);
            arenaScore.gameObject.SetActive(game.IsArena && game.Mode==TrialMode.Playing&&!showBoss);
            if(showBoss)
            {
                bossPanel.anchoredPosition=new Vector2(-440,game.IsEndless?-64:-38);
                if(!UpdateTwinBars())
                {
                    bossHealth.fillAmount=boss.Health/boss.MaxHealth;
                    posture.fillAmount=RemainingPosture(boss);
                }
                string nextName=boss.Champion?ChampionName(boss):boss.DisplayName;
                if(shownBossName!=nextName){shownBossName=nextName;bossName.text=nextName;}
                string nextSkill=game.QuayDuel?"":boss.Champion?ChampionSkill(boss):boss.Boss && boss.WindingUp?boss.Boss.SkillName:"";
                bossSkill.gameObject.SetActive(!boss.Champion && nextSkill.Length>0);
                if(shownSkill!=nextSkill){shownSkill=nextSkill;bossSkill.text=nextSkill;}
                bossSkill.color=boss.Unblockable?new Color(1,.29f,.17f):gold;
            }
            dangerText.gameObject.SetActive(false);
            if(dangerText.gameObject.activeSelf)ScreenPosition(dangerText.rectTransform,boss.transform.position+Vector3.up*3.3f);
            TrialFighter target=game.Player.Locked?game.Player.LockTarget:game.NearestOpponent(game.Player,7);
            var player=game.Player;
            bool attacking=player.Action==FighterAction.Heavy || player.Action==FighterAction.Light && player.Combo!=TrialPlayer.AirStep;
            if(attacking || player.Health<lastHealth || player.Stamina<lastStamina)
                vitalsVisibleUntil=Time.time+1.15f;
            lastHealth=player.Health;
            lastStamina=player.Stamina;
            bool inCombat=target || showBoss || player.Stamina<player.MaxStamina || Time.time<vitalsVisibleUntil;
            for(int i=0;!inCombat && i<game.Enemies.Count;i++)
            {
                var enemy=game.Enemies[i];
                inCombat=enemy && enemy.isActiveAndEnabled && enemy.Alive && enemy.Awakened;
            }
            if(game.Mode==TrialMode.Playing)
                vitalsGroup.alpha=Mathf.MoveTowards(vitalsGroup.alpha,inCombat?1:0,Time.unscaledDeltaTime/(inCombat?.2f:.45f));
            bool showEnemy=target is TrialEnemy foe && !foe.IsBoss && target.Alive && game.Mode==TrialMode.Playing;
            enemyPanel.gameObject.SetActive(showEnemy);
            lockMarker.gameObject.SetActive(game.Player.Locked && game.Mode==TrialMode.Playing);
            if(showEnemy)
            {ScreenPosition(enemyPanel,target.transform.position+Vector3.up*2.4f);enemyHealth.fillAmount=target.Health/target.MaxHealth;enemyName.text=target is TrialPlayer rival?TrialNetworkManager.Current.NameOf(rival):target.Action==FighterAction.Stagger?"破绽":"";}
            if(game.Player.Locked)
            {
                ScreenPosition(lockMarker,game.Player.LockTarget.transform.position+Vector3.up*1.35f);
                var enemy=game.Player.LockTarget as TrialEnemy;
                markerImage.color=enemy && !(enemy.Champion && enemy.Champion.IsRemnant) && enemy.WindingUp?(enemy.Unblockable?new Color(1,.12f,.06f):new Color(1,.83f,.37f)):gold;
            }
            bool resultInProgress=game.ResultInProgress;
            if(game.Mode!=lastMode || resultInProgress!=lastResultInProgress)
            {lastMode=game.Mode;lastResultInProgress=resultInProgress;RefreshMenu();}
            UpdateRoguelikeHud();
            UpdateRespawnCountdown();
        }

        internal void ShowOpeningLine()
        {
            var area=Panel("Opening dialogue",touchRoot?touchRoot:root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            area.anchorMax=Vector2.one;
            var group=area.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=false;
            void Row(string label,string text,float y,int size,Color color)
            {
                var row=Label(label,area,text,new Vector2(.5f,y),new Vector2(-360,32),new Vector2(720,64),size,color,TextAnchor.MiddleCenter);
                var outline=row.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor=black;
                outline.effectDistance=new Vector2(1.5f,-1.5f);
            }
            Row("Speaker","凑企鹅",.134f,42,new Color(1,.81f,.48f));
            Row("Opening line","据说，大肥鱼出没在前方的水域内。",.062f,38,new Color(1,.97f,.89f));
            StartCoroutine(FadeOpeningLine(group));
        }

        System.Collections.IEnumerator FadeOpeningLine(CanvasGroup line)
        {
            const float duration=2.75f;
            for(float age=0;age<duration && !game.GateOpen;age+=Time.deltaTime)
            {
                float alpha=game.Mode==TrialMode.Playing?Mathf.Min(Mathf.Clamp01(age/.2f),Mathf.Clamp01((duration-age)/.25f)):0;
                line.alpha=alpha;
                yield return null;
            }
            Destroy(line.gameObject);
        }

        internal System.Collections.IEnumerator FadeOut()
        {
            var cover=Panel("Fade",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            cover.anchorMax=Vector2.one;
            cover.offsetMin=cover.offsetMax=Vector2.zero;
            var image=cover.GetComponent<UnityEngine.UI.Image>();
            image.raycastTarget=true;
            for(float t=0;t<1;)
            {
                t=Mathf.Min(1,t+Mathf.Min(Time.unscaledDeltaTime,1f/30)*(InkMainMenu.ReducedMotion?12:5));
                image.color=new Color(0,0,0,Mathf.SmoothStep(0,1,t));
                yield return null;
            }
        }

        internal RectTransform PrepareTransition()
        {
            root.gameObject.SetActive(true);
            foreach(Transform child in root)child.gameObject.SetActive(false);
            return root;
        }

        void LateUpdate()
        {
            if(!menu || (!menu.gameObject.activeInHierarchy && !pauseBackdrop.gameObject.activeInHierarchy))return;
            var events=EventSystem.current;
            if(!events || events.currentSelectedGameObject || !events.sendNavigationEvents || !uiModule)return;

            // Let the UI module process the move before giving an unselected menu its first focus.
            var move=uiModule.move?.action;
            if(move!=null && move.WasPressedThisFrame())
                (game.Mode==TrialMode.Paused?resumeButton:mainButton.interactable?mainButton:secondaryButton).Select();
        }

        void UpdateRespawnCountdown()
        {
            var network=TrialNetworkManager.SessionActive?TrialNetworkManager.Current:null;
            float remaining=network && !game.Player.Alive && game.Mode==TrialMode.Playing?network.LocalRespawnRemaining:0;
            respawnText.gameObject.SetActive(remaining>0);
            int seconds=Mathf.CeilToInt(remaining);
            if(seconds>0 && seconds!=shownRespawn)respawnText.text=$"{seconds} 秒后复活";
            shownRespawn=seconds;
        }

        void ScreenPosition(RectTransform ui,Vector3 world)
        {
            Vector3 point=view.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root,point,null,out var local);
            ui.anchoredPosition=local;ui.localScale=point.z>0?Vector3.one:Vector3.zero;
        }

        void RefreshMenu()
        {
            if(game.Mode!=TrialMode.Paused)CloseSettings();
            bool show=game.Mode!=TrialMode.Playing && !game.ResultInProgress && !game.AutoRespawn;
            bool paused=game.Mode==TrialMode.Paused;
            menu.gameObject.SetActive(show && !paused);
            if(paused && !SettingsOpen)CyberMenu.SlidePanel(pauseGroup,pauseCard,true);
            else if(pauseBackdrop.gameObject.activeSelf)CyberMenu.SlidePanel(pauseGroup,pauseCard,false);
            if(paused && EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            stats.SetActive(game.Mode==TrialMode.Playing);arenaScore.gameObject.SetActive(game.IsArena && game.Mode==TrialMode.Playing);
            if(paused)return;
            secondaryButton.gameObject.SetActive(game.Mode==TrialMode.Title || game.Mode==TrialMode.Dead || game.Mode==TrialMode.Victory);
            secondaryButton.GetComponentInChildren<UnityEngine.UI.Text>().text=game.Mode==TrialMode.Title?(game.IsChampionStage?"直接挑战 Boss   →":"直接挑战大肥鱼   →"):game.Mode==TrialMode.Dead?"退出到主菜单":"返回标题";
            footer.SetActive(game.Mode==TrialMode.Title);
            bool room=TrialNetworkManager.SessionActive && game.Mode==TrialMode.Victory;
            roomButton.gameObject.SetActive(room);
            mainButton.interactable=!(TrialNetworkManager.SessionActive && (game.Mode==TrialMode.Victory || game.Mode==TrialMode.Dead) && !TrialNetworkManager.Current.IsHost);
            if(room){Navigate(secondaryButton,mainButton.interactable?mainButton:roomButton,roomButton);Navigate(roomButton,secondaryButton,mainButton.interactable?mainButton:secondaryButton);}

            if(show && !SettingsOpen && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(null);
            menuSubtitle.text="";
            if(game.Mode==TrialMode.Title)
            {menuTitle.text=TrialChampionCatalog.LevelName(game.Level);menuCaption.text=game.IsEndless?"持续击杀获取经验，升级词条三选一。每 5 波精英来袭，挑战你的生存极限。":game.IsBossRush?"8 位 Boss 逐个挑战。开局 3 瓶药，全程不补充；每场胜利回满血量与耐力。":game.IsChampionStage?TrialChampionCatalog.Lesson(game.Level):"踏水迎战大肥鱼。";mainButtonLabel.text="进入";}
            if(game.Mode==TrialMode.Dead)
            {menuTitle.text="败北";menuCaption.text="";mainButtonLabel.text="重来";}
            if(game.Mode==TrialMode.Victory)
            {menuTitle.text="通关";menuCaption.text=$"{Mathf.FloorToInt(game.PlaySeconds/60):00}:{Mathf.FloorToInt(game.PlaySeconds%60):00}    倒下 {game.Deaths} 次";mainButtonLabel.text="重新挑战";}
            if(TrialNetworkManager.SessionActive)
            {
                if(!mainButton.interactable)mainButtonLabel.text="等待房主重来";
            }
        }

        public void Notify(string message,float duration){notice=message;noticeUntil=Time.unscaledTime+duration;}

        RectTransform Panel(string label,RectTransform parent,Vector2 anchor,Vector2 pos,Vector2 size,Color tint)
        {
            var obj=new GameObject(label,typeof(RectTransform),typeof(UnityEngine.UI.Image));var t=obj.GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=anchor;t.pivot=new Vector2(0,1);t.anchoredPosition=pos;t.sizeDelta=size;
            var image=obj.GetComponent<UnityEngine.UI.Image>();image.color=tint;image.raycastTarget=false;return t;
        }
        UnityEngine.UI.Text Label(string label,RectTransform parent,string text,Vector2 anchor,Vector2 pos,Vector2 size,int fontSize,Color tint,TextAnchor align=TextAnchor.UpperLeft)
        {
            var obj=new GameObject(label,typeof(RectTransform),typeof(UnityEngine.UI.Text));var t=obj.GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=anchor;t.pivot=new Vector2(0,1);t.anchoredPosition=pos;t.sizeDelta=size;
            var value=obj.GetComponent<UnityEngine.UI.Text>();value.font=font;value.text=text;value.fontSize=fontSize;value.color=tint;value.alignment=align;value.raycastTarget=false;value.supportRichText=true;value.horizontalOverflow=HorizontalWrapMode.Wrap;value.verticalOverflow=VerticalWrapMode.Overflow;return value;
        }
        static float RemainingPosture(TrialEnemy enemy) =>
            enemy.Alive && !enemy.Vulnerable ? 1-Mathf.Clamp01(enemy.Posture/enemy.PostureLimit) : 0;

        UnityEngine.UI.Image CombatBar(string label,RectTransform parent,float x,float y,float width,float height,bool vitality)
        {
            var fill=Bar(label,parent,new Vector2(x,y),new Vector2(width,height),Color.white);
            fill.transform.parent.gameObject.AddComponent<TrialBarSlant>();
            fill.gameObject.AddComponent<TrialBarSlant>();
            fill.sprite=Resources.Load<Sprite>(vitality?"Trial/Icons/Crimson":"Trial/Icons/Amber");
            return fill;
        }

        UnityEngine.UI.Image Bar(string label,RectTransform parent,Vector2 pos,Vector2 size,Color tint)
        {
            var background=Panel(label+" background",parent,new Vector2(0,1),pos,size,new Color(.11f,.12f,.12f,.92f));
            var foreground=Panel(label,background,new Vector2(0,1),new Vector2(1,-1),size-new Vector2(2,2),tint).GetComponent<UnityEngine.UI.Image>();
            foreground.type=UnityEngine.UI.Image.Type.Filled;foreground.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;foreground.fillOrigin=0;
            foreground.sprite=barSprite;return foreground;
        }
        UnityEngine.UI.Button Button(string label,RectTransform parent,Vector2 pos,Vector2 size,string caption,UnityEngine.Events.UnityAction click,bool edge=true)
        {
            var rect=Panel(label,parent,new Vector2(0,1),pos,size,new Color(.19f,.16f,.115f,.96f));rect.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var button=rect.gameObject.AddComponent<UnityEngine.UI.Button>();var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(3.8f,3.8f,3.8f);colors.selectedColor=colors.highlightedColor;colors.colorMultiplier=1;colors.pressedColor=new Color(.8f,.68f,.42f);button.colors=colors;if(click!=null)button.onClick.AddListener(click);
            if(edge)Panel("Button edge",rect,new Vector2(0,1),Vector2.zero,new Vector2(size.x,1),new Color(.84f,.71f,.48f,.34f));
            Label("Caption",rect,caption,new Vector2(0,1),new Vector2(23,0),size-new Vector2(38,0),22,ivory,TextAnchor.MiddleLeft);
            button.transition=UnityEngine.UI.Selectable.Transition.None;rect.gameObject.AddComponent<TrialMenuFocus>();return button;
        }
        void OnDestroy(){DisposeInkResult();DisposeDamageFeedback();DisposeSpellHud();if(ownsFont && font)Destroy(font);if(barSprite)Destroy(barSprite);}
    }
}
