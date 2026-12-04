using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.WaterSortPuzzle;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class GamePlayUIView
    {
        private const int HINTSEARCHMILLISECONDS = 3000; // 每次提示求解的实际时间上限。
        private const int REWARDHINTSTEPS = 5; // 一次激励视频提示提供的步数。
        [SerializeField] private HintHandGraphic m_hintHand; // 棋盘上方的方向引导手势。

        private WaterSortSolution m_hintPlan; // 对应当前瓶子顺序的最短路径。
        private List<BottleData> m_expectedHintBoard; // 当前路线执行到下一步之前的预期水层。
        private int m_hintIndex; // 路径中下一次尚未完成的倒水。
        private int m_hintRemaining; // 本轮剩余提示步数，-1 表示持续引导至通关。
        private int m_hintAllowance; // 本关剩余免费开启次数，与本轮的指引步数独立。
        private int m_hintsUsed; // 本轮已完成的提示步数，重新求解时保留。
        private bool m_hintPending; // 等待瓶子归位后更新提示。
        private PourCommand m_guidedPour; // 按实际显示的指引发起、尚未提交的倒水。
        private CancellationTokenSource m_hintSearch; // 正在后台搜索或等待退出的任务。
        private string m_hintFeedback; // 当前局面的搜索失败说明。
        private Text m_hintLabel; // 现有提示按钮的文字节点。

        private int DisplayHintRemaining =>
            m_playing && m_controller.LevelID > 0 && !m_controller.IsInfinity ? m_hintAllowance : 0;
        private bool ShouldShowHintAd => m_playing && m_controller.LevelID > 0
            && !m_controller.IsInfinity && m_hintRemaining == 0 && !m_hintPending
            && WaterSortWeChatAds.HintRewardAvailable && m_hintAllowance == 0;
        private bool CanStartHints =>
            CanPlay && m_controller.LevelID > 0 && !m_controller.IsInfinity
            && m_hintRemaining == 0 && !m_hintPending && m_hintSearch == null
            && (m_hintAllowance != 0 || ShouldShowHintAd);

        /// <summary>按本局剩余额度开启倒水提示，或先播放激励视频再给出提示（含无解提示）。</summary>
        public void StartHints()
        {
            if (!CanStartHints)
                return;

            ResetIdleTip();

            // 需要激励视频时先看广告，再由广告完成回调判定并给出路线或无解提示。
            if (ShouldShowHintAd)
            {
                BeginHintReward();
                return;
            }

            // 点用即扣除一次。重置或离开关卡会结束本轮指引。
            SetHintAllowance(m_hintAllowance - 1);
            if (m_knownDeadEnd)
            {
                ShowUnsolvableHint();
                return;
            }

            BeginHintSearch(WaterSortLevelCatalog.Get(m_controller.LevelID).HintSteps);
        }

        private void ShowUnsolvableHint()
        {
            m_hintFeedback = "无解，请撤销或重置";
            WaterSortTips.ShowUnsolvable();
            RefreshLevelInfo();
            RefreshButtons();
        }

        internal bool StartFullHints()
        {
            if (!CanPlay || m_controller.LevelID <= 0 || m_controller.IsInfinity)
                return false;

            ResetIdleTip();
            BeginHintSearch(-1);
            return true;
        }

        private void ResetHintAllowance()
        {
            // 重置或重新进入时沿用本关额度，无尽模式始终不支持提示。
            LevelDefinition level = WaterSortLevelCatalog.Get(m_controller.LevelID);
            m_hintAllowance = level.IsInfinity || level.HintSteps == 0 ? 0 : Progress.GetHintRemaining(level);
        }

        private void BeginRewardedHints()
        {
            // 完整观看开启一次本局的五步指引。
            BeginHintSearch(REWARDHINTSTEPS);
        }

        private void SetHintAllowance(int remaining)
        {
            // 先提交本次消耗或奖励，写盘异常时仍保留当前额度和提示流程。
            m_hintAllowance = remaining;
            try
            {
                Progress.SaveHintRemaining(m_controller.LevelID, remaining);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void BeginHintSearch(int steps)
        {
            // 新请求总是从此刻的棋盘求解，包括从限步提示切换到 GM 全程提示。
            StopHints();
            m_hintRemaining = steps;
            m_hintsUsed = 0;
            m_hintPending = true;
            m_hintFeedback = null;
            UpdateHintLabel("提示\n等待归位");
            RefreshLevelInfo();
            RefreshButtons();
        }

        private string GetHintLevelInfo()
        {
            if (m_hintFeedback != null)
                return m_levelLabel + "\n" + m_hintFeedback;
            return m_levelLabel;
        }

        private void UpdateHintLabel(string label)
        {
            if (m_hintLabel == null)
                m_hintLabel = BtnHint.GetComponentInChildren<Text>(true);
            if (m_hintLabel != null)
                m_hintLabel.text = label;
        }

        private void StopHints()
        {
            m_hintRemaining = 0;
            m_hintPending = false;
            m_hintPlan = null;
            m_expectedHintBoard = null;
            m_hintIndex = 0;
            m_hintsUsed = 0;
            m_guidedPour = null;
            m_hintFeedback = null;
            ClearHintMarkers();
            UpdateHintLabel("提示");
        }

        private void ClearHintMarkers()
        {
            // 旧搜索退出前保留令牌，连续点击时最多运行一个搜索。
            m_hintSearch?.Cancel();
            m_hintHand.Hide();
            foreach (BottleCell cell in m_liveCells)
                cell.SetHint(false);
        }

        private void HandleHintPourStarted(PourCommand command)
        {
            if (m_hintRemaining == 0)
            {
                m_hintPlan = null;
                ClearHintFeedback();
                return;
            }

            // 只追踪本次已经显示的指引。并行倒水会使后续路线失效。
            if (!m_hintPending && m_hintPlan != null)
            {
                var step = m_hintPlan.Steps[m_hintIndex];
                var bottles = m_controller.Bottles;
                if (bottles[step.SourceIndex] == command.Source && bottles[step.TargetIndex] == command.Target)
                    m_guidedPour = command;
            }

            if (m_guidedPour != command)
                m_hintPlan = null;

            ClearHintMarkers();
            m_hintPending = true;
            UpdateHintLabel("提示\n等待归位");
        }

        private void HandleHintPourFinished(PourCommand command)
        {
            if (m_guidedPour != command)
                return;

            // 仅已提交的引导步骤占用额度，随后等待瓶子归位。
            m_guidedPour = null;
            if (m_hintRemaining > 0)
                m_hintRemaining--;
            m_hintsUsed++;
            m_hintIndex++;
            if (m_hintPlan != null && m_hintIndex == m_hintPlan.Steps.Count)
                StopHints();
            else if (m_hintRemaining == 0)
            {
                m_hintPending = false;
                UpdateHintLabel("提示");
            }

            RefreshButtons();
        }

        private void HandleHintUndo(PourCommand command)
        {
            if (m_hintRemaining == 0)
            {
                m_hintPlan = null;
                ClearHintFeedback();
                return;
            }

            // 撤销未提交的引导命令时取消追踪，已消耗的额度保持原值。
            if (m_guidedPour == command)
                m_guidedPour = null;

            ClearHintMarkers();
            m_hintPlan = null;
            m_hintPending = true;
            UpdateHintLabel("提示\n等待归位");
        }

        private void ClearHintFeedback()
        {
            if (m_hintFeedback == null)
                return;

            m_hintFeedback = null;
            RefreshLevelInfo();
        }

        private void RefreshPendingHint()
        {
            if (!m_hintPending || m_hintSearch != null || !CanPlay)
                return;

            // 等待所有并行倒水提交且瓶子恢复可选，避免读取接水与源瓶扣层之间的瞬态。
            var bottles = m_controller.Bottles;
            for (int index = 0; index < bottles.Count; index++)
            {
                if (bottles[index].State != EBottleState.Idle || bottles[index].LockCount != 0)
                    return;
            }

            m_hintPending = false;
            if (m_knownDeadEnd)
            {
                StopHints();
                ShowUnsolvableHint();
                return;
            }

            if (m_hintPlan == null || !MatchesHintBoard(bottles))
            {
                m_hintPlan = null;
                m_expectedHintBoard = null;
                SearchHintsAsync(bottles).Forget();
                return;
            }

            // 本轮提示总数受当前路线长度和剩余额度共同限制。
            int remainingSteps = m_hintPlan.Steps.Count - m_hintIndex;
            if (m_hintRemaining > 0)
                remainingSteps = Math.Min(remainingSteps, m_hintRemaining);

            var step = m_hintPlan.Steps[m_hintIndex];
            // 清除之前选中的瓶子，确保点击闪烁源瓶只会选中它。
            m_controller.ClearSelection();
            AdvanceExpectedHintBoard(step);
            BottleCell source = m_cells[bottles[step.SourceIndex]];
            BottleCell target = m_cells[bottles[step.TargetIndex]];
            source.SetHint(true, isSource: true);
            target.SetHint(true);
            m_hintHand.Show((RectTransform)source.transform, (RectTransform)target.transform);
            UpdateHintLabel($"提示 {m_hintsUsed + 1}/{m_hintsUsed + remainingSteps}\n闪烁 → 常亮");
        }

        private bool MatchesHintBoard(IReadOnlyList<BottleData> bottles)
        {
            if (m_expectedHintBoard == null || m_expectedHintBoard.Count != bottles.Count)
                return false;

            // 同色瓶也须按画面顺序逐层匹配，隐藏层决定本次最多能倒出多少。
            for (int index = 0; index < bottles.Count; index++)
            {
                BottleData actual = bottles[index];
                BottleData expected = m_expectedHintBoard[index];
                if (actual.InvisibleCount != expected.InvisibleCount || actual.Colors.Count != expected.Colors.Count)
                    return false;
                for (int layer = 0; layer < actual.Colors.Count; layer++)
                {
                    if (actual.Colors[layer] != expected.Colors[layer])
                        return false;
                }
            }
            return true;
        }

        private void AdvanceExpectedHintBoard(WaterSortStep step)
        {
            BottleData source = m_expectedHintBoard[step.SourceIndex];
            BottleData target = m_expectedHintBoard[step.TargetIndex];
            int color = source.TopColor;
            while (source.Colors.Count > source.InvisibleCount && source.TopColor == color && !target.IsFull())
            {
                source.Colors.RemoveAt(source.Colors.Count - 1);
                target.Colors.Add(color);
            }
            source.InvisibleCount = Math.Min(source.InvisibleCount, Math.Max(0, source.Colors.Count - 1));
        }

        private async UniTask SearchHintsAsync(IReadOnlyList<BottleData> bottles)
        {
            // 只在主线程读取活动瓶子，后台只访问本次搜索的副本。
            var snapshot = new List<BottleData>(bottles.Count);
            foreach (BottleData bottle in bottles)
            {
                var copy = new BottleData { InvisibleCount = bottle.InvisibleCount };
                copy.Colors.AddRange(bottle.Colors);
                snapshot.Add(copy);
            }

            // 分别记录局面失效和搜索超时，只有当前局面的超时才提示重试。
            using var search = new CancellationTokenSource();
#if !UNITY_WEBGL || UNITY_EDITOR
            using var budget = new CancellationTokenSource(HINTSEARCHMILLISECONDS);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(search.Token, budget.Token);
#endif
            m_hintSearch = search;
            UpdateHintLabel("提示\n计算中");
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                WaterSortSolution plan = await WaterSortSolver.SolveHintAsync(
                    snapshot, HINTSEARCHMILLISECONDS, search.Token);
                if (plan == null && !search.IsCancellationRequested)
                {
                    StopHints();
                    m_hintFeedback = "局面较复杂，请倒一步后重试";
                    RefreshLevelInfo();
                    return;
                }
#else
                await UniTask.SwitchToThreadPool();
                WaterSortSolution plan = WaterSortSolver.Solve(snapshot, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                await UniTask.SwitchToMainThread();
#endif
                if (!search.IsCancellationRequested)
                {
                    if (plan.Steps.Count == 0)
                    {
                        StopHints();
                        if (plan.MinimumSteps < 0)
                        {
                            m_knownDeadEnd = true;
                            ShowUnsolvableHint();
                        }
                    }
                    else
                    {
                        m_hintPlan = plan;
                        m_expectedHintBoard = snapshot;
                        m_hintIndex = 0;
                        m_hintPending = true;
                    }
                    RefreshLevelInfo();
                }
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            catch (OperationCanceledException) when (search.IsCancellationRequested)
            {
                // 倒水、撤销或退出后，旧局面的结果失效。
            }
            catch (TimeoutException)
#else
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
#endif
            {
                await UniTask.SwitchToMainThread();
                if (!search.IsCancellationRequested)
                {
                    StopHints();
                    m_hintFeedback = "提示超时，请重试";
                    RefreshLevelInfo();
                }
            }
            catch (Exception)
            {
                await UniTask.SwitchToMainThread();
                if (!search.IsCancellationRequested)
                {
                    StopHints();
                    RefreshLevelInfo();
                }
                throw;
            }
            finally
            {
                await UniTask.SwitchToMainThread();
                m_hintSearch = null;
                if (m_controller != null)
                    RefreshButtons();
            }
        }
    }
}
