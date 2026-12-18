using UnityEngine;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        Image damageVeil,healingVeil,dodgeVeil;
        float healUntil,dodgeUntil;
        internal void PerfectDodgeFlash(){if(!InkMainMenu.ReducedMotion)dodgeUntil=Time.unscaledTime+.22f;}
        public void HealFlash(){healUntil=Time.unscaledTime+.85f;}
        public void ResetDamageFeedback()
        {healUntil=damageUntil=dodgeUntil=0;observedHealth=game.Player.Health;if(healingVeil)healingVeil.color=Color.clear;if(dodgeVeil)dodgeVeil.color=Color.clear;}
        Texture2D damageTexture;
        Sprite damageSprite;
        float damageUntil,nextHeartbeat,observedHealth,damageAlpha;

        void InitializeDamageFeedback()
        {
            const int size=128;
            damageTexture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Soft damage vignette",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float edge=Mathf.Max(Mathf.Abs(2f*x/(size-1)-1),Mathf.Abs(2f*y/(size-1)-1));
                pixels[y*size+x]=new Color(1,1,1,Mathf.Pow(Mathf.InverseLerp(.42f,1,edge),2.3f));
            }
            damageTexture.SetPixels(pixels);damageTexture.Apply(false,true);
            damageSprite=Sprite.Create(damageTexture,new Rect(0,0,size,size),Vector2.one*.5f);
            var rect=Panel("Damage · soft screen edges",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            damageVeil=rect.GetComponent<Image>();damageVeil.sprite=damageSprite;damageVeil.raycastTarget=false;
            var healRect=Panel("Spirit dew · green fade",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            healRect.anchorMax=Vector2.one;healRect.offsetMin=healRect.offsetMax=Vector2.zero;
            healingVeil=healRect.GetComponent<Image>();healingVeil.sprite=damageSprite;healingVeil.raycastTarget=false;
            var dodgeRect=Panel("Perfect dodge · blue edges",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
            dodgeRect.anchorMax=Vector2.one;dodgeRect.offsetMin=dodgeRect.offsetMax=Vector2.zero;
            dodgeVeil=dodgeRect.GetComponent<Image>();dodgeVeil.sprite=damageSprite;dodgeVeil.raycastTarget=false;
            observedHealth=game.Player.Health;
        }
        void UpdateDamageFeedback()
        {
            float hp=game.Player.Health,now=Time.unscaledTime;
            bool playing=game.Mode==TrialMode.Playing && game.Player.Alive;
            if(!playing || InkMainMenu.ReducedMotion)dodgeUntil=0;
            float remaining=dodgeUntil-now;
            float glow=Mathf.SmoothStep(0,1,remaining/.18f)*Mathf.SmoothStep(0,1,(.22f-remaining)/.04f);
            dodgeVeil.color=new Color(.79f,.89f,1,.12f*glow);
            // Healing is signalled by the actual flask event. Respawn and snapshots
            // also increase health, and must never be mistaken for drinking.
            if(!playing)healUntil=0;
            healingVeil.color=new Color(.12f,.9f,.40f,playing?Mathf.Clamp01((healUntil-now)/.85f)*.35f:0);
            if(playing && hp<observedHealth)
            {
                bufferStart=Mathf.Max(healthBuffer.fillAmount,observedHealth/game.Player.MaxHealth);
                damageUntil=now+.65f;
                damageAlpha=game.Player.Clash<0 && game.Player.Guarding?.1f:.7f;
            }
            if(hp>observedHealth || !playing)damageUntil=0;
            float elapsed=now-(damageUntil-.65f);
            healthBuffer.fillAmount=damageUntil>now ? Mathf.Lerp(bufferStart,health.fillAmount,(elapsed-.045f)/.2f) : health.fillAmount;
            observedHealth=hp;
            float flash=Mathf.Clamp01((damageUntil-now)/.65f);
            float danger=playing?Mathf.Clamp01((.3f-hp/game.Player.MaxHealth)/.3f):0;
            float pulse=InkMainMenu.ReducedMotion?1:.8f+.2f*Mathf.Sin(now*4);
            damageVeil.color=new Color(.65f,.025f,.012f,Mathf.Max(flash*damageAlpha,danger*.35f*pulse));
            if(danger>0 && now>=nextHeartbeat)
            {nextHeartbeat=now+1.25f;game.Effects.Sound("heartbeat",game.Player.transform.position);}
        }
        void DisposeDamageFeedback()
        {if(damageSprite)Destroy(damageSprite);if(damageTexture)Destroy(damageTexture);}
    }
}
