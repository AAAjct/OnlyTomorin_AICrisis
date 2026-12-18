using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialGame
    {
        // Each strike keeps its contacts through nested damage callbacks (chains, explosions).
        readonly List<TrialStrike> strikes=new();
        int strikeFrame=-1,nextStrike;
        BoxCollider cutBox;
        CapsuleCollider cutTarget;

        // Traps and bubbles have no controller. Query their current pose without inserting blockers.
        internal bool Intercepts(TrialStrike strike,Vector3 a,Vector3 b,float radius)
        {
            if(!cutBox)
            {
                var query=new GameObject("Cut query");
                query.SetActive(false);query.transform.SetParent(transform,false);
                cutBox=query.AddComponent<BoxCollider>();
                cutTarget=query.AddComponent<CapsuleCollider>();
            }
            var axis=b-a;
            cutTarget.radius=radius;cutTarget.height=axis.magnitude+2*radius;
            var rotation=axis.sqrMagnitude>.000001f?Quaternion.FromToRotation(Vector3.up,axis):Quaternion.identity;
            foreach(var box in strike.boxes)
            {
                cutBox.size=box.size;
                if(Physics.ComputePenetration(cutBox,box.center,box.rotation,cutTarget,(a+b)*.5f,rotation,out _,out _))return true;
            }
            return false;
        }

        internal TrialStrike Strike(TrialFighter source)
        {
            if(strikeFrame!=Time.frameCount)
            {
                strikeFrame=Time.frameCount;nextStrike=0;
                Physics.SyncTransforms();
            }
            if(nextStrike==strikes.Count)strikes.Add(new TrialStrike());
            var strike=strikes[nextStrike++];
            strike.Begin(Hud && Hud.ShowMoves?Hud.boxes:null,source);
            return strike;
        }
    }

    internal sealed class TrialStrike
    {
        const int Actors=1<<2;
        Collider[] results=new Collider[32];
        readonly List<Collider> contacts=new();
        internal readonly List<(Vector3 center,Vector3 size,Quaternion rotation)> boxes=new();
        TrialBoxes debug;
        Color32 tint;
        internal void Begin(TrialBoxes display,TrialFighter source)
        {
            contacts.Clear();boxes.Clear();debug=display;
            if(debug)tint=debug.StrikeColor(source);
        }
        internal bool Hits(TrialFighter target)
        {
            foreach(var c in contacts)if(c && c.transform.IsChildOf(target.transform))return true;
            return false;
        }
        internal Vector3 TailContact(TrialFighter target,Vector3 origin,Vector3 fallback)
        {
            float nearest=(fallback-origin).sqrMagnitude;
            foreach(var c in contacts)
            {
                if(c is not CapsuleCollider link || !link.transform.IsChildOf(target.transform))continue;
                var point=link.ClosestPoint(origin);
                float distance=(point-origin).sqrMagnitude;
                if(distance>=nearest)continue;
                nearest=distance;fallback=point;
            }
            return fallback;
        }
        void Collect(int count)
        {
            for(int i=0;i<count;i++)
            {
                var c=results[i];
                if(c is not CharacterController && !(c is CapsuleCollider && c.GetComponentInParent<TrialBossRig>()))continue;
                if(!contacts.Contains(c))contacts.Add(c);
            }
        }
#if UNITY_EDITOR
        // Editor validation probes the horizontal footprint without running combat queries.
        internal Vector3? probe;
        internal bool inside;
#endif
        internal TrialStrike Box(Vector3 center,Vector3 size,Quaternion rotation)
        {
#if UNITY_EDITOR
            if(probe.HasValue)
            {
                Vector3 p=Quaternion.Inverse(rotation)*(probe.Value-center);
                inside|=Mathf.Abs(p.x)<=size.x*.5f && Mathf.Abs(p.z)<=size.z*.5f;
                return this;
            }
#endif
            int n;
            while((n=Physics.OverlapBoxNonAlloc(center,size*.5f,results,rotation,Actors,QueryTriggerInteraction.Ignore))==results.Length)
                System.Array.Resize(ref results,results.Length*2);
            Collect(n);
            boxes.Add((center,size,rotation));
            if(debug)debug.StrikeBox(center,size,rotation,tint);
            return this;
        }
        internal TrialStrike Segment(Vector3 from,Vector3 to,float radius)
        {
            int n;
            if(from==to)return Ball(from,radius);
            while((n=Physics.OverlapCapsuleNonAlloc(from,to,radius,results,Actors,QueryTriggerInteraction.Ignore))==results.Length)
                System.Array.Resize(ref results,results.Length*2);
            Collect(n);
            if(debug)debug.StrikeCapsule(from,to,radius,tint);
            return this;
        }
        internal TrialStrike Ball(Vector3 center,float radius)
        {
            int n;
            while((n=Physics.OverlapSphereNonAlloc(center,radius,results,Actors,QueryTriggerInteraction.Ignore))==results.Length)
                System.Array.Resize(ref results,results.Length*2);
            Collect(n);
            if(debug)debug.StrikeCapsule(center,center,radius,tint);
            return this;
        }
        internal TrialStrike Ring(Vector3 point,float radius,float inner=0,float height=.4f)
            =>Arc(point-Vector3.up*.1f,Vector3.forward,radius,180,inner,height);

        internal TrialStrike Arc(Vector3 p,Vector3 direction,float radius,float angle,float inner=0,float height=1.1f,bool outline=false)
        {
            if(radius<=inner)return this;
            var forward=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            if(forward==Vector3.zero)forward=Vector3.forward;
            angle=Mathf.Clamp(angle,1,180);
            var display=debug;
            if(outline && debug)
            {
                debug.StrikeArc(p,forward,radius,angle,height,tint);
                debug=null;
            }
            FillArc(p,forward,radius,angle,inner,height);
            debug=display;
            return this;
        }
        void FillArc(Vector3 p,Vector3 forward,float radius,float angle,float inner,float height)
        {
            p+=Vector3.up*(height*.5f);
            if(angle==180 && inner==0)
            {
                float depth=radius*.2f;
                for(int i=0;i<10;i++)
                {
                    float z=(i-4.5f)*depth;
                    Box(p+Vector3.forward*z,new Vector3(2*Mathf.Sqrt(radius*radius-z*z),height,depth),Quaternion.identity);
                }
                return;
            }
            // Tangent boxes cover the whole travelling front, including the previous radius.
            int count=Mathf.Max(1,Mathf.CeilToInt(angle/Mathf.Min(10,Mathf.Sqrt(.16f/radius)*Mathf.Rad2Deg)));
            float half=angle/count;
            float width=2*radius*Mathf.Tan(half*Mathf.Deg2Rad);
            for(int i=0;i<count;i++)
            {
                var axis=Quaternion.AngleAxis((2*i+1)*half-angle,Vector3.up)*forward;
                Box(p+axis*((inner+radius)*.5f),new Vector3(width,height,radius-inner),Quaternion.LookRotation(axis));
            }
        }
    }
}
