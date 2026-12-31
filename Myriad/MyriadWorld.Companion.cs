using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private CharacterMainControl companion;
        private DuckNpcMovement companionWalk;
        private bool walkCorners,walkOn,companionMobile,clinging,rodeDown,rememberJump,rememberLoop,loopKnown;
        private float clingUntil,retryMemory,checkFollow,walkRun;
        private bool wasFollowing;
        private MyriadDeck petDeck;
        private int petCell=-1,petX,petZ;
        private ulong petVisited;
        private readonly Vector2Int[] petStart=new Vector2Int[MyriadGrid.Count];

        // 先脱开租户关系再挪排，否则桥和两侧屋会在同一帧分别搬运它。
        private void HoldCompanion()
        {
            if (!companion || clinging) return;
            clinging=true;
            Tenants.Carry(companion);
            if (companion.movementControl)
            {
                companionMobile=companion.movementControl.MovementEnabled;
                companion.movementControl.MovementEnabled=false;
            }
            walkOn=companionWalk && companionWalk.enabled;
            if (walkOn) companionWalk.enabled=false;
            companion.SetMoveInput(Vector2.zero);
        }

        private void LowerCompanion()
        {
            if (!clinging) return;
            clinging=false;
            Tenants?.Carry(null);
            if (companion && companion.movementControl) companion.movementControl.MovementEnabled=companionMobile;
            if (walkOn && companionWalk && (!companion || !companion.aiCharacterController ||
                !companion.aiCharacterController.isActiveAndEnabled)) companionWalk.enabled=true;
            walkOn=false;
        }

        private void ReleaseCompanion()
        {
            LowerCompanion();
            if (companionWalk)
            {
                companionWalk.TurnAtCorners=walkCorners;
                companionWalk.RunBeyond=walkRun;
            }
            wasFollowing=false;
            companion=null;
            companionWalk=null;
            rodeDown=rememberJump=rememberLoop=loopKnown=false;
            petVisited=0;
            petCell=-1;
            petX=petZ=0;
            checkFollow=retryMemory=clingUntil=0;
        }

        private void CompanionBeat()
        {
            if (!companion || disposed) return;
            HoldCompanion();
            clingUntil=Time.time+.6f;
        }

        private void TickCompanion(Vector3 player)
        {
            var actor=PetNestCompanionRuntime.HasCompanion ? PetNestCompanionRuntime.CompanionCharacter : null;
            if (actor!=companion || (!actor && clinging))
            {
                ReleaseCompanion();
                if (!actor) return;
                companion=actor;
                loopKnown=PetNestBond.Knows(PetNestCompanionRuntime.ActiveCompanionPetId,PetNestBond.MemoryMyriadLoop);
            }
            if (!actor) return;
            if (ride==Ride.Fall) rodeDown=true;
            if (rodeDown && ride!=Ride.Fall)
            {
                if (!Traveling && Current==toDeck && Current!=fromDeck) rememberJump=true;
                rodeDown=false;
            }
            if (Traveling || InCloset || Current==MyriadDeck.Tower)
            {
                petVisited=0;
                petCell=-1;
                petX=petZ=0;
            }
            else if (!loopKnown && !rememberLoop) WalkCompanion(player);
            if ((rememberJump || rememberLoop) && Time.time>=retryMemory)
            {
                var id=PetNestCompanionRuntime.ActiveCompanionPetId;
                if (rememberJump && (PetNestBond.Knows(id,PetNestBond.MemoryMyriadJump) ||
                    PetNestBond.Grow(id,0,PetNestBond.MemoryMyriadJump))) rememberJump=false;
                if (rememberLoop && PetNestBond.Grow(id,0,PetNestBond.MemoryMyriadLoop))
                {
                    rememberLoop=false;
                    loopKnown=true;
                }
                retryMemory=Time.time+2;
            }
            bool movingRoom=(shifting && Current==moving) || TowerMoving;
            if (movingRoom || Traveling || InCloset || Time.time<clingUntil)
            {
                HoldCompanion();
                if (Traveling || plunge) clingUntil=Time.time+.48f;
                var who=CharacterMainControl.Main;
                if (who) player=who.transform.position;
                var at=player+Vector3.up*.045f+(who?who.transform.right:Vector3.right)*.29f;
                if ((actor.transform.position-at).sqrMagnitude>.0004f) actor.SetPosition(at);
                actor.SetMoveInput(Vector2.zero);
                return;
            }
            if (clinging)
            {
                if (!Navigation.Ready) return;
                Vector3 safe;
                if (!Navigation.TryNearest(Current,player+Vector3.back*.9f,3.8f,out safe)) safe=player;
                actor.SetPosition(safe+Vector3.up*.04f);
                LowerCompanion();
                checkFollow=0;
            }
            if (Time.time<checkFollow && (!companionWalk || companionWalk.isActiveAndEnabled==wasFollowing)) return;
            checkFollow=Time.time+.45f;
            // 跟随档在第一次收起武器后才挂第二套寻路器，两套都要绑到当前楼层。
            if (!companionWalk)
            {
                companionWalk=actor.GetComponent<DuckNpcMovement>();
                if (companionWalk)
                {
                    walkCorners=companionWalk.TurnAtCorners;
                    walkRun=companionWalk.RunBeyond;
                    companionWalk.TurnAtCorners=true;
                    if(walkRun<=0f)companionWalk.RunBeyond=companionWalk.FollowStop+1.5f;
                }
            }
            wasFollowing=companionWalk && companionWalk.isActiveAndEnabled;
            Tenants.Register(actor);
            Navigation.Bind(Current,actor);
        }

        // 用走过的有向边累计圈数。折返相互抵消，鼓换排本身不算走路，允许为绕开断门而拐弯。
        private void WalkCompanion(Vector3 at)
        {
            if (shifting && moving==Current) { petCell=-1; return; }
            int cell=CellAt(Current,at);
            if (cell==petCell && petDeck==Current) return;
            if (petCell>=0 && petDeck==Current)
            {
                if (MyriadGrid.Neighbor(petCell,1)==cell) ++petZ;
                else if (MyriadGrid.Neighbor(petCell,2)==cell) ++petX;
                else if (MyriadGrid.Neighbor(petCell,4)==cell) --petZ;
                else if (MyriadGrid.Neighbor(petCell,8)==cell) --petX;
                else { petVisited=0; petX=petZ=0; }
            }
            if (petDeck!=Current) { petVisited=0;petX=petZ=0; }
            petCell=cell;
            petDeck=Current;
            var room=AtCell(Current,cell);
            if (room==null) return;
            ulong bit=1UL<<room.Id;
            if ((petVisited&bit)==0)
            {
                petStart[room.Id]=new Vector2Int(petX,petZ);
                petVisited|=bit;
                return;
            }
            Vector2Int old=petStart[room.Id];
            rememberLoop=Mathf.Abs(petX-old.x)>=MyriadGrid.Cols || Mathf.Abs(petZ-old.y)>=MyriadGrid.Rows;
        }
    }
}
