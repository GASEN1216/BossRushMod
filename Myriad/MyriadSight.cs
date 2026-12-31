using System;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using SodaCraft;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 楼里的黑（owner 2026-12-29 定）：身边 4 米；枪上有手电照到前方 14 米；夜视仪看到 20 米；敌人同样只看得见 4 米，带手电的也是 14 米。
    /// 视野走官方迷雾那三项属性，看不见处的颜色和天光走官方 LightControl 体积，不另画黑幕。
    /// 自己的数值排在最后加，装备、图腾和灶房蒸汽先照官方规则算完，加视野的仍然加、挡视野的仍然挡。
    /// </summary>
    internal sealed class MyriadSight : IDisposable
    {
        internal const float Ring = 4f, Torch = 14f, Goggles = 20f, TorchAngle = 70f;
        private const float Shade = .88f, NightRing = 8.5f;
        private const int Last = 100000;
        private static readonly string[] Names = { "SenseRange", "ViewDistance", "ViewAngle" };

        private readonly Stat[] stats = new Stat[3];
        private readonly Modifier[] extra = new Modifier[3];
        private readonly GameObject host;
        private readonly Volume volume;
        private readonly VolumeProfile profile;
        private readonly Light lamp, beam, stray;
        private readonly MyriadBeams beams;
        private Item body;
        private float level;

        /// <summary>0 是灯亮着，1 是全黑。</summary>
        internal float Level { get { return level; } }
        internal bool Dark { get { return level > .5f; } }

        internal MyriadSight(Transform root, float start)
        {
            level = start;
            host = new GameObject("MyriadSight");
            host.transform.SetParent(root, false);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<LightControl>(false);
            // 雾内天光压黑，雾外保留深靛色透光底，远处仍能分辨檐缘和下层灯纸。
            // 只调环境色，不改玩家和敌人的可见区域。
            tone.fowColor.Override(new Color(.099f,.113f,.145f,1));
            Blacken(tone.skyColor);
            Blacken(tone.equatorColor);
            Blacken(tone.groundColor);
            tone.sunIntensity.Override(0);
            volume = host.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 90;
            volume.weight = 0;
            volume.sharedProfile = profile;
            lamp = Bulb("Glow", new Color(1f, .80f, .56f), Ring + 2);
            stray = Bulb("Stray", new Color(.60f, .76f, 1f), 3.2f);
            // 官方手电自己有灯，压黑之后照到远处就看不清了。顺着枪口再补一道，亮度到 14 米刚好收住。
            var ahead = new GameObject("Beam");
            ahead.transform.SetParent(host.transform, false);
            beam = ahead.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new Color(1f, .92f, .80f);
            beam.range = Torch + 3;
            beam.spotAngle = TorchAngle;
            beam.innerSpotAngle = 34;
            beam.shadows = LightShadows.None;
            beam.enabled = false;
            beams = new MyriadBeams(host.transform);
        }

        private Light Bulb(string name, Color colour, float range)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(host.transform, false);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        /// <summary>黑里多出来的那个人。没有这点冷光，它站在哪儿都是一团黑。</summary>
        internal void Haunt(Vector3? at, bool snuffed)
        {
            stray.enabled = at.HasValue && level > .01f;
            if (!stray.enabled) return;
            stray.transform.position = at.Value + Vector3.up * 1.6f;
            // 门边那一下只有零点几秒，要亮一些，光圈收在脚边，别照成一盏灯。
            stray.range = snuffed ? 3.2f : 2.2f;
            stray.intensity = snuffed ? 8 : 30;
        }

        private static void Blacken(ColorParameter colour) { colour.Override(new Color(0, 0, 0, 1)); }

        /// <summary>灯亮得快，黑得慢。snuffed 是孤灯那一阵：黑幕已经另外收住了圈，手电和夜视都不顶用。</summary>
        internal void Tick(CharacterMainControl who, bool lit, bool snuffed)
        {
            level = Mathf.MoveTowards(level, lit ? 0 : 1, Time.deltaTime * (lit ? 2.2f : .55f));
            limitAim = !lit && Dark;
            if (who)
                foreach (var pair in seen)
                    if (pair.Value.Post != null && pair.Key && pair.Key == pair.Value.Post.AI)
                    {
                        CheckAim(pair.Value, who);
                        pair.Value.CheckedTarget = pair.Key.aimTarget;
                    }
            float ease = Mathf.SmoothStep(0, 1, level);
            var camera = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (camera)
            {
                int mask = camera.GetUniversalAdditionalCameraData().volumeLayerMask.value, layer = 0;
                while (layer < 31 && (mask >> layer & 1) == 0) ++layer;
                if (host.layer != layer) host.layer = layer;
            }
            float eyes = who ? Mathf.Clamp01(who.NightVisionAbility) : 0;
            volume.weight = ease * Mathf.Lerp(Shade, .5f, snuffed ? 0 : eyes);
            lamp.enabled = who && ease > .01f;
            beam.enabled = lamp.enabled && !snuffed && who.FlashLight;
            beams.Draw(ease);
            if (!who) return;
            if (beam.enabled)
            {
                var aim = who.CurrentAimDirection;
                aim.y = 0;
                beam.transform.position = who.transform.position + Vector3.up * 1.05f;
                if (aim.sqrMagnitude > .01f) beam.transform.rotation = Quaternion.LookRotation(aim.normalized + Vector3.down * .09f);
                beam.intensity = 42f * ease;
            }
            lamp.transform.position = who.transform.position + Vector3.up * 1.5f;
            lamp.intensity = 9f * ease;
            Reach(who, ease, eyes, snuffed);
        }

        private void Reach(CharacterMainControl who, float ease, float eyes, bool snuffed)
        {
            if (body != who.CharacterItem)
            {
                Release();
                body = who.CharacterItem;
                for (int i = 0; body && i < 3; ++i)
                {
                    stats[i] = body.GetStat(Names[i]);
                    if (stats[i] == null) continue;
                    extra[i] = new Modifier(ModifierType.Add, 0, true, Last, this);
                    stats[i].AddModifier(extra[i]);
                }
            }
            if (stats[0] == null || stats[1] == null || stats[2] == null) return;
            bool torch = who.FlashLight;
            float sense = Own(0), far = Own(1), angle = Own(2);
            float ring = Ring + Mathf.Max(0, sense - stats[0].BaseValue);
            float reach = Mathf.Max(torch ? Torch - Ring : 0, eyes * (Goggles - Ring));
            if (snuffed) { reach = 0; ring = Mathf.Max(ring, NightRing); }
            float share = Mathf.Clamp(far / Mathf.Max(1, stats[1].BaseValue), 0, 2);
            float front = ring + reach * share;
            float cone = torch && eyes < .6f ? angle * TorchAngle / Mathf.Max(1, stats[2].BaseValue) : angle;
            // 官方在夜里还会把这三项各乘一个系数。先除回来，白天黑夜看到的一样远。
            float used = Mathf.Clamp01(eyes + (torch ? .3f : 0));
            Set(0, sense, ring, TimeOfDayController.NightSenseRangeFactor, used, ease);
            Set(1, far, front, TimeOfDayController.NightViewDistanceFactor, used, ease);
            Set(2, angle, cone, TimeOfDayController.NightViewAngleFactor, used, ease);
        }

        private float Own(int i) { return stats[i].Value - extra[i].Value; }

        private void Set(int i, float own, float want, float night, float used, float ease)
        {
            want /= Mathf.Max(.2f, Mathf.Lerp(night, 1, used));
            float value = (want - own) * ease;
            if (Mathf.Abs(value - extra[i].Value) > .02f || ease <= 0 && extra[i].Value != 0) extra[i].Value = value;
        }

        private void Release()
        {
            for (int i = 0; i < 3; ++i)
            {
                if (extra[i] != null) extra[i].RemoveFromTarget();
                extra[i] = null;
                stats[i] = null;
            }
            body = null;
        }

        private sealed class Eyes
        {
            internal float Far, Angle, Set;
            internal MyriadRoster.Post Post;
            internal Transform Lost, CheckedTarget;
            internal bool Remember;
            internal Vector3 Last;
        }
        private bool limitAim;
        private readonly Dictionary<AICharacterController, Eyes> seen = new Dictionary<AICharacterController, Eyes>();
        private readonly List<AICharacterController> gone = new List<AICharacterController>();

        // 原版 sightDistance 只管发现目标。追逐时 Update 仍逐帧读取 aimTarget 的真位置。
        // 只松开枪口，保留 searchedEnemy、听觉与寻路。重见同一目标时再交还瞄准。
        private bool CheckAim(Eyes eyes, CharacterMainControl main)
        {
            var post = eyes.Post;
            var ai = post.AI;
            var actor = post.Actor;
            if (!ai || !actor || post.Away || post.Below || post.Dead || !ai.isActiveAndEnabled ||
                !main.mainDamageReceiver || !Team.IsEnemy(actor.Team, main.Team))
            {
                eyes.Lost = null;
                eyes.Remember = false;
                return false;
            }
            var target = ai.aimTarget;
            if ((!limitAim && !actor.GetGun()) ||
                (target ? !target.IsChildOf(main.transform) : ai.searchedEnemy != main.mainDamageReceiver))
            {
                eyes.Lost = null;
                eyes.Remember = false;
                return false;
            }
            float range = ai.sightDistance < Ring && ai.sightDistance != eyes.Set ? ai.sightDistance : eyes.Far;
            // 亮灯只恢复视距。原版行为树会在追踪时再次写入 aimTarget，
            // 即使没有暂存的目标，也要在瞄准、扣扳机和实际出弹时检查实墙与亮窗。
            bool visible = limitAim ? InReach(post, main, range) :
                MyriadWorld.LivePaper?.HasLine(post, main, true) != false;
            if (visible)
            {
                if (!target && eyes.Lost && eyes.Lost.IsChildOf(main.transform))
                {
                    ai.SetTarget(eyes.Lost);
                    actor.SetAimPoint(eyes.Lost.position + Vector3.up * .5f);
                }
                eyes.Lost = null;
                eyes.Remember = true;
                eyes.Last = main.mainDamageReceiver.transform.position + Vector3.up * .5f;
                return false;
            }
            // 亮处绕过墙后的重新发现交给原版。只保留暗处转出光束时的复瞄。
            if (!limitAim) eyes.Lost = null;
            if (target)
            {
                if (limitAim) eyes.Lost = target;
                ai.SetTarget(null);
                actor.SetAimPoint(eyes.Remember ? eyes.Last : actor.transform.position + actor.CurrentAimDirection * Ring);
            }
            return true;
        }

        // 守卫的行为树有时在本帧视野检查之后才写回瞄准对象。只复查新写入的目标，
        // 不重复扫描当前可见的敌人，也不动搜寻记忆和已经通过的纸影瞄准。
        internal void CheckRetargets()
        {
            var main = CharacterMainControl.Main;
            if (!main) return;
            foreach (var pair in seen)
            {
                var ai = pair.Key;
                var eyes = pair.Value;
                if (!ai || eyes.Post == null || ai != eyes.Post.AI) continue;
                var target = ai.aimTarget;
                if (target && target != eyes.CheckedTarget) CheckAim(eyes, main);
            }
        }

        private static bool InReach(MyriadRoster.Post post, CharacterMainControl main, float far)
        {
            var actor = post.Actor;
            var offset = main.transform.position - actor.transform.position;
            if (Mathf.Abs(offset.y) >= 6) return false;
            offset.y = 0;
            float distance = offset.sqrMagnitude;
            bool direct = distance <= Ring * Ring;
            if (!direct && actor.FlashLight && distance <= Torch * Torch)
            {
                var forward = actor.CurrentAimDirection;
                forward.y = 0;
                direct = Vector3.Dot(forward.normalized, offset.normalized) >= Mathf.Cos(TorchAngle * .5f * Mathf.Deg2Rad);
            }
            return MyriadWorld.LivePaper?.HasLine(post, main, direct && distance <= far * far) == true;
        }

        // 再查按键与实际发弹两刻，覆盖快速越界、半自动缓存和连发的下一发。
        internal bool LostAim(CharacterMainControl actor)
        {
            if (!actor || actor.IsMainCharacter) return false;
            var main = CharacterMainControl.Main;
            if (!main) return false;
            foreach (var pair in seen)
            {
                var post = pair.Value.Post;
                if (post != null && ReferenceEquals(post.Actor, actor) && post.AI == pair.Key)
                    return CheckAim(pair.Value, main);
            }
            return false;
        }

        /// <summary>敌人的眼睛跟玩家一样：黑里只看身边一圈，手电照着的往前看一截。灯亮了就还回去。</summary>
        internal void Dim(AICharacterController ai, CharacterMainControl who, Vector3 player)
        {
            if (!seen.TryGetValue(ai, out var eyes))
                seen.Add(ai, eyes = new Eyes { Far = ai.sightDistance, Angle = ai.sightAngle, Set = ai.sightDistance,
                    Post = MyriadRoster.GunGuard(ai) });
            if (ai.sightDistance != eyes.Set)
            {
                // 别处临时收了它的视力（比如野兽逃跑时），等那边还回来再管。
                if (ai.sightDistance < Ring) return;
                eyes.Far = Mathf.Max(eyes.Far, ai.sightDistance);
            }
            float far = eyes.Far, angle = eyes.Angle;
            if (Dark)
            {
                bool beam = who.FlashLight && (who.transform.position - player).sqrMagnitude > Ring * Ring;
                far = Mathf.Min(far, beam ? Torch : Ring);
                angle = beam ? TorchAngle : 360;
            }
            if (who.FlashLight && who.Health && !who.Health.IsDead) beams.Follow(who, player);
            ai.sightDistance = eyes.Set = far;
            ai.sightAngle = angle;
        }

        /// <summary>隔窗射击固定以手电的 14 米为上限。头目点亮室内只恢复正常视野。</summary>
        internal float Glimpse(AICharacterController ai)
        {
            float far = seen.TryGetValue(ai, out var eyes) ? eyes.Far : ai.sightDistance;
            return Mathf.Min(far, Torch);
        }

        internal void Forget()
        {
            beams.Clear();
            foreach (var pair in seen) if (!pair.Key) gone.Add(pair.Key);
            foreach (var ai in gone) seen.Remove(ai);
            gone.Clear();
        }

        /// <summary>每三个拿枪的守楼人里有一个在枪上装着手电。照得远，自己也藏不住；打倒了能捡走。</summary>
        internal static void Equip(CharacterMainControl actor, MyriadSlot slot)
        {
            if (slot.Id % 3 != 0 || slot.Post == MyriadPost.Named || slot.Post == MyriadPost.Turf ||
                slot.Post == MyriadPost.Puppet) return;
            var gun = actor.PrimWeaponSlot()?.Content;
            if (!gun || gun.Slots == null) return;
            Item torch = null;
            try
            {
                torch = ItemAssetsCollection.InstantiateSync(TorchItem);
                foreach (var place in gun.Slots)
                {
                    if (!torch || place.Content || !place.CanPlug(torch)) continue;
                    if (place.Plug(torch, out _)) torch = null;
                    break;
                }
            }
            finally { if (torch) torch.DestroyTree(); }
        }
        private const int TorchItem = 580; // 官方战术手电

        public void Dispose()
        {
            Release();
            foreach (var pair in seen)
                if (pair.Key) { pair.Key.sightDistance = pair.Value.Far; pair.Key.sightAngle = pair.Value.Angle; }
            seen.Clear();
            beams.Dispose();
            if (host) Object.Destroy(host);
            if (profile)
            {
                foreach (var part in profile.components) Object.Destroy(part);
                Object.Destroy(profile);
            }
        }
    }

    /// <summary>黑里看不见拿手电的人，只看得见他那束光在地上扫。照得远的，自己也藏不住。</summary>
    internal sealed class MyriadBeams : IDisposable
    {
        private const int Most = 6, Rows = 6, Cols = 9;
        // 12 米处保留一行柔光。避免最外两角三个零透明度顶点相连，
        // 在光束一侧切掉整块仍能照见人的地面。每束仍用原来九条遮挡射线。
        private static readonly float[] Along = { .03f, .16f, .42f, .72f, .86f, 1f };
        private static readonly float[] Fade = { .10f, .30f, .17f, .073f, .050f, 0f };
        private readonly BossRushGroundSheet sheet;
        private readonly List<CharacterMainControl> holders = new List<CharacterMainControl>(Most);
        private float next;

        internal MyriadBeams(Transform root)
        {
            sheet = new BossRushGroundSheet(root, "MyriadBeams",
                BossRushFxMaterials.Get(BossRushFxBlend.Additive, Texture2D.whiteTexture), Most, Rows, Cols, 9);
        }

        internal void Clear() { holders.Clear(); }

        internal void Follow(CharacterMainControl who, Vector3 player)
        {
            var d = who.transform.position - player;
            if (holders.Count < Most && who.gameObject.activeInHierarchy && Mathf.Abs(d.y) < 6 && d.sqrMagnitude < 34*34) holders.Add(who);
        }

        internal void Draw(float ease)
        {
            if (holders.Count == 0 || ease < .02f) { sheet.Shown = false; return; }
            if (Time.time < next) return;
            next = Time.time + .04f;
            for (int k = 0; k < Most; ++k)
            {
                var who = k < holders.Count ? holders[k] : null;
                int first = k * Rows * Cols;
                if (!who || !who.gameObject.activeInHierarchy)
                {
                    for (int i = 0; i < Rows * Cols; ++i) { sheet.Points[first+i] = sheet.Points[0]; sheet.Tints[first+i] = Color.clear; }
                    continue;
                }
                var aim = who.CurrentAimDirection;
                aim.y = 0;
                aim = aim.sqrMagnitude > .01f ? aim.normalized : who.transform.forward;
                var from = who.transform.position + Vector3.up * .06f;
                for (int c = 0; c < Cols; ++c)
                {
                    float turn = c * 2f / (Cols - 1) - 1;
                    var way = Quaternion.Euler(0, turn * MyriadSight.TorchAngle * .5f, 0) * aim;
                    // 光停在墙上，不从隔壁漏过来。
                    float reach = Physics.Raycast(from + Vector3.up * .9f, way, out var wall, MyriadSight.Torch, 1 << 6,
                        QueryTriggerInteraction.Ignore) ? wall.distance : MyriadSight.Torch;
                    float side = 1 - turn * turn;
                    for (int r = 0; r < Rows; ++r)
                    {
                        int i = first + r * Cols + c;
                        float far = Along[r] * MyriadSight.Torch;
                        sheet.Points[i] = from + way * Mathf.Min(far, reach);
                        sheet.Tints[i] = new Color(1f, .74f, .42f, Fade[r] * side * ease);
                    }
                }
            }
            sheet.Reshape();
            sheet.Recolor();
            sheet.Shown = true;
        }

        public void Dispose() { sheet.Dispose(); }
    }

    internal sealed partial class MyriadRoster
    {
        internal static Post GunGuard(AICharacterController ai)
        {
            if (current == null || current.closed || !current.known.TryGetValue(ai, out var post) ||
                post.Slot.Post == MyriadPost.Named || post.Slot.Post == MyriadPost.Turf) return null;
            return post;
        }
    }

    internal sealed partial class MyriadWorld
    {
        internal MyriadSight Sight { get; private set; }
        private readonly List<AICharacterController> watchers = new List<AICharacterController>(32);
        private float nextWatch, brightUntil;

        private void TickSight(Vector3 p)
        {
            var who = CharacterMainControl.Main;
            // 头一回进楼先让人看清这片檐，看完了灯才暗下去。
            bool vista = vistaArm || First && !vistaPlayed;
            if (Sight == null) Sight = new MyriadSight(Root, vista ? 0 : 1);
            float now = Time.time;
            if (now >= nextWatch)
            {
                nextWatch = now + .2f;
                if (ChiefHere(p)) brightUntil = now + 5;
                watchers.Clear();
                Tenants.CollectEyes(watchers);
                Sight.Forget();
                foreach (var ai in watchers)
                {
                    var actor = ai.CharacterMainControl;
                    if (!actor || !Team.IsEnemy(actor.Team, Teams.player)) continue;
                    if (actor.characterPreset && actor.characterPreset.isBoss && actor.gameObject.activeInHierarchy && who &&
                        ai.searchedEnemy && ai.searchedEnemy == who.mainDamageReceiver && Near(actor, p, 23)) brightUntil = now + 5;
                    Sight.Dim(ai, actor, p);
                }
            }
            // 撬缝到告别期间一直压住随机惊吓。赶往矮门和离开战层时，照明随附近的头目走。
            bool lit = vista || now < brightUntil || TellingEnding || mercyPending || mercyTalking ||
                HoldingKeeper || doorQuiet != null || stageQuiet != null;
            bool was = Sight.Dark;
            bool snuffed = night != null && night.Until > 0 && !night.Soft;
            Sight.Tick(who, lit, snuffed);
            Sight.Haunt(night != null && (night.Echo != null || night.Doll) ? night.EchoAt : peripheral?.Figure, snuffed);
            if (was != Sight.Dark)
            {
                sounds.Whisper(was ? "D16" : "P14", p, was ? .55f : .4f);
                nextWatch = 0;
            }
            if (Sight.Level > 0 && Sight.Level < 1) RefreshHaze();
        }

        private static bool Near(CharacterMainControl actor, Vector3 p, float metres)
        {
            var d = actor.transform.position - p;
            return Mathf.Abs(d.y) < 6 && d.x*d.x + d.z*d.z < metres*metres;
        }

        // 头目和你在一间屋里，或者已经冲你来了，灯才亮。隔壁听得见曲子，看不见人。
        private bool ChiefHere(Vector3 p)
        {
            if (sounds.InBattle && Current == MyriadDeck.Tower) return true;
            // 完整你单独追击，不在常规头目表里。收桥后用他实际落地的楼层。
            if (Current == FightDeck && !Traveling && !InCloset)
            {
                var rival = WholeShadow(false);
                if (rival && Near(rival, p, 23)) return true;
            }
            var home = Find(Current, p);
            foreach (var d in duels.Values)
            {
                if (d.Post.Slot.Chief == MyriadChief.None || !ActivePost(d.Post) || !Near(d.Actor, p, 23)) continue;
                if (d.Tell.Pending || d.Triggered || home != null && Find(Current, d.Actor.transform.position) == home) return true;
            }
            return false;
        }

        private void DisposeSight()
        {
            Sight?.Dispose();
            Sight = null;
            watchers.Clear();
        }
    }
}
