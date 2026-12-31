using System;
using UnityEngine;
using Kit = BossRush.BossRushFxKit;
using Tex = BossRush.BestiaryFxTex;
using Blend = BossRush.BossRushFxBlend;

namespace BossRush
{
    // 战斗预警、实际命中及装备效果共用场景的特效池、挂点与粒子预算。
    internal sealed partial class MyriadEffects
    {
        private static Vector3 Local(MyriadPoint p) { return new Vector3(p.X, 0, p.Z); }

        internal int Warn(MyriadStrike strike, Transform frame)
        {
            if (!frame) throw new ArgumentNullException(nameof(frame));
            MyriadFx kind;
            switch (strike.Move)
            {
                case MyriadMove.Push: case MyriadMove.Cross: kind = MyriadFx.Push; break;
                case MyriadMove.Panel: kind = MyriadFx.Panel; break;
                case MyriadMove.FirstMallet: case MyriadMove.LateMallet: kind = MyriadFx.Mallet; break;
                case MyriadMove.Palm: kind = MyriadFx.Palm; break;
                case MyriadMove.Cut: kind = MyriadFx.Cut; break;
                case MyriadMove.LanternX: case MyriadMove.LanternZ: kind = MyriadFx.Lantern; break;
                case MyriadMove.Fire: case MyriadMove.Smoke: case MyriadMove.Poison: case MyriadMove.Needles:
                    kind = MyriadFx.Drawer; break;
                default: throw new ArgumentOutOfRangeException(nameof(strike));
            }
            Vector3 at = frame.TransformPoint(Local(strike.Origin));
            Vector3 axis = frame.TransformDirection(Local(strike.Axis));
            Vector3 feet = CharacterMainControl.Main ? frame.InverseTransformPoint(CharacterMainControl.Main.transform.position) : Local(strike.Origin);
            var t = New(kind, frame, at, axis, strike.Delay + 1.35f);
            try
            {
                t.Warning = new MyriadFxInk(frame, strike, new MyriadPoint(feet.x, feet.z));
                t.Draw = (track, age) => track.Warning.Charge(age);
                if (kind == MyriadFx.Palm)
                {
                    float diameter = (strike.HalfWidth + MyriadStrike.Body) * 2f;
                    var palm = Quad(t, "slap", silhouettes[(int)MyriadPuppet.Slap], Blend.Alpha, at + Vector3.up * .072f,
                        frame.right * diameter, frame.forward * diameter, Soot);
                    t.Draw = (track, age) =>
                    {
                        track.Warning.Charge(age);
                        float u = age / strike.Delay;
                        // 只往四周摊开。连高度一起缩，刚起手那几帧会贴进地板里。
                        float spread = .24f + .76f * Smooth(u);
                        track.Transform.localScale = new Vector3(spread, 1f, spread);
                        palm.Fill(Alpha(Soot, Smooth(u * 6) * Smooth((1.31f - u) * 3.23f)).linear);
                    };
                }
                return Start(t, track => Resolve(track, strike), strike.Delay);
            }
            catch { Cancel(t.Id); throw; }
        }

