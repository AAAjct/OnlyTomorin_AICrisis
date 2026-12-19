using UnityEngine;
using UnityEngine.InputSystem;

namespace TomorinTrial
{
    // One input boundary: retain the project's Player map and add sword-specific actions.
    public sealed class TrialInput : MonoBehaviour
    {
        public Vector2 Move { get; private set; }
        internal bool MovementHeld
        {
            get
            {
                if(Move.sqrMagnitude>.04f)return true;
                if(NetworkDirected || TrialSettingsPanel.InputBlocked || Time.frameCount<=suppressUntilFrame)return false;
                foreach(var control in move.controls)
                    if(control is UnityEngine.InputSystem.Controls.KeyControl key && key.isPressed)return true;
                return false;
            }
        }
        public Vector2 Look { get; private set; }
        public bool Attack { get; private set; }
        public bool Heavy { get; private set; }
        public bool AttackHeld { get; private set; }
        public bool HeavyHeld { get; private set; }
        public bool Dodge { get; private set; }
        public bool Jump { get; private set; }
        public bool Guard { get; private set; }
        public bool GuardPressed { get; private set; }
        public bool Sprint { get; private set; }
        public bool Heal { get; private set; }
        public bool QuickTurn { get; private set; }
        public bool Lock { get; private set; }
        public bool Pause { get; private set; }
        internal bool ConsumeEntranceSkip()
        {
            if(!Pause && Keyboard.current?.escapeKey.wasPressedThisFrame!=true &&
                Touchscreen.current?.primaryTouch.press.wasPressedThisFrame!=true)return false;
            Pause=false;
            return true;
        }
        public bool Confirm { get; private set; }
        public bool Restart { get; private set; }
        public bool Upgrade { get; private set; }
        public bool UsingGamepad=>ActiveGamepad!=null;
        internal Gamepad ActiveGamepad {get;private set;}
        int suppressUntilFrame=-1;
        internal void PointerMode()
        {
            Look=Vector2.zero;Attack=AttackHeld=Heavy=HeavyHeld=Guard=GuardPressed=false;
        }
        public void SuppressCombat(){suppressUntilFrame=Time.frameCount+2;Upgrade=Attack=AttackHeld=Heavy=HeavyHeld=Dodge=Jump=Guard=GuardPressed=Heal=QuickTurn=Lock=false;touchGuardPressed=false;Spells=touchSpells=0;}
        bool sprintToggled;
        bool toggleSprint;
        int bindingVersion=-1;
        public Vector2 TouchMove, TouchLook;
        public bool TouchGuard,TouchSprint,TouchHeavy,TouchLight;
        bool touchGuardPressed;
        byte touchPressed;
        byte touchSpells;
        public byte Spells { get; private set; }
        InputAction[] spellActions=new InputAction[TrialPlayer.SpellCount];
        public void PressTouch(byte action){touchPressed|=action;}
        internal void PressTouchGuard(){TouchGuard=true;touchGuardPressed=true;}
        public void PressSpell(int slot){if(slot>=0 && slot<spellActions.Length)touchSpells|=(byte)(1<<slot);}
        public void ClearTouch(){TouchMove=TouchLook=Vector2.zero;TouchGuard=TouchSprint=TouchHeavy=TouchLight=touchGuardPressed=false;touchPressed=touchSpells=0;}
        public void ResetSprint(){sprintToggled=false;Sprint=false;ClearTouch();}
        void OnApplicationFocus(bool focused){if(!focused)ResetSprint();}
        InputAction move,look,attack,sprint,heavy,dodge,jump,guard,heal,target,quickTurn,pause,confirm,upgrade;
        InputActionAsset actions;
        InputActionMap combat;
        public bool NetworkDirected { get; private set; }
        public float NetworkYaw { get; private set; }
        public void SetNetworkYaw(float yaw) { NetworkDirected=true; NetworkYaw=yaw; }
        public TrialControls CaptureNetwork(float yaw) => new TrialControls
        {
            move=Move, yaw=yaw, spells=Spells,
            held=(byte)((Guard?1:0)|(Sprint?2:0)|(HeavyHeld?4:0)|(AttackHeld?8:0)),
            pressed=(byte)((Attack?1:0)|(Heavy?2:0)|(Dodge?4:0)|(Heal?8:0)|(Lock?16:0)|(QuickTurn?32:0)|(Jump?64:0)|(GuardPressed?TrialControls.GuardPress:0))
        };
        public void ApplyNetwork(TrialControls value)
        {
            NetworkDirected=true;NetworkYaw=value.yaw;Move=value.move;Look=Vector2.zero;Spells=value.spells;
            AttackHeld=(value.held&8)!=0;HeavyHeld=(value.held&4)!=0;Guard=(value.held&1)!=0;Sprint=(value.held&2)!=0;
            Attack=(value.pressed&1)!=0;Heavy=(value.pressed&2)!=0;Dodge=(value.pressed&4)!=0;
            Jump=TrialBindings.JumpEnabled && (value.pressed&64)!=0;
            GuardPressed=(value.pressed&TrialControls.GuardPress)!=0;
            Heal=(value.pressed&8)!=0;Lock=(value.pressed&16)!=0;QuickTurn=(value.pressed&32)!=0;
        }

