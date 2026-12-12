// ============================================================================
// PetNestDen.cs - 留在家里的崽：在巢旁边过日子
// ============================================================================
// owner 2026-12-03：「没带出门的崽，要不要也让它们在窝边走动、睡觉？」——「要」。
// 同日又要：「出来的不是随机而是好感度高的几只」，并按玩家在基地做的事有各种反应，粘人的一直跟着亲亲。
//   - 挂在巢建筑的交互点上，跟建筑同寿命：拆了巢、离开基地，它们一起收走；
//   - 最亲的 3 只先出来，第 4 个位置轮换（刚回来的、新孵的、收藏的、每天轮一只），一只一只来；
//   - 带出门的仍然只有出战席位上那一只（2026-09-20 契约）。家里粘人的跟着走，同时最多 MaxClinging 只，出不了基地；
//   - 派出门、设为「跟我走」、放生的，半秒内收走；
//   - 只做表现：不借席、不挂背包、不真打。一只怎么过日子在 PetNestDenCub.cs，一起演的在 PetNestDenScenes.cs。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Utilities;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed class PetNestDen : MonoBehaviour
    {
        private const float TickSeconds = 0.25f;
        private const float ReconcileSeconds = 0.5f;
        private const float HomeRange = 45f;
        private const float HearRange = 18f;
        private const int MaxClinging = 2;
        /// <summary>窝边按亲近排的位置；MaxDenCubs 里剩下的是轮换位（2026-12-09）。</summary>
        private const int FondSlots = 3;
        private const float ClingTurnSeconds = 100f;
        /// <summary>巢本身占的半径，走路绕开它。</summary>
        private const float NestRadius = 1.35f;
        /// <summary>四席坐满后隔多久看一次轮换位该不该换人；换下去的那只要离你这么远（不在眼前凭空消失）。</summary>
        private const float RotateCheckSeconds = 5f;
        private const float QuietSwapRange = 10f;

        private static PetNestDen _current;

        private readonly List<PetNestDenCub> _cubs = new List<PetNestDenCub>();
        /// <summary>这次回家叫不出来的（血脉缺资源等），不反复试。</summary>
        private readonly HashSet<string> _skipped = new HashSet<string>(StringComparer.Ordinal);
        private readonly PetNestPetRecord[] _fond = new PetNestPetRecord[FondSlots];
        private readonly float[] _fondScore = new float[FondSlots];
        private float _nextTick;
        private float _nextReconcile;
        private float _nextSpawn;
        private float _nextRotateCheck;
        private int _generation;
        private bool _spawning;

        internal PetNestDenScenes Scenes { get; private set; }
        /// <summary>家里在场的崽，最亲的排前面。</summary>
        internal List<PetNestDenCub> Cubs { get { return _cubs; } }
        /// <summary>你站着没动多久了（秒）。</summary>
        internal float PlayerStill { get; private set; }

        /// <summary>巢的交互点开始工作时挂上。建筑模板藏在地底（PetNestBuilder，y = -9999），不算。</summary>
        internal static void Attach(GameObject nestPoint)
        {
            if (nestPoint != null && nestPoint.transform.position.y > -5000f && nestPoint.GetComponent<PetNestDen>() == null)
                nestPoint.AddComponent<PetNestDen>();
        }

        /// <summary>静态状态重置（Mod 卸载 / 宿主重建）：崽和组件一起收走。</summary>
        internal static void ResetStaticCaches()
        {
            PetNestDen den = _current;
            _current = null;
            if (den != null) DestroyImmediate(den);
            PetNestDenScenes.ResetStaticCaches();
        }

        private void OnEnable()
        {
            _current = this;
            if (Scenes == null) Scenes = new PetNestDenScenes(this);
            Scenes.Open();
            AIMainBrain.OnSoundSpawned += HandleSound;
        }

        private void OnDisable()
        {
            AIMainBrain.OnSoundSpawned -= HandleSound;
            Scenes.Close();
            Clear();
            if (_current == this) _current = null;
        }

        private void HandleSound(AISound sound)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (_cubs.Count == 0 || !PetNestLife.IsPlayerQuack(sound, player)) return;
            Scenes.HearQuack(Time.time);
            float sqr = HearRange * HearRange;
            for (int i = 0; i < _cubs.Count; i++)
                if ((player.transform.position - _cubs[i].Position).sqrMagnitude < sqr) _cubs[i].HearQuack();
        }

        private void Update()
        {
            float now = Time.time;
            if (now < _nextTick) return;
            _nextTick = now + TickSeconds;
            try { Tick(now); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 窝边出错，这次先收走: " + e.Message);
                Clear();
                _nextSpawn = now + 60f;
            }
        }

        private void Tick(float now)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !PetNestUIBridge.IsPetNestUsable())
            {
                if (_cubs.Count > 0) Clear();
                return;
            }
            PlayerStill = player.Velocity.sqrMagnitude < 0.04f ? PlayerStill + TickSeconds : 0f;
            if (now >= _nextReconcile)
            {
                _nextReconcile = now + ReconcileSeconds;
                Reconcile(now, (player.transform.position - transform.position).sqrMagnitude < HomeRange * HomeRange);
            }
            if (_cubs.Count == 0)
            {
                Scenes.Forget();
                return;
            }
            Scenes.Tick(player, now);
            for (int i = 0; i < _cubs.Count; i++) _cubs[i].Tick(player, now);
        }

        #region 谁在家

        private static bool StaysHome(PetNestPetRecord pet)
        {
            if (pet == null || pet.state == (int)PetNestPetState.OnExpedition || string.IsNullOrEmpty(pet.lineageKey)) return false;
            PetNestPetRecord deployed = PetNestService.DeployedPet;
            return deployed == null || !string.Equals(deployed.id, pet.id, StringComparison.Ordinal);
        }

        private void Reconcile(float now, bool near)
        {
            for (int i = _cubs.Count - 1; i >= 0; i--)
                if (!_cubs[i].Alive || !StaysHome(PetNestService.TryGetPet(_cubs[i].PetId))) Remove(i);

            ModBehaviour owner = PetNestBaseIdleSpawner.BaseOwner;
            if (!near || _spawning || owner == null || now < _nextSpawn) return;
            if (_cubs.Count >= PetNestTuning.MaxDenCubs)
            {
                // 坐满了也要轮：新孵的、刚回来的、今天轮到的，换下轮换位上那只（不然要等谁走了才有位置）
                if (now >= _nextRotateCheck)
                {
                    _nextRotateCheck = now + RotateCheckSeconds;
                    if (TryFreeRotationSeat()) _nextSpawn = now;
                }
                return;
            }
            PetNestPetRecord next = PickNext();
            if (next != null) SpawnAsync(owner, next).Forget();
        }

        /// <summary>
        /// 四席坐满时：该出来的那只（PickNext）比轮换位上的更该在，就把轮换位上那只收回去，下次核对时它出来。
        /// 最亲的几只不动；换下去的要闲着、没粘着你、离你 QuietSwapRange 以外。该出来的是最亲的几只之一时，顶掉不在最亲之列的那只。
        /// </summary>
        private bool TryFreeRotationSeat()
        {
            PetNestPetRecord next = PickNext();
            if (next == null) return false;
            bool nextIsFond = IsFond(next.id);
            long ticks = DateTime.UtcNow.Ticks;
            int day = DayKey();
            CharacterMainControl player = CharacterMainControl.Main;
            int retire = -1;
            float lowest = float.MaxValue;
            for (int i = 0; i < _cubs.Count; i++)
            {
                PetNestDenCub cub = _cubs[i];
                PetNestPetRecord pet = PetNestService.TryGetPet(cub.PetId);
                if (pet == null || IsFond(pet.id) || !cub.Free || cub.Clinging) continue;
                if (player != null && (player.transform.position - cub.Position).sqrMagnitude < QuietSwapRange * QuietSwapRange) continue;
                float score = RotationScore(pet, ticks, day);
                if (score < lowest)
                {
                    lowest = score;
                    retire = i;
                }
            }
            if (retire < 0) return false;
            if (!nextIsFond && RotationScore(next, ticks, day) <= lowest) return false;
            Remove(retire);
            return true;
        }

        private bool IsFond(string petId)
        {
            for (int slot = 0; slot < FondSlots; slot++)
                if (_fond[slot] != null && string.Equals(_fond[slot].id, petId, StringComparison.Ordinal)) return true;
            return false;
        }

        private static int DayKey()
        {
            return DateTime.Now.DayOfYear + DateTime.Now.Year * 400;
        }

        /// <summary>
        /// 下一只出来的：先让最亲的 FondSlots 只出来；它们都在了，剩下的一个位置轮换（2026-12-09 生态优化）——
        /// 不然新孵的、认生的永远进不了家，摸不到也就永远认生。轮换位的先后：一天内刚自己出门回来的、孵出三天内的、
        /// 收藏的，再按「日期 + id」轮着来，每天换一只。
        /// </summary>
        private PetNestPetRecord PickNext()
        {
            List<PetNestPetRecord> pets = PetNestService.Pets;
            PetNestPetRecord[] fond = _fond;
            float[] fondScore = _fondScore;
            for (int slot = 0; slot < FondSlots; slot++)
            {
                fond[slot] = null;
                fondScore[slot] = -1f;
            }
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                if (!StaysHome(pet) || _skipped.Contains(pet.id)) continue;
                float score = PetNestBond.Points(pet) + (pet.favorite ? 0.5f : 0f) + pet.level * 0.01f;
                for (int slot = 0; slot < FondSlots; slot++)
                {
                    if (score <= fondScore[slot]) continue;
                    for (int move = FondSlots - 1; move > slot; move--)
                    {
                        fond[move] = fond[move - 1];
                        fondScore[move] = fondScore[move - 1];
                    }
                    fond[slot] = pet;
                    fondScore[slot] = score;
                    break;
                }
            }
            for (int slot = 0; slot < FondSlots; slot++)
                if (fond[slot] != null && IndexOf(fond[slot].id) < 0) return fond[slot];

            PetNestPetRecord best = null;
            float bestScore = -1f;
            long now = DateTime.UtcNow.Ticks;
            int day = DayKey();
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                if (!StaysHome(pet) || _skipped.Contains(pet.id) || IndexOf(pet.id) >= 0
                    || Array.IndexOf(fond, pet) >= 0) continue;
                float score = RotationScore(pet, now, day);
                if (score <= bestScore) continue;
                best = pet;
                bestScore = score;
            }
            return best;
        }

        /// <summary>轮换位的先后：刚回来 +4、孵出三天内 +3、收藏 +0.6，再加 0–0.5 的每日轮转。</summary>
        internal static float RotationScore(PetNestPetRecord pet, long nowTicks, int day)
        {
            float score = 0f;
            if (pet.lastHomeTicks > 0 && nowTicks - pet.lastHomeTicks >= 0 && nowTicks - pet.lastHomeTicks < TimeSpan.TicksPerDay) score += 4f;
            if (pet.birthTicks > 0 && nowTicks - pet.birthTicks >= 0 && nowTicks - pet.birthTicks < TimeSpan.TicksPerDay * 3) score += 3f;
            if (pet.favorite) score += 0.6f;
            int hash = day * 31;
            string id = pet.id ?? string.Empty;
            for (int i = 0; i < id.Length; i++) hash = unchecked(hash * 31 + id[i]);
            return score + ((hash & 0x7fffffff) % 1000) / 2000f;
        }

        private int IndexOf(string petId)
        {
            for (int i = 0; i < _cubs.Count; i++)
                if (string.Equals(_cubs[i].PetId, petId, StringComparison.Ordinal)) return i;
            return -1;
        }

        private async UniTaskVoid SpawnAsync(ModBehaviour owner, PetNestPetRecord pet)
        {
            int generation = _generation;
            _spawning = true;
            float wait = PetNestTuning.DenSpawnIntervalSeconds;
            PetNestCompanionHandle handle = null;
            try
            {
                Vector3 spot;
                if (!TryFindSpot(null, out spot))
                {
                    // 窝边挤不下：过会儿再看，不是这只崽的错
                    wait = 15f;
                    return;
                }
                PetNestLineageInfo lineage;
                CharacterRandomPreset source = PetNestCompanionSpawner.ResolveCompanionSourcePreset(pet.lineageKey);
                if (source == null || !PetNestLineageCatalog.TryGet(pet.lineageKey, out lineage) || lineage == null)
                {
                    _skipped.Add(pet.id);
                    return;
                }
                handle = await PetNestCompanionSpawner.CreateIsolatedAsync(source, pet.lineageKey, lineage.ModelScale,
                    transform.position + PetNestCompanionSpawner.StagingOffset);
                // 等待期间可能拆了巢、离开基地、把它带走了
                if (this == null || generation != _generation) return;
                CharacterMainControl player = CharacterMainControl.Main;
                string reason;
                if (handle != null && (player == null || !StaysHome(PetNestService.TryGetPet(pet.id)))) return;
                if (handle == null
                    || !PetNestCompanionSpawner.TryActivate(handle, spot, player, owner, pet, out reason, allowCombat: false, stayHome: true))
                {
                    _skipped.Add(pet.id);
                    return;
                }
                PetNestDenCub cub = new PetNestDenCub(this, handle, pet);
                _cubs.Add(cub);
                handle = null;
                if (!Scenes.Welcome(cub, player, _cubs.Count - 1)) cub.SettleIn();
            }
            catch (Exception e)
            {
                _skipped.Add(pet.id);
                ModBehaviour.DevLog("[PetNest] 窝边的崽没出来: " + e.Message);
            }
            finally
            {
                if (handle != null) PetNestCompanionSpawner.CleanupOnce(handle);
                if (generation == _generation)
                {
                    _spawning = false;
                    _nextSpawn = Time.time + wait;
                }
            }
        }

        private void Remove(int index)
        {
            PetNestDenCub cub = _cubs[index];
            _cubs.RemoveAt(index);
            cub.PassThrough(false);
            PetNestCompanionSpawner.CleanupOnce(cub.Handle);
        }

        private void Clear()
        {
            unchecked { _generation++; }
            _spawning = false;
            for (int i = _cubs.Count - 1; i >= 0; i--) Remove(i);
        }

        /// <summary>有没有位置让它粘着你；满了就看粘得最久的那只该不该换班。</summary>
        internal bool TakeCling(float now)
        {
            int clinging = 0;
            PetNestDenCub oldest = null;
            for (int i = 0; i < _cubs.Count; i++)
            {
                if (!_cubs[i].Clinging) continue;
                clinging++;
                if (oldest == null || _cubs[i].ClingSince < oldest.ClingSince) oldest = _cubs[i];
            }
            if (clinging < MaxClinging) return true;
            if (now - oldest.ClingSince < ClingTurnSeconds) return false;
            oldest.EndCling();
            return true;
        }

        #endregion

        #region 窝边的地方

        /// <summary>窝边一个空着的落脚点：走得到、不隔墙、不跟别的崽叠在一起。</summary>
        internal bool TryFindSpot(PetNestDenCub mover, out Vector3 spot)
        {
            Vector3 nest = transform.position;
            for (int i = 0; i < 10; i++)
            {
                Vector2 direction = UnityEngine.Random.insideUnitCircle.normalized;
                float radius = UnityEngine.Random.Range(1.9f, 3.9f);
                if (TrySnap(nest + new Vector3(direction.x * radius, 0f, direction.y * radius), mover, out spot)) return true;
            }
            spot = nest;
            return false;
        }

        /// <summary>把一个点落到能走的地面上；不合适返回 false。</summary>
        internal bool TrySnap(Vector3 point, PetNestDenCub mover, out Vector3 spot)
        {
            return TryGround(point, transform.position, mover, out spot);
        }

        /// <summary>直着走会撞上窝（寻路图里没有它）：给一个先绕过去的点。</summary>
        internal bool TryDetour(PetNestDenCub mover, Vector3 to, out Vector3 via)
        {
            Vector3 from = mover.Position;
            via = to;
            if (!CrossesNest(from, to)) return false;
            Vector3 nest = transform.position;
            Vector3 side = Vector3.Cross(Vector3.up, to - from);
            side.y = 0f;
            // 离哪边近走哪边
            side = side.normalized * (Vector3.Dot(from + to - nest * 2f, side) < 0f ? -2.1f : 2.1f);
            if (TryGround(nest + side, nest, mover, out via) || TryGround(nest - side, nest, mover, out via)) return true;
            via = to;
            return false;
        }

        /// <summary>你身边一个空着的方位：从它来的那边找起，一圈找过去，不跟别的崽挤在一起。</summary>
        internal bool TryBeside(PetNestDenCub mover, Vector3 player, float gap, out Vector3 spot)
        {
            Vector3 from = mover.Position - player;
            from.y = 0f;
            from = from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 1) / 2 * (i % 2 == 0 ? -42f : 42f);
                if (TryGround(player + Quaternion.Euler(0f, angle, 0f) * from * gap, player, mover, out spot)) return true;
            }
            spot = player;
            return false;
        }

        /// <summary>落到能走的地面上：和 origin 之间不隔墙，不跟别的崽叠在一起。</summary>
        internal bool TryGround(Vector3 point, Vector3 origin, PetNestDenCub mover, out Vector3 spot)
        {
            spot = point;
            if (AstarPath.active != null)
            {
                NNInfo node = AstarPath.active.GetNearest(point, NNConstraint.Walkable);
                if (node.node == null) return false;
                Vector3 gap = node.position - point;
                if (Mathf.Abs(gap.y) > 2.2f) return false;
                gap.y = 0f;
                if (gap.sqrMagnitude > 0.2f) return false;
                spot = node.position;
            }
            Vector3 eye = new Vector3(origin.x, spot.y + 0.6f, origin.z);
            if (Physics.Linecast(eye, spot + Vector3.up * 0.6f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 off = spot - transform.position;
            off.y = 0f;
            if (off.sqrMagnitude < NestRadius * NestRadius) return false;
            for (int i = 0; i < _cubs.Count; i++)
                if (_cubs[i] != mover && (_cubs[i].Goal - spot).sqrMagnitude < 0.8f) return false;
            return true;
        }

        private bool CrossesNest(Vector3 from, Vector3 to)
        {
            Vector2 a = new Vector2(from.x, from.z);
            Vector2 b = new Vector2(to.x, to.z);
            Vector2 nest = new Vector2(transform.position.x, transform.position.z);
            Vector2 line = b - a;
            float t = line.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector2.Dot(nest - a, line) / line.sqrMagnitude) : 0f;
            return (a + line * t - nest).sqrMagnitude < NestRadius * NestRadius;
        }

        /// <summary>窝边总得有醒着的：白天最多一半在睡，夜里留一只醒着。</summary>
        internal bool MaySleep()
        {
            int asleep = 0;
            for (int i = 0; i < _cubs.Count; i++) if (_cubs[i].Asleep) asleep++;
            int most = Mathf.Min(PetNestTuning.MaxDenCubs, PetNestService.Pets.Count);
            bool night = TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight;
            return asleep < Mathf.Max(1, night ? most - 1 : most / 2);
        }

        /// <summary>找个伴：醒着、闲着的另一只；asleep 时找一只睡着的挨着睡。</summary>
        internal PetNestDenCub FindMate(PetNestDenCub self, bool asleep)
        {
            int start = _cubs.Count > 0 ? UnityEngine.Random.Range(0, _cubs.Count) : 0;
            for (int i = 0; i < _cubs.Count; i++)
            {
                PetNestDenCub other = _cubs[(start + i) % _cubs.Count];
                if (other != self && other.Free && !other.Walking && !other.Clinging && other.Company == PetNestCompany.None
                    && other.Asleep == asleep) return other;
            }
            return null;
        }

        #endregion
    }

    /// <summary>窝边的崽身上唯一一项：摸摸它。不显示白点，走近才出字。</summary>
    internal sealed class PetNestDenPat : InteractableBase
    {
        /// <summary>官方挑离你最近的那个交互点：把它抬到天上，手边有箱子、工作台、窝的时候先给它们。</summary>
        private const float Lift = 6f;

        private PetNestDenCub _cub;

        internal static void Attach(PetNestDenCub cub, CharacterMainControl character)
        {
            GameObject root = new GameObject("PetNestDenPat");
            root.transform.SetParent(character.transform, false);
            root.transform.localPosition = new Vector3(0f, Lift, 0f);
            SphereCollider collider = root.AddComponent<SphereCollider>();
            collider.radius = 0.85f;
            collider.center = new Vector3(0f, 0.5f - Lift, 0f);
            collider.isTrigger = true;
            PetNestDenPat pat = root.AddComponent<PetNestDenPat>();
            pat._cub = cub;
            pat.interactMarkerOffset = new Vector3(0f, 1.1f - Lift, 0f);
        }

        protected override void Awake()
        {
            overrideInteractName = true;
            _overrideInteractNameKey = "BossRush_PetNest_Pat";
            interactCollider = GetComponent<Collider>();
            NPCInteractionGroupHelper.GetOrCreateGroupList(this, "[PetNestDen]");
            base.Awake();
            MarkerActive = false;
        }

        protected override bool IsInteractable()
        {
            return _cub != null && _cub.Alive && !SceneLoader.IsSceneLoading;
        }

        protected override void OnTimeOut()
        {
            base.OnTimeOut();
            if (_cub != null) _cub.Pat();
        }
    }
}
