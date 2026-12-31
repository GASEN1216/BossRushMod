using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ink = BossRush.BossRushUIColors;
using Skin = BossRush.BossRushInkSkin;

namespace BossRush
{
    internal sealed partial class MyriadMap
    {
        // 每个房号可出现在多块瓦上。只给有附加状态的瓦创建相应印记，不逐帧创建/销毁。
        private sealed class Tile
        {
            private const float LetterLinkLength = 16, LinkWidth = 7;
            private readonly int dx, dz;
            private readonly RectTransform root;
            private readonly Image picture;
            private Image otherFloor;
            private readonly Image[] marks = new Image[17];
            private TMP_Text caption, movement;
            private Vector2 captionHalf, captionCenter;
            private bool hasCaption, westLink, southLink;
            private LoomMark loomMark;
            private Image knot, thread;
            private static readonly Vector2[] KnotPositions = {
                new Vector2(0, 20), new Vector2(-16, 16), new Vector2(16, 16), new Vector2(0, 12),
                new Vector2(-20, 0), new Vector2(20, 0), new Vector2(0, -8), new Vector2(0, -20),
                new Vector2(-16, -16), new Vector2(16, -16), Vector2.zero,
                new Vector2(-26, 26), new Vector2(26, 26), new Vector2(-26, -26), new Vector2(26, -26)
            };

            internal Tile(Transform parent, int x, int z)
            {
                dx = x;
                dz = z;
                root = Rect("Room", parent, x * Pitch, z * Pitch, Pitch, Pitch);
                picture = Stamp("Image", root, 0, 0, 82, 82, null, Color.white);
            }

            private void Mark(int slot, string id, Sprite sprite, float x, float y, float w, float h, Color tint, bool behind = false)
            {
                Image image = marks[slot];
                if (!sprite)
                {
                    if (image) image.enabled = false;
                    return;
                }
                if (!image)
                {
                    image = marks[slot] = Stamp(id, root, x, y, w, h, sprite, tint);
                    if (behind) image.transform.SetAsFirstSibling();
                }
                else
                {
                    Vector2 position = new Vector2(x, y), size = new Vector2(w, h);
                    if (image.rectTransform.anchoredPosition != position) image.rectTransform.anchoredPosition = position;
                    if (image.rectTransform.sizeDelta != size) image.rectTransform.sizeDelta = size;
                }
                image.enabled = true;
                image.sprite = sprite;
                image.color = tint;
            }

            private static int LinkedRoom(MyriadMap map, int room, int side)
            {
                return map.Shown == MyriadDeck.Gallery || map.Shown == MyriadDeck.Well ?
                    map.Board.LinkedRoom(room, side) : -1;
            }

            private void Link(MyriadMap map, int room, int side)
            {
                int other = LinkedRoom(map, room, side);
                bool linked = other >= 0 && map.Known(other);
                bool pair = linked && map.Shown == MyriadDeck.Gallery && room < 16 && (room ^ 1) == other;
                bool east = side == MyriadGrid.East;
                // 字格只在接缝留一段短笔，给格心上下两条字带留空。
                float length = hasCaption || linked && !map.Picture(other) ? LetterLinkLength : 33;
                Color door = Ink.Divider;
                door.a = Mathf.Max(door.a, .48f);
                Mark(east ? 0 : 1, east ? "East" : "North", linked ?
                    (east ? Skin.GetBrushSprite() : Skin.GetVerticalBrushSprite()) : null,
                    east ? Pitch * .5f : 0, east ? 0 : Pitch * .5f,
                    east ? length : LinkWidth, east ? LinkWidth : length, pair ? Ink.Success : door, true);
            }

            private static string Arrows(MyriadShift move)
            {
                if (move.Row) return move.Steps > 0 ? (move.Steps == 2 ? "→→" : "→") : (move.Steps == -2 ? "←←" : "←");
                return move.Steps > 0 ? (move.Steps == 2 ? "↑↑" : "↑") : (move.Steps == -2 ? "↓↓" : "↓");
            }

