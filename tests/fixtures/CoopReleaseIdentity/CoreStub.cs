using System;
using FixtureHost;

namespace BossRush
{
#if BAD_CORE_TYPE
    public sealed class ModBehaviour { }
#else
    public sealed class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private void Awake()
        { State.CoreAwake++; if (State.ThrowAt == "awake") throw new InvalidOperationException("injected core Awake failure"); }
        protected override void OnAfterSetup()
        {
            State.CoreSetup++; State.CoreInfo = info; State.CoreMaster = master;
            if (State.ThrowAt == "setup") throw new InvalidOperationException("injected core Setup failure");
        }
        protected override void OnBeforeDeactivate()
        { State.CoreDeactivate++; if (State.ThrowAt == "deactivate") throw new InvalidOperationException("injected core deactivate failure"); }
        private void OnDestroy() { State.CoreDestroy++; }
    }
#endif
}
