using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal static partial class TidegateEnemyActors
    {
        private const float DroneHealth = 45f;
        /// <summary>肚子下那盏探照灯：灯塔透镜的收集品模型，只挂模型。摆位离线合成图核过（无人机身体悬在脚上约 1.17 米）。</summary>
        private static readonly BestiaryPropLook[] DroneKit =
        {
            BestiaryProps.Worn(BestiaryPropSource.Collectible, "tide_lighthouse_lens", BestiaryPropSocket.Chest, .34f, new Vector3(0f, -.5f, 0f), Vector3.zero),
        };

        static partial void PrepareDrone(ref CharacterRandomPreset source)
        {
            CharacterRandomPreset drone = EnemyBodyKit.Find(EnemyBodyKit.Quadcopter);
            if (drone != null) source = drone;
        }

        static partial void CheckDrone(CharacterRandomPreset source, ref bool ok) { ok = source != null && source.name == EnemyBodyKit.Quadcopter; }

        /// <summary>
        /// 水厂那台巡检机：官方四旋翼整份预设收窄成一名守备（<see cref="EnemyBodyKit.TameMachine"/>）。
        /// 45 血（成品 81，护甲 3），比穿二级甲的警卫脆得多；出手比官方那台（反应 0.3、前摇 0.2、散布 0.35）慢一拍、散一点，威胁在它掉下来那一下。
        /// </summary>
        static partial void TuneDrone(CharacterRandomPreset clone)
        {
            EnemyBodyKit.TameMachine(clone, EnemyBodyKit.Find(TidegateSandBoss.SourceName));
            clone.health = DroneHealth;
            clone.reactionTime = .6f;
            clone.shootDelay = .35f;
            clone.gunScatterMultiplier = .6f;
        }

        static partial void EquipDrone(CharacterMainControl character, TidegateTide tide, Func<bool> valid, ref bool handled)
        {
            handled = true; // 用机身自己的枪，不按守卫的精英档换枪。
            if (character == null) return;
            BestiaryProps.AttachAll(character, "tidegate-drone", DroneKit);
            character.gameObject.AddComponent<TidegateDrone>().Bind(character, tide, valid);
        }
    }

    /// <summary>
    /// 巡检无人机：肚子底下一盏探照灯，照到哪儿就是在看哪儿——平时是暖黄的，盯上你就变红、光斑跟到你脚下。
    /// 打爆它，机身会冒着烟往前栽（<see cref="TidegateDroneWreck"/>）。只有演出与死亡接线，追人和开火都是官方 AI。
    /// 灯：一条光柱、一片光斑、一圈光晕，建一次；离主角 35 米外整套停画。墙会挡住光（每 0.1 秒探一次），光斑挨着墙就往这一侧让。
    /// </summary>
    internal sealed class TidegateDrone : MonoBehaviour
    {
        private const float LampHeight = .72f, Ahead = 3.6f, LockRange = 15f, PoolRadius = 1.25f, Rim = PoolRadius * 1.08f, ProbeStep = .1f, FollowRate = 5f;

        private CharacterMainControl owner;
        private AICharacterController ai;
        private TidegateTide tide;
        private Func<bool> valid;
        private Transform holder;
        private LineRenderer beam;
        private SpriteRenderer pool, halo;
        private Vector3 spot, want;
        private float haloSprite, nextProbe, heat;
        private bool subscribed, fell, lit;

        internal void Bind(CharacterMainControl character, TidegateTide localTide, Func<bool> stillValid)
        {
            owner = character; tide = localTide; valid = stillValid;
            ai = character.GetComponentInChildren<AICharacterController>(true);
            owner.BeforeCharacterSpawnLootOnDead += Fall;
            subscribed = true;
            spot = want = character.transform.position;
            try { BuildLamp(); }
            catch (Exception e)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 巡检无人机的探照灯不可用（不影响战斗）：" + e.Message);
                if (holder != null) Destroy(holder.gameObject);
                holder = null;
            }
        }

        private void BuildLamp()
        {
            holder = new GameObject("TidegateDroneLamp").transform;
            holder.SetParent(transform.parent, false);
            pool = ArenaTrialsFx.FlatSoft(holder, "Pool", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            halo = BestiaryFxAtlas.Flat(holder, "Halo", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, out haloSprite);
            beam = ArenaTrialsFx.GroundLine(holder, "Beam", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, SkyIslandGroundRing.SortingOrder - 4);
            if (pool == null || beam == null) throw new InvalidOperationException("共享特效材质不可用");
            ArenaTrialsFx.SetRadius(pool, PoolRadius, ArenaTrialsFx.SoftRadius);
            if (halo != null) ArenaTrialsFx.SetRadius(halo, Rim, haloSprite);
            // 光柱朝着镜头放，从灯口细到地面宽。
            beam.alignment = LineAlignment.View;
            beam.positionCount = 2;
            beam.numCapVertices = 0;
            beam.widthCurve = new AnimationCurve(new Keyframe(0f, .1f), new Keyframe(1f, PoolRadius * 1.5f));
            Light(false);
        }

        private void Light(bool on)
        {
            lit = on;
            if (holder != null && holder.gameObject.activeSelf != on) holder.gameObject.SetActive(on);
        }

        private void Update()
        {
            if (holder == null) return;
            float now = Time.time;
            if (now >= nextProbe)
            {
                nextProbe = now + (lit ? ProbeStep : .4f);
                Aim();
            }
            if (!lit) return;
            float dt = Time.deltaTime;
            spot = Vector3.Lerp(spot, want, 1f - Mathf.Exp(-FollowRate * dt));
            bool locked = OnPlayer(CharacterMainControl.Main);
            heat = Mathf.MoveTowards(heat, locked ? 1f : 0f, dt * 2.5f);
            Color tint = Color.Lerp(BestiaryFxShared.Amber, BestiaryFxShared.Cinnabar, heat);
            float breath = .92f + .08f * Mathf.Sin(now * 2.1f);
            holder.position = spot;
            ArenaTrialsFx.Tint(pool, tint, Mathf.Lerp(.20f, .30f, heat) * breath);
            if (halo != null)
            {
                ArenaTrialsFx.Tint(halo, tint, Mathf.Lerp(.16f, .34f, heat) * breath);
                ArenaTrialsFx.Spin(halo, dt * Mathf.Lerp(9f, 26f, heat));
            }
            // 官方把看不见的敌人整个藏起来，光柱跟着收，不从半空凭空照下来；地上那摊光还在，人没露面先看见灯。
            beam.enabled = !owner.Hidden;
            beam.SetPosition(0, owner.transform.position + Vector3.up * LampHeight);
            beam.SetPosition(1, spot + Vector3.up * .1f);
            beam.startColor = BestiaryFxShared.A(tint, Mathf.Lerp(.30f, .42f, heat) * breath);
            beam.endColor = BestiaryFxShared.A(tint, .05f);
        }

        /// <summary>它盯着的是不是主角；和别家交火不算，灯不变红。</summary>
        private bool OnPlayer(CharacterMainControl player)
        {
            return ai != null && player != null && ai.searchedEnemy != null && ai.searchedEnemy == player.mainDamageReceiver;
        }

        /// <summary>算光斑该落在哪：盯着主角就照他脚下，否则照正前方；中间有墙就照在墙根。</summary>
        private void Aim()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            bool near = owner != null && owner.characterModel != null && player != null
                && (player.transform.position - owner.transform.position).sqrMagnitude < BestiaryFxShared.CullMeters * BestiaryFxShared.CullMeters;
            if (near != lit) Light(near);
            if (!near) return;
            Vector3 feet = owner.transform.position, to = owner.characterModel.transform.forward * Ahead;
            if (OnPlayer(player))
            {
                Vector3 chase = player.transform.position - feet;
                if (chase.sqrMagnitude < LockRange * LockRange) to = chase;
            }
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < .05f) return;
            to /= distance;
            RaycastHit hit;
            if (Physics.Raycast(feet + Vector3.up * LampHeight, to, out hit, distance, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(.3f, hit.distance - .2f);
            Vector3 at = OffWalls(feet + to * distance);
            if (Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out hit, 4f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
            want = at;
        }

        /// <summary>
        /// 光斑整个留在墙这一侧：人贴着墙站时，不让半圈光从墙后面冒出来。六个方向各探一下，离墙不到一个半径就顺着墙面退开；
        /// 墙角两面各退各的，夹道里两边抵消、停在原处。
        /// </summary>
        private static Vector3 OffWalls(Vector3 at)
        {
            Vector3 from = at + Vector3.up * LampHeight, most = Vector3.zero, least = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward;
                RaycastHit hit;
                // 离墙面最近的那一下最多偏 30 度，探长一点才不会漏。
                if (!Physics.Raycast(from, side, out hit, Rim * 1.16f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 back = hit.normal;
                back.y = 0f;
                back.Normalize();
                back *= Mathf.Max(0f, Rim + hit.distance * Vector3.Dot(side, back));
                most = Vector3.Max(most, back);
                least = Vector3.Min(least, back);
            }
            return at + most + least;
        }

        private void Fall(DamageInfo damage)
        {
            if (fell) return;
            fell = true;
            if (valid == null || !valid()) return;
            TidegateDroneWreck.Drop(owner, tide);
        }

        private void OnDisable() { Light(false); }

        private void OnDestroy()
        {
            if (subscribed && owner != null) owner.BeforeCharacterSpawnLootOnDead -= Fall;
            subscribed = false;
            if (holder != null) Destroy(holder.gameObject);
        }
    }
}