            // 箭头跟屋，不跟格。先走完前几声定位这间屋，再依演奏次序画所选这一声的各步。
            private static string ForecastAt(MyriadMap map, int cell)
            {
                string path = "";
                for (int k = 0; k <= map.beat; ++k)
                {
                    var moves = map.data.Forecast[k];
                    for (int i = 0; i < moves.Count; ++i)
                    {
                        var step = moves[i];
                        int next = step.Destination(cell);
                        if (k == map.beat && next != cell) path += Arrows(step);
                        cell = next;
                    }
                }
                return path;
            }

            private void SetCaption(string name)
            {
                hasCaption = !string.IsNullOrEmpty(name);
                if (!hasCaption)
                {
                    if (caption) caption.enabled = false;
                    return;
                }
                if (!caption)
                {
                    caption = Label("Landmark", root, 0, 0, 88, 48, 17, Ink.TextSecondary);
                    caption.enableAutoSizing = false;
                    caption.overflowMode = TextOverflowModes.Overflow;
                    caption.margin = Vector4.zero;
                }
                if (caption.text == name) return;
                caption.text = name;
                caption.fontSize = 17;
                float width = caption.GetPreferredValues(name, 1000, 1000).x;
                caption.fontSize = Mathf.Clamp(17 * 88 / Mathf.Max(1, width), 13, 17);
                // 用字形墨迹的范围排版。行高里包含的行距不占圆点周围的纸面。
                caption.enabled = true;
                caption.ForceMeshUpdate(true);
                Vector2 min = Vector2.one * float.PositiveInfinity;
                Vector2 max = Vector2.one * float.NegativeInfinity;
                for (int i = 0; i < caption.textInfo.characterCount; ++i)
                {
                    TMP_CharacterInfo glyph = caption.textInfo.characterInfo[i];
                    if (!glyph.isVisible) continue;
                    min = Vector2.Min(min, glyph.bottomLeft);
                    max = Vector2.Max(max, glyph.topRight);
                }
                if (min.x < max.x && min.y < max.y)
                {
                    captionCenter = (min + max) * .5f;
                    captionHalf = (max - min) * .5f + Vector2.one;
                }
                else
                {
                    captionCenter = Vector2.zero;
                    captionHalf = caption.GetPreferredValues(name, 88, 1000) * .5f + Vector2.one;
                }
            }

            private bool HitsMark(Rect text)
            {
                for (int i = 0; i < marks.Length; ++i)
                {
                    // 选择圈与任务圈沿屋格边缘描线，内部仍可排字。
                    if (i == 2 || i == 15 || !marks[i] || !marks[i].enabled) continue;
                    RectTransform mark = marks[i].rectTransform;
                    if (text.Overlaps(new Rect(mark.anchoredPosition - mark.sizeDelta * .5f, mark.sizeDelta)))
                        return true;
                }
                // 西、南两笔由邻格绘制，可见的那半笔也需避让。
                float half = LetterLinkLength * .5f;
                return westLink && text.Overlaps(new Rect(-Pitch * .5f, -LinkWidth * .5f, half, LinkWidth)) ||
                    southLink && text.Overlaps(new Rect(-LinkWidth * .5f, -Pitch * .5f, LinkWidth, half));
            }

            private static bool HitsDot(Rect text, Vector2 center, float radius)
            {
                Vector2 nearest = new Vector2(Mathf.Clamp(center.x, text.xMin, text.xMax),
                    Mathf.Clamp(center.y, text.yMin, text.yMax));
                return (center - nearest).sqrMagnitude < radius * radius;
            }