        public void Initialize(InputActionAsset source)
        {
            toggleSprint=TrialPreferences.ToggleSprint;
            actions=Instantiate(source);
            move=actions.FindAction("Player/Move",true);look=actions.FindAction("Player/Look",true);
            attack=actions.FindAction("Player/Attack",true);sprint=actions.FindAction("Player/Sprint",true);
            attack.AddBinding("<Keyboard>/j");
            combat=new InputActionMap("SwordCombat");
            heavy=Button("Heavy","<Keyboard>/q","<Gamepad>/rightShoulder");
            dodge=Button("Dodge","<Keyboard>/space","<Gamepad>/buttonEast");
            jump=Button("Jump","<Keyboard>/leftCtrl","<Keyboard>/rightCtrl","<Gamepad>/buttonNorth");
            guard=Button("Guard","<Mouse>/rightButton","<Keyboard>/k","<Gamepad>/leftShoulder");
            heal=Button("Heal","<Keyboard>/r","<Gamepad>/dpad/up");
            target=Button("Lock","<Keyboard>/tab","<Mouse>/middleButton","<Gamepad>/rightStickPress");
            quickTurn=Button("QuickTurn","<Keyboard>/x","<Gamepad>/leftTrigger");
            pause=Button("Pause","<Keyboard>/escape","<Gamepad>/start");
            confirm=Button("Confirm","<Keyboard>/enter","<Gamepad>/buttonSouth");
            upgrade=Button("Upgrade","<Keyboard>/t","<Gamepad>/dpad/down");
            for(int i=0;i<spellActions.Length;i++)
            {
                var entry=TrialBindings.Spells[i];
                spellActions[i]=Button(entry.Id,entry.Defaults);
            }
            actions.FindActionMap("Player",true).Enable();combat.Enable();
            foreach(var map in actions.actionMaps)foreach(var action in map.actions)action.performed+=TrackDevice;
            foreach(var action in combat.actions)action.performed+=TrackDevice;
            RefreshBindings();
        }
        void TrackDevice(InputAction.CallbackContext context)
        {
            if((context.action==move || context.action==look) && context.ReadValue<Vector2>().sqrMagnitude<.025f)return;
            ActiveGamepad=context.control.device as Gamepad;
        }
        InputAction Button(string label,params string[] bindings)
        {var action=combat.AddAction(label,InputActionType.Button);foreach(var binding in bindings)action.AddBinding(binding);return action;}
        public void SetDeviceFilter(InputDevice[] devices)
        {actions.devices=devices;combat.devices=devices;}

        void RefreshBindings(){TrialBindings.Apply(actions,combat);bindingVersion=TrialBindings.Version;ResetSprint();}
        public void Read()
        {
            Spells=0;
            if(bindingVersion!=TrialBindings.Version)RefreshBindings();
            if(TrialSettingsPanel.InputBlocked || Time.frameCount<=suppressUntilFrame)
            {
                Move=Look=Vector2.zero;Upgrade=Attack=AttackHeld=Heavy=HeavyHeld=Dodge=Jump=Guard=GuardPressed=Heal=QuickTurn=Lock=Pause=Confirm=Restart=false;ResetSprint();return;
            }
            Move=Vector2.ClampMagnitude(move.ReadValue<Vector2>()+TouchMove,1);
            Look=look.ReadValue<Vector2>()*(look.activeControl?.device is Gamepad?125*Time.unscaledDeltaTime:.105f);
            if(look.activeControl?.device is Mouse)Look*=TrialPreferences.MouseSensitivity;
            // Touch look is routed exclusively by the right-side UI pad. Pointer
            // bindings can also read the same finger as a mouse/touch delta.
            if(look.activeControl?.device is Touchscreen || Application.isMobilePlatform && look.activeControl?.device is Mouse)Look=Vector2.zero;
            AttackHeld=attack.IsPressed() || TouchLight;Attack=attack.WasPressedThisFrame();HeavyHeld=heavy.IsPressed() || TouchHeavy;Heavy=heavy.WasPressedThisFrame();Dodge=dodge.WasPressedThisFrame();Guard=guard.IsPressed();
            Jump=TrialBindings.JumpEnabled && (jump.WasPressedThisFrame() || (touchPressed&64)!=0);Upgrade=upgrade.WasPressedThisFrame();
            GuardPressed=guard.WasPressedThisFrame() || touchGuardPressed;
            touchGuardPressed=false;
            // Mobile taps belong to UI controls, including taps reported as mouse clicks.
            // Apply the dedicated light-attack button below after filtering raw pointer input.
            if(attack.activeControl?.device is Touchscreen || Application.isMobilePlatform && attack.activeControl?.device is Mouse){Attack=false;AttackHeld=TouchLight;}
            if(toggleSprint!=TrialPreferences.ToggleSprint){toggleSprint=TrialPreferences.ToggleSprint;ResetSprint();}
            if(toggleSprint && sprint.WasPressedThisFrame())sprintToggled=!sprintToggled;
            Sprint=TouchSprint || (toggleSprint?sprintToggled:sprint.IsPressed());Heal=heal.WasPressedThisFrame();Lock=target.WasPressedThisFrame();QuickTurn=quickTurn.WasPressedThisFrame();Pause=pause.WasPressedThisFrame();Confirm=confirm.WasPressedThisFrame();Restart=Confirm;
            Look+=TouchLook;TouchLook=Vector2.zero;
            Attack|=(touchPressed&1)!=0;Heavy|=(touchPressed&2)!=0;Dodge|=(touchPressed&4)!=0;
            Heal|=(touchPressed&8)!=0;Lock|=(touchPressed&16)!=0;
            QuickTurn|=(touchPressed&32)!=0;
            Pause|=(touchPressed&128)!=0;Guard|=TouchGuard;touchPressed=0;
            Spells=touchSpells;touchSpells=0;
            for(int i=0;i<spellActions.Length;i++)
            {
                var spell=spellActions[i];
                if(spell.WasPressedThisFrame() && !(Application.isMobilePlatform && spell.activeControl?.device is Mouse))
                    Spells|=(byte)(1<<i);
            }
        }
        void OnDestroy(){combat?.Dispose();if(actions){actions.Disable();Destroy(actions);}}
    }
}
