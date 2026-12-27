// ============================================================================
// StormArmsChain.cs - 锚链炮：打出去是一条带钩的链子，到头顿一下，再一把拽回来
// ============================================================================
// 官方那颗子弹照飞、照穿、照算伤害；链子只是跟着它。拽回来的那一下归这里：钩子经过谁，谁就挨一下、跟着走，停在你面前一堆。
// 地上那一笔的宽就是拽得着的宽。隔着墙的拽不着，Boss 挨打但拽不动。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsChain
    {
        private const float MeshLong = 1.943f, Link = 0.92f, Thick = 0.42f, HookSize = 0.5f;
        private enum Phase { Fly, Hold, Back, Done }

        private readonly CharacterMainControl player;
        private readonly ItemAgent_Gun gun;
        private readonly StormArmsShot shot;
        private readonly StormBossStage stage;
        private readonly Transform hook;
        private readonly Transform[] links;
        private readonly StormStroke swath;
        private readonly ParticleSystem dust, sparks;
        private readonly HashSet<int> struck = new HashSet<int>();
        private readonly List<StormArmsTarget> near = new List<StormArmsTarget>(24);
        private readonly List<StormArmsTarget> caught = new List<StormArmsTarget>(12);
        private StormArmsProjectileEnd flight;
        private Phase phase;
        private Vector3 tip, end, way, foot, dir;
        private float clock, left = 1f, sag, debt, length;
        private int bites;

        internal bool Done { get { return stage == null || phase == Phase.Done; } }

        internal StormArmsChain(MonoBehaviour owner, CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet, StormArmsParts parts)
        {
            this.player = player;
            this.gun = gun;
            shot = StormArmsShot.Of(gun);
            StormInk ink = StormEnvoy.InkOf(StormEnvoyKind.Anchor);
            stage = StormBossStage.Create("StormArmsChain", player.transform.position, owner, player, 3f);
            links = new Transform[Mathf.CeilToInt((StormArmsRules.ChainLong + 2f) / Link) + 1];
            for (int i = 0; i < links.Length; i++) { links[i] = parts.Put(stage.transform, 0, "Link" + i); links[i].gameObject.SetActive(false); }
            hook = parts.Put(stage.transform, 1, "Hook");
            hook.localScale = Vector3.one * HookSize;
            swath = new StormStroke(stage.transform, ink);
            dust = StormFx.Dust(stage.transform, ink, 40);
            sparks = StormFx.Sparks(stage.transform, BossSignatureFx.Gold, 90);
            tip = bullet.transform.position;
            way = bullet.transform.forward;
            stage.Draw = Draw;
            stage.Closing = StopFollowing;
            flight = StormArmsProjectileEnd.Watch(bullet, AtRelease);
            StormArmsSound.Play(StormArmsSound.ChainOut, tip);
        }

        private void AtRelease(Transform projectile)
        {
            tip = projectile.position;
            way = projectile.forward;
            flight = null;
        }

        internal void StopFollowing()
        {
            if (flight != null) flight.Forget(AtRelease);
            flight = null;
        }

        private Vector3 Muzzle
        {
            get
            {
                if (gun != null && gun.muzzle != null && gun.gameObject.activeInHierarchy) return gun.muzzle.position;
                return player.transform.position + Vector3.up * 1.15f + player.CurrentAimDirection * 0.5f;
            }
        }

        private void Draw(float dt)
        {
            clock += dt;
            Vector3 from = Muzzle;
            switch (phase)
            {
                case Phase.Fly:
                    if (flight != null)
                    {
                        Transform projectile = flight.transform;
                        way = projectile.forward;
                        tip = projectile.position;
                        if (clock < 1.2f) break;
                        StopFollowing();
                    }
                    phase = Phase.Hold;
                    clock = 0f;
                    end = tip;
                    StormFx.Throw(sparks, end, -way, 70f, 12, 3f, 8f, 1f, 4f, 0.03f, 0.07f, 0.2f, 0.45f);
                    DragonKingFxShared.Shake(end, 0.2f);
                    break;
                case Phase.Hold:
                    sag = Mathf.MoveTowards(sag, 1f, dt * 9f);
                    tip = end + Vector3.down * (0.35f * sag);
                    if (clock < StormArmsRules.ChainHold) break;
                    phase = Phase.Back;
                    clock = 0f;
                    end = tip;
                    StormArmsSound.Play(StormArmsSound.ChainYank, player.transform.position);
                    break;
                case Phase.Back:
                    Pull(from, dt);
                    break;
                default:
                    clock += dt;
                    if (clock < StormArmsRules.ChainBack + 0.24f) Drag(dt);
                    swath.Fade(dt);
                    return;
            }
            Lay(from);
        }

        private void Pull(Vector3 from, float dt)
        {
            sag = Mathf.MoveTowards(sag, 0f, dt * 12f);
            float before = left;
            left = StormArmsRules.ChainLeft(clock);
            tip = Vector3.Lerp(from, end, left);
            foot = player.transform.position;
            Vector3 line = StormArmsCombat.Flat(end - foot);
            length = line.magnitude;
            if (length < 0.6f) { Finish(); return; }
            dir = line / length;
            Vector3 side = StormFx.Side(dir);
            swath.Show(foot + dir * 0.6f, dir, length - 0.6f, StormArmsRules.ChainHalf, 0.55f, 0.36f * left, 0.45f * left, dt);

            StormArmsCombat.Around(player, foot + dir * length * 0.5f, length * 0.5f + StormArmsRules.ChainHalf, near);
            for (int i = 0; i < near.Count; i++)
            {
                StormArmsTarget t = near[i];
                if (struck.Contains(t.Id)) continue;
                Vector3 to = StormArmsCombat.Flat(t.At - foot);
                float along = Vector3.Dot(to, dir), across = Vector3.Dot(to, side);
                if (!StormArmsRules.ChainCatches(length * before, length * left, along, across) || StormArmsCombat.Walled(foot + dir * along, t.Middle)) continue;
                struck.Add(t.Id);
                Vector3 bite = foot + dir * along + Vector3.up;
                if (!StormArmsCombat.Hurt(player, shot, t, StormArmsRules.ChainReturn, bite + dir)) continue;
                StormFx.Throw(sparks, t.Middle, -dir, 60f, 9, 3f, 9f, 1f, 5f, 0.03f, 0.08f, 0.2f, 0.5f);
                if (bites++ < 3) StormArmsSound.Play(StormArmsSound.ChainBite, t.Middle);
                if (along <= StormArmsRules.ChainStop || !StormArmsCombat.Light(t)) continue;
                caught.Add(t);
                if (BossRushCoop.IsClient) HaulOnce(t, side);
            }
            Drag(dt);

            debt += dt * 60f;
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 p = foot + dir * (length * left) + side * StormFx.Rnd(-1.2f, 1.2f);
                StormFx.Lay(dust, p + Vector3.up * 0.25f, -dir * StormFx.Rnd(2f, 6f) + Vector3.up * StormFx.Rnd(0.3f, 1.2f), StormFx.Rnd(0.5f, 1.1f), StormFx.Rnd(0.35f, 0.7f));
            }
            if (clock < StormArmsRules.ChainBack) return;
            if (caught.Count > 0)
            {
                Vector3 heap = foot + dir * StormArmsRules.ChainStop;
                StormFx.Ring(dust, heap, 0.7f, 10, 3f, 0.6f, 0.9f, 0.6f);
                DragonKingFxShared.Shake(heap, Mathf.Min(0.6f, 0.25f + 0.07f * caught.Count));
                BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, heap);
            }
            Finish();
        }

        /// <summary>
        /// 联机客机：钩住的那一刻把整段路一次交给房主，路程除以时长就是速度，走完正好停在面前那一堆。
        /// 客机看到的位置比房主晚一个来回，照下面那样每帧补差距会一直报最快，怪会被拽过头、甩到身后。
        /// </summary>
        private void HaulOnce(StormArmsTarget t, Vector3 side)
        {
            Vector3 to = StormArmsCombat.Flat(t.Who.transform.position - foot);
            float travel = Mathf.Max(0f, Vector3.Dot(to, dir) - StormArmsRules.ChainStop), across = Vector3.Dot(to, side);
            Vector3 road = -dir * travel - side * (across - Mathf.Clamp(across, -StormArmsRules.ChainPile, StormArmsRules.ChainPile));
            float far = road.magnitude;
            if (far < 0.05f) return;
            float seconds = Mathf.Max(0.12f, far / StormArmsRules.ChainFastest, StormArmsRules.ChainBack - clock);
            StormArmsCombat.Shove(t, road / seconds, seconds);
        }

        /// <summary>钩住的人每帧往钩子那儿拽一把，到你面前那一堆就停。客机不走这里（见 HaulOnce）。</summary>
        private void Drag(float dt)
        {
            if (caught.Count == 0 || BossRushCoop.IsClient) return;
            Vector3 side = StormFx.Side(dir);
            for (int i = 0; i < caught.Count; i++)
            {
                if (!StormArmsCombat.Light(caught[i])) continue;
                Vector3 to = StormArmsCombat.Flat(caught[i].Who.transform.position - foot);
                float across = Vector3.Dot(to, side), slip = across - Mathf.Clamp(across, -StormArmsRules.ChainPile, StormArmsRules.ChainPile);
                Vector3 pull = -dir * StormArmsRules.ChainPull(Vector3.Dot(to, dir), length * left, dt) - side * (slip * 6f);
                StormArmsCombat.Shove(caught[i], pull, 0.1f);
            }
        }

        private void Finish()
        {
            phase = Phase.Done;
            hook.gameObject.SetActive(false);
            for (int i = 0; i < links.Length; i++) links[i].gameObject.SetActive(false);
            stage.Land();
            stage.End(0.45f);
        }

        /// <summary>从钩子往炮口一节一节摆；飞的时候一路甩着浪，顿住时坠下来，拽的时候绷直。</summary>
        private void Lay(Vector3 from)
        {
            Vector3 line = tip - from;
            float d = line.magnitude;
            if (d < 0.05f) return;
            Vector3 dir = line / d, side = Vector3.Cross(Vector3.up, dir).normalized;
            if (side.sqrMagnitude < 0.5f) side = Vector3.right;
            int n = Mathf.Min(links.Length, Mathf.CeilToInt(d / Link));
            float wave = phase == Phase.Fly ? 0.2f : phase == Phase.Hold ? 0.12f * (1f - sag) : 0.03f;
            Vector3 next = tip;
            for (int i = 0; i < links.Length; i++)
            {
                bool on = i < n;
                if (links[i].gameObject.activeSelf != on) links[i].gameObject.SetActive(on);
                if (!on) continue;
                float at = Mathf.Max(0f, d - Link * (i + 1)), k = at / d;
                float hang = Mathf.Sin(k * Mathf.PI);
                Vector3 p = from + dir * at + side * (Mathf.Sin(at * 1.7f - Time.time * 34f) * wave * hang) + Vector3.down * (0.55f * sag * hang);
                Vector3 leg = next - p;
                float length = leg.magnitude;
                if (length > 1e-3f)
                {
                    links[i].SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.Cross(side, leg), -leg));
                    links[i].localScale = new Vector3(Thick, length / MeshLong, Thick);
                }
                next = p;
            }
            hook.SetPositionAndRotation(tip, Quaternion.LookRotation(Vector3.Cross(side, dir), -dir));
        }
    }
}
