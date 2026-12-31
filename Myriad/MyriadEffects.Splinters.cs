using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Kit = BossRush.BossRushFxKit;
using Blend = BossRush.BossRushFxBlend;

namespace BossRush
{
    internal sealed partial class MyriadEffects
    {
        private static BossRushFxBurst Chips(int count, float speed)
        {
            var chip = Kit.Sparks(new Color(.70f, .42f, .16f), count);
            chip.Blend = Blend.Alpha;
            chip.Shape = BossRushParticleShape.Shard;
            chip.Gain = Kit.GainSoft;
            chip.Core = new Color(.93f, .71f, .39f, 1f);
            chip.End = new Color(.21f, .096f, .047f, 0f);
            chip.SizeMin = .05f;
            chip.SizeMax = .194f;
            chip.SpeedMin = .55f * speed;
            chip.SpeedMax = speed;
            chip.Upward = true;
            chip.Stretch = 0;
            chip.Drag = .95f;
            chip.Gravity = 1.16f;
            chip.LifeMin = .35f;
            chip.LifeMax = .78f;
            chip.Spin = 420f;
            return chip;
        }

        // 一次碰撞的碎木合成一个动态网格。翻滚、第一次落地和弹跳都在本排自己的坐标中计算。
        private sealed class Splinters : IDisposable
        {
            private struct Chip
            {
                internal Vector3 Start, Speed, Axis, Size;
                internal float Impact, Spin, StartAngle, Stop;
            }
            private readonly Chip[] chips;
            private readonly Vector3[] vertices;
            private readonly Mesh mesh;
            private readonly MeshRenderer renderer;
            private readonly MaterialPropertyBlock reflected;
            private static readonly int GlowId=Shader.PropertyToID("_MyriadSplinterGlow");
            // 横截面有厚度，顺纹劈开的一头偏窄。避免夜里在亮尘环上读成黑色三角片。
            private static readonly int[] Faces = {
                0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4,
                1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7
            };

            internal Splinters(Track t, Material material, int count, float size, float speed, float drop)
            {
                var root = new GameObject("fx_my_splinters");
                root.transform.SetParent(t.Transform, false);
                if (t.Kind==MyriadFx.Crash) reflected = new MaterialPropertyBlock();
                chips = new Chip[count];
                vertices = new Vector3[count * 8];
                var triangles = new int[count * Faces.Length];
                var tints = new Color32[vertices.Length];
                for (int i = 0; i < count; ++i)
                {
                    float grain = Mathf.Repeat(.7548777f * i + .171f * t.Id, 1f);
                    float flight = Mathf.Repeat(.5698403f * i + .115f * t.Id, 1f);
                    float angle = 2.399963f * (i + t.Id) + .45f * grain;
                    var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    float noise = Mathf.PerlinNoise(i * .648f, .617f);
                    float lift = speed * (.21f + .46f * noise + .14f * grain);
                    float scale = size * (.43f + .53f * grain + .27f * noise);
                    if (reflected!=null)
                        scale*=.49f+.68f*grain*grain;
                    float h = drop + scale * .13f;
                    float hit = (lift + Mathf.Sqrt(lift * lift + 19.62f * h)) / 9.81f;
                    chips[i] = new Chip
                    {
                        Start = radial * (.089f + size * noise) + Vector3.up * (h - drop),
                        Speed = radial * (speed * (.44f + .72f * flight)) + Vector3.up * lift,
                        Size = new Vector3(.104f + .038f * grain, .059f + .021f * noise, .92f) * scale,
                        Axis = new Vector3(-radial.z, grain - .5f, radial.x).normalized,
                        StartAngle = 360f * Mathf.Repeat(.381966f * i + .618f * noise, 1f),
                        Impact = hit, Spin = (392 + 380 * noise) * ((i & 1) == 0 ? 1 : -1),
                        Stop = Mathf.Min(t.Lifetime - t.Hit, hit + .39f)
                    };
                    for (int n = 0; n < 8; ++n)
                    {
                        float k = .79f + noise * .2f;
                        if (n==0 || n==1) k *= grain<.23f ? .67f : .86f;
                        tints[i * 8 + n] = n>=4 ? MyriadSurface.Dye((byte)(251*k),(byte)(181*k),(byte)(104*k),3)
                            : MyriadSurface.Dye((byte)(210*k),(byte)(120*k),(byte)(53*k),3);
                    }
                    for (int j = 0; j < Faces.Length; ++j) triangles[i * Faces.Length + j] = i*8 + Faces[j];
                }
                mesh = new Mesh { name = "fx_my_splinters" };
                mesh.MarkDynamic();
                mesh.vertices = vertices;
                mesh.colors32 = tints;
                mesh.triangles = triangles;
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Step(0f);
            }

            internal void Step(float age)
            {
                if (!renderer || !renderer.enabled) return;
                bool any = false;
                for (int i = 0; i < chips.Length; ++i)
                {
                    Chip c = chips[i];
                    float u = Mathf.Min(age, c.Impact);
                    float bounce = Mathf.Clamp(age - c.Impact, 0f, .186f);
                    var at = c.Start + c.Speed * u + Vector3.down * (4.905f * u * u)
                        + Vector3.up * (4.905f * bounce * (.186f - bounce))
                        + Vector3.ProjectOnPlane(c.Speed, Vector3.up) * (bounce * .31f);
                    float fade = Smooth((c.Stop - age) / .17f);
                    any |= fade > 0;
                    var rotation = Quaternion.AngleAxis(c.StartAngle + c.Spin * (u + .43f * bounce), c.Axis);
                    var x = rotation * Vector3.right * (fade * c.Size.x);
                    var y = rotation * Vector3.up * (fade * c.Size.y);
                    var z = rotation * Vector3.forward * (fade * c.Size.z);
                    int v = i*8;
                    vertices[v] = at - x - y - z*.47f;
                    vertices[v+1] = at + x - y - z*.38f;
                    vertices[v+2] = at + x + y - z*.43f;
                    vertices[v+3] = at - x + y - z*.47f;
                    vertices[v+4] = at - x*.47f - y*.72f + z*.29f;
                    vertices[v+5] = at + x*.61f - y*.67f + z*.42f;
                    vertices[v+6] = at + x*.68f + y*.44f + z*.53f;
                    vertices[v+7] = at - x*.46f + y*.48f + z*.36f;
                }
                if (!any) { renderer.enabled = false; return; }
                if (reflected!=null)
                {
                    reflected.SetFloat(GlowId,1.18f*Smooth(1f-age/.53f));
                    renderer.SetPropertyBlock(reflected);
                }
                mesh.SetVertices(vertices);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            public void Dispose() { if (mesh) Object.Destroy(mesh); }
        }

        private void Wood(Track t, int count, float size, float speed, float drop = 0)
        {
            if (!Reserve(t, count)) return;
            if (surface == null) surface = new MyriadSurface();
            t.Chips = new Splinters(t, surface.Palette, count, size, speed, drop);
        }
    }
}
