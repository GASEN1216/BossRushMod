// ============================================================================
// BestiaryEcologyScenes.cs - 让习性发生在玩家看得见的地方：一趟出击最多两场
// ============================================================================
// 百兽刷在玩家三十到六十米外，一屏只看得到二十来米，捕猎和拾尸多半演在屏幕外头。这里每秒看一眼，玩家空下来时挑现场已有的成员演一场：
//   追猎：猎手盯上猎物，猎物往玩家面前跑，从跟前横穿过去，猎手在后头追。
//   抢食：玩家附近倒着新尸体时，叫一只还在屏幕外的拾荒者走过来。
// 怪的数量、数值和掉落都不变；不瞬移、不造怪，只用逃跑、捕猎、拾尸这三套现成的习性引路，玩家插手后各按自己的习性来。
// 到点了凑不齐角色时由 BestiaryRaidScenes 补一对，场上总数不变。
// 性能（§4.12）：演够两场就不再看；没到时间是两次浮点比较；挑成员是一次 O(成员数²) 的距离比较，稳态不分配。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology
    {
        private BestiaryMember sceneHunter, scenePrey;
        private float sceneReadyAt, sceneUntil, sceneQuietSince, scenePlayerHealth;
        private int scenes, sceneCasts;
        private bool sceneBolted, sceneCrossed;
#if BOSSRUSH_DEV
        /// <summary>F3 逐家验证期间不插戏（BestiaryRaid.Tick 写）。</summary>
        internal bool ScenesHeld;
#endif

        /// <summary>Tick 末尾每秒一次。</summary>
        private void TickScenes(bool hasPlayer, Vector3 at, float now)
        {
            if (!ReferenceEquals(sceneHunter, null)) { TickChase(hasPlayer, at, now); return; }
            if (!hasPlayer || scenes >= BestiaryEcologyRules.SceneLimit) return;
#if BOSSRUSH_DEV
            if (ScenesHeld) return;
#endif
            WatchQuiet(now);
            if (sceneReadyAt <= 0f) sceneReadyAt = now + BestiaryEcologyRules.SceneFirst(seed);
            if (!BestiaryEcologyRules.SceneDue(scenes, sceneReadyAt, sceneQuietSince, now)) return;
            // 追猎跑到玩家跟前才算演过一场（TickChase）；半路散了过一会儿重来。
            if (!StageChase(at, now))
            {
                if (!StageFeast(at, now)) { sceneReadyAt = now + BestiaryEcologyRules.SceneRetry; return; }
                scenes++;
            }
            sceneReadyAt = now + BestiaryEcologyRules.SceneGap;
        }

        /// <summary>玩家掉血，或有成员正盯着玩家：重新数安静的时间。</summary>
        private void WatchQuiet(float now)
        {
            Health h = player.Health;
            float hp = h != null ? h.CurrentHealth : 0f;
            bool busy = hp < scenePlayerHealth - 0.01f;
            scenePlayerHealth = hp;
            DamageReceiver body = player.mainDamageReceiver;
            for (int i = 0; i < members.Count && !busy; i++)
            {
                AICharacterController ai = AiOf(members[i]);
                busy = ai != null && body != null && ai.searchedEnemy == body;
            }
            if (busy || sceneQuietSince <= 0f) sceneQuietSince = now;
        }

        /// <summary>能被叫来演戏：醒着、没在逃、没盯着玩家、没带队也没跟队，也不是巢穴主、拟态、蛋和潜伏的。屏幕外自己打起来的也算，正好撵过来。</summary>
        private bool Idle(BestiaryMember m)
        {
            if (m == null || m.Down || !m.Alive || m.Mode == BestiaryEcoMode.Flee || m.Dormant || m.RushPhase != 0 || m.LeaderLinked) return false;
            BestiarySlot slot = families[m.FamilyIndex].Slot;
            if (slot == BestiarySlot.Lair || slot == BestiarySlot.Mimic || slot == BestiarySlot.Event || IsUnhatchedEgg(m)) return false;
            AICharacterController ai = AiOf(m);
            return ai != null && (ai.searchedEnemy == null || ai.searchedEnemy != player.mainDamageReceiver) && m.Character.gameObject.activeInHierarchy;
        }

        /// <summary>
        /// 到点了却演不起来：缺哪个角色，返回要补的普通家族（缺猎手先补猎手；猎手在场就补它爱吃的，hunter 是它，刷在它身边）。
        /// 角色都在、只是这一刻走不过来时返回 -1，不多补。一趟最多补 SceneCasts 只。
        /// </summary>
        internal int SceneCast(BestiaryPickContext context, float now, out BestiaryMember hunter)
        {
            hunter = null;
            if (disposed || !ReferenceEquals(sceneHunter, null) || sceneCasts >= BestiaryEcologyRules.SceneCasts || sceneReadyAt <= 0f
                || !BestiaryEcologyRules.SceneDue(scenes, sceneReadyAt - BestiaryEcologyRules.SceneRetry, sceneQuietSince, now)) return -1;
            for (int i = 0; i < families.Count; i++)
            {
                if (preyOf[i].Length == 0 || families[i].Slot != BestiarySlot.Common || !BestiaryRules.Eligible(families[i], context, true)) continue;
                hunter = IdleOf(i);
                if (ReferenceEquals(hunter, null)) return i;
                int[] prey = preyOf[i];
                for (int j = 0; j < prey.Length; j++)
                {
                    BestiaryFamily f = families[prey[j]];
                    if (f.Slot != BestiarySlot.Common || !BestiaryRules.Eligible(f, context, true)) continue;
                    return ReferenceEquals(IdleOf(prey[j]), null) ? prey[j] : -1;
                }
            }
            return -1;
        }

        internal void SceneCastMade() { sceneCasts++; }

        private BestiaryMember IdleOf(int family)
        {
            for (int i = 0; i < members.Count; i++) if (members[i].FamilyIndex == family && Idle(members[i])) return members[i];
            return null;
        }

        // ---------------- 追猎 ----------------

        /// <summary>挑一对猎手与被撵的：都在屏幕外、都够得着玩家。名册里的猎物优先，没有就撵离得最近的异阵营普通怪。</summary>
        private bool StageChase(Vector3 at, float now)
        {
            BestiaryMember hunter = null, prey = null;
            float range = BestiaryEcologyRules.ScenePairRange * BestiaryEcologyRules.ScenePairRange, best = float.MaxValue;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember h = members[i];
                if (!Idle(h) || !families[h.FamilyIndex].Has(BestiaryTrait.Hunter)) continue;
                Vector3 from = h.Character.transform.position;
                if (!BestiaryEcologyRules.SceneOffscreen((from - at).sqrMagnitude)) continue;
                for (int j = 0; j < members.Count; j++)
                {
                    BestiaryMember o = members[j];
                    bool favourite = IsPrey(preyOf[h.FamilyIndex], o.FamilyIndex);
                    if (!favourite && families[o.FamilyIndex].Slot != BestiarySlot.Common || !Idle(o) || o.Character.Team == h.Character.Team) continue;
                    Vector3 pos = o.Character.transform.position;
                    float d2 = (pos - from).sqrMagnitude;
                    float score = favourite ? d2 : d2 + range;
                    if (d2 > range || score >= best || !BestiaryEcologyRules.SceneOffscreen((pos - at).sqrMagnitude)) continue;
                    best = score;
                    hunter = h;
                    prey = o;
                }
            }
            if (ReferenceEquals(hunter, null) || !Cross(prey, at, true)) return false;
            sceneHunter = hunter;
            scenePrey = prey;
            sceneCrossed = false;
            sceneBolted = false;
            sceneUntil = now + BestiaryEcologyRules.SceneSeconds;
            Engage(hunter, prey.Character);
            hunts++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[hunter.FamilyIndex].Id + " 去撵 " + families[prey.FamilyIndex].Id);
            return true;
        }

        /// <summary>
        /// 追的过程每秒一次：猎手先摸过去，逼近了猎物才撒腿，这样两只一前一后跑进画面；猎手没了目标就再盯上；
        /// 猎物还没到跟前就一直往玩家面前跑，跑过去之后按逃跑自己挑路。
        /// </summary>
        private void TickChase(bool hasPlayer, Vector3 at, float now)
        {
            BestiaryMember h = sceneHunter, o = scenePrey;
            bool over = !hasPlayer || now >= sceneUntil || h == null || o == null || h.Down || o.Down || !h.Alive || !o.Alive
                || h.Ecology != this || o.Ecology != this || h.Mode == BestiaryEcoMode.Flee || (sceneBolted && o.Mode != BestiaryEcoMode.Flee);
            if (over)
            {
                if (!sceneCrossed) sceneReadyAt = now + BestiaryEcologyRules.SceneRetake;
                sceneHunter = null;
                scenePrey = null;
                return;
            }
            AICharacterController ai = AiOf(h);
            if (ai != null && (ai.searchedEnemy == null || ai.searchedEnemy != player.mainDamageReceiver)) Engage(h, o.Character);
            Vector3 pos = o.Character.transform.position;
            if (!sceneBolted)
            {
                if (o.Mode != BestiaryEcoMode.Flee && !BestiaryEcologyRules.SceneBolts((h.Character.transform.position - pos).sqrMagnitude)) return;
                sceneBolted = true;
                sceneUntil = now + BestiaryEcologyRules.SceneSeconds;
                if (o.Mode != BestiaryEcoMode.Flee) StartFlee(o, BestiaryFleeCause.Chased, h.Character, now);
            }
            if (sceneCrossed) return;
            sceneCrossed = BestiaryEcologyRules.SceneArrived((pos - at).sqrMagnitude);
            if (sceneCrossed) scenes++;
            else Cross(o, at, false);
        }

        /// <summary>猎物的下一站：玩家面前几米的可走处。probe 只问走不走得到。</summary>
        private bool Cross(BestiaryMember m, Vector3 at, bool probe)
        {
            AICharacterController ai = AiOf(m);
            if (ai == null) return false;
            Vector3 front = player.CurrentAimDirection;
            front.y = 0f;
            Vector3 raw = at + (front.sqrMagnitude > 0.01f ? front.normalized : Vector3.forward) * BestiaryEcologyRules.SceneFront;
            Vector3 spot;
            if (!SpawnPositionHelper.TryResolveReachableFrom(raw, m.Character.transform.position, BestiaryEcologyRules.FleeSnap, 0f, out spot)) return false;
            if (probe || (spot - m.Destination).sqrMagnitude < BestiaryEcologyRules.FleeArrive * BestiaryEcologyRules.FleeArrive) return true;
            m.Destination = spot;
            ai.patrolPosition = spot;
            ai.MoveToPos(spot);
            return true;
        }

        // ---------------- 抢食 ----------------

        /// <summary>玩家附近有新尸体：叫最近的一只屏幕外的拾荒者过来。路上的时间另算，到了照样转一会儿。</summary>
        private bool StageFeast(Vector3 at, float now)
        {
            int slot = corpses.Find(at.x, at.y, at.z, now, BestiaryEcologyRules.SceneFeastRange, 0);
            if (slot < 0) return false;
            BestiaryMember guest = null;
            float best = float.MaxValue;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                if (!Idle(m) || m.Mode != BestiaryEcoMode.Normal || !families[m.FamilyIndex].Has(BestiaryTrait.Scavenger)
                    || m.LastCorpseSerial == corpses.SerialAt(slot)) continue;
                float d2 = (m.Character.transform.position - at).sqrMagnitude;
                if (d2 >= best || !BestiaryEcologyRules.SceneOffscreen(d2)) continue;
                best = d2;
                guest = m;
            }
            if (ReferenceEquals(guest, null)) return false;
            AICharacterController ai = AiOf(guest);
            return ai != null && ai.searchedEnemy == null && GoScavenge(guest, ai, slot, Mathf.Sqrt(best) * BestiaryEcologyRules.SceneWalkSecondsPerMeter, now);
        }
    }
}
