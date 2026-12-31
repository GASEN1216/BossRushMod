using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        internal MyriadRoster Enemies { get; private set; }

        partial void PreparePaper();
        partial void TickPaper(Vector3 player);
        partial void ClearPaper();
        partial void PreparePositions();
        partial void TickPositions(Vector3 player);
        partial void StopPositions();
        partial void OnSlide();
        partial void JumpPanels(ref bool jumped);
        private bool towerLocked=false;
        internal bool CanLeaveTower
        {
            get { return !HoldingKeeper && !towerLocked && !TowerMoving && secondSwing<=0 && guestAt<=0 &&
                (keeper==null || !keeper.Tell.Pending); }
        }
        internal bool TryTowerJump()
        {
            bool jumped=false;
            if (Current==MyriadDeck.Tower && !disposed) JumpPanels(ref jumped);
            return jumped;
        }
        internal void PausePosts() { OnSlide(); }

        internal void PrepareEnemies()
        {
            if (disposed || Enemies!=null) return;
            if (Tenants==null || Navigation==null || !Navigation.Ready)
                throw new System.InvalidOperationException("Myriad roster requires a published navigation graph");
            Enemies=arrivalRoster ?? new MyriadRoster(this);
            arrivalRoster=null;
            Enemies.Publish();
            Tenants.Roster=Enemies;
            PreparePaper();
            PreparePositions();
            BindQuestKills();
        }

        // 异层挪排时玩家仍可走动、换枪和穿门。只更新脚下这一层的投影和镜位，
        // 不推进名册、岗位、剧情或攻击。鼓楼仍按自己的节拍完整运行。
        internal bool SlideImagesOnly { get { return shifting && moving!=Current && Current!=MyriadDeck.Tower; } }

        internal void TickEnemies(Vector3 player)
        {
            if (disposed || Time.deltaTime<=0 || Enemies==null) return;
            if (shifting && Current!=MyriadDeck.Tower)
            {
                if (moving!=Current)
                {
                    if (Current==MyriadDeck.Gallery || Current==MyriadDeck.Well) TickPaper(player);
                    RefreshMirrors(InMirrorRoom(player));
                }
                return;
            }
            if(doorQuiet!=null && WatchingFinale(player))
            {
                TickPaper(player);
                return;
            }
            if (HoldStage())
            {
                TickPaper(player);
                TickEntrance();
                TickWhole(player);
                return;
            }
            Enemies.Tick(player);
            TickPaper(player);
            TickPositions(player);
        }

        internal void ClearEnemies()
        {
            // 特效与场景的销毁顺序不固定，任一清理异常都必须释放全局名册。
            try
            {
                try { EndDoorQuiet(); StopPositions(); }
                finally { ClearPaper(); }
            }
            finally
            {
                if (Tenants!=null) Tenants.Roster=null;
                Enemies?.Dispose();
                Enemies=null;
                // 在定檐门之后、导航发布之前取消入场时，预选名册还没有交给 Enemies。
                arrivalRoster?.Dispose();
                arrivalRoster=null;
            }
        }
    }
}