        private void Resolve(Track t, MyriadStrike strike)
        {
            Vector3 at = t.At + Vector3.up * .115f;
            Vector3 axis = t.Anchor.TransformDirection(t.LocalAxis);
            switch (strike.Move)
            {
                case MyriadMove.Cross:
                case MyriadMove.Push:
                    // 真正的落点在来撞的房间上，判定接触时另调 Crash。
                    break;
                case MyriadMove.Panel:
                    for (int i = 0; i < 4; ++i)
                    {
                        var corner = new Vector3((i & 1) == 0 ? -1 : 1, 0, (i & 2) == 0 ? -1 : 1) * strike.HalfWidth;
                        Burst(t, at + t.Anchor.TransformDirection(corner), Chips(6, 2.3f));
                    }
                    break;
                case MyriadMove.FirstMallet:
                case MyriadMove.LateMallet:
                    Strike(t, false);
                    break;
                case MyriadMove.Palm:
                    Burst(t, at, Ash(16, .95f, 4.9f, Soot));
                    var ink = Chips(19, 3.06f);
                    BestiaryFxAtlas.Use(ref ink, Tex.InkDrops2x2);
                    ink.Core = ink.Main = Soot;
                    Burst(t, at, ink);
                    break;
                case MyriadMove.Fire:
                    Group(t, 3, at, axis, Vector3.one);
                    var coals = Kit.Sparks(Gold, 21);
                    coals.Upward = true;
                    coals.SizeMin = .11f;
                    coals.SizeMax = .23f;
                    coals.LifeMin = .32f;
                    coals.LifeMax = .56f;
                    coals.Stretch = .09f;
                    Burst(t, at, coals);
                    Burst(t, at, Ash(11, .97f, 5.3f, Red));
                    break;
                case MyriadMove.Poison:
                    var poison = Ash(21, 1.11f, 2.93f, new Color(.51f, .592f, .208f, .8f));
                    poison.ShapeRadius = .88f;
                    Burst(t, at, poison);
                    var drops = Chips(14, 3.5f);
                    drops.Shape = BossRushParticleShape.Bubble;
                    drops.Core = drops.Main = new Color(.69f, .71f, .24f);
                    Burst(t, at, drops);
                    break;
                case MyriadMove.Needles:
                    var spikes = Kit.Sparks(Paper, 21);
                    spikes.SpeedMax = strike.Reach / .24f;
                    spikes.SpeedMin = spikes.SpeedMax * .84f;
                    spikes.ShapeRadius = .16f;
                    spikes.Shape = BossRushParticleShape.Shard;
                    spikes.SizeMin = .097f;
                    spikes.SizeMax = .16f;
                    spikes.Direction = axis;
                    spikes.Cone = Mathf.Atan2(strike.HalfWidth, strike.Reach) * Mathf.Rad2Deg;
                    spikes.Drag = 0;
                    spikes.Stretch = .091f;
                    Burst(t, at + Vector3.up * .51f, spikes);
                    break;
                case MyriadMove.Smoke:
                    float scale = (strike.HalfWidth + MyriadStrike.Body) / 8f;
                    Group(t, 4, at, axis, Vector3.one * scale, null, 6.2f);
                    break;
                case MyriadMove.Cut:
                    var snap = Kit.Sparks(Soot, 27);
                    snap.Core = snap.Main = Soot;
                    snap.Blend = Blend.Alpha;
                    snap.Cone = Mathf.Atan2(strike.HalfWidth, strike.Reach) * Mathf.Rad2Deg;
                    snap.Direction = axis;
                    snap.SizeMin = .175f;
                    snap.SizeMax = .344f;
                    snap.SpeedMin = .95f;
                    snap.SpeedMax = strike.Reach * 2.9f;
                    snap.Stretch = .06f;
                    snap.Drag = .2f;
                    BestiaryFxAtlas.Use(ref snap, Tex.InkDrops2x2);
                    Burst(t, at, snap);
                    var side = Vector3.Cross(Vector3.up, axis);
                    var center = at + axis * (.5f * strike.Reach);
                    var cut = Quad(t,"cut",BestiaryFxAtlas.TextureOf(Tex.BrushDryStroke),Blend.Alpha,
                        center,axis*strike.Reach,side*1.51f,Soot);
                    var split = Quad(t,"split",BestiaryFxAtlas.TextureOf(Tex.BrushDryStroke),Blend.Additive,
                        center + Vector3.up * .042f,axis*strike.Reach,side * .26f,Paper,65);
                    t.Draw = (track,age) =>
                    {
                        track.Warning.Charge(age);
                        float since = age - track.Hit;
                        cut.Fill(Alpha(Soot,1f - Smooth(since/.58f)).linear);
                        split.Fill(Alpha(Paper,1f - Smooth(since/.211f)).linear);
                    };
                    break;
                case MyriadMove.LanternX:
                case MyriadMove.LanternZ:
                    for (int i = 0; i < 3; ++i)
                        Group(t, 3, at + axis * (strike.Reach * (i + .5f) / 3f), axis, Vector3.one);
                    break;
            }
        }

