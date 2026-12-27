// ============================================================================
// CoopNpcWorld_Holds.cs - 客机正在和哪位 NPC 打交道：告诉房主，让他站住
// ============================================================================
// NPC 只在房主那头走路，四个移动组件原本只看房主本人有没有在跟他说话。
// 客机每 0.25 秒看一次自己的菜单与页面（判定与单机同一套），选中或打开时报给房主，结束时再报一次空的。
// 房主按人记一份短租约：一人同时只占一位，两秒半没续就自动放开；断线、换图、阵亡、走远都放开。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class CoopNpcWorld
    {
        /// <summary>Id 为空表示放开；Page 表示已经打开对白、商店这类页面，不只是在选菜单。</summary>
        [Serializable] internal sealed class HoldReport { public string Id, Run, Token, Epoch; public int Scene; public bool Page; }
        private struct HoldLease { internal Transform Npc; internal bool Page; internal float Until; }

        private const string HoldTopic = "npc.hold";
        private const float HoldRenewSeconds = 1f, HoldLeaseSeconds = 2.5f, HoldMeters = 6f;

        private readonly Dictionary<string, HoldLease> holds = new Dictionary<string, HoldLease>(StringComparer.Ordinal);
        private IDisposable holdSubscription;
        private string heldId;
        private bool heldPage;
        private float holdRenewAt;

        /// <summary>房主：有没有队友正占着这位 NPC。pageOnly 只认已经打开的页面。单机与客机恒为 false。</summary>
        internal static bool IsHeldByPeer(Transform npc, bool pageOnly)
        {
            CoopNpcWorld world = Current;
            if (world == null || world.holds.Count == 0 || npc == null || !BossRushCoop.IsHost) return false;
            float now = Time.unscaledTime;
            foreach (HoldLease lease in world.holds.Values)
            {
                if (lease.Npc == null || now >= lease.Until || (pageOnly && !lease.Page)) continue;
                if (npc == lease.Npc || npc.IsChildOf(lease.Npc)) return true;
            }
            return false;
        }

        /// <summary>客机副本停走之后，用哪个组件去问「我是不是正在和他打交道」。没有移动组件的居民用角色本体。</summary>
        private static MonoBehaviour FindHoldProbe(GameObject npc)
        {
            foreach (MonoBehaviour component in npc.GetComponentsInChildren<MonoBehaviour>(true))
                if (component is CourierMovement || component is GoblinMovement || component is NurseMovement
                    || component is DuckNpcMovement) return component;
            return npc.GetComponent<CharacterMainControl>();
        }

        /// <summary>客机：看这一位。已经打开的页面优先于旁边另一位的菜单。</summary>
        private static void ProbeHold(string id, Actor actor, ref string held, ref bool page)
        {
            if (page || actor.HoldProbe == null) return;
            if (NPCInteractionGroupHelper.HasActiveInteractionUI(actor.HoldProbe)) { held = id; page = true; }
            else if (held == null && NPCInteractionGroupHelper.HasInteractionFocus(actor.HoldProbe)) held = id;
        }

        /// <summary>客机：有变化马上报，没变化一秒续一次；没发出去的下一拍再发。</summary>
        private void ReportHold(string id, bool page)
        {
            if (id == null && heldId == null) return;
            if (id == heldId && page == heldPage && Time.unscaledTime < holdRenewAt) return;
            if (!BossRushCoop.SendToHost(HoldTopic, new HoldReport { Id = id ?? string.Empty, Page = page, Run = runId,
                Token = sceneToken, Epoch = BossRushCoop.LocalReadyEpoch, Scene = sceneGeneration })) return;
            heldId = id; heldPage = page; holdRenewAt = Time.unscaledTime + HoldRenewSeconds;
        }

        private void OnHoldReport(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene || message.IsFromHost) return;
            RefreshCoopNpcScope();
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(message.SenderId);
            HoldReport report = message.Read<HoldReport>();
            if (player == null || !player.IsConnected || report == null
                || string.IsNullOrEmpty(report.Epoch) || report.Epoch != player.ReadyEpoch
                || report.Run != runId || report.Scene != sceneGeneration
                || string.IsNullOrEmpty(report.Token) || report.Token != sceneToken) return;
            holds.Remove(player.Id);
            Actor actor;
            if (string.IsNullOrEmpty(report.Id) || !player.IsAlive || player.Character == null
                || !actors.TryGetValue(report.Id, out actor) || actor.Object == null) return;
            Vector3 gap = player.Character.transform.position - actor.Object.transform.position;
            if (gap.sqrMagnitude > HoldMeters * HoldMeters) return;
            holds[player.Id] = new HoldLease { Npc = actor.Object.transform, Page = report.Page, Until = Time.unscaledTime + HoldLeaseSeconds };
        }

        private void SubscribeHolds() { holdSubscription = BossRushCoop.Register(HoldTopic, OnHoldReport); }

        private void ClearHolds() { holds.Clear(); heldId = null; heldPage = false; holdRenewAt = 0f; }

        private void DisposeHolds()
        {
            if (holdSubscription != null) holdSubscription.Dispose();
            holdSubscription = null;
            ClearHolds();
        }
    }
}
