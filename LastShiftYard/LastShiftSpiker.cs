using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 道钉工：扛枕木、抡大锤的壮汉（近战拾荒者的 AI 与掉落，官方壮汉鸭的身体）。近身照常抡锤；隔着几米看得见人时有一招只有他会的——
    /// 「甩锤」：站定把锤子扬到脑后，脚前画出一条笔直的墨道，一松手，大锤贴着地皮打着旋飞过去，道砟沿路翻起来，锤头扎在道的尽头。
    /// 躲法：侧移出那条道，或在锤子到脚下时翻滚；躲到掩体后面也行，矮掩体就够（起手量到掩体就截断，够不着人不出这一招；锤子到跟前再看一次）。
    /// 甩完他两手空空，得自己跑过去把锤子拔出来，这几秒打不了人；锤子落在股道上，他也照样上股道去拔。
    /// - 朝向起手时锁定，蓄力期间不再跟人；预警画不出来就不出手：不许无预警伤人。
    /// - 停手走 <see cref="BossAIController"/>（按角色计数，能和别处的停手叠加）；它会收枪，所以起手后把锤子拿回手里。
    /// - 倒下、整只停用、换图都会走 OnDisable：预警收走、AI 还原，没拔走的锤子自己沉下去。
    /// 平时每 0.15 秒看一眼距离与视线，其余时间首行返回（根 AGENTS.md §4.12）；只有出招到拔锤那几秒逐帧跑。
    /// </summary>
    internal sealed class LastShiftSpiker : MonoBehaviour
    {
        internal const float Reach = 9.5f, HalfWidth = .85f, Damage = 26f, Windup = 1.15f, Flight = .5f;
        /// <summary>起手距离；拔回锤子到下一招、发现玩家到第一招的间隔。</summary>
        private const float Near = 3.4f, Far = 8.8f, Cooldown = 9f, FirstDelay = 1.1f;
        /// <summary>松手后站多久才动身；离锤子多近够得着、拔多久；跑多久还没到就作罢（回手里重新抄一把）。</summary>
        private const float Recover = .8f, Grab = 1.2f, PullSeconds = .6f, FetchMax = 6f, Repath = .8f;
        /// <summary>蓄力后仰、松手前倾（度）；挥击动画提前多少秒播，让锤子正好在判定那一刻出手。</summary>
        private const float LeanBack = 15f, LeanForward = 24f, SwingLead = .12f;
        private const float StepMeters = .55f, LookStep = .15f, MaxStep = 1.4f;
        /// <summary>官方音效：重铁家伙抡出去的风声，砸进道砟的一声碎响。</summary>
        private const string SwingCue = "SFX/Combat/Melee/attack_metal_heavy", ThudCue = "SFX/Combat/Hit/hit_solid_break";
        private enum Phase { Idle, Windup, Throw, Fetch, Pull }

        private CharacterMainControl owner;
        private AICharacterController ai;
        private AI_PathControl legs;
        private EnemyStrikeMarkPool pool;
        private EnemyStrikeMark mark;
        private LastShiftSledge sledge;
        private BossAIController hold;
        private Action<string> bark;
        private Func<bool> valid;
        private Transform body;
        private Quaternion rest;
        private Vector3 origin, direction;
        private Phase phase;
        private float nextLook, nextPath, readyAt, spottedAt = -1f, startedAt, length, front;
        private bool swung, hit;

        internal sealed class Warning
        {
            public Vector3 Origin, Direction;
            public float Length, Elapsed;
            public int Id;
        }

        internal Warning CaptureWarning(int id)
        {
            if (phase != Phase.Windup && phase != Phase.Throw) return null;
            float elapsed = Time.time - startedAt + (phase == Phase.Throw ? Windup : 0f);
            if (elapsed > Windup + Flight) return null;
            return new Warning { Id = id, Origin = origin, Direction = direction, Length = length, Elapsed = elapsed };
        }

        internal void Bind(CharacterMainControl character, AICharacterController controller, EnemyStrikeMarkPool marks, Action<string> say, Func<bool> stillValid)
        {
            owner = character; ai = controller; pool = marks; bark = say; valid = stillValid;
            legs = character.GetComponentInChildren<AI_PathControl>(true);
            body = character.characterModel != null ? character.characterModel.transform : null;
            // 同一批人的检查错开，不挤在同一帧。
            nextLook = Time.time + (GetInstanceID() & 7) * .02f;
        }

        private void Update()
        {
            float now = Time.time;
            if (phase == Phase.Idle && now < nextLook) return;
            try { Step(now); }
            catch (Exception e)
            {
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 道钉工甩锤中断：" + e.Message);
                Cancel();
                nextLook = now + 3f;
            }
        }

        private void Step(float now)
        {
            if (owner == null || owner.Health == null || owner.Health.IsDead || valid == null || !valid())
            {
                Cancel();
                nextLook = now + 1f;
                return;
            }
            CharacterMainControl player = CharacterMainControl.Main;
            if (BossRushCoop.IsHost)
            {
                player = null;
                foreach (var peer in BossRushCoop.Players)
                {
                    if (!peer.IsAlive) continue;
                    if (ai != null && ai.searchedEnemy == peer.Character.mainDamageReceiver) { player = peer.Character; break; }
                    if (player == null) player = peer.Character;
                }
            }
            float age = now - startedAt;
            switch (phase)
            {
                case Phase.Windup:
                {
                    float left = Windup - age, k = Mathf.Clamp01(age / Windup);
                    Stand();
                    if (!swung && left <= SwingLead)
                    {
                        swung = true;
                        if (owner.characterModel != null) owner.characterModel.ForcePlayAttackAnimation();
                    }
                    // 慢慢往后仰，最后一下猛地往前送。
                    Lean(swung ? Mathf.Lerp(-LeanBack, LeanForward, 1f - Mathf.Clamp01(left / SwingLead)) : -LeanBack * BossRushUI.SmoothStep(Mathf.Clamp01(k * 1.35f)));
                    mark.Charge(k);
                    if (left <= 0f) LetFly(now);
                    return;
                }
                case Phase.Throw:
                    Stand();
                    Lean(LeanForward * (1f - BossRushUI.SmoothStep(Mathf.Clamp01(age / (Recover * .8f)))));
                    Travel(player, age, now);
                    if (age < Recover) return;
                    if (sledge == null) Finish(now);
                    else SetOff(player, now);
                    return;
                case Phase.Fetch:
                    Fetch(age, now);
                    return;
                case Phase.Pull:
                    Stand();
                    Lean(LeanForward * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / PullSeconds)));
                    if (age >= PullSeconds) Finish(now);
                    return;
                default:
                    nextLook = now + LookStep;
                    TryOpen(player, now);
                    return;
            }
        }

        // ---------------- 起 ----------------
        private void TryOpen(CharacterMainControl player, float now)
        {
            // 官方 AI 停着（守货岗冻结、远处停用、被别的招按住）时不出手。
            if (ai == null || !ai.enabled || !ai.gameObject.activeInHierarchy) return;
            if (player == null || player.Health == null || player.Health.IsDead) return;
            if (ai.searchedEnemy == null || ai.searchedEnemy != player.mainDamageReceiver) { spottedAt = -1f; return; }
            // 丢了人再认上，只重算「刚看见」那一拍；上一招的冷却照走，来回探头引不出一锤接一锤。
            if (spottedAt < 0f) spottedAt = now;
            if (now < readyAt || now < spottedAt + FirstDelay) return;
            // 手上这一下还没抡完，官方不让换手持：等他收住再起手，不然空着手蓄力。
            if (!owner.CanEditInventory()) return;
            Vector3 feet = owner.transform.position, to = player.transform.position - feet;
            if (Mathf.Abs(to.y) > MaxStep) return;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < Near || distance > Far) return;
            LayerMask walls = GameplayDataSettings.Layers.wallLayerMask;
            if (Physics.Linecast(feet + Vector3.up * .9f, player.transform.position + Vector3.up * .9f, walls, QueryTriggerInteraction.Ignore)) return;
            origin = feet;
            direction = to / distance;
            RaycastHit wall;
            length = Physics.Raycast(origin + Vector3.up * .45f, direction, out wall, Reach, walls, QueryTriggerInteraction.Ignore) ? wall.distance - .15f : Reach;
            mark = length >= distance && pool != null ? pool.Rent() : null;
            if (mark == null) { readyAt = now + 2f; return; }
            mark.Lane(origin + direction * .5f, direction, length - .5f, HalfWidth);
            bark(L10n.T("接着！", "Catch!"));
            Enter(Phase.Windup, now);
            swung = false;
            if (body != null) rest = body.localRotation;
            if (hold == null) hold = new BossAIController(owner, "LastShiftSpiker");
            hold.Pause();
            // 停手会把武器收起来：拿回锤子，蓄力和出手都要看得见。
            owner.SwitchToWeapon(-1);
        }

        private void Enter(Phase next, float now)
        {
            phase = next;
            startedAt = now;
        }

        /// <summary>出招期间站住、朝着 <see cref="direction"/>。守货岗惊醒会把 AI 组件重新打开，这里按住到拔完锤为止。</summary>
        private void Stand()
        {
            if (ai != null && ai.enabled) ai.enabled = false;
            owner.SetMoveInput(Vector3.zero);
            owner.SetAimPoint(owner.transform.position + direction * 8f + Vector3.up);
            if (owner.movementControl != null) owner.movementControl.ForceSetAimDirectionToAimPoint();
        }

        private void Lean(float degrees)
        {
            if (body != null) body.localRotation = rest * Quaternion.Euler(degrees, 0f, 0f);
        }

        // ---------------- 出手 ----------------
        private void LetFly(float now)
        {
            Enter(Phase.Throw, now);
            front = .4f;
            hit = false;
            mark.Strike();
            Vector3 end = Floor(origin + direction * (length - .35f));
            DuckovItemAgent held = owner.CurrentHoldItemAgent;
            sledge = LastShiftSledge.Throw(held != null ? held.gameObject : null, owner.transform.parent, origin + direction * .7f, end);
            // 手里这把已经飞出去了；抄不出来就留在手里，当一锤砸在地上，道砟照样翻过去。
            if (sledge != null) owner.agentHolder.ChangeHoldItem(null);
            else EnemyStrikeMark.Crash(origin + direction * 1.1f, 1.3f, ThudCue, .6f);
            EnemyStrikeMark.Cue(SwingCue, origin + direction);
            mark.Kick(origin + direction * 1.1f, direction * 2.4f, .7f, 8, true);
        }

        private static Vector3 Floor(Vector3 at)
        {
            RaycastHit ground;
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out ground, 4f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) at.y = ground.point.y;
            return at;
        }

        /// <summary>锤子一路飞过去：道砟跟着翻，锤子到谁脚下才打谁，到头扎住。</summary>
        private void Travel(CharacterMainControl player, float age, float now)
        {
            if (front >= length) return;
            float before = front;
            front = Mathf.Min(length, Mathf.Max(.4f, length * age / Flight));
            if (sledge != null) sledge.Fly(age / Flight);
            for (float at = Mathf.Ceil(before / StepMeters) * StepMeters; at < front; at += StepMeters)
                mark.Kick(origin + direction * at, direction * 3.6f, HalfWidth * .8f, 3, Mathf.RoundToInt(at / StepMeters) % 2 == 0);
            if (!hit && BossRushCoop.IsHost)
            {
                // 同一锤只命中最先碰到的一个人，沿途的翻滚和掩体照常生效。
                foreach (var peer in BossRushCoop.Players)
                {
                    if (!peer.IsAlive) continue;
                    TryHit(peer.Character, before);
                    if (hit) break;
                }
            }
            else if (!hit && player != null) TryHit(player, before);
            if (front < length || sledge == null) return;
            sledge.Fly(1f);
            Land(sledge.Spot);
            mark.Kick(sledge.Spot, direction * 1.6f, .6f, 7, true);
        }

        private void TryHit(CharacterMainControl player, float before)
        {
            Vector3 to = player.transform.position - origin;
            float along = Vector3.Dot(to, direction);
            Vector3 across = to - direction * along;
            float rise = Mathf.Abs(across.y);
            across.y = 0f;
            // 画多宽就打多宽；中间隔着东西就不算（起手只量了中线，箱角、后来开进来的车厢要在这里看）。
            if (along >= before - .45f && along <= front + .2f && rise < 1.2f && across.magnitude <= HalfWidth + .08f && !Covered(player)) hit = Hurt(player);
        }

        /// <summary>锤头砸进道砟的那一下；他半路倒下、锤子自己飞完时也走这里，不伤人。</summary>
        internal static void Land(Vector3 spot) { EnemyStrikeMark.Crash(spot, 1.1f, ThudCue, .6f); }

        /// <summary>他和主角之间隔着墙层没有；高度同起手那条线，矮掩体也算。</summary>
        private bool Covered(CharacterMainControl player)
        {
            return Physics.Linecast(origin + Vector3.up * .45f, player.transform.position + Vector3.up * .45f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>照官方护甲结算，翻滚中不算；震一下屏，挨打的声音归官方受击。返回打中没有。</summary>
        private bool Hurt(CharacterMainControl player)
        {
            if (player.Health == null || player.Health.IsDead || player.Dashing) return false;
            Vector3 at = player.transform.position + Vector3.up;
            CoopCombat.HurtPlayer(player, new DamageInfo(owner) { damageValue = Damage, fromWeaponItemID = 0, damagePoint = at, damageNormal = -direction });
            if (player == CharacterMainControl.Main) BestiaryHitFx.Shake(BestiaryHitTier.Medium, at, direction, player.transform.position, Time.time);
            return true;
        }

        // ---------------- 去拔锤子 ----------------
        private void SetOff(CharacterMainControl player, float now)
        {
            Enter(Phase.Fetch, now);
            // 预警演完就还回池子，跑路这几秒里可能已经借给别人：从这里起不再碰它。
            mark = null;
            if (body != null) body.localRotation = rest;
            nextPath = 0f;
            if (legs != null) legs.enabled = true;
            // 记一笔「刚看见人」：巡逻、守营那两处见他没在交火，会把他叫回原位，和拔锤抢同一条路。
            if (player != null) { ai.SetNoticedToTarget(player.mainDamageReceiver); ai.noticed = true; }
            bark(L10n.T("我的锤子！", "My hammer!"));
        }

        private void Fetch(float age, float now)
        {
            if (ai.enabled) ai.enabled = false;
            Vector3 to = sledge.Spot - owner.transform.position;
            float rise = Mathf.Abs(to.y);
            to.y = 0f;
            float left = to.magnitude;
            if (left > .3f) direction = to / left;
            if (left <= Grab && rise < 1.2f)
            {
                Halt();
                Enter(Phase.Pull, now);
                sledge.Take();
                sledge = null;
                owner.SwitchToWeapon(-1);
                return;
            }
            if (age >= FetchMax)
            {
                // 走不过去（股道封着、掉到够不着的地方）：不要那把了。
                Halt();
                Finish(now);
                return;
            }
            if (now >= nextPath && !ai.WaitingForPathResult()) { nextPath = now + Repath; ai.MoveToPos(sledge.Spot); }
            owner.SetRunInput(true);
            owner.SetAimPoint(owner.transform.position + direction * 8f + Vector3.up);
        }

        private void Halt()
        {
            ai.StopMove();
            if (legs != null) legs.enabled = false;
            owner.SetRunInput(false);
        }

        // ---------------- 收 ----------------
        private void Finish(float now)
        {
            phase = Phase.Idle;
            readyAt = now + Cooldown;
            nextLook = now + LookStep;
            LetGo();
        }

        private void Cancel()
        {
            if (phase == Phase.Idle) return;
            phase = Phase.Idle;
            readyAt = Time.time + Cooldown * .5f;
            try { if (mark != null) mark.Withdraw(); }
            catch (Exception e) { ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 收走甩锤预警失败：" + e.Message); }
            LetGo();
        }

        private void LetGo()
        {
            if (sledge != null) sledge.Abandon();
            sledge = null;
            mark = null;
            if (body != null) body.localRotation = rest;
            if (hold == null) return;
            bool alive = owner != null && owner.Health != null && !owner.Health.IsDead;
            if (alive) hold.Resume(CharacterMainControl.Main);
            else { hold.Cleanup(); hold = null; }
        }

        private void OnDisable() { Cancel(); }
    }
}
