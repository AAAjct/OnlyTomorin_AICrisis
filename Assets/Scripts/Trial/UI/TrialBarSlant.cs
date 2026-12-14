using UnityEngine;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed class TrialBarSlant : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;
            var rect=graphic.GetPixelAdjustedRect();
            var image=(Image)graphic;
            if(image.type==Image.Type.Simple)
            {
                mesh.Clear();
                void Layer(float inset,Color32 color)
                {
                    int first=mesh.currentVertCount;
                    float left=rect.xMin+inset*1.4f,right=rect.xMax-inset*1.4f;
                    float bottom=rect.yMin+inset,top=rect.yMax-inset;
                    float offset=(top-bottom)*.5f;
                    mesh.AddVert(new Vector3(left-offset,bottom),color,Vector2.zero);
                    mesh.AddVert(new Vector3(left+offset,top),color,Vector2.zero);
                    mesh.AddVert(new Vector3(right+offset,top),color,Vector2.zero);
                    mesh.AddVert(new Vector3(right-offset,bottom),color,Vector2.zero);
                    mesh.AddTriangle(first,first+1,first+2);
                    mesh.AddTriangle(first,first+2,first+3);
                }
                Layer(-1,new Color32(16,13,13,245));
                Layer(0,new Color32(183,161,126,255));
                Layer(1,new Color32(35,30,30,255));
                return;
            }
            var vertex=new UIVertex();
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref vertex,i);
                vertex.position.x+=vertex.position.y-rect.center.y;
                // Reserve the final 1% of the texture for the edge light.
                vertex.uv0.x*=.98f;
                mesh.SetUIVertex(vertex,i);
            }
            if(image.type!=Image.Type.Filled || image.fillAmount<=0 || image.fillAmount>=1 || !image.sprite || image.sprite.texture==Texture2D.whiteTexture)return;

            // Sample the pale end of the gradient only at the current value.
            float edge=rect.xMin+rect.width*image.fillAmount;
            float half=rect.height*.5f;
            int start=mesh.currentVertCount;
            void Slice(float x,byte alpha)
            {
                var tint=new Color32(255,255,255,alpha);
                mesh.AddVert(new Vector3(x-half,rect.yMin),tint,Vector2.right);
                mesh.AddVert(new Vector3(x+half,rect.yMax),tint,Vector2.right);
            }
            Slice(Mathf.Max(rect.xMin,edge-9),0);
            Slice(edge,230);
            Slice(Mathf.Min(rect.xMax,edge+4),0);
            for(int i=start;i<start+4;i+=2)
            {
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i+2,i+1,i+3);
            }
        }
    }
}
