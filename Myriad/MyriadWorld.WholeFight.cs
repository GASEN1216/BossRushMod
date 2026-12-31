using System;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using Pathfinding;
using UnityEngine;
using Object = UnityEngine.Object;
using Post = BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadTenants
    {
        private CharacterMainControl dropFirst, dropSecond;
        internal void PairDrops(CharacterMainControl first, CharacterMainControl second)
        {
            dropFirst=first;
            dropSecond=second;
        }

        // 天桥西翼直接走出缺口也有真实的下落过程，但不经过收桥事件，不能计入同拍落敌。
        internal bool PairLeavingRoof(CharacterMainControl actor)
        {
            return actor && tracked.TryGetValue(actor.transform,out var guest) && guest.Drop!=null &&
                guest.Drop.Landing.Deck==MyriadDeck.Gallery;
        }

        // 同一次收桥中，两个相邻脚点可能吸附到同一个下层节点。保留先落者的目标，
        // 后一个按两人离桥时的相对方向分开，起飞前确定轨迹，落地不再瞬移。
        private Vector3 PairLanding(Guest g,MyriadHouse landing,Vector3 point,Vector3 goal)
        {
            var mate=g.Actor==dropFirst ? dropSecond : g.Actor==dropSecond ? dropFirst : null;
            if (!mate || !tracked.TryGetValue(mate.transform,out var other) || other.Drop==null ||
                other.Drop.Landing!=landing) return goal;
            var fall=other.Drop;
            Vector3 anchor=landing.Position+fall.Local;
            anchor.y=goal.y;
            if ((anchor-goal).sqrMagnitude>1.55f*1.55f) return goal;
            Vector3 away=point-fall.From;
            away.y=0;
            away=away.sqrMagnitude>.01f ? away.normalized : Vector3.right;
            for (int i=0;i<16;++i)
            {
                int turn=i%8;
                float angle=((turn+1)/2)*((turn&1)==1 ? 45f : -45f);
                var candidate=anchor+Quaternion.Euler(0,angle,0)*away*(i<8 ? 1.94f : 1.36f);
                var local=candidate-landing.Position;
                if (Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.z))>8.55f ||
                    !landing.FloorBetween(anchor,candidate) ||
                    !Physics.Raycast(candidate+Vector3.up*.48f,Vector3.down,out var hit,.82f,1<<7,QueryTriggerInteraction.Ignore))
                    continue;
                candidate.y=hit.point.y;
                if (!Physics.CheckCapsule(candidate+Vector3.up*.38f,candidate+Vector3.up*1.42f,
                    .34f,landing.ObstacleLayers,QueryTriggerInteraction.Ignore)) return candidate;
            }
            return goal;
        }
    }

    internal sealed partial class MyriadWorld
    {
        internal const string WholeName = "BossRush_Myriad_M4B.boss_name";
        private Duel whole, partner;
        private bool wholeFalling, partnerFalling;
        private MyriadDeck FightDeck { get { return whole==null ? MyriadDeck.Gallery : whole.Post.Home.Deck; } }

        internal void LandedFighter(CharacterMainControl actor,MyriadHouse landing)
        {
            if (wraiths.Contains(actor)) { TendWraith(actor); return; }
            if (!WholeUnmasked || wholeDefeated || whole==null || partner==null) return;
            Duel fighter;
            if (actor==whole.Actor) { wholeFalling=false; fighter=whole; }
            else if (actor==partner.Actor) { partnerFalling=false; fighter=partner; }
            else return;
            SetFightFloor(fighter,landing);
            Debug.Log("[Myriad] K04_LANDED boss="+(fighter==whole)+" at="+landing.Deck+" hp="+actor.Health.CurrentHealth);
        }

        private void SetFightFloor(Duel fighter,MyriadHouse landing)
        {
            fighter.Post.Home=landing;
            var ai=fighter.Post.AI;
            ai.patrolPosition=fighter.Actor.transform.position;
            ai.searchedEnemy=null;
            ai.aimTarget=null;
            Navigation.Bind(landing.Deck,fighter.Actor);
            PauseFighter(fighter);
            fighter.Duty.Walk=0;
        }

        // 真身留在实际落地处。两人掉到不同层时，掌鼓人从别层经远端的通路赶来。
        // 在收桥、腾空和换层期间均不放置，也不把同伴搬到枪口前。
        private bool MeetFighter()
        {
            if (partner.Post.Home.Deck==FightDeck) return true;
            ShowFighter(partner,false);
            if (Current!=FightDeck || Traveling || InCloset || shifting || !Navigation.Ready) return false;
            var at=whole.Actor.transform.position;
            var house=Find(FightDeck,at);
            if (house==null || Tenants.Frozen(house)) return false;
            Vector3 from=at-shotOwner.transform.position;
            from.y=0;
            if (from.sqrMagnitude<.1f) from=Vector3.forward;
            Vector3 spot;
            if (!StandWhole(house,at-house.Position+from.normalized*7f,out spot)) return false;
            partner.Actor.SetPosition(spot);
            Tenants.Register(partner.Actor);
            SetFightFloor(partner,house);
            ShowFighter(partner,true);
            Pose(partner.Actor,MyriadPose.Landing,.42f);
            sounds.Play("P10",spot);
            return true;
        }
        private Health wholeHealth;
        private int wholeGeneration;
        private bool wholePreparing, wholeFinished, wholeDefeated, wholeHalf, wholeMusic, lastRoll, wholeDrawn;
        private float wholeRetry, wholeBorn, rollDue, rollAgain, rollBark, slamDue, slamNext, lastInput, wholeSpeakAt;
        private Vector3 copiedRoll;
        private float interceptTime, lastImpact;
        private bool intercept;
        private MyriadHouse impactHouse;
        private Vector3 impactLocal;

        private static void RemoveFighter(Duel d)
        {
            if (d==null || !d.Actor) return;
            d.Release();
            d.Actor.gameObject.SetActive(false);
            Object.Destroy(d.Actor.gameObject);
        }

        private void SetWholeMusic(bool on)
        {
            if (wholeMusic==on || whole==null) return;
            wholeMusic=on;
            sounds.Boss("M2a",whole.Actor,on);
        }

        private void ResetWhole()
        {
            ++wholeGeneration;
            wholePreparing=false;
            SetWholeMusic(false);
            StopWholeStage();
            if (wholeHealth)
            {
                wholeHealth.OnHealthChange.RemoveListener(WholeLife);
                wholeHealth.OnDeadEvent.RemoveListener(WholeDown);
            }
            wholeHealth=null;
            Tenants?.PairDrops(null,null);
            RemoveFighter(whole);
            RemoveFighter(partner);
            if (reserveKeeper) Object.Destroy(reserveKeeper.gameObject);
            reserveKeeper=null;
            whole=partner=null;
            wholeFalling=partnerFalling=false;
            WholeUnmasked=wholeDefeated=wholeFinished=intercept=wholeHalf=lastRoll=wholeDrawn=false;
            rollDue=rollAgain=rollBark=slamDue=slamNext=lastInput=wholeRetry=lastImpact=interceptTime=wholeSpeakAt=0;
            if (!disposed) paper?.Reveal(false);
        }

        private void PauseWhole()
        {
            if (!WholeUnmasked && !keeperTea) return;
            PauseFighter(whole);
            PauseFighter(partner);
            slamDue=rollDue=0;
            if (Current!=FightDeck) SetWholeMusic(false);
        }

        private static void PauseFighter(Duel d)
        {
            if (d==null || !d.Actor) return;
            d.Release();
            if (d.Actor.gameObject.activeInHierarchy) d.Duty.Stop();
            d.Cool=Time.time+1f;
        }

        private void ShowFighter(Duel d,bool show)
        {
            if (d==null || !d.Post.Alive || d.Actor.gameObject.activeSelf==show) return;
            if (!show) PauseFighter(d);
            d.Actor.gameObject.SetActive(show);
            if (!show) return;
            SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(d.Actor);
            d.Duty.Take(true);
            d.Duty.Stop();
            d.Cool=Time.time+1.25f;
            Tenants.Register(d.Actor);
            Navigation.Bind(d.Post.Home.Deck,d.Actor);
        }

        private static Item DressCopy(Item source,Slot target,int depth)
        {
            if (target==null) return null;
            if (!source)
            {
                var old=target.Content;
                if (old) { old.Detach(); old.DestroyTree(); }
                return null;
            }
            // 不序列化背包、保险箱、词条归属或任务物。只按外观件与枪装配件重新取实例。
            var piece=ItemAssetsCollection.InstantiateSync(source.TypeID);
            try
            {
                if (!piece || piece.TypeID!=source.TypeID || !target.CanPlug(piece)) return null;
                if (GameplayDataSettings.Tags.DestroyOnLootBox) piece.Tags.Add(GameplayDataSettings.Tags.DestroyOnLootBox);
                if (depth>0 && source.Slots!=null && piece.Slots!=null)
                    foreach (Slot part in source.Slots)
                        if (part!=null && part.Content)
                            DressCopy(part.Content,SkyIslandBossForge.FindSlot(piece,part.Key),depth-1);
                Item displaced;
                if (!target.Plug(piece,out displaced)) return null;
                var result=piece;
                piece=null;
                if (displaced) displaced.DestroyTree();
                return result;
            }
            finally { if (piece) piece.DestroyTree(); }
        }

        private static int BorrowCaliber(Item gunItem,ItemSetting_Gun original,ItemSetting_Gun copy)
        {
            var bullet=original.GetCurrentLoadedBullet();
            if (bullet && copy.IsValidBullet(bullet)) return bullet.TypeID;
            int target=original.TargetBulletID;
            var round=target>0 ? ItemAssetsCollection.GetPrefab(target) : null;
            if (round && copy.IsValidBullet(round)) return target;
            var tags=GameplayDataSettings.Tags;
            if (tags==null || tags.Bullet==null) return 0;
            var filter=default(ItemFilter);
            filter.requireTags=new[]{tags.Bullet};
            filter.caliber=gunItem.Constants.GetString("Caliber",null);
            filter.minQuality=1;filter.maxQuality=99;
            var types=ItemAssetsCollection.GetAllTypeIds(filter);
            if (types!=null) foreach (int type in types)
            {
                if (type<=0 || LootBlacklistRegistry.Contains(type)) continue;
                var spare=ItemAssetsCollection.GetPrefab(type);
                if (spare && copy.IsValidBullet(spare)) return type;
            }
            return 0;
        }

        private void MirrorPlayer(CharacterMainControl actor)
        {
            // 先请原版收回手持代理，再替换并销毁预设枪。避免代理仍指向已经脱槽的枪。
            if (actor.CurrentHoldItemAgent) actor.agentHolder.ChangeHoldItem(null);
            var model=shotOwner.characterModel;
            if (!model || !actor.characterModel) throw new InvalidOperationException("missing mirror body");
            if (model.CustomFace && actor.characterModel.CustomFace)
                actor.characterModel.SetFaceFromData(model.CustomFace.ConvertToSaveData());
            if (actor.modelRoot && shotOwner.modelRoot) actor.modelRoot.localScale=shotOwner.modelRoot.localScale;
            foreach (var key in new[]{"Armor","Helmat","Headset","FaceMask","Backpack"})
            {
                var source=SkyIslandBossForge.FindSlot(shotOwner.CharacterItem,key);
                if (source!=null) DressCopy(source.Content,SkyIslandBossForge.FindSlot(actor.CharacterItem,key),0);
            }
            var primary=shotOwner.PrimWeaponSlot()?.Content;
            if (!primary) primary=shotOwner.SecWeaponSlot()?.Content;
            var gun=primary?primary.GetComponent<ItemSetting_Gun>():null;
            if (gun)
            {
                var actual=DressCopy(primary,actor.PrimWeaponSlot(),4);
                var settings=actual?actual.GetComponent<ItemSetting_Gun>():null;
                if (settings)
                {
                    int round=BorrowCaliber(primary,gun,settings);
                    if (round>0)
                    {
                        settings.SetTargetBulletType(round);
                        SkyIslandEnemyArmory.TopUpReserve(actor.CharacterItem,settings,round,WholeName);
                        actor.gameObject.AddComponent<SkyIslandAmmoKeeper>().Bind(actor,round,0,WholeName);
                    }
                    if (actor.agentHolder.ChangeHoldItem(actual) as ItemAgent_Gun)
                    {
                        if (round>0) actor.TryToReload();
                        return;
                    }
                }
            }
            var blade=shotOwner.MeleeWeaponSlot()?.Content;
            var copy=blade?DressCopy(blade,actor.MeleeWeaponSlot(),1):null;
            if (copy && actor.agentHolder.ChangeHoldItem(copy)) return;
            // 空装出击仍须有能交战的实体。保留原版底模的实装武器。
            actor.SwitchToFirstAvailableWeapon();
        }

        // 两位不占常规岗位，因此各自校验视线。实体挡弹层和不挡弹的纸窗都不能透视出手。
        private bool WholeCover(Vector3 at,Vector3 to)
        {
            var masks=GameplayDataSettings.Layers;
            return Physics.Linecast(at+Vector3.up*.8f,to+Vector3.up*.8f,
                masks.wallLayerMask.value|masks.blockBulletLayers.value|(1<<paperLayer),QueryTriggerInteraction.Ignore);
        }

        internal CharacterMainControl WholeShadow(bool keeperBody)
        {
            var duel=keeperBody ? partner : whole;
            if (duel==null || !duel.Post.Alive || !duel.Actor.gameObject.activeInHierarchy) return null;
            return duel.Actor;
        }

        private bool ClearWhole(MyriadHouse room,Vector3 at)
        {
            var masks=GameplayDataSettings.Layers;
            return room!=null && Find(room.Deck,at)==room &&
                Physics.Raycast(at+Vector3.up*.5f,Vector3.down,.86f,masks.groundLayerMask,QueryTriggerInteraction.Ignore) &&
                !Physics.CheckCapsule(at+Vector3.up*.38f,at+Vector3.up*1.42f,.34f,
                    masks.wallLayerMask.value|masks.fowBlockLayers.value,QueryTriggerInteraction.Ignore);
        }

        private bool StandWhole(MyriadHouse room,Vector3 local,out Vector3 found)
        {
            found=default;
            float best=float.PositiveInfinity;
            foreach (var step in room.Walk)
            {
                if (Mathf.Max(Mathf.Abs(step.x),Mathf.Abs(step.y))>8.6f) continue;
                Vector3 at=room.Position+new Vector3(step.x,.035f,step.y);
                float score=(room.Position+local-at).sqrMagnitude;
                if (score>=best || (shotOwner.transform.position-at).sqrMagnitude<2.8f ||
                    (whole!=null && whole.Actor && (whole.Actor.transform.position-at).sqrMagnitude<3f) ||
                    !ClearWhole(room,at)) continue;
                best=score;
                found=at;
            }
            return best<float.PositiveInfinity;
        }

        private async UniTask<Duel> IssueWhole(bool enemy,MyriadHouse room,Vector3 at,int generation)
        {
            CharacterRandomPreset clone=null;
            CharacterMainControl actor=null;
            bool keep=false;
            try
            {
                MyriadSlot slot=null;
                foreach (var p in Enemies.Posts)
                    if (p.Slot.Chief==(enemy ? MyriadChief.Mirror : MyriadChief.Drum)) { slot=p.Slot; break; }
                if (slot==null) throw new InvalidOperationException("whole preset");
                if (!enemy && reserveKeeper)
                {
                    actor=reserveKeeper;
                    reserveKeeper=null;
                }
                else
                {
                    var basis=BestiaryData.OfficialPreset(slot.Preset);
                    if (!basis) throw new InvalidOperationException(slot.Preset);
                    clone=Object.Instantiate(basis);
                    MyriadCombatTuning.Tune(clone,basis,slot,Session.Host.GetBossHealthMultiplier());
                    clone.name="BossRush_Myriad_"+(enemy?"Whole":"Keeper")+"(Clone)";
                    clone.nameKey=enemy?WholeName:slot.NameKey;
                    clone.team=enemy?Teams.scav:Teams.player;
                    clone.exp=0;
                    clone.hasCashChance=0;
                    clone.hasSoul=clone.hasSkill=clone.showName=clone.dropBoxOnDead=false;
                    clone.showHealthBar=clone.isBoss=enemy;
                    if (enemy)
                    {
                        clone.health=MyriadCombatTuning.Life(MyriadChief.Drum)*Session.Host.GetBossHealthMultiplier();
                        Sign(WholeName,"M4B.boss_name");
                    }
                    actor=await clone.CreateCharacterAsync(at,Vector3.forward,-1,null,false);
                    if (disposed || generation!=wholeGeneration || !Root || !shotOwner) return null;
                    if (!actor || !actor.Health || !actor.CharacterItem || !actor.characterModel)
                        throw new InvalidOperationException("whole body");
                    actor.gameObject.AddComponent<TidegatePresetOwner>().Preset=clone;
                    clone=null;
                    // 联手时的掌鼓人和鼓楼里是同一身衣服。
                    if (!enemy) MyriadChiefLook.Apply(actor,slot);
                }
                if (disposed || generation!=wholeGeneration || Current!=MyriadDeck.Gallery || shifting ||
                    Tenants.Frozen(room) || !ClearWhole(room,at)) return null;
                var ai=actor.GetComponentInChildren<AICharacterController>(true);
                if (!ai || !actor.GetComponentInChildren<Seeker>(true)) throw new InvalidOperationException("whole navigation");
                actor.transform.SetParent(Root,true);
                actor.SetTeam(enemy?Teams.scav:Teams.player);
                if (enemy && !Team.IsEnemy(actor.Team,Teams.player)) actor.SetTeam(Teams.wolf);
                if (enemy && !Team.IsEnemy(actor.Team,Teams.player)) throw new InvalidOperationException("whole hostility");
                actor.SetPosition(at);
                actor.gameObject.SetActive(true);
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(actor);
                actor.Health.SetInvincible(true);
                actor.Health.showHealthBar=enemy;
                var duel=new Duel(new Duty(new Post { Slot=slot,Actor=actor,AI=ai,Issued=true,Home=room }));
                duel.Duty.Take(true);
                duel.Duty.Stop();
                ai.patrolPosition=at;
                ai.searchedEnemy=null;
                ai.aimTarget=null;
                actor.Trigger(false,false,true);
                if (enemy) MirrorPlayer(actor);
                else ai.PutBackWeapon();
                Tenants.Register(actor);
                Navigation.Bind(MyriadDeck.Gallery,actor);
                keep=true;
                return duel;
            }
            finally
            {
                if (!keep && actor) { actor.gameObject.SetActive(false); Object.Destroy(actor.gameObject); }
                if (clone) Object.Destroy(clone);
            }
        }

        private async UniTaskVoid IssuePair(bool tea)
        {
            if (wholePreparing) return;
            wholePreparing=true;
            int generation=wholeGeneration;
            Duel a=null,b=null;
            try
            {
                var room=tea?Hall(19):LowHome;
                Vector3 spot;
                if (!tea)
                {
                    if (!PickBreach(room,out spot)) return;
                    a=await IssueWhole(true,room,spot,generation);
                    if (generation!=wholeGeneration || disposed || a==null) return;
                    a.Actor.gameObject.SetActive(false);
                }
                var preferred=tea?teaKeeperSeat:Quaternion.Euler(0,breachSide*90f,0)*new Vector3(3.7f,0,5.2f);
                if (tea)
                {
                    spot=room.Position+teaKeeperSeat+Vector3.up*.035f;
                    if ((shotOwner.transform.position-spot).sqrMagnitude<1f || !ClearWhole(room,spot)) return;
                }
                else if (!StandWhole(room,preferred,out spot)) return;
                b=await IssueWhole(false,room,spot,generation);
                if (disposed || generation!=wholeGeneration || b==null || Current!=MyriadDeck.Gallery || shifting ||
                    (tea?!keeperTea:!WholeUnmasked)) return;
                partner=b;
                b=null;
                if (tea) { SitKeeper(); return; }
                whole=a;
                a=null;
                Tenants.PairDrops(whole.Actor,partner.Actor);
                wholeHealth=whole.Actor.Health;
                wholeHealth.OnHealthChange.AddListener(WholeLife);
                wholeHealth.OnDeadEvent.AddListener(WholeDown);
                ShowFighter(whole,true);
                BeginBreach();
            }
            catch (Exception e)
            {
                if (!disposed && generation==wholeGeneration)
                    Debug.LogWarning("[Myriad] K04 actor issue "+e);
            }
            finally
            {
                RemoveFighter(a);
                RemoveFighter(b);
                if (generation==wholeGeneration) { wholePreparing=false; wholeRetry=Time.time+2f; }
            }
        }

        private void WholeLife(Health hp)
        {
            if (disposed || !WholeUnmasked || hp!=wholeHealth || wholeDefeated || lastImpact>0 || intercept) return;
            if (!wholeHalf && hp.CurrentHealth<=hp.MaxHealth*.5f)
            {
                wholeHalf=true;
                battleCalls.Hold(Time.time);
                Narrate("M4B.boss_half");
                wholeSpeakAt=Time.time+3f;
            }
            if (hp.CurrentHealth>0) return;
            // 最后一枪在实际存活的两个身体上演出。结束时仍走官方 Health 死亡事件。
            intercept=true;
            hp.SetInvincible(true);
            hp.SetHealth(1f);
            interceptTime=0;
            ResetFinalLine();
            nextFinalTry=0;
            finalCaught=finalArmed=reserveTried=false;
            finalShots=0;
        }

        private void WholeDown(DamageInfo info)
        {
            if (disposed || wholeDefeated || !WholeUnmasked) return;
            wholeDefeated=true;
            Tenants.PairDrops(null,null);
            UnwatchFinal();
            wholeBorn=Time.time;
            // 真实死亡即落盘。告别期间阵亡或断开战局也不要求玩家重打，笔记在散成木屑后才揭示。
            SaveWholeVictory();
            SetWholeMusic(false);
            Narrate("M4B.boss_down");
            if (partner!=null && partner.Actor)
            {
                partner.Duty.Stop();
                impactHouse=Find(FightDeck,partner.Actor.transform.position);
                impactLocal=partner.Actor.transform.position-impactHouse.Position;
            }
            Debug.Log("[Myriad] K04_WHOLE_DOWN caught="+finalCaught+" shots="+finalShots);
        }

        private void TickWhole(Vector3 player)
        {
            if (breachActive) RefreshBreach();
            if (keeperTea) { TickKeeperTea(player); return; }
            if (!WholeUnmasked || wholeFinished || !shotOwner || !shotOwner.Health || shotOwner.Health.IsDead) return;
            bool here=Current==FightDeck && !Traveling && !InCloset;
            if (wholeDefeated) { EndWhole(here); return; }
            if (whole==null)
            {
                if (here && Time.time>=wholeRetry && !shifting && Navigation.Ready &&
                    (LowHome.Position-player).sqrMagnitude<21*21) IssuePair(false).Forget();
                return;
            }
            if (!whole.Actor || partner==null || !partner.Actor)
            {
                Debug.LogWarning("[Myriad] K04 pair lost, retry");
                ResetWhole();
                WholeUnmasked=alliedThisRun=true;
                paper?.Reveal(true);
                wholeRetry=Time.time+1f;
                return;
            }
            bool bossInAir=wholeFalling || whole.Post.Home.Deck==MyriadDeck.Eaves && Tenants.PairLeavingRoof(whole.Actor);
            bool keeperInAir=partnerFalling || partner.Post.Home.Deck==MyriadDeck.Eaves && Tenants.PairLeavingRoof(partner.Actor);
            if (bossInAir || keeperInAir)
            {
                if (!bossInAir) PauseFighter(whole);
                if (!keeperInAir) PauseFighter(partner);
                return;
            }
            ShowFighter(whole,here);
            SetWholeMusic(here);
            if (!MeetFighter()) return;
            ShowFighter(partner,here);
            if (!here || shifting || !Navigation.Ready) return;
            whole.Duty.Take(true);
            partner.Duty.Take(true);
            whole.Release();
            partner.Release();
            if (StepBreach()) return;
            if (intercept) { LastShot(); return; }
            if (!whole.Actor.Dashing && !BossRushUI.IsGamePaused()) AttackWhole(player);
            HelpAgainstWhole();
        }

        private bool OpenStep(Vector3 at,Vector3 axis)
        {
            var masks=GameplayDataSettings.Layers;
            return !Physics.CapsuleCast(at+Vector3.up*.38f,at+Vector3.up*1.38f,.34f,axis,4.3f,
                masks.wallLayerMask.value|masks.fowBlockLayers.value,QueryTriggerInteraction.Ignore) &&
                ClearWhole(Find(FightDeck,at),at+axis*4.3f);
        }

        private bool PickWholeRoll(Vector3 at,Vector3 requested,out Vector3 axis)
        {
            // 床脚和窗台可能同时封住镜像方向和反向。沿同一节拍找最近的安全斜线。
            requested.y=0;
            if(requested.sqrMagnitude<.001f) requested=Vector3.right;
            requested.Normalize();
            var side=Vector3.Cross(Vector3.up,requested);
            axis=requested;
            if(OpenStep(at,axis))return true;
            for(int turn=1;turn<=3;turn++)
            {
                float along=turn==2?0:turn==1?.70710678f:-.70710678f;
                float across=turn==2?1f:.70710678f;
                axis=requested*along+side*across;
                if(OpenStep(at,axis))return true;
                axis=requested*along-side*across;
                if(OpenStep(at,axis))return true;
            }
            axis=-requested;
            return OpenStep(at,axis);
        }

        private void AttackWhole(Vector3 player)
        {
            var actor=whole.Actor;
            var at=actor.transform.position;
            Vector3 delta=player-at;
            delta.y=0;
            bool input=shotOwner.Dashing;
            if (input && !lastRoll)
            {
                rollDue=Time.time+.42f;
                lastInput=Time.time;
                copiedRoll=-shotOwner.MoveInput.normalized;
            }
            lastRoll=input;
            if (Time.time>=rollAgain && (rollDue>0 ? Time.time>=rollDue : Time.time-lastInput>5.6f))
            {
                Vector3 wanted=copiedRoll.sqrMagnitude>.4f?copiedRoll:Vector3.Cross(Vector3.up,delta);
                if (PickWholeRoll(at,wanted,out var axis))
                {
                    whole.Duty.Stop();
                    actor.SetMoveInput(axis);
                    actor.Dash();
                    if (actor.Dashing)
                    {
                        whole.Cool=Time.time+.82f;
                        rollAgain=Time.time+1.6f;
                        rollDue=0;
                        lastInput=Time.time;
                        if (Time.time>=rollBark && Time.time>=wholeSpeakAt)
                        {
                            CallOutKey("M4B.boss_skill");
                            rollBark=Time.time+14f;
                        }
                        return;
                    }
                }
                rollAgain=Time.time+.24f;
            }
            bool gun=actor.GetGun();
            if (delta.sqrMagnitude>(gun?13*13:2.25f) || WholeCover(at,player))
            {
                whole.Duty.Go(player,true,.39f);
                return;
            }
            whole.Duty.Stop();
            actor.SetAimPoint(player+Vector3.up*.93f);
            if (gun) FireAt(whole,player+Vector3.up*.93f);
            else if (Time.time>=whole.Cool)
            {
                actor.Attack();
                whole.Cool=Time.time+1.14f;
            }
        }

        private void HelpAgainstWhole()
        {
            var ally=partner.Actor;
            var target=whole.Actor;
            var at=ally.transform.position;
            var to=target.transform.position;
            float range=(at-to).sqrMagnitude;
            if (slamDue>0)
            {
                if (Time.time<slamDue) return;
                slamDue=0;
                slamNext=Time.time+2.6f;
                if (range>3.3f*3.3f || WholeCover(at,to) || target.Dashing) return;
                sounds.Play("B01",to);
                fx.Play(MyriadFx.Crash,Find(FightDeck,to).Root,to,Vector3.up,.65f);
                target.Health.Hurt(new DamageInfo(ally){ damageType=DamageTypes.realDamage,
                    damageValue=target.Health.MaxHealth*.038f,damageNormal=Vector3.up,damagePoint=to+Vector3.up*.8f });
                return;
            }
            if (range>2.4f*2.4f || WholeCover(at,to))
            {
                partner.Duty.Go(to,true,.37f);
                return;
            }
            partner.Duty.Stop();
            ally.SetAimPoint(to+Vector3.up*.8f);
            if (Time.time>=slamNext)
            {
                Pose(ally,MyriadPose.Drum,.81f);
                slamDue=Time.time+.52f;
            }
        }
    }
}