            // 红菱、蓝圆、金线各自描底，不靠闪烁或颜色辨认。只在这块瓦第一次有结时建图。
            private void SetKnot(LoomMark mark)
            {
                if (loomMark == mark) return;
                loomMark = mark;
                if (mark == LoomMark.None)
                {
                    knot.enabled = thread.enabled = false;
                    return;
                }
                if (!knot)
                {
                    knot = Stamp("LoomMark", root, 0, 0, 22, 22, null, Ink.SurfaceSelected);
                    thread = Stamp("Thread", knot.transform, 0, 0, 16, 16, null, Ink.Accent);
                }
                bool red = mark == LoomMark.Red, blue = mark == LoomMark.Blue;
                knot.sprite = thread.sprite = red ? Skin.GetSealSprite() : blue ? Skin.GetBlotSprite() : Skin.GetBrushSprite();
                knot.color = red || blue ? Ink.SurfaceSelected : Ink.TextPrimary;
                thread.color = red ? Ink.Accent : blue ? new Color(.10f, .36f, .66f) : BossRushInkColors.Gold;
                knot.rectTransform.localRotation = Quaternion.Euler(0, 0, blue ? 0 : 45);
                knot.rectTransform.sizeDelta = red ? new Vector2(16, 16) : blue ? new Vector2(22, 22) : new Vector2(22, 9);
                thread.rectTransform.sizeDelta = red ? new Vector2(12, 12) : blue ? new Vector2(17, 17) : new Vector2(19, 5);
            }

            // 字和原有印记先落位。格心有玩家时才尝试靠角，任务圈与选择圈内不挤角。
            private void PlaceKnot(Vector2 player, float dotRadius, Vector2? other)
            {
                Vector2 position = root.anchoredPosition;
                bool rim = marks[2] && marks[2].enabled || marks[15] && marks[15].enabled || otherFloor && otherFloor.enabled;
                bool named = hasCaption && caption.enabled;
                Rect name = named ? new Rect(caption.rectTransform.anchoredPosition + captionCenter - captionHalf, captionHalf * 2) : default(Rect);
                foreach (Vector2 at in KnotPositions)
                {
                    if (rim && at.sqrMagnitude > 24 * 24) continue;
                    Rect box = new Rect(at.x - 11, at.y - 11, 22, 22);
                    if (named && name.Overlaps(box) || HitsDot(box, player - position, dotRadius) ||
                        other.HasValue && HitsDot(box, other.Value - position, dotRadius) || HitsMark(box)) continue;
                    if (knot.rectTransform.anchoredPosition != at) knot.rectTransform.anchoredPosition = at;
                    knot.enabled = thread.enabled = true;
                    return;
                }
                knot.enabled = thread.enabled = false;
            }

            internal void PlaceCaption(Rect view, Vector2 player, float dotRadius, Vector2? other)
            {
                if (hasCaption) PlaceName(view, player, dotRadius, other);
                if (loomMark != LoomMark.None) PlaceKnot(player, dotRadius, other);
            }

            private void PlaceName(Rect view, Vector2 player, float dotRadius, Vector2? other)
            {
                Vector2 position = root.anchoredPosition;
                Vector2 half = captionHalf;
                Vector2 span = Vector2.one * (Pitch * .5f - 1) - half;
                float left = Mathf.Max(-span.x, view.xMin - position.x + half.x);
                float right = Mathf.Min(span.x, view.xMax - position.x - half.x);
                float bottom = Mathf.Max(-span.y, view.yMin - position.y + half.y);
                float top = Mathf.Min(span.y, view.yMax - position.y - half.y);
                if (left <= right && bottom <= top)
                {
                    float x = Mathf.Clamp(0, left, right), y = Mathf.Clamp(0, bottom, top);
                    Vector2 dot = player - position;
                    float upper = Mathf.Clamp(dot.y + dotRadius + half.y + .25f, bottom, top);
                    float lower = Mathf.Clamp(dot.y - dotRadius - half.y - .25f, bottom, top);
                    for (int row = 0; row < 5; ++row)
                    {
                        float atY;
                        switch (row)
                        {
                            case 0: atY = y; break;
                            case 1: atY = upper; break;
                            case 2: atY = lower; break;
                            case 3: atY = top; break;
                            default: atY = bottom; break;
                        }
                        for (int column = 0; column < 3; ++column)
                        {
                            Vector2 at = new Vector2(column == 0 ? x : column == 1 ? left : right, atY);
                            Rect text = new Rect(at - half, half * 2);
                            if (HitsDot(text, dot, dotRadius) ||
                                other.HasValue && HitsDot(text, other.Value - position, dotRadius) ||
                                HitsMark(text)) continue;
                            Vector2 anchor = at - captionCenter;
                            if (caption.rectTransform.anchoredPosition != anchor) caption.rectTransform.anchoredPosition = anchor;
                            caption.enabled = true;
                            return;
                        }
                    }
                }
                // 纸边只剩一截或印记占满屋格时，完整房名仍可从页脚和详情阅读。
                caption.enabled = false;
            }

