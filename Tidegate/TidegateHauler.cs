using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal static partial class TidegateEnemyActors
    {
        private const int Shovel = 98;
        private const float HaulerHealth = 100f;
        /// <summary>背上那袋沙；看见你换弹时他会把它甩掉（<see cref="TidegateSandbag"/>）。</summary>
        internal const string SackModel = "mw_cement_sack";
        /// <summary>背上一袋沙、胸前一只疏浚船的小钟：都是现成的模型，只挂不掉。摆位离线合成图核过（官方壮汉鸭的插槽）。</summary>
        private static readonly BestiaryPropLook[] HaulerKit =
        {
            BestiaryProps.Worn(BestiaryPropSource.Moonwatch, SackModel, BestiaryPropSocket.Back, .66f, new Vector3(-.1f, -.02f, -.2f), new Vector3(0f, 180f, 20f)),
            BestiaryProps.Worn(BestiaryPropSource.Collectible, "tide_dredger_bell", BestiaryPropSocket.Chest, .24f, new Vector3(.31f, -.30f, .05f), Vector3.zero),
        };

        static partial void PrepareHauler(ref CharacterRandomPreset source)
        {
            CharacterRandomPreset melee = EnemyBodyKit.Find(EnemyBodyKit.MeleeScav);
            if (melee != null && EnemyBodyKit.Find(EnemyBodyKit.Brute) != null) source = melee;
        }

        static partial void CheckHauler(CharacterRandomPreset source, ref bool ok) { ok = source != null && source.name == EnemyBodyKit.MeleeScav; }

        /// <summary>近战拾荒者的 AI 与掉落，换官方壮汉鸭的身体；100 血（成品 150），不穿甲。</summary>
        static partial void TuneHauler(CharacterRandomPreset clone)
        {
            EnemyBodyKit.SwapBody(clone, EnemyBodyKit.Find(EnemyBodyKit.Brute));
            clone.health = HaulerHealth;
        }

        static partial void EquipHauler(CharacterMainControl character, TidegateTide tide, Func<bool> valid)
        {
            if (character == null) return;
            // 先染羽色再穿戴：只认身体自己的材质，不染帽子和铲子。
            EnemyBodyKit.TintFeathers(character.characterModel, 0xA8804E);
            BestiaryProps.AttachAll(character, "tidegate-hauler", HaulerKit);
            // 铲子本来就在近战拾荒者的刀池里，照旧随尸体留下。
            try { EnemyOutfitKit.EquipFixedWeapon(character, "MeleeWeapon", Shovel, "Item_Shovel", 0, false, false); }
            catch (Exception e) { Debug.LogWarning(TidegateRaidScene.LogTag + " 扛砂工没拿到铲子，沿用原来的近战武器：" + e.Message); }
            character.gameObject.AddComponent<TidegateHauler>().Bind(character, tide, valid);
        }

        /// <summary>会话在黑幕底下调（<see cref="TidegateSession"/>，它占着随身件模型的租约）：模型读好，坠落和沙老大两招各空走一遍。画面全黑，一帧做完、不分帧。</summary>
        internal static void PreloadCrew()
        {
            BestiaryProps.Preload(DroneKit);
            BestiaryProps.Preload(HaulerKit);
            TidegateSandRig.Preload();
            TidegateDroneWreck.Preload();
        }
    }

    /// <summary>
    /// 扛砂工：背一袋沙的壮汉，一把长柄铲（近战拾荒者的 AI）。沙袋压着，他走得慢；可他一直盯着你的枪——
    /// 看见你换弹，就把沙袋往边上一甩、喊一嗓子冲上来，甩掉之后就一直是平常的脚程。
    /// 躲法：先躲到他看不见的地方再换弹，或者趁他还背着袋子先打掉。他没有自己的伤害，近身就是官方的一铲。
    /// 每 0.1 秒看一眼玩家手里的枪，甩掉沙袋就停掉自己（根 AGENTS.md §4.12）。
    /// </summary>
    internal sealed class TidegateHauler : MonoBehaviour
    {
        /// <summary>背着沙袋慢几成；多远以内看得清你在换弹。</summary>
        internal const float Burden = -.25f, Sight = 14f;
        private const float LookStep = .1f;
        private const string ModifierContext = "TidegateHauler";

        private readonly List<BossRushStatModifierRecord> burden = new List<BossRushStatModifierRecord>(2);
        private CharacterMainControl owner;
        private AICharacterController ai;
        private TidegateTide tide;
        private Func<bool> valid;
        private float nextLook;

        internal void Bind(CharacterMainControl character, TidegateTide localTide, Func<bool> stillValid)
        {
            owner = character; tide = localTide; valid = stillValid;
            ai = character.GetComponentInChildren<AICharacterController>(true);
            RuntimeStatModifierTracker.TryAdd(character, "WalkSpeed", Burden, this, burden, ModifierContext);
            RuntimeStatModifierTracker.TryAdd(character, "RunSpeed", Burden, this, burden, ModifierContext);
        }

        private void Update()
        {
            float now = Time.time;
            if (now < nextLook) return;
            nextLook = now + LookStep;
            if (owner == null || owner.Health == null || owner.Health.IsDead || valid == null || !valid()) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (BossRushCoop.IsHost && ai != null && ai.searchedEnemy != null)
            {
                foreach (var peer in BossRushCoop.Players)
                    if (peer.IsAlive && peer.Character.mainDamageReceiver == ai.searchedEnemy) { player = peer.Character; break; }
            }
            ItemAgent_Gun gun = player != null ? player.GetGun() : null;
            if (gun == null || !gun.IsReloading()) return;
            // 官方 AI 停着、或者还没盯上你的时候，看不见你在忙什么。
            if (ai == null || !ai.enabled || !ai.gameObject.activeInHierarchy || ai.searchedEnemy == null || ai.searchedEnemy != player.mainDamageReceiver) return;
            Vector3 eye = owner.transform.position + Vector3.up * 1.2f, hands = player.transform.position + Vector3.up * .9f;
            if ((hands - eye).sqrMagnitude > Sight * Sight) return;
            // 墙和掩体的口径同官方索敌（fowBlockLayers），隔着烟也看不见。
            if (Physics.Linecast(eye, hands, GameplayDataSettings.Layers.fowBlockLayers, QueryTriggerInteraction.Collide)) return;
            Unload();
        }

        private void Unload()
        {
            enabled = false;
            RuntimeStatModifierTracker.RemoveAll(burden, ModifierContext);
            try { DialogueBubblesManager.Show(L10n.T("他在换弹！上！", "He's reloading! Get him!"), transform, 2f, false, false, -1f, 1.2f).Forget(); }
            catch (Exception e) { ModBehaviour.DevLog("[Tidegate] 扛砂工的话没冒出来：" + e.Message); }
            Transform back = BestiaryProps.Socket(owner.characterModel, BestiaryPropSocket.Back);
            Transform worn = back != null ? back.Find(BestiaryProps.InstancePrefix + TidegateEnemyActors.SackModel) : null;
            if (worn == null) return;
            TidegateSandbag.Toss(worn, owner, tide);
            Destroy(worn.gameObject);
        }
    }

    /// <summary>
    /// 扛砂工甩下来的那袋沙：从背上翻到身侧，砸在地上裂开、扬一片沙，躺几秒沉下去；落在水里只溅一片水花。
    /// 只是样子，不带碰撞也不伤人。模型抄自他背上那件，自己占一份租约，随它销毁还。
    /// </summary>
    internal sealed class TidegateSandbag : MonoBehaviour
    {
        private const float FallSeconds = .45f, StaySeconds = 7f, SinkSeconds = 1.6f, SinkMeters = .6f, Arc = .35f, Rest = .12f;

        private Vector3 from, to, axis;
        private Quaternion start;
        private float startedAt;
        private bool landed, wet;

        internal static void Toss(Transform worn, CharacterMainControl owner, TidegateTide tide)
        {
            GameObject root = null;
            try
            {
                Transform content = worn.GetChild(0);
                Vector3 center = content.GetComponentInChildren<Renderer>(true).bounds.center;
                root = new GameObject("TidegateSandbag");
                BestiaryBodyAssets.Hold();
                root.AddComponent<BestiaryPropLease>();
                root.transform.SetParent(owner.transform.parent, false);
                root.transform.position = center;
                GameObject copy = Instantiate(content.gameObject, content.position, content.rotation, root.transform);
                copy.transform.localScale = content.lossyScale;
                // 他身上的部件跟着官方的显隐换图层，掉到地上就归普通物体。
                foreach (Renderer part in copy.GetComponentsInChildren<Renderer>(true)) part.gameObject.layer = 0;
                root.AddComponent<TidegateSandbag>().Begin(owner, tide);
            }
            catch (Exception e)
            {
                if (root != null) Destroy(root);
                ModBehaviour.DevLog("[Tidegate] 沙袋没甩出来（人照样冲上来）：" + e.Message);
            }
        }

        private void Begin(CharacterMainControl owner, TidegateTide tide)
        {
            Vector3 forward = owner.characterModel.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * (UnityEngine.Random.value < .5f ? -1f : 1f);
            from = transform.position;
            start = transform.rotation;
            axis = Vector3.Cross(Vector3.up, side);
            to = owner.transform.position + side * 1.15f - forward * .45f;
            RaycastHit ground;
            if (Physics.Raycast(to + Vector3.up, Vector3.down, out ground, 4f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) to.y = ground.point.y;
            wet = tide != null && tide.WaterLevelAt(to) > to.y + .06f;
            startedAt = Time.time;
        }

        private void Update()
        {
            float age = Time.time - startedAt;
            if (!landed)
            {
                float k = Mathf.Clamp01(age / FallSeconds);
                Vector3 at = Vector3.Lerp(from, to + Vector3.up * Rest, k);
                at.y = Mathf.Lerp(from.y, to.y + Rest, k * k) + Mathf.Sin(k * Mathf.PI) * Arc;
                transform.SetPositionAndRotation(at, Quaternion.AngleAxis(92f * BossRushUI.SmoothStep(k), axis) * start);
                if (k < 1f) return;
                landed = true;
                BestiaryAbilityFx.Splash(to, wet ? BestiaryFxStyle.Water : BestiaryFxStyle.Dust);
                return;
            }
            float sunk = age - FallSeconds - StaySeconds;
            if (sunk < 0f) return;
            transform.position += Vector3.down * (SinkMeters / SinkSeconds * Time.deltaTime);
            if (sunk >= SinkSeconds) Destroy(gameObject);
        }
    }
}
