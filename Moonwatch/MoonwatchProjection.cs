using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    // D8 地面投影。地面着色器不采样 URP 附加灯的 cookie，直接在原地坪投放透明特效。
    // 在灯的视角重画经过的角色轮廓，只用现有 Renderer，既不增加场景实体也不读回像素。
    internal sealed class MoonwatchProjection : IDisposable
    {
        private const int Width = 512, Height = 288;
        private readonly List<Renderer> parts = new List<Renderer>();
        private RenderTexture image;
        private Texture2D pixels;
        private SpriteRenderer receiver;
        private Material silhouette;
        private CommandBuffer draw;
        private Transform lens;
        private Sprite frame;
        private Texture last;
        private bool shaded;
        private float next;

        internal MoonwatchProjection(Transform root, Transform source, Vector3 center)
        {
            try
            {
                Prepare(root, source, center);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void Prepare(Transform root, Transform source, Vector3 center)
        {
            lens = source;
            var go = new GameObject("MoonwatchFloorProjection");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(90, 0, 0));
            receiver = go.AddComponent<SpriteRenderer>();
            pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            pixels.wrapMode = TextureWrapMode.Clamp;
            pixels.Apply(false, true);
            frame = Sprite.Create(pixels, new Rect(0, 0, Width, Height),
                new Vector2(.5f, .5f), 112f, 0, SpriteMeshType.FullRect);
            receiver.sprite = frame;
            receiver.enabled = false;
            receiver.color = new Color(1, .95f, .82f, .9f);
            silhouette = new Material(receiver.sharedMaterial);
            silhouette.color = Color.black;
            image = new RenderTexture(Width, Height, 0, pixels.graphicsFormat);
            image.Create();
            draw = new CommandBuffer { name = "MoonwatchProjection" };
        }

        internal void Hide()
        {
            if (receiver) receiver.enabled = false;
        }

        internal bool Begin(float clock, Texture still)
        {
            if (!still || !receiver) return false;
            if (receiver.enabled && last == still && clock < next) return false;
            next = clock + 1f / 15;
            draw.Clear();
            draw.Blit(still, image);
            draw.SetRenderTarget(image);
            var projection = Matrix4x4.Perspective(29, Width / (float)Height, .25f, 7.6f);
            var view = Matrix4x4.TRS(lens.position, Quaternion.Euler(-5, 0, 0), Vector3.one).inverse;
            draw.SetViewProjectionMatrices(view, GL.GetGPUProjectionMatrix(projection, true));
            return true;
        }

        internal bool Cast(CharacterMainControl actor)
        {
            if (!actor || !actor.characterModel) return false;
            Vector3 d = lens.position - actor.transform.position;
            if (d.z < .5f || d.z > 7.5f || Mathf.Abs(d.x) > .55f * d.z + .35f || Mathf.Abs(d.y) > 2.5f)
                return false;
            actor.characterModel.GetComponentsInChildren(false, parts);
            bool hit = false;
            foreach (var part in parts)
            {
                if (!part.enabled || !(part is SkinnedMeshRenderer || part is MeshRenderer)) continue;
                draw.DrawRenderer(part, silhouette, 0, 0);
                hit = true;
            }
            parts.Clear();
            return hit;
        }

        internal void End(Texture still, bool casting)
        {
            if (!casting && !shaded && receiver.enabled && last == still) return;
            draw.CopyTexture(image, pixels);
            var previous = RenderTexture.active;
            try { Graphics.ExecuteCommandBuffer(draw); }
            finally { RenderTexture.active = previous; }
            receiver.enabled = true;
            last = still;
            shaded = casting;
        }

        public void Dispose()
        {
            draw?.Release();
            if (image) { image.Release(); UnityEngine.Object.Destroy(image); }
            if (receiver) UnityEngine.Object.Destroy(receiver.gameObject);
            if (frame) UnityEngine.Object.Destroy(frame);
            if (pixels) UnityEngine.Object.Destroy(pixels);
            if (silhouette) UnityEngine.Object.Destroy(silhouette);
        }
    }
}
