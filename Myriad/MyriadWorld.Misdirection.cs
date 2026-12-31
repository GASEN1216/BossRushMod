using System;
using UnityEngine;

namespace BossRush
{
    // 只在有余光事件的战局挂载。跟随相机渲染前的最终视线，暂停时也能及时收掉图像。
    [DefaultExecutionOrder(18990)]
    internal sealed class MyriadGlance : MonoBehaviour
    {
        internal MyriadWorld Owner;
        private void LateUpdate() { Owner?.Glance(); }
    }

    internal sealed partial class MyriadWorld
    {
        private MyriadPeripheralScare peripheral;
        private (int Limit,int Count,float Next) edgeBudget;
        private MyriadGlance glance;
        private ItemAgent_Gun heardGun;
        private bool glimpseBlocked = true;
        private int beatGap;
        private float dotAfter, idleFrom, lastUse, nextWhisper, secondKnock, coinAfter = -1, lastCombat;
        private Vector3 idlePoint;
        private string mimic;
        private MyriadHouse lip;

        partial void InitMisdirection()
        {
            peripheral = new MyriadPeripheralScare(this, night.Draw, edgeBudget);
            glance = Root.gameObject.AddComponent<MyriadGlance>();
            glance.Owner = this;
            mapData.Glimpse = MapGlimpse;
        }

        private bool MapGlimpse()
        {
            if (night == null || Reduced || !night.Who || Time.time < dotAfter || NearDrum(4) ||
                countdown != null || NightBlocked(night.Who.transform.position, true)) return false;
            dotAfter = Time.time + 12;
            if (night.Draw.Next(36) != 0) return false;
            dotAfter = Time.time + 240;
            return true;
        }

        internal void Glance()
        {
            if (peripheral == null) return;
            peripheral.Tick(glimpseBlocked || !CanHaunt || Reduced || BranchCinematic || map.IsOpen || sounds.InBattle ||
                Time.time < lastCombat+8f || night==null || !night.Who ||
                night.Who.useItemAction && night.Who.useItemAction.Running ||
                BossRushUI.IsOfficialHudHidden() || BossRushUI.IsGamePaused());
        }

        private bool MayDropNow(MyriadDeck deck, Vector3 p)
        {
            return night != null && !Reduced && Current == deck && !MyriadRules.VibrationOnly(Pattern) &&
                countdown == null && night.Until <= 0 && !NightBlocked(p);
        }

        // 上次落击后至少五声正常自然鼓，另层的等待、手动敲、绞盘和弹线都不消费本层的抽签。
        private bool TryDropBeat(MyriadDeck deck, Vector3 p)
        {
            return beatGap <= 0 && MayDropNow(deck,p) && night.Draw.Next(12) == 0;
        }

        private void CountNaturalBeat(bool missed)
        {
            if (missed) beatGap = 5;
            else if (beatGap > 0) --beatGap;
        }

        private void RememberPenny()
        {
            if (night != null && CanHaunt && !Reduced) coinAfter = Time.time + 300;
        }

        private void ObserveGun(ItemAgent_Gun gun)
        {
            if (ReferenceEquals(gun,heardGun)) return;
            if (!ReferenceEquals(heardGun,null)) heardGun.OnLoadedEvent -= HeardReload;
            heardGun = gun;
            if (heardGun) heardGun.OnLoadedEvent += HeardReload;
        }

        private void HeardReload()
        {
            if (!heardGun || !heardGun.GunItemSetting || !heardGun.GunItemSetting.LoadBulletsSuccess) return;
            var key = heardGun.GunItemSetting.reloadKey;
            if (!string.IsNullOrEmpty(key)) RecordAction("SFX/Combat/Gun/Reload/"+key.ToLower()+"_end");
        }

        partial void RecordAction(string key)
        {
            if (night == null || Reduced || !CanHaunt || string.IsNullOrEmpty(key)) return;
            mimic = key;
            lastUse = Time.time;
        }

        private void NightGun(DuckovItemAgent agent)
        {
            lastCombat = Time.time;
            if (night == null || Reduced || Current != MyriadDeck.Gallery || !CanHaunt || !night.Who ||
                NightBlocked(night.Who.transform.position)) return;
            var gun = agent as ItemAgent_Gun;
            if (!gun || !gun.GunItemSetting || gun.GunItemSetting.BulletCount > 0) return;
            // 空仓状态本身没有声音事件。只给真实打空的最后一发补一声现成机括，回放同一个键。
            if (sounds.Whisper("W01",night.Who.transform.position,.2f)) RecordAction("W01");
        }

