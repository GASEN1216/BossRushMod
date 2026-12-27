// ============================================================================
// ModeHRuntimeModule_SeasonFlow.cs - Mode H 幕间路由与赛季终局（设计提案 §17.7-§17.8、§18.2）
// ============================================================================
// 承载 Intermission 之后的路由、转会窗口与名人堂两段提交。
//
// 冻结的出口优先级（§18.2）：
//   无存活合同选手 -> SeasonEnded
//   第 6 场胜利且有存活 -> HallOfFame -> SeasonEnded
//   第 6 场失败 -> SeasonEnded
//   第 2/4 场 -> TransferWindow
//   第 1/3/5 场 -> 下一场 MatchBrief
//
// matchIndex **只**在真正打开下一场 MatchBrief 时推进一格，且必须小于 SeasonMatchCount。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class ModeHRuntimeModule
    {
        #region 转会窗口

        private ModeHPageContent BuildTransferPageContent()
        {
            ModeHPageContent page = new ModeHPageContent();
            page.Title = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Page_Transfer");
            if (_season == null) return page;

            // 转会窗口保留（第 2、4 场后各一次），但「不换」是一键直接开打下一场；
            // 两个按钮都经 RunAutoAdvance，关窗后不再停在看盘 / 赔率页（2026-09-23 owner：场间最多按一个键）。
            ModeHOfferDto offer = EnsureTransferOffer();
            if (offer == null)
            {
                page.Body = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Summary_NoOffer");
                page.Actions.Add(new ModeHActionData
                {
                    Label = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Button_NextMatch"),
                    OnClick = delegate { RunAutoAdvance("transfer_no_offer", delegate { CloseTransferWindow("no_offer"); }); },
                });
                return page;
            }

            // 报价对象用选人卡讲清楚（立绘 + 白话），卡片本身不带按钮：签 / 不签由下面两个动作按钮承担。
            // 旁边并排一张「现任接力」：签下他换掉的就是这一位，两张摆在一起才比得出来（审查 B-34）。
            page.Body = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Transfer_Summary");
            ModeHProfileDto offered = FindSeasonProfile(offer.profileId);
            if (offered != null)
            {
                ModeHCardData card = BuildProfileCard(offered);
                card.ActionLabel = null;
                card.OnClick = null;
                card.Subtitle = L10n.T("新人 · ", "Newcomer · ") + card.Subtitle;
                page.Cards.Add(card);
            }
            ModeHProfileDto currentRelay = _season.contract != null ? FindSeasonProfile(_season.contract.contractSubProfileId) : null;
            if (currentRelay != null && offered != null)
            {
                ModeHCardData current = BuildProfileCard(currentRelay);
                current.ActionLabel = null;
                current.OnClick = null;
                current.Subtitle = L10n.T("现任接力 · ", "Current relay · ") + current.Subtitle;
                page.Cards.Add(current);
                page.Body += "\n" + L10n.T("签下他会换掉现任接力 ", "Signing him replaces your current relay, ")
                    + ResolveProfileDisplayName(currentRelay.profileId) + L10n.T("。", ".");
            }

            page.Actions.Add(new ModeHActionData
            {
                Label = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Transfer_Accept"),
                OnClick = delegate { RunAutoAdvance("transfer_accept", delegate { AcceptTransferOffer(offer); }); },
            });
            page.Actions.Add(new ModeHActionData
            {
                Label = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Transfer_Keep"),
                // 「不换人，下一场」是往前走的那一颗：本页主按钮；「签下他」是次级（两个都一键直达下一场）
                IsPrimary = true,
                OnClick = delegate { RunAutoAdvance("transfer_keep", delegate { RejectTransferOffer(offer); }); },
            });
            return page;
        }

        /// <summary>同一窗口内只抽一次 offer：关页重开不得重抽（§17.7）。</summary>
        private ModeHOfferDto EnsureTransferOffer()
        {
            if (_season == null || _runState == null) return null;
            if (_season.currentOffer != null) return _season.currentOffer;

            try
            {
                string failureReasonId;
                ModeHOfferDto offer = ModeHTransferMarket.BuildOffer(
                    _season, _runState.MatchIndex, out failureReasonId);
                if (offer == null)
                {
                    ModBehaviour.DevLog("[ModeH] 转会 offer 生成为空: "
                        + (failureReasonId != null ? failureReasonId : "none"));
                    return null;
                }
                _season.currentOffer = offer;
                TryPersistSeason("transfer_offer");
                return offer;
            }
            catch (Exception e)
            {
                LogFailure("build_offer", e);
                return null;
            }
        }

        private void AcceptTransferOffer(ModeHOfferDto offer)
        {
            if (_commandsClosed || _season == null || offer == null) return;
            if (_runState == null || _runState.Lifecycle != ModeHLifecycle.TransferWindow) return;

            try
            {
                string failureReasonId;
                ModeHContractDto proposed = new ModeHContractDto();
                proposed.contractMainProfileId = _season.contract != null
                    ? _season.contract.contractMainProfileId : null;
                proposed.contractSubProfileId = offer.profileId;
                if (!CanConstructRemainingSeason(proposed, _season.echoAssignments,
                        _runState.MatchIndex + 1, out failureReasonId))
                {
                    if (_owner != null) _owner.ShowMessage(L10n.T(
                        "签入这名选手后无法生成剩余赛程，请保留当前阵容。",
                        "The remaining schedule cannot be generated after this transfer. Keep the current roster."));
                    ModBehaviour.DevLog("[ModeH] 转会组合可行性检查失败: "
                        + (failureReasonId != null ? failureReasonId : "unknown"));
                    return;
                }
                if (!ModeHTransferMarket.TryAcceptOffer(_season, offer.offerId, out failureReasonId))
                {
                    ModBehaviour.DevLog("[ModeH] 接受 offer 失败: "
                        + (failureReasonId != null ? failureReasonId : "unknown"));
                    return;
                }
                CloseTransferWindow("offer_accepted");
            }
            catch (Exception e)
            {
                LogFailure("accept_offer", e);
            }
        }

        private void RejectTransferOffer(ModeHOfferDto offer)
        {
            if (_commandsClosed || _season == null || offer == null) return;
            if (_runState == null || _runState.Lifecycle != ModeHLifecycle.TransferWindow) return;

            try
            {
                string failureReasonId;
                ModeHTransferMarket.TryRejectOffer(_season, offer.offerId, out failureReasonId);
                CloseTransferWindow("offer_rejected");
            }
            catch (Exception e)
            {
                LogFailure("reject_offer", e);
            }
        }

        /// <summary>
        /// 接受 / 拒绝 / 过期走同一个出口（§18.2）：清 offer、落盘、打开下一场看盘。
        /// </summary>
        private void CloseTransferWindow(string reasonId)
        {
            if (_season == null || _runState == null) return;
            try
            {
                ModeHTransferMarket.ExpireOffer(_season);
                _season.currentOffer = null;
                TryPersistSeason("transfer_closed");
                OpenNextMatchBrief(reasonId);
            }
            catch (Exception e)
            {
                LogFailure("close_transfer", e);
            }
        }

        #endregion

        #region 下一场

        /// <summary>
        /// 打开下一场看盘。**这里是 matchIndex 唯一的推进点**（§18.2）：
        /// 只有真正开下一场时才 +1，且必须小于 SeasonMatchCount。
        /// </summary>
        private void OpenNextMatchBrief(string reasonId)
        {
            if (_season == null || _runState == null) return;
            try
            {
                string failureReasonId;
                if (!_runState.TryAdvanceMatchIndex(out failureReasonId))
                {
                    // 已经是最后一场：按赛季结束路由，不是错误
                    FinishSeason(failureReasonId != null ? failureReasonId : "season_complete");
                    return;
                }

                // 新一场的敌军计划必须原子替换，不能留上一场的残留
                _season.currentMatchPlan = null;
                _season.currentLoadoutLock = null;
                _season.preMatchSnapshot = null;

                if (TryTransition(_runState.Lifecycle, ModeHLifecycle.MatchBrief, reasonId))
                {
                    TryPersistSeason("match_brief");
                }
            }
            catch (Exception e)
            {
                LogFailure("open_next_brief", e);
            }
        }

        #endregion

        #region 名人堂与赛季终局

        /// <summary>
        /// 名人堂页。
        ///
        /// 此前这一页**只渲染标题和一个「确认」按钮**：记录一直在写、32 席上限也一直在守，
        /// 但 `ModeHHallOfFamePersistence.GetRecords()` 零调用，玩家打完整季进了名人堂，
        /// 看到的是一张空页。而「名人堂只有 32 席、第 33 个进来最底下那个被挤掉」正是
        /// 鸭王征程整条剧情线的锚点——看不见它，那条剧情就落在空处。
        ///
        /// `ModeHPageContent.Cards` 的注释本来就写着「五席候选、市场 offer、**名人堂条目**」，
        /// 这里补上它缺的第三种用法。
        ///
        /// 排序由 GetRecords 负责（createdUtc + hallOfFameId 稳定序），本方法不再重排。
        /// no-throw：读盘失败只让这一页少几张卡，不能挡住玩家点「确认」结束赛季——
        /// 那是赛季终局的唯一出口。
        /// </summary>
        private ModeHPageContent BuildHallOfFamePageContent()
        {
            ModeHPageContent page = new ModeHPageContent();
            page.Title = L10n.T(ModeHConfig.LocalizationKeyPrefix + "Page_HallOfFame");

            try
            {
                List<ModeHHallOfFameRecordDto> records = ModeHHallOfFamePersistence.GetRecords();
                int count = records != null ? records.Count : 0;
                page.Body = L10n.T("已入堂 ", "Inducted ") + count
                    + " / " + ModeHConfig.MaxHallOfFameRecords
                    + L10n.T(" 席", " seats");

                for (int i = 0; i < count; i++)
                {
                    ModeHCardData card = BuildHallOfFameCard(records[i]);
                    if (card != null) page.Cards.Add(card);
                }
            }
            catch (Exception e)
            {
                // 读不出记录不该挡住赛季收尾：正文退回一句说明，按钮照常给
                page.Body = L10n.T("名人堂记录暂时读取不到", "Hall of Fame records are unavailable");
                LogFailure("hall_of_fame_records", e);
            }

            page.Actions.Add(new ModeHActionData
            {
                // 按钮写它真正做的事：结束这一季（审查 B-18：旧版写「确认」）
                Label = L10n.T("结束赛季", "End season"),
                IsPrimary = true,
                OnClick = delegate { FinishSeason("hall_of_fame_ack"); },
            });
            return page;
        }

        /// <summary>
        /// 一条名人堂记录 -> 一张只读卡。
        ///
        /// 冠军名优先用记录自带的 `aliasKey`（外号），没有再回落到选手名 key；
        /// 两者都缺时用 profileId 兜底，绝不显示空标题。
        /// `IsAnomaly` 让带异常的冠军换成 Warning 描边，与选秀卡同一套视觉口径。
        /// </summary>
        private ModeHCardData BuildHallOfFameCard(ModeHHallOfFameRecordDto record)
        {
            if (record == null) return null;
            string prefix = ModeHConfig.LocalizationKeyPrefix;

            ModeHProfileDto snapshot = record.championProfileSnapshot;
            string profileId = snapshot != null ? snapshot.profileId : null;

            ModeHCardData card = new ModeHCardData();
            if (!string.IsNullOrEmpty(record.aliasKey))
            {
                card.Title = L10n.T(record.aliasKey);
            }
            else if (!string.IsNullOrEmpty(profileId))
            {
                card.Title = L10n.T(prefix + "Fighter_" + profileId);
            }
            else
            {
                card.Title = L10n.T("无名冠军", "Unnamed champion");
            }

            List<string> subtitle = new List<string>(2);
            if (!string.IsNullOrEmpty(record.archetypeId))
            {
                subtitle.Add(L10n.T(prefix + "Archetype_" + record.archetypeId));
            }
            if (!string.IsNullOrEmpty(record.temperamentId))
            {
                subtitle.Add(L10n.T(prefix + "Temperament_" + record.temperamentId));
            }
            card.Subtitle = string.Join(" · ", subtitle.ToArray());

            // 正文写白话（审查 B-18：旧版是「口令名　最高赔率胜 x3」这样用全角空格拼起来的术语）
            List<string> body = new List<string>(4);
            if (!string.IsNullOrEmpty(record.signatureCommandId))
            {
                body.Add(L10n.T("招牌口令：", "Signature call: ") + L10n.T(prefix + "Command_" + record.signatureCommandId));
            }
            if (record.maxOddsWin > 0)
            {
                body.Add(L10n.T("赢过赔率 x" + record.maxOddsWin + " 的冷门", "Won an upset at x" + record.maxOddsWin));
            }
            if (record.maxVirtualStakeWin > 0)
            {
                body.Add(L10n.T("单场最多赢 " + record.maxVirtualStakeWin + " 枚筹码", "Best credit win: " + record.maxVirtualStakeWin));
            }
            if (snapshot != null) body.Add(L10n.T("名声 ", "Fame ") + snapshot.fameDisplayCount);
            int scarCount = record.scarIds != null ? record.scarIds.Count : 0;
            if (scarCount > 0)
            {
                body.Add(L10n.T("身上 " + scarCount + " 道战痕", scarCount + " scar(s)"));
            }
            card.Body = string.Join(L10n.T("；", "; "), body.ToArray());
            // 冠军立绘（与选人卡同一条立绘链）：快照里有 stableKey
            if (snapshot != null) card.PortraitKey = snapshot.stableKey;

            card.IsAnomaly = !string.IsNullOrEmpty(record.anomalyId);
            return card;
        }

        #region 选人页出口（V6-1）

        /// <summary>本局选人撞上「凑不齐六场搭档」时记下的 runId：选人页据此挂出「退出本赛季」。纯运行时，不落盘。</summary>
        private string _draftDeadEndRunId;

        /// <summary>
        /// 选人撞上「五种搭配都凑不出六场」后，选人页挂一颗「退出本赛季」（危险色）。
        /// 提示叫玩家退出重进，可选人页是停住时间的模态页，原本一个按钮都没有（2026-09-23 复核 V6-1）。
        /// </summary>
        private void AppendDraftLeaveAction(ModeHPageContent page)
        {
            if (page == null || _runState == null
                || !string.Equals(_draftDeadEndRunId, _runState.RunId, StringComparison.Ordinal)) return;
            // 原因写进页面正文（审查 B-05：旧版只走一条官方提示，页面上突然多出一颗按钮却不说为什么）
            page.Body = L10n.T("这五位怎么搭都凑不齐六场对手，只能退出本赛季重进；重进会重新抽五位。",
                "No pairing of these five can fill six matches. Leave this season and come back for a fresh five.");
            page.Actions.Add(new ModeHActionData
            {
                Label = L10n.T("退出本赛季", "Leave season"),
                IsDanger = true,
                OnClick = LeaveSeasonFromDraft,
            });
        }

        /// <summary>当前五席里是否还有任意一对能签约并排满六场（只在接力被拒时调用，最多 20 对）。</summary>
        private bool HasAnyViableDraftPair()
        {
            List<ModeHProfileDto> profiles = _season != null ? _season.profiles : null;
            if (profiles == null || _runState == null) return false;
            for (int i = 0; i < profiles.Count; i++)
            {
                for (int j = 0; j < profiles.Count; j++)
                {
                    if (i == j || profiles[i] == null || profiles[j] == null) continue;
                    ModeHContractDto contract;
                    List<ModeHEchoAssignmentDto> assignments;
                    string reason;
                    if (ModeHDraftController.TrySignContracts(profiles, profiles[i].profileId, profiles[j].profileId,
                            out contract, out reason)
                        && ModeHDraftController.TryAssignEchoDestinations(_runState.RunSeed, profiles, contract,
                            out assignments, out reason)
                        && CanConstructFullSeason(contract, assignments, out reason)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 选人页的「退出本赛季」：复用已有的 Drafting → None 冻结边与赛季终局的退出路径
        /// （与 Dev 验收收场 DebugFinishValidationSeason 同一序列：先转相位、再 durable 落盘、再 RequestExit(SeasonComplete)），
        /// 不另造状态转换。赛季记录归档成 None，下次进场重抽候选；选人阶段还没有下注与押品，退出不涉及资产。
        /// </summary>
        private void LeaveSeasonFromDraft()
        {
            if (_commandsClosed || _runState == null || _runState.Lifecycle != ModeHLifecycle.Drafting) return;
            try
            {
                if (!TryTransition(ModeHLifecycle.Drafting, ModeHLifecycle.None, "draft_no_viable_pair")) return;
                _draftDeadEndRunId = null;
                TryPersistSeason("draft_left", true);
                RequestExit(ModeHExitReason.SeasonComplete, "draft_left");
                if (_owner != null)
                {
                    _owner.ShowMessage(L10n.T("已退出本赛季，下次进场会重新抽选手。",
                        "Season ended. A fresh lineup will be drawn next time."));
                }
            }
            catch (Exception e)
            {
                LogFailure("draft_leave", e);
            }
        }

        #endregion

        /// <summary>赛季终局：唯一允许把持久 lifecycle 写成 None 的路径之一（§18.2）。</summary>
        private void FinishSeason(string reasonId)
        {
            if (_runState == null) return;
            try
            {
                if (_runState.Lifecycle != ModeHLifecycle.SeasonEnded)
                {
                    if (!TryTransition(_runState.Lifecycle, ModeHLifecycle.SeasonEnded, reasonId))
                    {
                        return;
                    }
                }
                TryPersistSeason("season_ended");
                CashOutSeasonChipsIfDue(); // 第六场结算时没换成（存档正忙）的筹码，离场前再试一次，本场总结才写得出换到多少
                RequestExit(ModeHExitReason.SeasonComplete, reasonId);
            }
            catch (Exception e)
            {
                LogFailure("finish_season", e);
            }
        }

        #endregion
    }
}