            internal void Paint(MyriadMap map)
            {
                int cell = map.CellAt(dx, dz);
                int room = map.RoomAt(cell);
                bool guide=map.Across && map.data.WholeCell==cell;
                if (guide && !otherFloor)
                    otherFloor=Stamp("LowDoorRing",root.parent,dx*Pitch,dz*Pitch,93,93,Skin.GetRingSprite(),Ink.DangerText);
                if (otherFloor) otherFloor.enabled=guide;
                bool present = map.Projection || Has(map.data.Occupied, room);
                if (root.gameObject.activeSelf != present) root.gameObject.SetActive(present);
                SetKnot(present ? map.LoomAt(room) : LoomMark.None);
                if (!present)
                {
                    hasCaption = false;
                    return;
                }
                bool known = map.Known(room);
                picture.sprite = map.Picture(room);
                picture.enabled = picture.sprite;
                picture.color = map.PictureTint(room, known);
                picture.rectTransform.sizeDelta = Vector2.one * (known ? 82 : 47 + room * 11 % 12);
                picture.rectTransform.localRotation = known ? Quaternion.identity : Quaternion.Euler(0, 0, room * 137f);
                SetCaption(!picture.enabled && known ? map.RoomName(room) : "");
                int west = hasCaption ? LinkedRoom(map, room, MyriadGrid.West) : -1;
                int south = hasCaption ? LinkedRoom(map, room, MyriadGrid.South) : -1;
                westLink = west >= 0 && map.Known(west);
                southLink = south >= 0 && map.Known(south);
                if (known)
                {
                    Link(map, room, MyriadGrid.East);
                    Link(map, room, MyriadGrid.North);
                }
                else
                {
                    if (marks[0]) marks[0].enabled = false;
                    if (marks[1]) marks[1].enabled = false;
                }
                bool here = map.selected == room;
                bool pinned = map.pins[(int)map.Shown] == room;
                bool active = !map.Projection;
                bool boss = active && map.data.Bosses.ContainsKey(room);
                bool lost = active && Has(map.data.LostRooms, room);
                bool soul = active && Has(map.data.SoulRooms, room);
                Mark(2, "Selected", here ? Skin.GetRingSprite() : null, 0, 0, 107, 107, Ink.Accent, true);
                float sealSize = hasCaption ? 19 : 23;
                Mark(3, "Pin", pinned ? Skin.GetSealSprite() : null,
                    hasCaption ? 37 : 32, hasCaption ? -36 : -31, sealSize, sealSize, Ink.Accent);
                Mark(4, "Sun", cell == MyriadGrid.Sun && map.Shown == MyriadDeck.Gallery ?
                    ModSprites.Get(ModItemIcons.IconPath("collectible_z37_sun_relief")) : null, -30, 30, 38, 38, Color.white);
                Mark(5, "Boss", boss ? BossMapBeaconFx.GetIcon() : null, 30, 30, 36, 36, Ink.DangerText);
                Mark(6, "Chalk", Has(map.chalk, room) ? ModItemIcons.ForType(BossRushItemIds.MyriadRouteChalk) : null,
                    -30, -30, 34, 34, Color.white);
                Mark(7, "Lost", lost ? MyriadIllustrations.Room(23) : null, 30, 0, 34, 34, Color.white);
                Mark(8, "Soul", soul ? ModSprites.Get(ModItemIcons.IconPath("collectible_arena_soul_orb")) : null,
                    -30, 0, 34, 34, Color.white);
                string move = "";
                if (map.strike.HasValue)
                {
                    var shove=map.strike.Value;
                    if (shove.Destination(cell)!=cell)
                        move=shove.Row ? (shove.Step>0?"→":"←") : (shove.Step>0?"↑":"↓");
                }
                else if (map.plan != null)
                {
                    if (map.plan.Move.Destination(cell) != cell) move = Arrows(map.plan.Move);
                }
                else if (!map.choosing && map.HasWarning && map.Shown != MyriadDeck.Tower && map.Shown != MyriadDeck.Eaves)
                    move = ForecastAt(map, cell);
                Mark(9, "Beat", move.Length > 0 ? Skin.GetBrushSprite() : null, 0, -33,
                    Mathf.Clamp(20 * move.Length + 6, 65, 92), 28, Ink.ButtonSurface);
                Color lamp = map.data.Lanterns[(int)map.Shown, room];
                Mark(10, "Lantern", lamp.a > 0 ? Skin.GetBlotSprite() : null, 0, 36, 25, 25, lamp);
                bool roof = active && map.Shown == MyriadDeck.Eaves;
                Mark(11, "Den", roof && Has(map.data.Dens,room) ? ModItemIcons.ForType(BestiaryItemIds.LairToken) : null,
                    -30, 30, 35, 35, Has(map.data.Prints,room) ? Ink.Accent : Color.white);
                Mark(12, "Eye", roof && Has(map.data.Eyes,room) ? ModItemIcons.ForType(BestiaryItemIds.StormCrystal) : null,
                    0, -32, 32, 32, Color.white);
                Mark(13, "Scout", roof && map.data.ScoutRoom == room ?
                    ModItemIcons.ForType(BestiaryItemIds.Banner(BestiaryEventRules.ScoutFamily)) : null,
                    -15, 12, 33, 33, Color.white);
                Mark(14, "Windscar", roof && map.data.WindscarRoom == room ?
                    ModItemIcons.ForType(BestiaryItemIds.Banner(StormSurgeRules.WindscarId)) : null,
                    15, 12, 33, 33, Color.white);
                bool errand = map.Errand(room);
                Mark(15, "Whole", errand || map.WholeHere(room) ? Skin.GetRingSprite() : null, 0, 0, 96, 96,
                    !errand ? Ink.DangerText : map.ErrandDone(map.Board) ? Ink.SuccessText : Ink.Accent);
                Mark(16, "HouseExit", map.HouseExit(room) && !roof ? SkyIslandMapMarkers.ExitIcon() : null,
                    30, -11, 34, 34, Ink.SuccessText);
                if (move.Length > 0)
                {
                    if (!movement)
                    {
                        movement = Label("Shift", root, 0, -33, 90, 30, 22, Ink.AccentFill);
                        movement.margin = Vector4.zero;
                        movement.enableWordWrapping = false;
                        movement.fontSizeMin = 13;
                    }
                    // 六箭头的交叉鼓在粗体下会超出纸上的一格。长路保留原字重、字号下限与完整笔画。
                    movement.fontStyle = move.Length > 3 ? FontStyles.Normal : FontStyles.Bold;
                    movement.enabled = true;
                    movement.text = move;
                }
                else if (movement) movement.enabled = false;
            }
        }
    }
}
