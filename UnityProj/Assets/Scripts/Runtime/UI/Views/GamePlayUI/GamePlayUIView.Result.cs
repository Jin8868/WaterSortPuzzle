using System;
using System.Threading;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.WaterSortPuzzle;

namespace Game.UI
{
    public sealed partial class GamePlayUIView
    {
        private ResultRequest m_resultRequest; // 当前关卡拥有的结算请求。
        private UniTaskCompletionSource m_resultClosing; // 旧结算退出时通知等待中的打开或关页流程。

        private bool CanLeaveWithoutResult => m_playing && !m_navigating && m_controller.IsStopped
            && (m_resultRequest == null || m_resultRequest.Handle?.IsValid == false);

        internal UniTask WaitForResultCloseAsync()
        {
            return m_resultClosing?.Task ?? UniTask.CompletedTask;
        }

        private async UniTask ShowResultAsync()
        {
            StopGameplayAudio();

            // 先冻结结果与归属，再等确认弹窗和上一份结算退出。
            using var loading = new CancellationTokenSource();
            var request = new ResultRequest(this, GetNextLevelID(), loading);
            m_resultRequest = request;
            UniTask previousClose = WaitForResultCloseAsync();
            RefreshLevelInfo();
            RefreshButtons();
            try
            {
                await DismissConfirmationAsync();
                await previousClose.AttachExternalCancellation(loading.Token);
                loading.Token.ThrowIfCancellationRequested();
                request.Handle = await UIManager.Instance.OpenAsync(GameUI.ResultUI, request.Data, loading.Token);
                if (ReferenceEquals(m_resultRequest, request) && request.Handle?.IsValid == true)
                    WaterSortWeChatAds.ShowInterstitial();
            }
            catch (OperationCanceledException) when (loading.IsCancellationRequested)
            {
                // 切换关卡或关页后，当前结算失效。
            }
            finally
            {
                request.Loading = null;
                if (request.Handle == null && ReferenceEquals(m_resultRequest, request))
                {
                    m_resultRequest = null;
                    RefreshButtons();
                }

                request.Opened.TrySetResult();
            }
        }

        private int GetNextLevelID()
        {
            if (m_controller.IsInfinity ? m_controller.Score <= 0 : !m_controller.IsCompleted)
                return 0;

            // 按玩法和前置编号衔接各自的关卡链，不跨到其他模式。
            bool challenge = WaterSortLevelCatalog.GetSummary(m_controller.LevelID).IsChallenge;
            for (int levelID = m_controller.LevelID + 1; levelID <= WaterSortLevelCatalog.Count; levelID++)
            {
                LevelSummary next = WaterSortLevelCatalog.GetSummary(levelID);
                if (next.IsInfinity == m_controller.IsInfinity && next.IsChallenge == challenge
                    && next.PrerequisiteID == m_controller.LevelID && Progress.IsUnlocked(levelID))
                    return levelID;
            }
            return 0;
        }

        private void InvalidateResult()
        {
            ResultRequest request = m_resultRequest;
            if (request == null)
                return;

            // 立即撤销按钮操作，等在途打开退出后只关闭属于这次请求的界面。
            m_resultRequest = null;
            WaterSortWeChatAds.CancelInterstitial();
            UniTask previousClose = WaitForResultCloseAsync();
            var closing = new UniTaskCompletionSource();
            m_resultClosing = closing;
            request.Loading?.Cancel();
            CloseResultAsync(request, previousClose, closing).Forget();
        }

        private async UniTask CloseResultAsync(
            ResultRequest request,
            UniTask previousClose,
            UniTaskCompletionSource closing)
        {
            try
            {
                await previousClose;
                await request.Opened.Task;
                UIHandle<ResultUIController> handle = request.Handle;
                if (UIManager.Instance != null && handle != null && handle.IsValid
                    && handle.Controller.Owns(request.Data))
                    await handle.CloseAsync();
            }
            finally
            {
                if (ReferenceEquals(m_resultClosing, closing))
                    m_resultClosing = null;

                closing.TrySetResult();
            }
        }

        private sealed class ResultRequest
        {
            private readonly GamePlayUIView m_owner; // 发起结算的玩法页。
            private readonly int m_nextLevelID; // 普通关成功通关后可进入的后续关卡。
            private readonly int m_currentLevelID; // 此份结算对应的关卡编号。
            private readonly bool m_isVictory; // 本份结算是否为胜利状态。

            internal ResultRequest(GamePlayUIView owner, int nextLevelID, CancellationTokenSource loading)
            {
                m_owner = owner;
                m_nextLevelID = nextLevelID;
                m_currentLevelID = owner.m_controller.LevelID;
                m_isVictory = owner.m_controller.IsInfinity
                    ? owner.m_controller.Score > 0
                    : owner.m_controller.IsCompleted;
                Loading = loading;
                LevelSummary level = WaterSortLevelCatalog.GetSummary(m_currentLevelID);
                int? stars = WaterSortStars.Calculate(level, owner.m_controller.IsCompleted,
                    owner.m_controller.PourStepCount);
                Data = new ResultUIData(
                    owner.GetResultTitle(),
                    (int)owner.m_controller.ElapsedSeconds,
                    owner.m_controller.SortedBottleCount,
                    owner.m_controller.PourStepCount,
                    stars,
                    level.OptimalSteps,
                    nextLevelID > 0,
                    ReturnToSelectionAsync,
                    EnterNextLevelAsync,
                    ReplayAsync);
            }

            internal ResultUIData Data { get; }
            internal UniTaskCompletionSource Opened { get; } = new UniTaskCompletionSource();
            internal CancellationTokenSource Loading { get; set; }
            internal UIHandle<ResultUIController> Handle { get; set; }

            private bool CanSubmit => ReferenceEquals(m_owner.m_resultRequest, this)
                && m_owner.m_playing && !m_owner.m_navigating;

            private UniTask ReturnToSelectionAsync()
            {
                return CanSubmit ? m_owner.ReturnToSelectionAsync() : UniTask.CompletedTask;
            }

            private UniTask ReplayAsync()
            {
                // 重新加载同一关，开始独立的一局并重置计时与步数；胜利结算点重玩时额外弹一次插屏。
                if (CanSubmit)
                {
                    m_owner.StartLevel(m_currentLevelID);
                    ShowVictoryTransitionInterstitial();
                }

                return UniTask.CompletedTask;
            }

            private async UniTask EnterNextLevelAsync()
            {
                if (!CanSubmit || m_nextLevelID <= 0 || !Progress.IsUnlocked(m_nextLevelID))
                    return;

                // 读取期间可能返回选关页，只有原结算仍有效时才切换棋盘；胜利结算点下一关时额外弹一次插屏。
                await WaterSortLevelCatalog.LoadLevelAsync(m_nextLevelID, CancellationToken.None);
                if (CanSubmit)
                {
                    m_owner.StartLevel(m_nextLevelID);
                    ShowVictoryTransitionInterstitial();
                }
            }

            private void ShowVictoryTransitionInterstitial()
            {
                if (!m_isVictory)
                    return;

                // 在 StartLevel 清理旧结算之后触发新插屏，并在展示期间暂停新局计时。
                WaterSortWeChatAds.ShowInterstitial();
                m_owner.m_controller.InterstitialPending = WaterSortWeChatAds.IsInterstitialActive;
                m_owner.RefreshButtons();
            }
        }
    }
}
