// ============================================================================
// BestiaryLairAct.cs - 两只巢穴主的招牌本事：货堆长虫一节节断、雷云团打散后换个地方重聚
// ============================================================================
// owner 是 BestiaryLairs：造好巢穴主时按家族取一份，每帧 Drive，撤掉巢穴主时 End。另外两只在别处：
//   锈泥团打碎分裂两代走分裂词条（BestiaryEcologyMechanics），漂浮培养舱沉进地里再冒出来走冲击招（BestiaryEcologyAbilities.TrySurge）。
// 长虫：官方受击壳只有头那么大，这里给它同一个受击体加几颗跟着身子走的球，打尾巴也算打中。子弹按受击体认人、爆炸按生命认人，
//   都只算一次；官方近战按碰撞体逐个结算，同一刀多碰到的那几下归零（并进成员自己的减伤登记）。
//   血量每掉一截，离最近一处弹着点最近的那一节脱落，剩下的接上继续爬，越短爬得越快。
// 雷云：血量掉到两道线上各散一次，散开时打不着、快速飘到巢穴另一头再聚起来；一口气打死的不散。
// ============================================================================

using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryLairAct
    {
        private readonly BestiaryMember member;
        private readonly BestiaryBody body;
        private readonly bool cloud;
        // 长虫
        private DamageReceiver receiver;
        private SphereCollider[] links;
        private CharacterMainControl slasher;
        private Vector3 lastHit;
        private int slashFrame = -1;
        // 雷云
        private int scatters;
        private float gatherAt;
        private Vector3 refuge;

        /// <summary>读数（F3 与实机验收读回）：断过几节、散过几次。</summary>
        internal int Shed { get { return body.ShedCount; } }
        internal int Scatters { get { return scatters; } }
        internal bool Scattered { get { return gatherAt > 0f; } }
        internal Vector3 Refuge { get { return refuge; } }

        private BestiaryLairAct(BestiaryMember member, BestiaryBody body, bool cloud)
        {
            this.member = member;
            this.body = body;
            this.cloud = cloud;
            if (!cloud) GrowLinks();
        }

        /// <summary>这只巢穴主有没有这里的本事；没有返回 null。</summary>
        internal static BestiaryLairAct For(string familyId, BestiaryMember member, BestiaryBody body)
        {
            bool cloud = familyId == BestiaryLairRules.ThundercloudId;
            return cloud || familyId == BestiaryLairRules.StackwormId ? new BestiaryLairAct(member, body, cloud) : null;
        }

        private void GrowLinks()
        {
            receiver = member.Character.mainDamageReceiver;
            if (receiver == null) return;
            lastHit = receiver.transform.position;
            links = new SphereCollider[body.PartCount - 1];
            float scale = Mathf.Max(0.01f, receiver.transform.lossyScale.x);
            for (int i = 0; i < links.Length; i++)
            {
                links[i] = receiver.gameObject.AddComponent<SphereCollider>();
                links[i].radius = BestiaryLairRules.LinkRadius / scale;
            }
            member.LairCut = OneCut;
            BestiaryEcology.RegisterGuard(member);
        }

        /// <summary>记弹着点（断哪一节）；同一刀碰到几颗球只算第一下。</summary>
        private float OneCut(DamageInfo info)
        {
            lastHit = info.damagePoint;
            CharacterMainControl from = info.fromCharacter;
            if (from == null || info.isFromBuffOrEffect || info.isExplosion) return 1f;
            ItemAgent_MeleeWeapon blade = from.GetMeleeWeapon();
            if (blade == null || blade.Item == null || blade.Item.TypeID != info.fromWeaponItemID) return 1f;
            if (slashFrame == Time.frameCount && ReferenceEquals(slasher, from)) return 0f;
            slashFrame = Time.frameCount;
            slasher = from;
            return 1f;
        }

        /// <summary>每帧（BestiaryLairs.Drive）。返回真表示正散着：往 Refuge 飘。</summary>
        internal bool Drive(Vector3 center, float radius, float now)
        {
            Health h = member.Character.Health;
            float ratio = h != null && h.MaxHealth > 0f ? h.CurrentHealth / h.MaxHealth : 1f;
            return cloud ? DriveCloud(h, ratio, center, radius, now) : DriveWorm(ratio, now);
        }

        private bool DriveWorm(float ratio, float now)
        {
            if (links == null) return false;
            while (body.ShedCount < BestiaryLairRules.LinksLost(ratio, links.Length) && body.ShedLink(lastHit, now)) { }
            Transform t = receiver.transform;
            for (int i = 0; i < links.Length; i++)
            {
                Vector3 at;
                bool on = body.TryLink(i + 1, out at);
                if (links[i].enabled != on) links[i].enabled = on;
                if (on) links[i].center = t.InverseTransformPoint(at + Vector3.up * 0.5f);
            }
            return false;
        }

        private bool DriveCloud(Health h, float ratio, Vector3 center, float radius, float now)
        {
            if (Scattered)
            {
                Vector3 left = refuge - member.Character.transform.position;
                left.y = 0f;
                if (now < gatherAt && (left.sqrMagnitude > 1f || now < gatherAt - BestiaryLairRules.ScatterSeconds + 0.9f)) return true;
                gatherAt = 0f;
                body.Scatter(false);
                h.SetInvincible(false);
                BestiaryAbilityFx.Impact(member.Character.transform.position, BestiaryFxStyle.Lightning, 3f);
                return false;
            }
            if (!BestiaryLairRules.ScattersAt(ratio, scatters)) return false;
            scatters = BestiaryLairRules.ScattersDue(ratio);
            Vector3 pos = member.Character.transform.position, away = center - pos;
            CharacterMainControl target = member.LairTarget;
            if (target != null) away = center - target.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1f) away = -member.Character.transform.forward;
            refuge = center;
            // 先找目标对面，不通就左右偏着找，再不行往近处找。
            for (int k = 0; k < 14; k++)
            {
                float angle = (k % 7 + 1) / 2 * (k % 2 == 0 ? 35f : -35f), reach = radius * BestiaryLairRules.RefugeFactor * (k < 7 ? 1f : 0.55f);
                Vector3 spot;
                if (!SpawnPositionHelper.TryResolveReachableFrom(center + Quaternion.Euler(0f, angle, 0f) * away.normalized * reach, pos, 2f, 0f, out spot)) continue;
                refuge = spot;
                if ((spot - pos).sqrMagnitude > 36f) break;
            }
            gatherAt = now + BestiaryLairRules.ScatterSeconds;
            h.SetInvincible(true);
            body.Scatter(true);
            BestiaryAbilityFx.Puff(pos + Vector3.up, BestiaryFxStyle.Lightning);
            return true;
        }

        /// <summary>巢穴主倒下、被收回或出图：摘掉加上的碰撞体与减伤登记，收回无敌。幂等。</summary>
        internal void End()
        {
            if (!ReferenceEquals(member, null)) member.LairCut = null;
            receiver = null;
            if (links != null)
                for (int i = 0; i < links.Length; i++) if (links[i] != null) UnityEngine.Object.Destroy(links[i]);
            links = null;
            if (!Scattered) return;
            gatherAt = 0f;
            CharacterMainControl c = member != null ? member.Character : null;
            if (c != null && c.Health != null) c.Health.SetInvincible(false);
        }
    }
}