        private bool EchoNextDoor(MyriadHouse room, Vector3 p)
        {
            int first = night.Draw.Next(4);
            for (int i=0; i<4; ++i)
            {
                int side = (first+i)%4;
                var axis = NightAxis(side);
                var other = Find(Current,room.Position+axis*24f);
                if (other == null || (other.Position-room.Position).sqrMagnitude > 25*25) continue;
                Vector3 from = other.Position-axis*8.9f+Vector3.up*.93f;
                Vector3 cross = Vector3.Cross(Vector3.up,axis);
                from += cross * (Vector3.Dot(p-room.Position,cross) < 0 ? -3.4f : 3.4f);
                if ((p-from).sqrMagnitude > 18*18) continue;
                if (!Physics.Linecast(p + Vector3.up*.94f,from,(1<<6)|(1<<paperLayer),QueryTriggerInteraction.Ignore)) continue;
                if (sounds.Whisper(mimic,from,.42f)) return true;
            }
            return false;
        }

        private void DoorWhispers(MyriadHouse room, Vector3 p)
        {
            float now = Time.time;
            if (secondKnock > 0 && now >= secondKnock)
            {
                secondKnock = 0;
                if (HasDarkObject()) sounds.Whisper("H13",p+Vector3.up*.54f,.12f);
            }
            if (coinAfter >= 0 && now >= coinAfter && (room.Front == "hall36" || room.Front == "hall37"))
            {
                var local = p - room.Position;
                bool near = Mathf.Abs(local.x) < 3.45f && Mathf.Abs(local.z) < 4.45f;
                if (near && lip != room && !copper)
                {
                    lip = room;
                    if (night.Draw.Next(4) == 0 && sounds.Whisper("V08",room.Position+Vector3.down*4.1f,.45f))
                    {
                        night.Say("M3.well_echo");
                        coinAfter = -1;
                        nextWhisper = now+16;
                    }
                }
                if (local.sqrMagnitude>56) lip = null;
            }
            else lip = null;
            if ((p-idlePoint).sqrMagnitude > .12f*.12f || idleFrom <= 0)
            {
                idlePoint = p;
                idleFrom = now;
            }
            if (now < nextWhisper || now < lastCombat+8 || now < idleFrom+6 || now < lastUse+6) return;
            nextWhisper = now + night.Between(8,15);
            if (mimic != null && now < lastUse+80 && night.Draw.Next(14) == 0 && EchoNextDoor(room,p))
            {
                mimic = null;
                nextWhisper = now + 85;
                return;
            }
            if (night.Draw.Next(22) == 0 && HasDarkObject() && sounds.Whisper("H13",p+Vector3.up*.54f,.16f))
            {
                night.Say("M3.dark_obj");
                secondKnock = now+.29f;
                nextWhisper = now + 120;
            }
        }

        private static bool HasDarkObject()
        {
            return MyriadItemRuntime.Count(BossRushItemIds.MyriadHouseBottle) > 0 ||
                MyriadItemRuntime.Count(BossRushItemIds.MyriadHouseScroll) > 0;
        }

        partial void TickMisdirection(Vector3 p, bool blocked)
        {
            glimpseBlocked = blocked;
            if (Reduced) mimic = null;
            if (blocked)
            {
                ObserveGun(null);
                idleFrom = 0;
                secondKnock = 0;
                return;
            }
            ObserveGun(night.Who.GetGun());
            if (Current != MyriadDeck.Gallery)
            {
                idleFrom = secondKnock = 0;
                return;
            }
            var room = Find(Current,p);
            if (room != null) DoorWhispers(room,p);
        }

        partial void DisposeMisdirection()
        {
            ObserveGun(null);
            if (glance)
            {
                glance.Owner = null;
                UnityEngine.Object.Destroy(glance);
            }
            glance = null;
            if (mapData != null) mapData.Glimpse = null;
            if (peripheral != null) edgeBudget = peripheral.Budget;
            glimpseBlocked = true;
            secondKnock = idleFrom = 0;
            mimic = null;
            lip = null;
            peripheral?.Dispose();
            peripheral = null;
        }
    }
}
