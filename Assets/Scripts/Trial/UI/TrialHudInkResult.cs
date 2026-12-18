using UnityEngine;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed partial class TrialHud
    {
        const float InkResultDuration=2.5f;
        CanvasGroup resultInk;
        RectTransform resultGlyph,resultCut;
        Text resultCharacter;
        readonly RawImage[] resultPieces=new RawImage[4];
        readonly Material[] resultInkMaterials=new Material[5];
        Texture2D resultVictoryInk,resultDefeatInk;
        float resultStarted=-10;
        bool resultIsVictory;
        bool resultWasAlive=true;
        TrialMode resultMode=TrialMode.Title;
        static readonly int RevealId=Shader.PropertyToID("_Reveal");
        static readonly int SplitId=Shader.PropertyToID("_Split");
        static readonly int RedId=Shader.PropertyToID("_Red");

        static Vector2 Corner(int i)=>new(i<2?-1:1,i%2==0?1:-1);

        void InitializeInkResult()
        {
            var holder=Panel("Ink verdict",root,Vector2.one*.5f,Vector2.zero,new Vector2(800,660),Color.clear);
            holder.pivot=Vector2.one*.5f;
            resultInk=holder.gameObject.AddComponent<CanvasGroup>();
            resultInk.blocksRaycasts=false;resultInk.interactable=false;resultInk.alpha=0;
            resultVictoryInk=Resources.Load<Texture2D>("UI/InkVerdictVictory");
            resultDefeatInk=Resources.Load<Texture2D>("UI/InkVerdictDefeat");
            var shader=Resources.Load<Shader>("UI/InkVerdict");
            resultGlyph=new GameObject("Split calligraphy",typeof(RectTransform)).GetComponent<RectTransform>();
            resultGlyph.SetParent(holder,false);resultGlyph.sizeDelta=new Vector2(510,510);resultGlyph.anchoredPosition=new Vector2(0,24);
            for(int i=0;i<resultPieces.Length;i++)
            {
                resultPieces[i]=InkResultImage("Ink fragment "+i,resultGlyph,new Vector2(510,510));
                if(shader)
                {
                    var material=new Material(shader){name="Verdict ink fragment "+i};
                    material.SetVector("_Corner",Corner(i));resultInkMaterials[i]=material;resultPieces[i].material=material;
                }
            }
            resultCut=InkResultImage("Central blade incision",holder,new Vector2(510,510)).rectTransform;
            resultCut.anchoredPosition=new Vector2(0,24);
            if(shader)
            {
                resultInkMaterials[4]=new Material(shader){name="Verdict blade incision"};
                resultInkMaterials[4].SetFloat("_Layer",2);resultCut.GetComponent<RawImage>().material=resultInkMaterials[4];
            }
            else resultCut.gameObject.SetActive(false);
            // Keep a readable fallback if an artwork resource is missing.
            resultCharacter=Label("Verdict character",holder,"斩",Vector2.one*.5f,new Vector2(-220,240),new Vector2(440,440),300,new Color(.035f,.028f,.025f),TextAnchor.MiddleCenter);
            holder.gameObject.SetActive(false);
        }

        static RawImage InkResultImage(string name,RectTransform parent,Vector2 size)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(RawImage));
            var rect=obj.GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=size;
            var image=obj.GetComponent<RawImage>();image.raycastTarget=false;return image;
        }

        public void ShowInkResult(bool victory)
        {
            resultIsVictory=victory;
            resultStarted=Time.unscaledTime;resultCharacter.text=victory?"斩":"菜";
            var texture=victory?resultVictoryInk:resultDefeatInk;
            bool useArtwork=texture && resultInkMaterials[0];
            if(useArtwork)foreach(var material in resultInkMaterials)material.SetFloat("_Victory",victory?1:0);
            resultCharacter.enabled=!useArtwork;
            foreach(var piece in resultPieces){piece.texture=texture;piece.enabled=useArtwork;}
            resultInk.gameObject.SetActive(true);resultInk.transform.SetAsLastSibling();
            RenderInkResult(0);
        }

        void UpdateInkResult()
        {
            bool alive=game.Player.Alive;
            if(game.HasResult)
            {
                if(game.ResultAge<TrialGame.ResultInkDelay)
                {
                    resultStarted=-10;
                    resultInk.gameObject.SetActive(false);
                    resultWasAlive=alive;
                    resultMode=TrialMode.Playing;
                    return;
                }
                if(resultMode!=game.Mode)ShowInkResult(game.Mode==TrialMode.Victory);
            }
            else if(!alive && resultWasAlive)ShowInkResult(false);
            else if((alive && !resultWasAlive) || resultMode==TrialMode.Victory || resultMode==TrialMode.Dead)resultStarted=-10;
            resultWasAlive=alive;resultMode=game.Mode;
            float age=Time.unscaledTime-resultStarted;
            if(age>=InkResultDuration){if(resultInk.gameObject.activeSelf)resultInk.gameObject.SetActive(false);return;}
            RenderInkResult(age);
        }

        // The ink plays at the same speed during slow motion and on the result screen.
        void RenderInkResult(float age)
        {
            float Beat(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,age));
            bool reduced=InkMainMenu.ReducedMotion;
            float reveal=Beat(0,resultIsVictory?.31f:.64f);
            float fade=Beat(1.86f,InkResultDuration);
            float split=resultIsVictory && !reduced?Beat(.89f,1.09f)*.14f+Beat(1.35f,2.5f)*.86f:0;
            float red=resultIsVictory?1-Beat(.9f,1.4f):Beat(.51f,1.62f);
            resultInk.alpha=Beat(0,.14f)*(1-fade);
            float scale=resultIsVictory?1+.22f*(1-reveal)+.06f*Beat(.76f,.91f)*(1-Beat(.91f,1.1f)):1-.09f*fade;
            resultGlyph.localScale=Vector3.one*(reduced?1:scale);
            resultGlyph.anchoredPosition=Vector2.up*(24+(reduced || resultIsVictory?0:42*(1-reveal)-65*fade));
            for(int i=0;i<resultPieces.Length;i++)
            {
                Vector2 corner=Corner(i);
                var rect=resultPieces[i].rectTransform;
                rect.anchoredPosition=new Vector2(corner.x*156-corner.y*47,corner.y*156+corner.x*47)*split;
                rect.localRotation=Quaternion.Euler(0,0,reduced?0:-corner.x*corner.y*split*12);
                var material=resultInkMaterials[i];if(!material)continue;
                material.SetFloat(RevealId,reveal);material.SetFloat(SplitId,split);material.SetFloat(RedId,red);
            }
            float incision=resultIsVictory?Beat(.71f,.91f):0;
            if(resultInkMaterials[4])
            {
                resultInkMaterials[4].SetFloat(RevealId,incision);
                resultInkMaterials[4].SetFloat("_Opacity",(1-Beat(.91f,1.13f))*(reduced?.45f:1));
            }
            resultCharacter.color=Color.Lerp(new Color(.035f,.028f,.025f),new Color(.72f,.025f,.018f),red);
        }

        void DisposeInkResult()
        {
            foreach(var material in resultInkMaterials)if(material)Destroy(material);
        }
    }
}
