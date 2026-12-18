using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomorinTrial
{
    internal sealed class GooseSector:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            Color gold=new(.92f,.77f,.49f,.95f);
            const int steps=112;
            // Each radial strip runs from the inner ink bleed to the dry outer brush edge.
            float seed=transform.GetSiblingIndex()+.3f;
            for(int i=0;i<=steps;i++)
            {
                float a=Mathf.Lerp(-35.6f,35.6f,i/(float)steps)*Mathf.Deg2Rad;
                var dir=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                float wash=Mathf.PerlinNoise(i*.09f,seed);
                float grain=Mathf.Sin(i*47.3f);
                float rim=197+wash*10+grain*2;
                int first=v.currentVertCount;
                void Ring(float radius,Color tint)
                {
                    if(i==0 && radius>=59 && radius<=192)tint=gold;
                    v.AddVert(dir*radius,tint,Vector2.zero);
                }
                Color ink=Color.Lerp(color,new Color(.36f,.42f,.39f,1),wash*.48f);
                Ring(49+grain*3,Color.clear);
                Ring(56,ink);
                Ring(59,gold);
                Ring(60,color);
                Ring(85+wash*20,ink);
                Ring(115,color);
                Ring(148+wash*22,color);
                Ring(180,ink);
                Ring(190,color);
                Ring(192,gold);
                Ring(193+wash,color);
                Ring(rim-2,ink);
                Ring(rim,new Color(.63f,.55f,.39f,wash*.8f));
                Ring(rim+1+wash*2,color);
                Ring(rim+4+grain*4,Color.clear);
                if(i==0)continue;
                int stride=v.currentVertCount-first;
                for(int n=first;n<first+stride-1;n++)
                {
                    v.AddTriangle(n-stride,n-stride+1,n);
                    v.AddTriangle(n,n-stride+1,n+1);
                }
            }
        }
    }

    public sealed partial class TrialHud
    {
        RectTransform wheel;
        bool wheelOpen;
        Vector2 cursor;
        int hover;
        static readonly Color inkBase=new(.045f,.081f,.09f,.985f);
        readonly GooseSector[] sectors=new GooseSector[5];
        static readonly string[] gestures={"飞踢","糖哭","hey?","唐笑","咕咕嘎嘎！"};
        void BuildWheel()
        {
            wheel=Panel("动作",root,Vector2.one*.5f,Vector2.zero,new Vector2(430,430),Color.clear);wheel.pivot=Vector2.one*.5f;
            for(int i=0;i<5;i++)
            {
                var s=new GameObject(gestures[i],typeof(RectTransform),typeof(CanvasRenderer)).AddComponent<GooseSector>();
                s.color=inkBase;s.transform.SetParent(wheel,false);s.rectTransform.sizeDelta=wheel.sizeDelta;s.raycastTarget=false;
                s.transform.localRotation=Quaternion.Euler(0,0,-72*i);sectors[i]=s;
                Vector2 pos=s.transform.localRotation*Vector3.up*126;
                Label("Action",wheel,gestures[i],Vector2.one*.5f,pos+new Vector2(-60,19),new Vector2(120,38),23,ivory,TextAnchor.MiddleCenter);
            }
        }
        bool WheelInput(Keyboard key,bool menu)
        {
            if(!wheelOpen && key!=null && key.yKey.wasPressedThisFrame && !menu && game.Player.Action==FighterAction.Free)
            {
                if(!wheel)BuildWheel();wheel.gameObject.SetActive(true);wheel.SetAsLastSibling();
                wheelOpen=true;hover=-1;cursor=Vector2.zero;
                Mouse.current?.WarpCursorPosition(new Vector2(Screen.width,Screen.height)*.5f);
            }
            if(!wheelOpen)return false;
            bool cancel=menu || game.Input.Pause || key==null || game.Player.Action!=FighterAction.Free;
            if(cancel || !key.yKey.isPressed)
            {
                wheelOpen=false;wheel.gameObject.SetActive(false);game.Input.SuppressCombat();
                if(!cancel && hover>=0)game.Player.GestureStart(hover);
                if(game.Input.Pause){game.SetCursor(true);pointer=false;return true;}
                return false;
            }
            if(Mouse.current!=null && !key.yKey.wasPressedThisFrame)
                RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel,Mouse.current.position.ReadValue(),null,out cursor);
            hover=cursor.magnitude<56?-1:Mathf.RoundToInt(Mathf.Atan2(cursor.x,cursor.y)*Mathf.Rad2Deg/72+5)%5;
            for(int i=0;i<5;i++)sectors[i].color=i==hover?new Color(.56f,.2f,.09f,1):inkBase;
            game.Input.SuppressCombat();return false;
        }
        internal void KickUI(bool active)
        {
            if(active && wheel){wheelOpen=false;wheel.gameObject.SetActive(false);}
            if(boxes)boxes.enabled=!active && Boxes;
            if(practice && showing)practice.gameObject.SetActive(!active);
        }
        CanvasGroup speech;
        internal void Farewell()
        {
            if(!speech)
            {
                var area=Panel("Farewell",root,Vector2.zero,Vector2.zero,Vector2.zero,Color.clear);
                area.anchorMax=Vector2.one;speech=area.gameObject.AddComponent<CanvasGroup>();speech.blocksRaycasts=false;
                void Row(string line,float y,int size,Color tint)
                {
                    var text=Label("Line",area,line,new Vector2(.5f,y),new Vector2(-560,40),new Vector2(1120,80),size,tint,TextAnchor.MiddleCenter);
                    text.gameObject.AddComponent<Outline>().effectDistance=new Vector2(1.5f,-1.5f);
                }
                Row("大肥鱼",.20f,46,gold);Row("等着吧，等我v4.1pro...我们再战。",.09f,42,ivory);
            }
            DOTween.Kill(speech);
            speech.alpha=0;speech.gameObject.SetActive(true);
            DOTween.Sequence().SetTarget(speech).SetLink(speech.gameObject)
                .Append(DOVirtual.Float(0,1,.35f,v=>speech.alpha=v).SetEase(Ease.InOutSine))
                .AppendInterval(3.75f)
                .Append(DOVirtual.Float(1,0,.5f,v=>speech.alpha=v).SetEase(Ease.InOutSine))
                .OnComplete(()=>speech.gameObject.SetActive(false));
        }
    }
}