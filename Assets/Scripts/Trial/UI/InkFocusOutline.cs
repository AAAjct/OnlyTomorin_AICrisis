using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace TomorinTrial
{
    public sealed class InkFocusOutline : Outline
    {
        float spread;
        float started;
        bool diffuse;

        internal void BeginSpread()
        {
            diffuse = true;
            started = Time.unscaledTime;
            spread = InkMainMenu.ReducedMotion ? 1 : 0;
        }

        void Update()
        {
            if (!diffuse || spread >= 1) return;
            spread = Mathf.SmoothStep(0, 1, (Time.unscaledTime - started) / .15f);
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!diffuse) { base.ModifyMesh(mesh); return; }
            if (!IsActive()) return;
            using var pool = ListPool<UIVertex>.Get(out var vertices);
            mesh.GetUIVertexStream(vertices);
            int count = vertices.Count;
            // Offset the original brush silhouette, keeping the unmodified face on top.
            for (int ring = 5; ring >= 1; ring--)
            {
                float radius = ring * (1 + spread);
                Color tint = effectColor;
                tint.a = .42f * Mathf.Pow(.48f, ring - 1);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    int end = vertices.Count;
                    ApplyShadowZeroAlloc(vertices, tint, end - count, end, radius * Mathf.Cos(a), radius * Mathf.Sin(a));
                }
            }
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(vertices);
        }
    }
}
