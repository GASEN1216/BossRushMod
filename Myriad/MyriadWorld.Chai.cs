using System;
using BossRush.Utils;
using Duckov.Utilities;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadHouse
    {
        // 闭笼的两扇门是包内实际碰撞盒。沿东面滑入两个固定木匣，始终跟随这间屋子的刚体。
        internal BoxCollider CellWing(int sign)
        {
            var center = new Vector3(-3.159f, 1.2f, 4f + sign * .54f);
            for (int i = 0; i < kit.Shapes.Length; ++i)
                if ((kit.Shapes[i].Center - center).sqrMagnitude < .00001f) return frameHits[i];
            throw new InvalidOperationException("Missing cell wing " + sign + " on " + Key);
        }

        internal void FinishCellDoor()
        {
            // SetKit 会新建整间的外墙碰撞。若与更房合屋，沿用已升墙的方向与进度。
            int side = join;
            float since = raise;
            SetKit("hall08_b");
            if (side == 0) return;
            join = 0;
            Join(side, true);
            raise = since;
            if (since < 0) RenderJoin(side, 1);
            else LiftWall();
        }
    }

    internal sealed partial class MyriadWorld
    {
        private MyriadHouse chaiHome;
        private CharacterMainControl chai;
        private AICharacterController chaiBrain;
        private BossAIController chaiPause;
        private bool chaiSpawning, chaiReleased, chaiWaiting, chaiUnlocked;
        private MyriadChaiAssist assist;
        private float chaiCheck, chairAt, cellOpening;
        private float nextChaiDown, nextChaiRise, thanksUntil;
        private Transform northWing, southWing;
        private BoxCollider northGrille, southGrille;
        private Quaternion standPose;
        private Vector3 standPoint;
        internal CharacterMainControl Chai { get { return chai; } }
        internal bool ChaiFollowing { get { return chai && chaiReleased && !chaiWaiting; } }
        internal event Action<CharacterMainControl> ChaiArrived;

        private void InstallChai()
        {
            chaiUnlocked = !states.Current(MyriadSite.Jail).Baseline;
            chaiHome = ById[(int)MyriadDeck.Gallery, chaiUnlocked ? 11 : 8];
            if (!chaiUnlocked)
            {
                // 在建楼阶段把开门态的静态陈设拼好。关门时不多挂两个绘制器。
                Library.Interior(Library.Get("hall08_b"));
                northGrille = chaiHome.CellWing(1);
                southGrille = chaiHome.CellWing(-1);
            }
            Sign("Character_myriad_chai", "R10.name");
            Sign(MyriadChaiAssist.Help, "R10.help");
            Sign(MyriadChaiAssist.Open, "P05.action");
            Sign(MyriadChaiAssist.Join, "R10.menu");
        }

        // 用官方友军控制器完成索敌、瞄准、换弹。蓝图只提供捏脸和甲，不能把名册里的敌人改阵营。
        private async void SpawnChai()
        {
            if (chaiSpawning || chai || disposed) return;
            CharacterRandomPreset preset = null;
            CharacterMainControl actor = null;
            chaiSpawning = true;
            try
            {
                DuckNpcBlueprint look;
                CustomFaceSettingData face;
                var original = BestiaryData.OfficialPreset("EnemyPreset_Scav_low_ak74");
                if (!original || !DuckNpcRegistry.TryGet("myriad_chai", out look) || !DuckNpcRegistry.TryResolveFace(look, out face))
                    throw new InvalidOperationException("Chai preset");
                preset = Object.Instantiate(original);
                preset.name = original.name + "(Clone) Myriad_Chai";
                preset.team = Teams.middle;
                preset.exp = 0;
                preset.hasSoul = preset.hasSkill = false;
                preset.hasCashChance = 0;
                preset.nameKey = "Character_myriad_chai";
                preset.setActiveByPlayerDistance = preset.showHealthBar = preset.showName = false;
                preset.forceTracePlayerDistance = 0;
                preset.dropBoxOnDead = preset.isBoss = false;
                Vector3 local = chaiUnlocked ? new Vector3(2.2f, 0, 2.52f) : new Vector3(-3.84f, 0, 4f);
                actor = await preset.CreateCharacterAsync(chaiHome.Position + local, Vector3.right, -1, null, false);
                if (disposed || !Root) return;
                if (!actor || !actor.Health || !actor.characterModel || !actor.characterModel.CustomFace)
                    throw new InvalidOperationException("Chai body");
                var ai = actor.GetComponentInChildren<AICharacterController>(true);
                if (!ai) throw new InvalidOperationException("Chai AI");
                actor.gameObject.AddComponent<TidegatePresetOwner>().Preset = preset;
                preset = null;
                actor.SetTeam(Teams.middle);
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(actor);
                actor.Health.SetInvincible(true);
                actor.Health.showHealthBar = false;
                actor.transform.SetParent(Root, true);
                actor.SetPosition(chaiHome.Position + local);
                actor.characterModel.SetFaceFromData(face);
                actor.modelRoot.localScale = Vector3.one * look.modelScale;
                foreach (string slot in new[] { "Helmat", "Headset", "FaceMask", "Backpack" })
                    if (SkyIslandBossForge.FindSlot(actor.CharacterItem, slot) != null) EnemyOutfitKit.Equip(actor, slot, 0);
                EnemyOutfitKit.Equip(actor, "Armor", 32, true);
                SkyIslandEnemyArmory.Arm(actor, SkyIslandEnemyTier.Scav);
                ai.StopMove();
                ai.PutBackWeapon();
                ai.patrolPosition = actor.transform.position;
                Tenants.Register(actor);
                Navigation.Bind(MyriadDeck.Gallery, actor);
                assist = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadChaiAssist>(
                    actor.transform, "ChaiAssist", Vector3.up * .55f, marker =>
                    {
                        marker.World = this;
                        var hit = marker.GetComponent<SphereCollider>();
                        hit.radius = 1.72f;
                        hit.isTrigger = true;
                    });
                if (!assist) throw new InvalidOperationException("Chai interaction");
                chai = actor;
                actor = null;
                chaiBrain = ai;
                chaiPause = new BossAIController(chai, "MyriadChai");
                chaiPause.Pause();
                MyriadChaiHit.Current = this;
                if (Gallery.Joined(MyriadPair.JailWatch)) FreeChai();
                ChaiArrived?.Invoke(chai);
            }
            catch (Exception ex)
            {
                if (!disposed) Debug.LogWarning("[Myriad] Chai " + ex);
            }
            finally
            {
                if (actor) { actor.gameObject.SetActive(false); Object.Destroy(actor.gameObject); }
                if (preset) Object.Destroy(preset);
                chaiSpawning = false;
                chaiCheck = Time.time + (chai ? .2f : 4f);
            }
        }

        private void FreeChai()
        {
            if (disposed || !chai || !chaiBrain) return;
            if (chaiReleased)
            {
                if (Gallery.Joined(MyriadPair.JailWatch)) rewards.TakePair(Gallery, MyriadPair.JailWatch);
                return;
            }
            if (!chaiUnlocked)
            {
                if (northWing) return;
                northWing = Plume(chaiHome.Visual, "ChaiNorth", Library.MeshFor("chai_wing_north"), Library.Material);
                southWing = Plume(chaiHome.Visual, "ChaiSouth", Library.MeshFor("chai_wing_south"), Library.Material);
                chaiHome.Interior.GetComponent<MeshFilter>().sharedMesh = Library.Interior(Library.Get("hall08_b"));
                cellOpening = Time.time;
                SlideCell(0);
                sounds.Play("R18", northWing);
                return;
            }
            chai.SetTeam(Teams.player);
            chaiBrain.leader = CharacterMainControl.Main;
            chaiBrain.searchedEnemy = null;
            chai.Health.SetInvincible(false);
            chaiPause.Resume();
            chaiReleased = true;
            thanksUntil = Time.time + 9f;
            ThankPlayer();
            assist.gameObject.SetActive(false);
            if (Gallery.Joined(MyriadPair.JailWatch)) rewards.TakePair(Gallery, MyriadPair.JailWatch);
        }

        // 只用 HUD 报队友状态。隔层合屋等跑到玩家身边再说，战斗中相同提醒分别限频。
        private void ChaiLine(string key)
        {
            if (WholeUnmasked) return;
            var line = MyriadLines.Pair(key);
            var name = MyriadLines.Pair("R10.name");
            CallOut(name[0] + "  " + line[0], name[1] + "  " + line[1]);
        }

        private void ThankPlayer()
        {
            if (thanksUntil <= Time.time || Current != chaiDeck || Traveling || InCloset || serving) return;
            var player = CharacterMainControl.Main;
            if (!player || (player.transform.position - chai.transform.position).sqrMagnitude > 18 * 18) return;
            thanksUntil = 0;
            ChaiLine("R10.ok");
        }

        private void SlideCell(float t)
        {
            float slide = .54f + 1.08f * Mathf.SmoothStep(0, 1, t);
            northWing.localPosition = new Vector3(-3.159f, 0, 4f + slide);
            southWing.localPosition = new Vector3(-3.159f, 0, 4f - slide);
            northGrille.center = northWing.localPosition + Vector3.up * 1.2f;
            southGrille.center = southWing.localPosition + Vector3.up * 1.2f;
        }

        private void TickCell()
        {
            float t = Mathf.Clamp01((Time.time - cellOpening) / .58f);
            SlideCell(t);
            if (t < 1 || !Settled) return;
            chaiHome.FinishCellDoor();
            Object.Destroy(northWing.gameObject);
            Object.Destroy(southWing.gameObject);
            northWing = southWing = null;
            northGrille = southGrille = null;
            Physics.SyncTransforms();
            // 撤掉旧图门内禁行区并接好四个外门，才让阿柴开始寻路。
            Navigation.Refresh();
            chaiUnlocked = true;
            FreeChai();
        }

        internal string HelpKey
        {
            get { return chaiWaiting ? MyriadChaiAssist.Help : chaiUnlocked ? MyriadChaiAssist.Join : MyriadChaiAssist.Open; }
        }

        internal bool CanAidChai()
        {
            if (!CanUseSite() || !chai || !chaiBrain || shifting || northWing) return false;
            var who = CharacterMainControl.Main;
            if (!who || !who.Health || who.Health.IsDead || (who.transform.position - chai.transform.position).sqrMagnitude > 6.25f)
                return false;
            if (chaiReleased) return chaiWaiting && Time.time >= chairAt;
            return chaiUnlocked || Gallery.Joined(MyriadPair.JailWatch) || NpcQuestRuntimeModule.Finished(590410);
        }

        internal void HelpChai()
        {
            if (!CanAidChai()) return;
            if (!chaiReleased) { FreeChai(); return; }
            chai.modelRoot.localPosition = standPoint;
            chai.modelRoot.localRotation = standPose;
            chai.Health.SetHealth(chai.Health.MaxHealth);
            chai.Health.SetInvincible(false);
            chaiBrain.leader = CharacterMainControl.Main;
            chaiPause.Resume();
            chaiWaiting = false;
            assist.gameObject.SetActive(false);
            if (Time.time >= nextChaiRise)
            {
                nextChaiRise = Time.time + 18f;
                ChaiLine("R10.rise");
            }
        }

        internal bool ChaiKnockedDown(Health health)
        {
            if (disposed || !chaiReleased || !chai || chai.Health != health) return false;
            if (chaiWaiting) return true;
            chaiWaiting = true;
            chairAt = Time.time + 1.15f;
            standPose = chai.modelRoot.localRotation;
            standPoint = chai.modelRoot.localPosition;
            health.SetInvincible(true);
            chaiBrain.leader = null;
            chaiBrain.searchedEnemy = null;
            chaiBrain.StopMove();
            chaiBrain.PutBackWeapon();
            chaiPause.Pause();
            assist.RefreshKey();
            assist.gameObject.SetActive(true);
            thanksUntil = 0;
            if (Time.time >= nextChaiDown)
            {
                nextChaiDown = Time.time + 18f;
                ChaiLine("R10.down");
            }
            return true;
        }

        private MyriadDeck chaiDeck = MyriadDeck.Gallery;
        // Q11 要和同一个阿柴从同一口井起跳。普通异层跟随只负责追上玩家，不能代替同行。
        private CharacterMainControl jumpingChai;
        private Vector3 chaiStart, chaiOffset;
        private bool restoreChaiMotion;
        private bool TakeChai()
        {
            if (!ChaiFollowing || !chaiBrain || !chai.Health || chai.Health.IsDead ||
                !chai.gameObject.activeInHierarchy || chaiDeck != MyriadDeck.Well || chaiPause.IsPaused) return false;
            var from = chai.transform.position;
            var well = Find(MyriadDeck.Well, takeoff);
            if (well == null || Find(MyriadDeck.Well, from) != well ||
                (from - takeoff).sqrMagnitude > 36f ||
                !Physics.Raycast(from + Vector3.up * .32f, Vector3.down, out var hit, .72f, 1 << 7,
                    QueryTriggerInteraction.Ignore) || hit.rigidbody != well.Body) return false;
            jumpingChai = chai;
            chaiStart = from;
            var camera = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            var side = camera ? -camera.transform.right : Vector3.left;
            side.y = 0;
            chaiOffset = side.normalized * .95f;
            Tenants.RideChai(chai);
            chaiBrain.StopMove();
            chaiBrain.searchedEnemy = null;
            chaiPause.Pause();
            restoreChaiMotion = chai.movementControl && chai.movementControl.MovementEnabled;
            if (restoreChaiMotion) chai.movementControl.MovementEnabled = false;
            return true;
        }

        private void FallTogether(Vector3 at, float time)
        {
            if (!jumpingChai) return;
            // 右边留给宠物，左边从阿柴当时的站位收进井口。半拍起跳差在遮蔽前收完。
            var offset = Vector3.Lerp(chaiStart - takeoff, chaiOffset, Mathf.SmoothStep(0, 1, time / .68f));
            if (time < .75f) offset.y -= .24f * Mathf.Sin(time * (Mathf.PI / .75f));
            jumpingChai.SetPosition(at + offset);
        }

        private bool LandChai(bool landed)
        {
            var guest = jumpingChai;
            jumpingChai = null;
            if (ReferenceEquals(guest, null)) return false;
            try
            {
                if (disposed || !guest || guest != chai) return false;
                var target = landed ? arriveAt : chaiStart;
                var foot = target;
                bool solid = false;
                if (landed)
                {
                    // 先试镜头左侧，再试身后。狭窄瓦面沿用寻路与实体胶囊双校验。
                    var back = Vector3.Cross(Vector3.up, chaiOffset);
                    solid = ChaiBoard(target + chaiOffset, out foot) || ChaiBoard(target + back, out foot) ||
                        ChaiBoard(target - back, out foot) || TrySupport(target + chaiOffset, 2f, out foot);
                    if (!solid) foot = target;
                }
                guest.SetPosition(foot);
                Navigation.Bind(Current, guest);
                chaiDeck = Current;
                return solid && Current == MyriadDeck.Eaves && ChaiFollowing && guest.Health && !guest.Health.IsDead &&
                    (guest.transform.position - arriveAt).sqrMagnitude <= 9f;
            }
            finally
            {
                Tenants.RideChai(null);
                if (restoreChaiMotion && guest && guest.movementControl) guest.movementControl.MovementEnabled = true;
                restoreChaiMotion = false;
                if (!disposed && guest)
                {
                    Tenants.Register(guest);
                    if (guest == chai && !chaiWaiting) chaiPause.Resume();
                }
            }
        }

        private bool ChaiBoard(Vector3 at, out Vector3 foot)
        {
            return PetBoard(at, out foot) && !Physics.CheckCapsule(foot + Vector3.up * .33f,
                foot + Vector3.up * 1.42f, .31f, (1 << 6) | (1 << paperLayer), QueryTriggerInteraction.Ignore);
        }

        private void TickChai()
        {
            if (shifting || jumpingChai) return;
            if (northWing) { TickCell(); return; }
            if (chaiWaiting && chai)
            {
                float phase = Time.time - chairAt;
                float roll = Mathf.SmoothStep(0, 1, (phase + 1.15f) / .33f) - Mathf.SmoothStep(0, 1, (phase + .55f) / .55f);
                chai.modelRoot.localPosition = standPoint - Vector3.up * (.14f + .09f * roll);
                chai.modelRoot.localRotation = standPose * Quaternion.Euler(15f - 68f * roll, 0, 6f + 19f * roll);
                return;
            }
            if (Time.time < chaiCheck || chaiSpawning || !Navigation.Ready) return;
            chaiCheck = Time.time + .35f;
            if (!chai) { SpawnChai(); return; }
            if (!chaiReleased)
            {
                if (Gallery.Joined(MyriadPair.JailWatch)) FreeChai();
                return;
            }
            var who = CharacterMainControl.Main;
            if (!who || !who.Health || who.Health.IsDead) return;
            if (chaiBrain.leader != who) chaiBrain.leader = who;
            if (thanksUntil > Time.time) ThankPlayer();
            if (Current == chaiDeck) return;
            Vector3 landing;
            if (!Navigation.TryNearest(Current, who.transform.position - who.transform.forward * 1.38f, 3f, out landing)) return;
            chaiBrain.StopMove();
            chaiBrain.searchedEnemy = null;
            chai.SetPosition(landing);
            Navigation.Bind(Current, chai);
            chaiDeck = Current;
        }

        private void RelocateChai(Vector3 near)
        {
            if (!ChaiFollowing || !Navigation.Ready) return;
            var who = CharacterMainControl.Main;
            Vector3 back = who ? who.transform.forward * 1.38f : Vector3.back * 1.38f;
            Vector3 landing;
            if (!Navigation.TryNearest(Current, near - back, 3.5f, out landing)) landing = near;
            chaiBrain.StopMove();
            chaiBrain.searchedEnemy = null;
            chai.SetPosition(landing);
            Navigation.Bind(Current, chai);
            chaiDeck = Current;
        }

        private void DisposeChai()
        {
            if (ReferenceEquals(MyriadChaiHit.Current, this)) MyriadChaiHit.Current = null;
            ChaiArrived = null;
            if (assist) assist.World = null;
            chaiPause?.Cleanup();
            if (chai) { chai.gameObject.SetActive(false); Object.Destroy(chai.gameObject); }
            chaiBrain = null;
            chai = null;
        }
    }

    public sealed class MyriadChaiAssist : BossRushBuildingInteractableBase
    {
        internal const string Open = "BossRush_Myriad_P05.action";
        internal const string Join = "BossRush_Myriad_R10.menu";
        internal const string Help = "BossRush_Myriad_R10.help";
        internal MyriadWorld World;
        protected override string InteractNameKey { get { return World == null ? Open : World.HelpKey; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World != null && World.CanAidChai(); }
        protected override void OnInteractCompleted() { World?.HelpChai(); }
        internal void RefreshKey() { ApplyInteractName("Chai"); }
    }

    // 只在官方 Hurt 结算阿柴的致死伤害时拦住死亡。卸载、其他角色及普通改血不受影响。
    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Health), "CurrentHealth", MethodType.Setter)]
    internal static class MyriadChaiHit
    {
        internal static MyriadWorld Current;
        [HarmonyPrefix]
        private static void Prefix(Health __instance, ref float value)
        {
            if (value <= 0 && Current != null && BossRushHealthHurtContextPatch.IsInsideHurt &&
                Current.ChaiKnockedDown(__instance)) value = 1f;
        }
    }
}
