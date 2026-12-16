using System;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal static class MoonwatchDevices
    {
        internal static string Bell { get { return L10n.T("摇响铜铃叫船", "Ring the brass bell for the ferry"); } }
        internal static string Called { get { return L10n.T("铜铃声传过河面，对岸船家解缆摇桨过来了。", "The chime carries across the water — the boatman unties and rows over."); } }
        internal static string Crane { get { return L10n.T("扳动门机起吊开关", "Engage gantry hoist"); } }
        internal static string Resume { get { return L10n.T("接着绞起半空的铁箱", "Resume Winching the Hanging Crate"); } }
        internal static string Zip { get { return L10n.T("挂上滑车", "Hook onto the trolley"); } }
        internal static string Card { get { return L10n.T("刷门禁卡开保险柜室", "Swipe Dam Access Card"); } }
        internal static string Key { get { return L10n.T("拧开军械库大锁", "Unlock Armory Door"); } }
        internal static string Receded { get { return L10n.T("洪峰退了，下游沙洲上好像挂住了冲下来的包。", "The flood crest has passed — something washed up on the downstream sandbar."); } }
        internal static string Lift { get { return L10n.T("工业电梯", "Plant Freight Lift"); } }
        internal static string Well { get { return L10n.T("拉开内侧插销，推开井盖爬出去", "Pull inside latch and push open manhole cover"); } }
        internal static string Outlet { get { return L10n.T("拉开内侧插销，顺检修梯钻出水帘上岸", "Pull inside latch and climb ladder through the water curtain"); } }
        internal static string Tail { get { return L10n.T("顺尾水闸门槽爬梯上平台", "Climb tailrace gate-slot ladder to outer deck"); } }
        internal static string Power { get { return L10n.T("合上主电闸", "Close main breaker"); } }
        internal static string Powered { get { return L10n.T("主闸已合上，电流嗡嗡地往坝顶和厂房送过去了。", "Main breaker closed — power hums out toward the crest and powerhouse."); } }
        internal static string Lever { get { return L10n.T("拉下泄洪闸把手", "Pull spillway gate lever"); } }
        internal static string Alarm { get { return L10n.T("【全坝广播】泄洪警笛拉响！请河滩、低栈道与导流洞出口人员立即撤往高处！", "[Dam PA] Spillway siren sounding! Clear the shoals, low catwalk, and tunnel outlet immediately!"); } }

        internal static MoonwatchDeviceInteractable Bind(GameObject world, string path, float seconds, Func<string> title, Func<bool> canUse, Action callback)
        {
            var mark = world.transform.Find("Markers/" + path);
            if (mark == null) throw new InvalidOperationException(path);
            return Bind(mark, seconds, title, canUse, callback);
        }

        internal static MoonwatchDeviceInteractable Bind(Transform mark, float seconds, Func<string> title, Func<bool> canUse, Action callback)
        {
            var device = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchDeviceInteractable>(
                mark, "Operate", Vector3.up * .9f, c => c.Bind(mark.name, seconds, title, canUse, callback));
            if (!device) throw new InvalidOperationException(mark.name);
            // 官方交互在脚底上方 0.5 米、向前 0.2 米处查询。标记点可能在柜面里面。
            var reach = device.GetComponent<SphereCollider>();
            reach.center = Vector3.down * .35f;
            reach.radius = .9f;
            return device;
        }
    }

    public sealed class MoonwatchDeviceInteractable : BossRushBuildingInteractableBase
    {
        private string key = "BossRush_Moonwatch_Device";
        private Func<string> label;
        private string labelText;
        private Func<bool> available;
        private Action action;

        protected override string InteractNameKey { get { return key; } }
        protected override string LogPrefix { get { return MoonwatchRaidScene.LogTag + " "; } }

        internal void Bind(string id, float seconds, Func<string> title, Func<bool> canUse, Action callback)
        {
            key = "BossRush_Moonwatch_Device_" + id;
            label = title;
            available = canUse;
            action = callback;
            Relabel();
            // 读条时长是官方 InteractableBase 的私有序列化字段，AddComponent 出来恒为 0；写进去再读回核对。
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", seconds);
            if (Mathf.Abs(InteractTime - seconds) > 0.01f)
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 机关读条时长没有写进官方字段（可能已改名），将变成立即完成：" + id);
        }

        /// <summary>
        /// 交互名在靠近时按当前语言取，字有变化才重新注入。
        /// </summary>
        private void Relabel()
        {
            if (label == null) return;
            string text = label();
            if (string.Equals(text, labelText, StringComparison.Ordinal)) return;
            labelText = text;
            LocalizationHelper.InjectLocalization(key, text);
            ApplyInteractName("bind");
        }

        internal Func<float> HoldSeconds;
        internal Action<bool> Operating;
        internal Action AdvanceRide;

        protected override void OnInteractStart(CharacterMainControl who)
        {
            base.OnInteractStart(who);
            if (who == CharacterMainControl.Main) Operating?.Invoke(true);
        }

        protected override void OnInteractStop()
        {
            Operating?.Invoke(false);
            base.OnInteractStop();
        }

        protected override void OnUpdate(CharacterMainControl who, float deltaTime)
        {
            base.OnUpdate(who, deltaTime);
            if (who == CharacterMainControl.Main && deltaTime > 0) AdvanceRide?.Invoke();
        }

        protected override bool IsBuildingInteractable()
        {
            if (available == null || !available()) return false;
            if (HoldSeconds != null)
            {
                float time = HoldSeconds();
                if (Mathf.Abs(InteractTime - time) > .01f) ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", time);
            }
            Relabel();
            return true;
        }

        protected override void OnInteractCompleted()
        {
            if (action != null && available()) action();
        }
    }
}
