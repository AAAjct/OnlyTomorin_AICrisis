using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TomorinTrial
{
    sealed class MooringCrateImporter : AssetPostprocessor
    {
        // Group connected pieces across split face normals.
        static Vector3[] PieceCenters(Mesh mesh)
        {
            var points=mesh.vertices;
            var triangles=mesh.triangles;
            var parent=Enumerable.Range(0,points.Length).ToArray();
            int Root(int i)
            {
                while(parent[i]!=i)i=parent[i]=parent[parent[i]];
                return i;
            }
            var shared=new Dictionary<Vector3,int>();
            for(int i=0;i<points.Length;i++)
                if(!shared.TryAdd(points[i],i))parent[i]=shared[points[i]];
            for(int i=0;i<triangles.Length;i+=3)
            {
                int r=Root(triangles[i]);
                parent[Root(triangles[i+1])]=r;
                parent[Root(triangles[i+2])]=r;
            }
            var anchors=new Vector3[points.Length];
            foreach(var group in Enumerable.Range(0,points.Length).GroupBy(Root))
            {
                var b=new Bounds(points[group.First()],Vector3.zero);
                foreach(int i in group)b.Encapsulate(points[i]);
                var center=b.center;
                foreach(int i in group)anchors[i]=center;
            }
            return anchors;
        }

        void OnPostprocessModel(GameObject model)
        {
            if(assetPath=="Assets/Art/Courts/SunkenVale/AfterRain.fbx")
            {
                context.DependsOnSourceAsset("Assets/Editor/Trial/MooringCrateImporter.cs");
                foreach(var part in model.GetComponentsInChildren<MeshFilter>())
                {
                    if(part.name!="Mooring_Wood")continue;
                    // The mirrored pairs have 0.95 m lids on 0.48 m centres.
                    // Fit both crates inside the existing 1.5 m collision footprint.
                    // The straps cross the midpoint, so classify by piece, not vertex.
                    var mesh=part.sharedMesh;
                    var centers=PieceCenters(mesh);
                    var points=mesh.vertices;
                    for(int i=0;i<points.Length;i++)
                    {
                        float x=Mathf.Abs(centers[i].x)*100;
                        bool inner=x<2.6f || Mathf.Abs(x-2.79f)<.01f || Mathf.Abs(x-2.96f)<.01f;
                        float side=Mathf.Sign(centers[i].x);
                        float local=points[i].x-side*(inner?.0251f:.0299f);
                        points[i].x=side*(inner?.0237f:.0313f)+local*.73f;
                    }
                    mesh.vertices=points;
                    mesh.RecalculateBounds();
                }
                return;
            }
        }
    }
}
