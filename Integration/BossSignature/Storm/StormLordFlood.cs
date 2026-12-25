// ============================================================================
// StormLordFlood.cs - 暴洪：岚君扑在地上，砸起水柱和一圈留有缺口的洪峰；浪推出去，它绕到外面从那道缺口里撞进来，原地再砸一圈。
//   站在缺口里不动会被撞，让开了不回来会被第二圈卷走：进缺口、让过龙头、再踏回缺口。
// ============================================================================

using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordFlood : StormLordMove
    {
        private const int Sectors = 44, Samples = Sectors + 1, GroundRows = 8, GroundBudget = 14;
        private const int ColumnSides = 24, ColumnRows = 8, Crest = 6;
        // 顺着浪的剖面量过去，每一排离后脚多少米
        private static readonly float[] Slope = { 0f, 1.15f, 2.3f, 3.6f, 5f, 6.4f, 7.5f, 8.2f, 9.2f, 10.4f, 11.3f };
        private const float WaveHeight = 3.6f, ColumnSeconds = 0.78f, DiveSeconds = 0.46f;
        private const float GroundReach = StormLordRules.FloodRadius + StormLordRules.FloodHalf;
        private const float WaveSeconds = (StormLordRules.FloodRadius - StormLordRules.FloodInner) / StormLordRules.FloodSpeed;
        private static readonly float[] Depth = { -5f, -3.9f, -2.9f, -1.9f, -1.15f, -0.62f, 0.01f, 0.54f, 0.4f, 0.67f, 0.85f };
        private static readonly float[] Height = { 0.02f, 0.03f, 0.08f, 0.18f, 0.35f, 0.73f, 1f, 0.89f, 0.69f, 0.31f, 0.02f };
        private static readonly Color Turquoise = new Color(0.58f, 0.95f, 1f);
        private static readonly Color FoamWhite = new Color(0.83f, 0.93f, 0.94f);
        private static readonly Vector3[] ColumnDirections = Directions(ColumnSides, 0f, 360f);

        private readonly Vector3[] directions = new Vector3[Samples], crestAt = new Vector3[Samples];
        private readonly float[] ground = new float[Samples * GroundRows];
        private readonly Vector3[] waveAt = new Vector3[Samples * Depth.Length], columnAt = new Vector3[(ColumnSides + 1) * ColumnRows];
        private readonly Color32[] waveColor = new Color32[Samples * Depth.Length], columnColor = new Color32[(ColumnSides + 1) * ColumnRows];
        private readonly LineRenderer[] margins = new LineRenderer[2];
        private readonly SpriteRenderer[] tips = new SpriteRenderer[2];
        private Mesh wave, column;
        private StormLordPane waveView, columnView;
        private StormLordGround crater, danger;
        private StormLordTrace lane;
        private readonly StormLordWall[] split = new StormLordWall[2];
        private ParticleSystem spray, foam, whitewater, mist;
        private Light splashLight;
        private Vector3 center, gap;
        private int groundRead, nextFoam;
        private float swell;   // 量过的地，最高的比圆心高多少
        private bool locked, finished, again, rushing, laid;
        private float foamDebt, ringAt, rushed = -1f;
        private Vector3 rush;   // 从砸点指向它冲进来的那个道口

        protected override bool Rolling { get { return Landed && !finished; } }

        protected override void Build()
        {
            Fx.Closing = ReleaseMeshes;
            wave = Surface("FloodWater", Sectors, Depth.Length, waveAt, waveColor, 4, 1.45f, Slope, out waveView);
            column = Surface("FloodColumn", ColumnSides, ColumnRows, columnAt, columnColor, 5, 0.6f, null, out columnView);
            columnView.Block.SetVector(StormLordPaints.ScrollId, new Vector4(0.05f, -1.6f, 0f, 0f));
            danger = new StormLordGround(Root, BossSignatureFx.Cinnabar * 1.3f, BossSignatureFx.Ember * 1.6f);
            crater = new StormLordGround(Root, BossSignatureFx.Cinnabar * 1.6f, BossSignatureFx.GoldWhite * 1.4f, 1);
            lane = new StormLordTrace(Root, StormLord.Ink, 2);
            for (int i = 0; i < split.Length; i++) split[i] = new StormLordWall(Root, StormLordLook.Dust(3f, 0.1f), 5);
            for (int i = 0; i < margins.Length; i++)
            {
                margins[i] = Line("FloodGap", 0.13f, 7, GroundRows);
                tips[i] = BossSignatureFx.Board(Root, "FloodGapCrest", BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                if (tips[i] != null) tips[i].sortingOrder = 8;
            }
            spray = StormFx.Splash(Root, StormLord.Ink, 130);
            foam = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 180, 1.25f, 0.065f);
            whitewater = BossSignatureFx.Hand(Root, "Whitewater", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha,
                BossRushFxKit.GainSoft, 108, BossSignatureFx.A(FoamWhite, 0.55f), 0.04f, 1.7f, 45f);
            if (whitewater != null)
            {
                ParticleSystem.MainModule main = whitewater.main;
                main.gravityModifier = 1.65f;
                whitewater.GetComponent<ParticleSystemRenderer>().sortingOrder = 6;
            }
            mist = StormFx.Puffs(Root, "FloodMist", FoamWhite, 0.39f, 1.65f, 72, 4);
            splashLight = BossSignatureFx.Lamp(Root, Vector3.up * 1.3f, Turquoise, 10f);
        }

        protected override IEnumerator Run()
        {
            Come(StormLordRules.FloodAhead + 2f, 7.3f, StormLordRules.FloodLock);
            L.Roar(0.72f);
            while (Age < StormLordRules.FloodLock)
            {
                center = L.Floor(L.PlayerAt + L.Up * StormLordRules.FloodAhead);
                Stay(Vector3.zero);
                Gather();
                yield return null;
            }

            Lock();
            Vector3 away = StormBossActor.Flat(center - L.PlayerAt);
            away = away.sqrMagnitude > 0.1f ? away.normalized : L.Up;
            Vector3 high = center + away * 4.7f + Vector3.up * 8.3f;
            float diveAt = StormLordRules.FloodImpact - DiveSeconds;
            while (Age < diveAt)
            {
                ReadGround();
                L.Hover(high, 0.17f);
                Gather();
                yield return null;
            }

            Vector3 joint = center + away * 2.6f + Vector3.up * 1.25f;
            var dive = L.Route(Vector3.Lerp(high, joint, 0.38f) + away * 1.2f, joint);
            L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt);
            while (Age < StormLordRules.FloodImpact)
            {
                ReadGround();
                float k = BossSignatureFx.EaseIn((Age - diveAt) / DiveSeconds);
                L.Fly(dive, dive.Total * k);
                L.Look(center + Vector3.up * 0.4f, 0.07f);
                L.Wings(1f - 0.68f * k, 26f + 24f * k, 9f, 1.25f, 17f, 0.12f);
                L.Arena.Pull(1f);
                yield return null;
            }

            L.Carry(joint);
            Land();
            Crash();

            // 从浪头上翻出去，绕到缺口外面掉头，顺着缺口撞进来，在正中竖起来再砸一次
            Vector3 y = Vector3.up, aside = StormFx.Side(gap), second = joint;
            aside *= Vector3.Dot(aside, away) >= 0f ? 1f : -1f;
            // 刚砸下去头还朝着地，不能接着原来的朝向画
            var path = new StormLordPath(joint, center + aside * 5.5f + y * 6.5f, center + gap * 9f + aside * 8.5f + y * 7f);
            float outside = 0f, inside = 0f, pace = 1f;
            bool bitten = false;
            while (Since < StormLordChain.AgainAt)
            {
                ReadGround();
                Ring();
                float t = Since, front = StormLordChain.RushFront(t), was = StormLordChain.RushFront(t - L.Dt);
                float over = StormLordChain.RushAt + StormLordChain.RushFar / StormLordChain.RushSpeed;
                if (t < StormLordChain.RushWarn)
                {
                    float k = t / StormLordChain.RushWarn;
                    L.Fly(path, 5.5f * k * k);
                    L.Wings(1f, 20f * k, 0f, 1.5f, 20f, 0.12f);
                }
                else if (t < StormLordChain.RushAt)
                {
                    if (outside <= 0f)
                    {
                        Aimed();
                        Vector3 mouth = center + rush * (StormLordChain.RushFar + Snout);
                        mouth.y = L.Floor(mouth).y;
                        second = center - rush * 1.4f + y * 1.25f;
                        path = L.Route(center + rush * 13f + aside * 8f + y * 6.5f, mouth + rush * 1.5f + aside * 3f + y * 3.6f, mouth + y * Low,
                            center + rush * Snout + y * Low, center - rush * 3.4f + y * 4.6f, center - rush * 3f + y * 7.6f, second);
                        outside = path.RunTo(4);
                        inside = path.RunTo(5);
                        pace = Mathf.Clamp(L.Speed * (StormLordChain.RushAt - t) / outside, 0.4f, 1f);
                    }
                    // 到道口时的速度正好接上冲进来的速度
                    float k = (t - StormLordChain.RushWarn) / (StormLordChain.RushAt - StormLordChain.RushWarn);
                    L.Fly(path, Mathf.Lerp(outside * (pace * k + (1f - pace) * k * k), outside - StormLordChain.RushSpeed * (StormLordChain.RushAt - t), Mathf.Clamp01(k * 4f - 3f)));
                    L.Wings(1f, 34f * k, 0f, 1.5f, 18f * (1f - 0.7f * k), 0.12f);
                }
                else if (t < over)
                {
                    if (!rushing)
                    {
                        rushing = true;
                        L.Sound.Follow(StormCue.Growl, () => L.Body.HeadAt);
                        L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt);
                        DragonKingFxShared.Shake(L.PlayerAt + rush * 3f, 1f);
                        StormLordBurst.Shock(L, L.Body.HeadAt, -rush, 7f, 0.5f, 0.07f, 0.8f);
                    }
                    L.Fly(path, outside + (inside - outside) * (t - StormLordChain.RushAt) / (over - StormLordChain.RushAt));
                    L.Body.Jaw = 1.1f;
                    L.Wings(0.5f, 48f, 0f, 0.6f, 5f, 0.08f);
                    float along, across;
                    Where(center + rush * StormLordChain.RushFar, -rush, out along, out across);
                    if (!bitten && StormLordRules.Swept(along, across, StormLordChain.RushHalf, StormLordChain.RushFar - was - 1.2f, StormLordChain.RushFar - front)
                        && L.Hit(StormLordRules.Damage, L.PlayerAt + rush * 3f))
                    {
                        // 撞上了就被顶着往里推：第二圈马上从里头砸开
                        bitten = true;
                        BossSignatureStrike.Push(CharacterMainControl.Main, L.PlayerAt + rush * 3f, 9f);
                    }
                }
                else
                {
                    if (rushed < 0f) { rushed = Since; rushing = false; }
                    float k = (t - over) / (StormLordChain.AgainAt - over);
                    L.Fly(path, Mathf.Lerp(inside, path.Total, k * k * (0.45f + 0.55f * k) + k * (1f - k) * 0.95f));
                    L.Look(center + y * 0.4f, 0.1f);
                    L.Wings(1f - 0.6f * k, 20f, -10f * (1f - k), 1.4f, 20f, 0.1f);
                }
                L.Arena.Pull(1f);
                yield return null;
            }

            L.Carry(second);
            again = true;
            ringAt = Since;
            Crash();
            Vector3 peel = center - rush * 9f + aside * 7f + y * 7.8f;
            while (Since - ringAt < WaveSeconds + StormLordRules.FloodFade)
            {
                ReadGround();
                Ring();
                float lift = BossSignatureFx.Smooth((Since - ringAt - 0.12f) / 1.05f);
                L.Carry(Vector3.Lerp(second, peel, lift));
                L.Look(Vector3.Lerp(center, peel + aside * 5f, lift), 0.15f);
                L.Wings(Mathf.Lerp(0.36f, 1f, lift), 32f * (1f - lift), 0f, 1.2f, 21f, 0.16f);
                L.Arena.Pull(0.96f);
                yield return null;
            }
            finished = true;
            Close(0.3f);
        }

        /// <summary>冲进来时颈口离地多高；嘴在颈口前面几米。</summary>
        private const float Low = 1.7f, Snout = 3f;
        private bool struck;
        private float before;
        private Vector3 previous;

        /// <summary>道亮起来：从哪个方向冲进来，这一刻定死。</summary>
        private void Aimed()
        {
            Vector3 to = StormBossActor.Flat(Aim(StormLordChain.RushLead) - center);
            rush = Quaternion.AngleAxis(StormLordChain.RushAim(Vector3.Dot(to, gap), Vector3.Dot(to, StormFx.Side(gap))), Vector3.up) * gap;
            L.Sound.Tell(StormCue.TellDive, center + rush * StormLordChain.RushFar, StormLordChain.RushAt - StormLordChain.RushWarn);
        }

        /// <summary>砸下去：正中那一圈当场挨，浪从里往外推。</summary>
        private void Crash()
        {
            Impact();
            struck = PlayerFrom(center) <= StormLordRules.FloodInner && Mathf.Abs(L.PlayerAt.y - center.y) < 2.2f
                && !Blocked(L.PlayerAt - center) && L.Hit(StormLordRules.Damage, center);
            before = StormLordRules.FloodInner;
            previous = L.PlayerAt;
        }

        /// <summary>这一圈浪这一帧推到哪、扫没扫到人。</summary>
        private void Ring()
        {
            float front = StormLordRules.FloodFront(Since - ringAt);
            if (!struck && before < StormLordRules.FloodRadius) struck = Sweep(before, front, previous);
            previous = L.PlayerAt;
            before = front;
        }

        private void Gather()
        {
            L.Look(center, 0.12f);
            L.Wings(0.95f, 12f, -12f, 1f, 21f, 0.12f);
            L.Arena.Pull(0.94f);
        }

        private void Lock()
        {
            locked = true;
            if (Root != null) Root.position = center;
            Vector3 toPlayer = StormBossActor.Flat(L.PlayerAt - center);
            float distance = toPlayer.magnitude;
            Vector3 toward = distance > 0.2f ? toPlayer / distance : -L.Up;
            Quaternion left = Quaternion.Euler(0f, -StormLordRules.FloodGapOffset, 0f), right = Quaternion.Euler(0f, StormLordRules.FloodGapOffset, 0f);
            Vector3 a = left * toward, b = right * toward;
            if (Vector3.Dot(L.PlayerVelocity, a - b) < 0f) { Vector3 swap = a; a = b; b = swap; }
            Vector3 chest = L.PlayerAt + Vector3.up * 0.85f;
            gap = ClearLane(chest, a, distance) ? a : ClearLane(chest, b, distance) ? b : toward;

            Quaternion turn = Quaternion.LookRotation(gap);
            float sweep = 360f - StormLordRules.FloodGapHalf * 2f;
            for (int i = 0; i < Samples; i++) directions[i] = turn * StormFx.Dir(StormLordRules.FloodGapHalf + sweep * i / Sectors);
            L.Sound.Play(StormCue.TellWave, center);
        }

        private bool ClearLane(Vector3 chest, Vector3 toward, float distance)
        {
            // 选逃生方向时要算上已落稳的大件，龙自身量活动空间时会忽略它们。
            Vector3 feet = L.PlayerAt;
            Vector3 path = StormBossActor.Flat(center + toward * distance - chest);
            int walls = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.halfObsticleLayer.value;
            if (Physics.SphereCast(chest, 0.34f, path.normalized, out _, path.magnitude, walls, QueryTriggerInteraction.Ignore)) return false;
            return Mathf.Abs(L.Floor(feet + path * 0.5f).y - feet.y) < 1.4f && Mathf.Abs(L.Floor(feet + path).y - feet.y) < 1.4f;
        }

        private void ReadGround()
        {
            // 按半径从近到远找地，固定单帧预算。低帧时还没量到的远处先沿用最近一圈。
            int budget = Mathf.Min(groundRead + GroundBudget, ground.Length);
            for (; groundRead < budget; groundRead++)
            {
                int ray = groundRead % Samples;
                float radius = GroundReach * (groundRead / Samples + 1) / GroundRows;
                ground[groundRead] = L.Floor(center + directions[ray] * radius).y - center.y;
                swell = Mathf.Max(swell, ground[groundRead]);
            }
        }

        /// <summary>红圈盖到量过的最高处再多一点就够：盖高了，站在圈里的人和趴下来的龙都会被画成红的。</summary>
        private float Cover { get { return Mathf.Min(swell + 0.3f, 1.9f); } }

        private float Ground(int ray, float radius)
        {
            float ring = Mathf.Clamp(radius * GroundRows / GroundReach, 0f, GroundRows);
            int row = Mathf.Min(Mathf.FloorToInt(ring), GroundRows - 1);
            int index = row * Samples + ray;
            float near = 0f;
            int measured = index - Samples;
            while (measured >= groundRead) measured -= Samples;
            if (measured >= 0) near = ground[measured];
            return index < groundRead ? Mathf.Lerp(near, ground[index], ring - row) : near;
        }

        private bool Sweep(float before, float front, Vector3 previous)
        {
            float t = StormLordRules.WaveContact(before, front, StormBossActor.Flat(previous - center).magnitude, PlayerFrom(center), StormLordRules.FloodHalf);
            if (t < 0f) return false;
            Vector3 contact = Vector3.Lerp(previous, L.PlayerAt, t) - center;
            Vector3 d = StormBossActor.Flat(contact);
            float range = d.magnitude;
            Vector3 radial = range > 0.01f ? d / range : gap;
            if (StormLordRules.FloodGap(Vector3.Dot(radial, gap))) return false;
            float angle = Vector3.SignedAngle(gap, radial, Vector3.up);
            if (angle < 0f) angle += 360f;
            int ray = Mathf.Clamp(Mathf.RoundToInt((angle - StormLordRules.FloodGapHalf) * Sectors / (360f - 2f * StormLordRules.FloodGapHalf)), 0, Sectors);
            float rise = contact.y - Ground(ray, range);
            if (rise > WaveHeight + 0.65f || rise < -2.2f || Blocked(contact)) return false;
            if (!L.Hit(StormLordRules.Damage, L.PlayerAt - radial * 2f)) return false;
            BossSignatureStrike.Push(CharacterMainControl.Main, center, 8.5f);
            return true;
        }

        private bool Blocked(Vector3 fromCenter)
        {
            Vector3 d = StormBossActor.Flat(fromCenter);
            return d.sqrMagnitude > 0.16f && L.Wall(center + fromCenter + Vector3.up * 1.1f, -d.normalized, d.magnitude);
        }

        private void Impact()
        {
            // 灰和水沫都不往缺口里喷：那一扇是安全的，得看得见
            StormLordBurst.Slam(L, center, StormLordRules.FloodInner * 1.6f, 1.9f, StormCue.Flood, gap, StormLordRules.FloodGapHalf);
            StormFx.Ring(mist, center, 0.85f, 15, 4.6f, 1.9f, 2.1f, 0.77f, 0.35f, gap, Mathf.Cos(StormLordRules.FloodGapHalf * Mathf.Deg2Rad));
            for (int i = 0; i < 62; i++)
            {
                Vector3 outwards = StormFx.AnyDir();
                if (StormLordRules.FloodGap(Vector3.Dot(outwards, gap))) continue;
                Vector3 p = center + outwards * StormFx.Rnd(0.2f, 1.6f) + Vector3.up * 0.4f;
                Vector3 velocity = outwards * StormFx.Rnd(2.5f, 9f) + Vector3.up * StormFx.Rnd(4.5f, 14f);
                BossSignatureFx.Put(foam, p, velocity, StormFx.Rnd(0.12f, 0.27f), StormFx.Rnd(0.34f, 0.81f));
                if (i < 30) BossSignatureFx.Put(whitewater, p, velocity * 0.74f, StormFx.Rnd(0.65f, 1.45f), StormFx.Rnd(0.39f, 0.68f));
                if (i < 20) StormFx.Lay(spray, p, velocity * 0.58f, StormFx.Rnd(0.55f, 1.4f), StormFx.Rnd(0.55f, 0.85f));
            }
        }

        protected override void Draw(float dt)
        {
            // 整片都会被水扫过，只有缺口那一扇不会：红光推到边，它就砸下来
            bool warned = Landed && !again && Since >= StormLordChain.AgainWarn;
            float shown = Landed ? Since - StormLordChain.AgainWarn : Age;
            float due = BossSignatureFx.Smooth(shown / (Landed ? StormLordChain.AgainAt - StormLordChain.AgainWarn : StormLordRules.FloodImpact));
            if (Landed && !warned) crater.Off();
            else
            {
                crater.Disc(center, StormLordRules.FloodInner);
                L.Body.Charge = due;
                crater.Show(due, 0.8f, 0.6f + 0.6f * due, 0.7f + 0.4f * due, 0f, Mathf.Clamp01(shown / 0.3f));
            }
            if (!locked) return;
            Rush(dt);
            if (!Landed || warned)
            {
                float k = warned ? due : BossSignatureFx.Smooth((Age - StormLordRules.FloodLock) / (StormLordRules.FloodImpact - StormLordRules.FloodLock));
                danger.Ring(center, StormLordRules.FloodRadius, StormLordRules.FloodInner, Cover);
                danger.Gap(gap, StormLordRules.FloodGapHalf);
                danger.Show(k, 0.5f, 0.35f + 0.65f * k, 0.55f + 0.35f * k, 0f, Mathf.Clamp01(k * 5f));
                MarkGap(8.7f, 0.44f + 0.45f * k, false);
                if (splashLight != null) splashLight.intensity = k * 0.9f;
                if (!Landed) return;
                DrawWave(Since, StormLordRules.FloodRadius, 1f - BossSignatureFx.Smooth((Since - WaveSeconds + 0.22f) / (StormLordRules.FloodFade + 0.22f)));
                columnView.Show(0f);
                return;
            }
            float time = Since - ringAt, front = StormLordRules.FloodFront(time);
            float present = 1f - BossSignatureFx.Smooth((time - WaveSeconds + 0.22f) / (StormLordRules.FloodFade + 0.22f));
            DrawWave(time, front, present);
            // 浪推到哪，哪以外还是红的
            float ahead = Mathf.Min(StormLordRules.FloodRadius - 0.2f, front + StormLordRules.FloodHalf);
            danger.Ring(center, StormLordRules.FloodRadius, ahead, Cover);
            danger.Show(1.2f, 0.4f, 0.55f, 0.3f, 0f, present * (1f - BossSignatureFx.Smooth((front - StormLordRules.FloodRadius + 5f) / 5f)));
            MarkGap(front, present, true);
            DrawColumn(time);
            ShedFoam(dt, present);
        }

        /// <summary>龙头要冲进来的那条道：亮到它冲过去为止，冲到哪收到哪；水和灰从道的两边被劈开。</summary>
        private void Rush(float dt)
        {
            if (!Landed) return;
            float t = Since, front = StormLordChain.RushFront(t), k = Mathf.Clamp01((t - StormLordChain.RushWarn) / (StormLordChain.RushAt - StormLordChain.RushWarn));
            if (rushed >= 0f || again) lane.Fade(dt);
            else if (k > 0f && rush != Vector3.zero)
            {
                if (!laid || rushing) { laid = true; lane.Lay(L, center + rush * front, -rush, Mathf.Max(0.1f, front)); }
                lane.Show(1f, StormLordChain.RushHalf, 0.85f, 0.4f + 0.6f * k, 0.5f + 0.5f * k, dt, rushing ? 1.2f : k);
            }
            float since = t - StormLordChain.RushAt, level = since < 0f ? 0f : Mathf.Clamp01(since / 0.08f) * (1f - BossSignatureFx.Smooth((since - 0.45f) / 0.5f));
            for (int i = 0; i < split.Length; i++)
            {
                if (level <= 0f) { split[i].Off(); continue; }
                Vector3 off = StormFx.Side(rush) * (i == 0 ? 1f : -1f);
                split[i].Show(center + rush * front + off, center + rush * StormLordChain.RushFar + off * 1.6f, 2.6f * (1f - 0.5f * Mathf.Clamp01(since)), off * (1f + 1.6f * since), 0.8f * level);
            }
        }

        private Vector3 Base(int ray, float radius)
        {
            return directions[ray] * radius + Vector3.up * (Ground(ray, radius) + ArenaTrialsFx.GroundLift);
        }

        private void DrawWave(float time, float front, float present)
        {
            if (wave == null) return;
            if (present <= 0f) { waveView.Show(0f); return; }
            float lift = WaveHeight * Mathf.Lerp(0.42f, 1f, BossSignatureFx.EaseOut(time / 0.32f)) * present;
            for (int s = 0; s < Samples; s++)
            {
                float crestPhase = s * 0.63f - time * 7.6f;
                float shear = Mathf.Sin(s * 1.22f + time * 8.3f) * 0.16f + Mathf.Sin(s * 1.95f - time * 9.4f) * 0.07f;
                float billow = 0.83f + 0.27f * Mathf.Sin(crestPhase) + shear;
                float shoulder = BossSignatureFx.Smooth(Mathf.Min(s, Sectors - s) / 4f);
                float broken = Mathf.Lerp(0.45f, 1f, shoulder);
                int index = s * Depth.Length;
                for (int j = 0; j < Depth.Length; j++)
                {
                    float curl = Mathf.Sin(crestPhase - j * 0.85f), tall = Height[j];
                    float radius = Mathf.Max(0.12f, front + Depth[j] + curl * (0.34f + 0.2f * tall) + shear * 0.5f);
                    Vector3 p = Base(s, radius);
                    p.y += lift * tall * Mathf.Max(0.15f, billow + curl * 0.16f) * broken;
                    waveAt[index + j] = p;
                    // 浪脊薄、透光、挂着沫；浪头往下翻的那一面也带沫，后背是深水
                    float glint = Mathf.Max(0f, Mathf.Sin(crestPhase * 1.76f + j * 1.51f) + shear), foamy = Mathf.Clamp01((j >= Crest ? 0.95f - 0.12f * (j - Crest) : 0.25f + 0.65f * tall * tall) - 0.25f + 0.35f * glint);
                    float shown = j == 0 || j == Depth.Length - 1 ? 0f : j == 1 ? 0.55f : 1f;
                    waveColor[index + j] = new Color(foamy, Mathf.Clamp01(tall * tall + 0.15f * glint), 1f, shown * present * Mathf.Lerp(0.06f, 1f, shoulder));
                }
                crestAt[s] = center + waveAt[index + Crest];
            }
            wave.vertices = waveAt;
            wave.colors32 = waveColor;
            wave.RecalculateNormals();
            waveView.Show(1f);
        }

        private void MarkGap(float front, float visible, bool lifted)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            for (int side = 0; side < 2; side++)
            {
                int ray = side == 0 ? 0 : Sectors;
                LineRenderer line = margins[side];
                float reach = Mathf.Min(StormLordRules.FloodRadius, front + (lifted ? 2.5f : 0f));
                for (int p = 0; line != null && p < GroundRows; p++)
                {
                    float r = Mathf.Lerp(StormLordRules.FloodInner, Mathf.Max(StormLordRules.FloodInner, reach), p / (float)(GroundRows - 1));
                    line.SetPosition(p, center + Base(ray, r) + Vector3.up * 0.04f);
                }
                ArenaTrialsFx.Tint(line, Turquoise, visible * (lifted ? 0.53f : 0.92f));
                SpriteRenderer tip = tips[side];
                if (tip == null) continue;
                tip.transform.position = lifted ? crestAt[ray] + Vector3.up * 0.16f : center + Base(ray, reach) + Vector3.up * 0.14f;
                BossSignatureFx.Face(tip, view, lifted ? 1.55f : 0.9f, lifted ? 1f : 0.65f, Turquoise, visible * 0.35f);
            }
        }

        private void DrawColumn(float time)
        {
            float rise = BossSignatureFx.EaseOut(time / 0.23f);
            float settle = 1f - BossSignatureFx.Smooth((time - 0.21f) / (ColumnSeconds - 0.21f));
            if (splashLight != null) splashLight.intensity = 3.1f * settle * settle;
            if (column == null) return;
            if (settle <= 0f) { columnView.Show(0f); return; }
            for (int s = 0; s <= ColumnSides; s++)
            {
                float angle = s * 2f * Mathf.PI / ColumnSides;
                float rag = Mathf.Sin(angle * 5f - time * 12.5f) * 0.68f + Mathf.Cos(angle * 8f + time * 9f) * 0.34f;
                for (int j = 0; j < ColumnRows; j++)
                {
                    float k = j / (float)(ColumnRows - 1);
                    float flare = k * k * k;
                    float width = (0.64f + flare * (1.65f + rag * 0.88f) + (1f - settle) * k) * (0.68f + 0.83f * rise);
                    float y = 0.04f + rise * (k * 6.5f + rag * k * k * 2.2f - flare * (1f - settle) * 2.8f) * (0.36f + settle * 0.64f);
                    int index = s * ColumnRows + j;
                    columnAt[index] = ColumnDirections[s] * width + StormFx.Side(gap) * (flare * 1.15f * rise) + Vector3.up * y;
                    float alpha = settle * Mathf.Clamp01(j == 0 ? 0f : 1.3f - k * k * 1.1f + 0.3f * rag * k);
                    columnColor[index] = new Color(Mathf.Clamp01(0.25f + 0.6f * k + 0.3f * rag), k, 1f, alpha);
                }
            }
            column.vertices = columnAt;
            column.colors32 = columnColor;
            column.RecalculateNormals();
            columnView.Show(1f);
        }

        private void ShedFoam(float dt, float level)
        {
            foamDebt = Mathf.Min(11f, foamDebt + 146f * dt * level);
            while (foamDebt >= 1f)
            {
                foamDebt -= 1f;
                int ray = nextFoam;
                nextFoam = (nextFoam + 17) % Samples;
                Vector3 d = directions[ray], p = crestAt[ray], side = StormFx.Side(d);
                bool tip = ray < 4 || ray > Sectors - 4;
                Vector3 velocity = d * StormFx.Rnd(2.7f, tip ? 5.4f : 7.9f) + Vector3.up * StormFx.Rnd(1.1f, 5.3f);
                BossSignatureFx.Put(foam, p + side * StormFx.Rnd(-0.15f, 0.15f), velocity, StormFx.Rnd(0.105f, 0.25f), StormFx.Rnd(0.28f, 0.63f));
                if (tip || ray % 3 != 0)
                    BossSignatureFx.Put(whitewater, p - d * 0.22f, velocity * 0.79f, StormFx.Rnd(0.54f, 1.4f), StormFx.Rnd(0.34f, 0.61f));
                if (ray % 4 == 0)
                    StormFx.Lay(mist, p - d * 0.66f - Vector3.up * 0.47f, velocity * 0.52f, StormFx.Rnd(0.8f, 1.47f), StormFx.Rnd(0.38f, 0.63f));
            }
        }

        /// <summary>一张水面：u 绕着走、v 从后往前，单位按米给，沫和波纹才不会拉长。</summary>
        private Mesh Surface(string name, int sectors, int rows, Vector3[] points, Color32[] colors, int order, float along, float[] across, out StormLordPane view)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var uv = new Vector2[points.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(i / rows * along, across != null ? across[i % rows] : i % rows * 1.1f);
            int[] triangles = new int[6 * sectors * (rows - 1)];
            int t = 0;
            for (int s = 0; s < sectors; s++)
            {
                for (int j = 0; j < rows - 1; j++)
                {
                    int v = s * rows + j;
                    triangles[t++] = v; triangles[t++] = v + 1; triangles[t++] = v + rows;
                    triangles[t++] = v + 1; triangles[t++] = v + rows + 1; triangles[t++] = v + rows;
                }
            }
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.up * 3f, new Vector3(GroundReach * 2f, 60f, GroundReach * 2f));
            view = StormLordPane.Open(Root, name, StormLordPaint.Water, mesh, false, order);
            return mesh;
        }

        private LineRenderer Line(string name, float width, int order, int points)
        {
            LineRenderer line = BossSignatureFx.Line(Root, name, BossRushFxBlend.Additive, BossRushFxKit.GainBright, width, order);
            if (line != null) line.positionCount = points;
            return line;
        }

        private static Vector3[] Directions(int sides, float from, float sweep)
        {
            var axis = new Vector3[sides + 1];
            for (int i = 0; i <= sides; i++) axis[i] = StormFx.Dir(from + sweep * i / sides);
            return axis;
        }

        protected override void Dropped()
        {
            // Retire 淡出线和粒子。中途断招的实体浪头立即消掉，免得留一面还像会打人的水墙。
            if (waveView != null) waveView.Show(0f);
            if (columnView != null) columnView.Show(0f);
            if (danger != null) danger.Off();
            if (crater != null) crater.Off();
            for (int i = 0; i < split.Length; i++) if (split[i] != null) split[i].Off();
            if (splashLight != null) splashLight.intensity = 0f;
        }

        private void ReleaseMeshes()
        {
            if (wave != null) Object.Destroy(wave);
            if (column != null) Object.Destroy(column);
        }
    }
}
