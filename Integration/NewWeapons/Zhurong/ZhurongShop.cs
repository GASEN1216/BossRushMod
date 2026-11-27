namespace BossRush
{
    /// <summary>
    /// 折翎的兵器架：好感 5 级解锁，用随身贝壳换祝融喷火器，与钟守的两只匣子共用同一条贝壳兑换事务。
    /// 挂在折翎这个永久 NPC 身上（天空岛与婚后基地都在），占他的「商店」位，不再另挂通用商店。
    /// 岛上不保证有 StockShopView，照旧用共享确认框展示单件兑换。
    /// </summary>
    internal sealed class ZhurongShopInteractable : NPCShopInteractable
    {
        private const string ShopNameKey = "BossRush_ZhurongShop";

        /// <summary>交互名随语言重注入（挂在 ZhurongWeaponConfig.InjectLocalization，切语言时整条链会再跑一遍）。</summary>
        internal static void InjectNameLocalization()
        {
            LocalizationHelper.InjectLocalization(ShopNameKey, L10n.T("折翎的兵器架", "Zheling's Weapon Rack"));
        }

        protected override void SetupInteractName()
        {
            overrideInteractName = true;
            _overrideInteractNameKey = ShopNameKey;
            InteractName = _overrideInteractNameKey;
            InjectNameLocalization();
        }

        protected override void DoInteract(CharacterMainControl character)
        {
            if (!CanTrade(character)) return;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("折翎的兵器架", "Zheling's Weapon Rack"),
                Target = L10n.T(ZhurongConfig.DisplayNameCN, ZhurongConfig.DisplayNameEN),
                Body = L10n.T("架子最底下压着一把喷火器，枪口铸成龙头。折翎说是航路上缴来的，他用不惯。\n每次兑换一件，只收背包里的贝壳。",
                    "At the bottom of the rack lies a flamethrower with a muzzle cast as a dragon's head. Zheling says it was seized on the sky lanes and never suited him.\nOne item per exchange; seashells must be in your backpack."),
                ConfirmLabel = L10n.T("兑换 · ", "Exchange · ") + ZhurongConfig.ShellCost + L10n.T(" 贝壳", " seashells"),
                CancelLabel = L10n.T("放回架上", "Leave it on the rack"),
                Danger = false,
                Anchor = gameObject,
                OnConfirm = () => Exchange(character)
            });
        }

        private bool CanTrade(CharacterMainControl player)
        {
            return ReloadMetronomeTrade.CanTradeAt(this, npcId, ZhurongConfig.VendorNpcId, player);
        }

        private void Exchange(CharacterMainControl player)
        {
            string message;
            ReloadMetronomeTrade.TryExchangeForShells(player, () => CanTrade(player), BossRushItemIds.ZhurongFlamethrower,
                ZhurongConfig.ShellCost, L10n.T("折翎把喷火器递过来，枪口还是温的。", "Zheling hands you the flamethrower. The muzzle is still warm."),
                out message);
            if (player != null) player.PopText(message, 3f);
        }
    }
}
