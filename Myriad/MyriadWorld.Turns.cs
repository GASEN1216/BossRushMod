using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 翻面使用独立、没有碰撞和交互的下层，正反两组网格绕同一根轴转。
        // 保持原箱位的库存和注册对象，只有朝上的一层获得交互与碰撞。
        private sealed class Turning
        {
            internal MyriadHouse Room;
            internal Transform Underside;
            internal MeshFilter Floor, Windows, Lamps;
            internal string Back, Destination;
            internal bool TurningNow, Sweep;
        }

        private readonly Turning[] rollers = new Turning[6];
        private ulong reverseRooms;
        private const float TurningTime = 1.6f;

        private static string TurnBack(int slot) { return "hall" + (33 + slot % 3); }

        private MeshFilter UndersideMesh(Transform parent, string name)
        {
            var part = MyriadHouse.Child(parent, name);
            var filter = part.gameObject.AddComponent<MeshFilter>();
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Library.Material;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return filter;
        }

        private void InstallRollers()
        {
            for (int i = 0; i < rollers.Length; i++)
            {
                var room = ById[(int)MyriadDeck.Gallery, i + 24];
                InstallAxle(room);
                var under = MyriadHouse.Child(room.Visual, "Reverse");
                under.localRotation = Quaternion.Euler(180, 0, 0);
                under.localPosition = Vector3.down * .54f;
                under.gameObject.SetActive(false);
                rollers[i] = new Turning
                {
                    Room = room, Underside = under, Back = TurnBack(i),
                    Floor = UndersideMesh(under, "Interior"),
                    Windows = UndersideMesh(under, "Windows"),
                    Lamps = UndersideMesh(under, "Lamps")
                };
            }
        }

        private ulong NextRoomFaces()
        {
            ulong occupied = 0;
            var player = CharacterMainControl.Main;
            var standing = player && !InCloset && Current == MyriadDeck.Gallery ? Find(Current, player.transform.position) : null;
            foreach (var piece in rollers)
            {
                if (piece.Room == standing || Tenants.Occupied(piece.Room))
                    occupied |= 1UL << piece.Room.Id;
            }
            return MyriadRules.FacesAfterBeat(Pattern, reverseRooms, occupied);
        }

        private void BeginTurns()
        {
            if (moving != MyriadDeck.Gallery || disposed) return;
            ulong next = NextRoomFaces();
            ulong change = next ^ reverseRooms;
            foreach (var piece in rollers)
            {
                var room = piece.Room;
                ulong bit = 1UL << room.Id;
                if ((change & bit) == 0) continue;
                piece.TurningNow = true;
                piece.Sweep = false;
                piece.Destination = (next & bit) != 0 ? piece.Back : room.Front;
                piece.Floor.sharedMesh = Library.Interior(Library.Get(piece.Destination));
                piece.Windows.sharedMesh = Library.MeshFor(piece.Destination + "_structure");
                piece.Lamps.sharedMesh = Library.MeshFor(piece.Destination + "_lights");
                piece.Underside.gameObject.SetActive(true);
                affects[room.Id] = true;
                sounds.Play("R10", room.Root);
            }
        }

        private void TickTurns(float seconds)
        {
            if (moving != MyriadDeck.Gallery || seconds <= 0f) return;
            // 减晕保持起始姿态直到中点，正常翻面在轴停时直接换面。
            if (seconds >= TurningTime) { FinishTurns(); return; }
            float t = seconds / TurningTime;
            var tilt = Quaternion.Euler(180f * (.5f - .5f * Mathf.Cos(t * Mathf.PI)), 0, 0);
            var pivot = Vector3.down * .27f;
            foreach (var piece in rollers)
            {
                if (!piece.TurningNow) continue;
                var room = piece.Room;
                if (!piece.Sweep && t > .11f)
                {
                    piece.Sweep = true;
                    sounds.Play("R11", room.Root);
                    fx.Play(MyriadFx.Turn, room.Root, room.Position + new Vector3(0, 1f, 9.5f), Vector3.forward, .92f);
                }
                room.Visual.localRotation = tilt;
                room.Visual.localPosition = pivot - tilt * pivot;
            }
        }

        private static void ProtectTurningPlayer(MyriadHouse room, MyriadKits.Kit kit, CharacterMainControl who)
        {
            Vector3 local = who.transform.position - room.Position;
            // 玩家脚下仍有足够空地就不碰坐标。换面后才有的新实心家具才需要避让。
            foreach (var s in kit.Shapes)
            {
                if (s.Kind != 0 || s.Center.y - s.Size.y * .5f > local.y + 1.7f ||
                    s.Center.y + s.Size.y * .5f < local.y + .05f ||
                    Mathf.Abs(local.x - s.Center.x) > s.Size.x * .5f + .36f ||
                    Mathf.Abs(local.z - s.Center.z) > s.Size.z * .5f + .36f) continue;
                Vector2 at = new Vector2(local.x, local.z), landing = at;
                float best = float.PositiveInfinity;
                foreach (var p in room.Walk)
                {
                    if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > 8.5f) continue;
                    float d = (p - at).sqrMagnitude;
                    if (d < best) { best = d; landing = p; }
                }
                who.SetPosition(room.Position + new Vector3(landing.x, .06f, landing.y));
                break;
            }
        }

        private void FinishTurns()
        {
            if (moving != MyriadDeck.Gallery) return;
            foreach (var piece in rollers)
            {
                if (!piece.TurningNow) continue;
                var room = piece.Room;
                piece.TurningNow = false;
                room.Visual.localRotation = Quaternion.identity;
                room.Visual.localPosition = Vector3.zero;
                piece.Underside.gameObject.SetActive(false);
                room.SetKit(piece.Destination);
                if (tints[room.Id] != 0)
                {
                    int tint = tints[room.Id];
                    tints[room.Id] = 0;
                    Relight(room.Id, tint);
                }
                room.Link(room.Doors);
                bool back = piece.Back == piece.Destination;
                if (back) reverseRooms |= 1UL << room.Id;
                else reverseRooms &= ~(1UL << room.Id);
                Loot.SetFlipped(room.Id, back);
                room.CheckChests();
                Tenants.ProtectTurns(room);
                var player = CharacterMainControl.Main;
                if (player && !InCloset && Current == MyriadDeck.Gallery && Find(Current, player.transform.position) == room)
                    ProtectTurningPlayer(room, Library.Get(piece.Destination), player);
                sounds.Play("R12", room.Root);
            }
        }
    }
}
