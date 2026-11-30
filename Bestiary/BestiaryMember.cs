// ============================================================================
// BestiaryMember.cs - 挂在百兽志敌人身上的身份标记，同时持有它自己的克隆 preset
// ============================================================================
// 环带刷怪器造完怪后挂上：记住它是哪个家族。后续的行为调度、图鉴击杀分流和 F3 状态都从这里认人，不靠名字或 preset 文本匹配。
// 克隆 preset 要活到角色销毁：官方死亡掉落、经验与魂都还会读 characterPreset（同潮闸镇 TidegatePresetOwner）。
// 倒下的角色由官方 Health.DestroyOnDead 过一会儿销毁、收回的角色由百兽志销毁，两条路都经这里的 OnDestroy 销毁克隆。
// 组件本身不跑 Update（§4.12：没有每帧成本）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryMember : MonoBehaviour
    {
        internal string FamilyId;
        internal CharacterMainControl Character;
        internal CharacterRandomPreset Preset;

        internal bool Alive
        {
            get { return Character != null && Character.Health != null && !Character.Health.IsDead; }
        }

        private void OnDestroy()
        {
            if (Preset != null) Destroy(Preset);
            Preset = null;
        }
    }
}