        // 背枪客和装备共用镜片原稿，两端按同一条弹道提供，颜色区分谁开的枪。
        internal int Seam(Transform frame, Vector3 exit, Vector3 entry, bool enemy, float seconds)
        {
            var t = New(MyriadFx.Seam, frame, exit, entry - exit, seconds + .05f);
            try
            {
                var tint = enemy ? Red : Cold;
                if (!GameCamera.Instance || !GameCamera.Instance.renderCamera) { Cancel(t.Id); return 0; }
                foreach (Vector3 point in new[] { exit, entry })
                    Group(t, 2, point, Vector3.forward, Vector3.one * 1.61f, null, 1f / Mathf.Max(.08f, seconds), tint);
                var stroke = BestiaryFxAtlas.TextureOf(Tex.EmberStreak);
                var glint = BestiaryFxAtlas.TextureOf(Tex.ArcSpark);
                var bands = new BossRushGroundSheet[4];
                for (int i = 0; i < bands.Length; ++i)
                    bands[i] = Quad(t,"screen",i % 2 == 0 ? stroke : glint,Blend.Additive,exit,Vector3.right,Vector3.up,tint);
                // 光缝守在子弹真正进出的那两点上。蓄力那一秒玩家还在走，等镜头定了位再摆，才不会和弹道错开。
                t.View = (track,camera) =>
                {
                    float u = Mathf.Clamp01((Time.time - track.Start) / seconds);
                    for (int i = 0; i < bands.Length; ++i)
                    {
                        var uv = camera.WorldToViewportPoint(i < 2 ? exit : entry);
                        bands[i].Shown = uv.z > 0;
                        uv.z = camera.nearClipPlane + .58f;
                        uv.x = Mathf.Clamp(uv.x, .021f, .979f);
                        uv.y = Mathf.Clamp(uv.y, .037f, .963f);
                        var center = camera.ViewportToWorldPoint(uv);
                        float height = 2f * (camera.orthographic ? camera.orthographicSize :
                            Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * uv.z);
                        bool alongX = Mathf.Abs(uv.x-.5f) < Mathf.Abs(uv.y-.5f);
                        var major = alongX ? camera.transform.right : camera.transform.up;
                        var minor = alongX ? camera.transform.up : camera.transform.right;
                        bool streak = (i&1) == 0;
                        float reach = streak ? .09f+.28f*Smooth(u*1.41f) : .096f;
                        float width = streak ? .063f-.042f*u : .112f;
                        var sheet = bands[i];
                        for (int j = 0; j < 4; ++j)
                            sheet.Points[j] = center + height * (major * ((j % 2 - .5f) * reach) +
                                minor * ((j / 2 - .5f) * width));
                        sheet.Reshape();
                        var c = tint.linear * (streak ? 2.15f : 1.65f);
                        c.a = Smooth((u+.041f) * 8f) * Smooth((1f-u) * 2.61f);
                        sheet.Fill(c);
                    }
                };
                Watch(true);
                return Start(t, null, .12f * seconds);
            }
            catch { Cancel(t.Id); throw; }
        }

        // 纸衣替人挨一枪，碎纸顺着弹道飘出去。
        internal int Scraps(Vector3 at, Vector3 axis)
        {
            var t = New(MyriadFx.Seal, null, at, axis, .97f);
            try
            {
                return Start(t, track =>
                {
                    var scraps = Kit.Sparks(Paper, 15);
                    scraps.Blend = Blend.Alpha;
                    scraps.Gain = Kit.GainSoft;
                    scraps.Shape = BossRushParticleShape.Shard;
                    scraps.Core = scraps.Main = Alpha(Paper, 1.1f);
                    scraps.End = Alpha(Paper, 0f);
                    scraps.SizeMin = .11f;
                    scraps.SizeMax = .23f;
                    scraps.SpeedMin = .9f;
                    scraps.SpeedMax = 3.1f;
                    scraps.LifeMin = .43f;
                    scraps.LifeMax = .86f;
                    scraps.Direction = axis;
                    scraps.Cone = 51f;
                    scraps.Drag = 2.7f;
                    scraps.Spin = 240f;
                    Burst(track, track.At, scraps);
                    Burst(track, track.At, Ash(5, .49f, 1.13f, Alpha(Paper, .55f)));
                });
            }
            catch { Cancel(t.Id); throw; }
        }

        // 算盘珠数到第七下，枪口迸一点铜星。
        internal int Bead(Vector3 at)
        {
            var t = New(MyriadFx.Seal, null, at, Vector3.forward, .41f);
            try
            {
                return Start(t, track =>
                {
                    Burst(track, track.At, Kit.Glint(Gold, .57f, .15f));
                    var sparks = Kit.Sparks(Gold, 7);
                    sparks.LifeMax = .34f;
                    Burst(track, track.At, sparks);
                });
            }
            catch { Cancel(t.Id); throw; }
        }

        // 装备自己保管鼓印与真实半径。这里只在交换、击碎鼓印的那一瞬描一笔。
        internal int Seal(MyriadSeal kind, Transform anchor, Vector3 point, float radius, float seconds)
        {
            var t = New(MyriadFx.Seal, anchor, point, Vector3.forward, seconds);
            try
            {
                var tint = kind == MyriadSeal.Swap ? Gold : Red;
                float scale = 2 * radius / BestiaryFxAtlas.VisibleRadius(Tex.BrushRing) * BestiaryAbilityFx.FlatFix;
                float start = kind == MyriadSeal.Swap ? 1.14f : .94f;
                var ring = Kit.Shockwave(tint, scale * start, 1f / start, seconds, true);
                BestiaryFxAtlas.Use(ref ring, Tex.BrushRing);
                return Start(t, track =>
                {
                    Burst(track, track.At + Vector3.up * .078f, ring);
                    var flecks = Kit.Sparks(tint, kind == MyriadSeal.Mallet ? 28 : 11);
                    flecks.ShellOnly = true;
                    flecks.ShapeRadius = radius;
                    flecks.SpeedMax = 1.38f;
                    flecks.SpeedMin = .71f;
                    flecks.Radial = true;
                    Burst(track, track.At + Vector3.up * .11f, flecks);
                });
            }
            catch { Cancel(t.Id); throw; }
        }
    }
}
