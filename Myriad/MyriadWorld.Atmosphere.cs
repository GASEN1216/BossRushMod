using System;
using System.Collections.Generic;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private MyriadHouse kitchenSteam, flowerFloor, shadowStage;
        private BossRushGroundSheet steamSheet;
        private readonly List<BossRushStatModifierRecord> steamSight = new List<BossRushStatModifierRecord>(1);
        private float steamFrame;
        private Vector2[] leafPoints;
        private bool redrawShadow;

        private void InstallAtmosphere()
        {
            if (states.Current(MyriadSite.Kitchen).Baseline)
                kitchenSteam = Hall(2);
            if (states.Current(MyriadSite.Stage).Baseline)
            {
                shadowStage = Hall(10);
                CharacterMainControl.OnMainCharacterSlotContentChangedEvent += CostumeChanged;
            }
            if (!states.Current(MyriadSite.Flowers).Baseline)
            {
                flowerFloor = Hall(7);
                // 读花房地面实物。只取地板上 2.3 至 3.4 厘米之间的碎叶材质，不把整间当成叶堆。
                var mesh = Library.MeshFor("hall07_b_furniture");
                var vertices = mesh.vertices;
                var colors = mesh.colors32;
                var leaves = new List<Vector2>(1220);
                for (int i = 0; i < vertices.Length; ++i)
                {
                    var v = vertices[i];
                    if (colors[i].a == 14 && v.y >= .0229f && v.y <= .0341f)
                        leaves.Add(new Vector2(v.x,v.z));
                }
                if (leaves.Count == 0) throw new InvalidOperationException("Myriad flower floor has no leaf geometry");
                leafPoints = leaves.ToArray();
                CharacterSoundMaker.OnFootStepSound += CrunchLeaf;
            }
        }

        // 由正式脚步事件定时。站定、换层、房间自行运动、潜行消声都不代替一次脚步。
        private void CrunchLeaf(Vector3 at, CharacterSoundMaker.FootStepTypes type, CharacterMainControl actor)
        {
            if (disposed || Traveling || InCloset || Current != MyriadDeck.Gallery || !actor ||
                actor != CharacterMainControl.Main || type == CharacterSoundMaker.FootStepTypes.swim) return;
            var p = at - flowerFloor.Position;
            if (Mathf.Abs(p.y) > .38f || Mathf.Abs(p.x) > 9.6f || Mathf.Abs(p.z) > 9.6f) return;
            var step = new Vector2(p.x,p.z);
            foreach (var leaf in leafPoints)
                if ((step-leaf).sqrMagnitude <= .31f*.31f)
                {
                    EnemyStrikeMark.Sound("Moonwatch/sfx_mw_leaves.wav",at,.91f);
                    return;
                }
        }

        private void CostumeChanged(CharacterMainControl actor, Slot slot)
        {
            if (actor == CharacterMainControl.Main && puppet != null) redrawShadow = true;
        }

        private void TickAtmosphere(Vector3 feet)
        {
            var who = CharacterMainControl.Main;
            bool inside = Current == MyriadDeck.Gallery && !Traveling && !InCloset && who && who.Health && !who.Health.IsDead;
            if (kitchenSteam != null)
            {
                Vector3 p = feet-kitchenSteam.Position;
                bool fog = inside && Mathf.Abs(p.y)<1.4f && Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)) < 9.6f;
                if (steamSight.Count != 0 && (!fog || steamSight[0].CharacterItem != who.CharacterItem))
                    RuntimeStatModifierTracker.RemoveAll(steamSight,"Myriad kitchen");
                if (fog && steamSight.Count == 0 && who.CharacterItem)
                    RuntimeStatModifierTracker.TryAdd(who,"ViewDistance",-.70f,this,steamSight,
                        "Myriad kitchen",ModifierType.PercentageMultiply);
                if (inside && p.sqrMagnitude < 29*29 && kitchenSteam.Visual.gameObject.activeInHierarchy) Steam(p);
                else if (steamSheet != null) steamSheet.Shown = false;
            }
            if (shadowStage == null) return;
            Vector3 local = feet-shadowStage.Position;
            // 南侧观众只看台上原有的皮影。左右两座台子后方都能把主角投在对应的幕上。
            if (!inside || !who.characterModel || Mathf.Abs(local.y)>1.4f ||
                Mathf.Abs(Mathf.Abs(local.x)-4)>2.34f || local.z<5.68f || local.z>9.68f)
            {
                if (curtainOpen) puppet?.Visible(false);
                curtainOpen=false;
                return;
            }
            if (redrawShadow)
            {
                puppet?.Dispose();
                puppet=null;
                redrawShadow=false;
            }
            Curtain(who);
        }

        // 36 层薄汽和两口锅各 6 股热汽共用现有雾片、一次绘制。形变在房间局部计算，整屋移动不留尾迹。
        private void Steam(Vector3 player)
        {
            if (steamSheet != null && steamSheet.Shown && Time.time<steamFrame) return;
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (!cam) return;
            if (steamSheet == null)
            {
                var mat = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff,BossRushFxBlend.Alpha,BossRushFxKit.GainSoft);
                steamSheet = new BossRushGroundSheet(kitchenSteam.Visual,"KitchenSteam",mat,48,2,2,14);
                for (int i=0; i<steamSheet.Points.Length; ++i)
                    steamSheet.Uv[i] = new Vector2(i&1,(i>>1)&1);
            }
            float t = Time.time;
            steamFrame = t + 1f/30f;
            Vector3 right = cam.transform.right, up = cam.transform.up;
            Color water = new Color(.91f,.91f,.866f).linear;
            // 汽自己不受光。楼里黑着时压暗，只有凑到身边灯影里的那几团还看得出是白的。
            float gloom = Sight==null ? 0f : Sight.Level;
            for (int i=0; i<48; ++i)
            {
                Vector3 center;
                float width,height,alpha;
                float phase = i*2.39996f;
                float c = Mathf.Cos(phase+t*.462f), s = Mathf.Sin(phase+t*.39f);
                if (i<36)
                {
                    float x = (i%6-2.5f)*2.74f + c*.58f, z = (i/6-2.5f)*2.74f + s*.49f;
                    center = new Vector3(x,1.31f+s*.51f,z);
                    width = 6.58f+s*.92f;
                    height = 4.71f+c*.71f;
                    float d = (center-player).sqrMagnitude;
                    alpha = (.302f+.066f*c)*Mathf.Lerp(.15f,1f,Mathf.InverseLerp(1.4f,34f,d));
                }
                else
                {
                    float age = Mathf.Repeat(t*.436f+(i-36)*.58333f,1);
                    center = new Vector3(-5f+(i%2==0 ? -.9f : .9f)+c*age*.78f,
                        1.233f+1.98f*age,5+s*.57f*age);
                    width = .85f+2.15f*age;
                    height = width*1.24f;
                    alpha = .63f*Mathf.Sin(age*Mathf.PI);
                }
                water.a = alpha*Mathf.Lerp(1f,Mathf.Lerp(.52f,.07f,Mathf.InverseLerp(4f,40f,(center-player).sqrMagnitude)),gloom);
                center += kitchenSteam.Position;
                for(int corner=0;corner<4;++corner)
                {
                    int j=i*4+corner;
                    var uv=steamSheet.Uv[j];
                    steamSheet.Points[j] = center+right*((uv.x-.5f)*width)+up*((uv.y-.5f)*height);
                    steamSheet.Tints[j]=water;
                }
            }
            steamSheet.Reshape();
            steamSheet.Recolor();
            steamSheet.Shown=true;
        }

        private void DisposeAtmosphere()
        {
            CharacterSoundMaker.OnFootStepSound -= CrunchLeaf;
            CharacterMainControl.OnMainCharacterSlotContentChangedEvent -= CostumeChanged;
            RuntimeStatModifierTracker.RemoveAll(steamSight,"Myriad kitchen");
            steamSheet?.Dispose();
            steamSheet=null;
            leafPoints=null;
        }
    }
}
