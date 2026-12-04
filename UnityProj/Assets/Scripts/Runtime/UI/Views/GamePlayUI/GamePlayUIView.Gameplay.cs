using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.WaterSortPuzzle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.U2D;

namespace Game.UI
{
    public sealed partial class GamePlayUIView : IPointerClickHandler
    {
        private readonly Dictionary<BottleData, BottleCell> m_cells = new Dictionary<BottleData, BottleCell>(); // 瓶子映射。
        private readonly List<BottleCell> m_liveCells = new List<BottleCell>(); // 包括正在滑出的实例。
        private readonly Stack<BottleCell> m_bottlePool = new Stack<BottleCell>(); // 回收后的瓶子。
        private IAssetHandle<SpriteAtlas> m_bottleAtlasHandle; // 瓶身、瓶盖和描边共用的图集句柄。
        private IAssetHandle<GameObject> m_bottlePrefabHandle; // 与瓶子实例共用页面生命周期的预制体句柄。
        private WaterSortPuzzleController m_controller; // 当前打开期间的游戏会话。
        private ConfirmationRequest m_confirmationRequest; // 当前关卡正在等待的确认请求。
        private string m_levelLabel; // 普通关卡标题。
        private bool m_playing; // 是否已载入关卡。
        private bool m_navigating; // 是否正在返回选关页。
        private int m_navigationVersion; // 避免旧的跳转完成后影响复用页面。
        private int m_lastReverse = int.MinValue; // 上次显示的撤销次数。
        private int m_lastHintCount = int.MinValue; // 上次显示的提示次数。
        private int m_lastTimerSecond = -1; // 上次显示的倒计时秒数。
        private RectTransform m_board; // 承载全部瓶子的棋盘节点。
        private float m_boardAnchorY; // 预制体中棋盘区域相对锚点的原始高度。
        private Rect m_boardLayoutBounds; // 相对静止瓶组中心的完整动画范围。

        private bool m_saveFailed; // 结算写盘失败时向玩家说明成绩状态。
        private bool m_rewardIsHint; // 正在播放的视频完成后给予提示。

        private static WaterSortProgressModel Progress => ModelManager.Instance.Get<WaterSortProgressModel>();
        private bool CanPlay => m_playing && !m_navigating && m_confirmationRequest == null
            && !m_controller.IsStopped && !m_controller.RewardPending && !m_controller.InterstitialPending;

        /// <summary>点击关卡空白处时取消当前选瓶。</summary>
        /// <param name="eventData">本次鼠标或触屏点击事件。</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            // 瓶子与按钮各自处理点击，背景的点击由玩法页接收。
            if (eventData.button == PointerEventData.InputButton.Left && CanPlay)
                m_controller.ClearSelection();
        }

        internal async UniTask PrepareGameplayAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (m_audioScope == null) await PrepareAudioAsync(cancellationToken);
            if (m_bottlePrefabHandle != null)
                return;

            // 先加载图集，使预制体解包时可绑定瓶身等 Sprite 的图集纹理。
            IAssetHandle<SpriteAtlas> atlasHandle = null;
            IAssetHandle<GameObject> prefabHandle = null;
            IAssetHandle<GameObject> rewardPopupHandle = null;
            try
            {
                atlasHandle = await WaterSortPuzzleResources.LoadBottleAtlasAsync(cancellationToken);
                prefabHandle = await WaterSortPuzzleResources.LoadBottlePrefabAsync(cancellationToken);
                rewardPopupHandle = await WaterSortPuzzleResources.LoadRewardAdPopupPrefabAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (m_bottlePrefabHandle != null)
                    return;

                // 页面关闭后可能复用，资源句柄统一保留至页面销毁。
                m_bottleAtlasHandle = atlasHandle;
                m_bottlePrefabHandle = prefabHandle;
                m_rewardAdPopupHandle = rewardPopupHandle;
                atlasHandle = null;
                prefabHandle = null;
                rewardPopupHandle = null;
            }
            finally
            {
                rewardPopupHandle?.Dispose();
                prefabHandle?.Dispose();
                atlasHandle?.Dispose();
            }
        }

        internal void OpenSession()
        {
            if (m_controller != null)
                return;

            m_controller = new WaterSortPuzzleController();
            InitIdleTip();
            ObserveDeadEnds();
            m_controller.LevelLoaded += HandleLevelLoaded;
            m_controller.BottleReplaced += HandleBottleReplaced;
            m_controller.Completed += HandleSettlement;
            m_controller.TimedOut += HandleSettlement;
            m_controller.BeginPour += HandleHintPourStarted;
            m_controller.BeginPour += HandleIdlePourEvent;
            m_controller.FinishPour += HandleHintPourFinished;
            m_controller.FinishPour += HandleIdlePourEvent;
            m_controller.SyncData += HandleHintUndo;
            m_controller.SyncData += HandleIdlePourEvent;
            m_controller.Stopped += StopHints;
            m_controller.Stopped += ResetIdleTip;
            BtnBack.onClick.AddListener(HandleBack);
            BtnReset.onClick.AddListener(HandleReset);
            BtnReturn.onClick.AddListener(HandleReverse);
            BtnHint.onClick.AddListener(StartHints);
            RefreshButtons();
        }

        internal void EnterLevel(int levelID)
        {
            if (!Progress.IsUnlocked(levelID))
                throw new ArgumentOutOfRangeException(nameof(levelID), "关卡不存在或尚未解锁。");

            WaterSortNavigation.OpenLevelAsync(levelID).Forget();
        }

        internal void StartLevel(int levelID)
        {
            if (m_controller == null)
                throw new InvalidOperationException("倒水页面尚未打开。");

            m_playing = true;
            m_controller.LoadLevel(levelID);
        }

        internal void CloseSession()
        {
            if (m_controller == null)
                return;

            // 先终止命令，再回收视图和解除本局的事件订阅。
            CancelReward();
            StopObservingDeadEnds();
            m_playing = false;
            StopGameplayAudio();
            ResetIdleTip();
            m_navigationVersion++;
            m_navigating = false;
            InvalidateConfirmation();
            InvalidateResult();
            m_controller.Stop();
            ReleaseAll();
            RefreshButtons();
            m_controller.LevelLoaded -= HandleLevelLoaded;
            m_controller.BottleReplaced -= HandleBottleReplaced;
            m_controller.Completed -= HandleSettlement;
            m_controller.TimedOut -= HandleSettlement;
            m_controller.BeginPour -= HandleHintPourStarted;
            m_controller.BeginPour -= HandleIdlePourEvent;
            m_controller.FinishPour -= HandleHintPourFinished;
            m_controller.FinishPour -= HandleIdlePourEvent;
            m_controller.SyncData -= HandleHintUndo;
            m_controller.SyncData -= HandleIdlePourEvent;
            m_controller.Stopped -= StopHints;
            m_controller.Stopped -= ResetIdleTip;
            BtnBack.onClick.RemoveListener(HandleBack);
            BtnReset.onClick.RemoveListener(HandleReset);
            BtnReturn.onClick.RemoveListener(HandleReverse);
            BtnHint.onClick.RemoveListener(StartHints);
            m_controller = null;
        }

        private void Update()
        {
            if (!m_playing)
                return;

            // 仅在重置插屏期间查询微信状态，关闭的首帧也跳过后台经过的时间。
            if (m_controller.InterstitialPending)
            {
                m_controller.InterstitialPending = WaterSortWeChatAds.IsInterstitialActive;
                if (!m_controller.InterstitialPending)
                    RefreshButtons();
                return;
            }

            // 广告结束回到前台的第一帧也略过计时，避免把后台停留计入本局。
            if (m_controller.RewardPending)
            {
                TickRewardAdLoadingOverlay(Time.unscaledDeltaTime);
                int result = WaterSortWeChatAds.RewardResult;
                if (result != 0)
                {
                    HideRewardAdLoadingOverlay();
                    m_controller.RewardPending = false;
                    if (result == 1)
                    {
                        if (m_rewardIsHint)
                            BeginRewardedHints();
                        else
                            m_controller.GrantRewardedReverse();
                    }
                    RefreshButtons();
                }
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            m_controller.Tick(deltaTime);
            TickIdleTip(deltaTime);
            if (!m_controller.IsStopped)
            {
                int second = Mathf.CeilToInt(m_controller.RemainingTime);
                UpdateCountdownAudio(second);
                if (second != m_lastTimerSecond)
                    RefreshLevelInfo();
            }

            // 外部关闭或刷新可能没有按钮回调；正常关闭期间保留等待中的选择。
            ConfirmationRequest request = m_confirmationRequest;
            UIHandle<ConfirmUIController> handle = request?.Handle;
            if (handle != null && (!handle.IsValid ||
                (handle.State != UIState.Closing && !handle.Controller.IsShowing(request.Data))))
                m_confirmationRequest = null;

            RefreshButtons();
        }

        private void LateUpdate()
        {
            if (m_playing)
                FitBoard();

            RefreshPendingHint();
            CheckPendingDeadEnd();
            // 等所有瓶子更新完倾角和接水动画，再按本帧液面连接水流。
            foreach (BottleCell source in m_liveCells)
            {
                if (source.Data.State == EBottleState.Pouring
                    && m_cells.TryGetValue(source.PourTarget, out BottleCell target))
                    source.RefreshStream(target);
            }
        }

        private BottleCell RentBottle(BottleData bottle)
        {
            BottleCell cell = m_bottlePool.Count > 0 ? m_bottlePool.Pop() : CreateBottle();
            cell.gameObject.SetActive(true);
            cell.Bind(m_controller, bottle);
            cell.Released += HandleReleased;
            m_liveCells.Add(cell);
            m_cells[bottle] = cell;
            return cell;
        }

        private BottleCell CreateBottle()
        {
            // 瓶身和图层来自现有预制体，BottleCell 只负责瓶子的交互和动画。
            GameObject instance = Instantiate(m_bottlePrefabHandle.Asset, GoBottle.transform, false);
            if (instance.TryGetComponent(out BottleCell cell))
                return cell;

            return instance.AddComponent<BottleCell>();
        }

        private void HandleReleased(BottleCell cell)
        {
            if (!m_liveCells.Remove(cell))
                return;

            // 滑出的旧瓶只能移除自己的数据映射。
            if (cell.Data != null && m_cells.TryGetValue(cell.Data, out BottleCell mapped) && mapped == cell)
                m_cells.Remove(cell.Data);
            cell.Released -= HandleReleased;
            cell.Unbind();
            cell.gameObject.SetActive(false);
            m_bottlePool.Push(cell);
        }

        private void ReleaseAll()
        {
            while (m_liveCells.Count > 0)
                HandleReleased(m_liveCells[m_liveCells.Count - 1]);
            m_cells.Clear();
        }

        private void HandleLevelLoaded()
        {
            WaterSortWeChatAds.CancelInterstitial();
            m_controller.InterstitialPending = false;
            CancelReward();
            ResetHintAllowance();
            ResetIdleTip();
            m_saveFailed = false;
            StartGameplayAudio();
            InvalidateConfirmation();
            InvalidateResult();
            ReleaseAll();

            IReadOnlyList<BottleData> bottles = m_controller.Bottles;
            if (m_board == null)
            {
                m_board = (RectTransform)GoBottle.transform;
                m_boardAnchorY = m_board.anchoredPosition.y;
            }

            // 按当前安全区选择排列，动画期间只缩放棋盘，不移动其他瓶子的原位。
            RectTransform safeArea = (RectTransform)m_board.parent;
            float centerY = safeArea.rect.center.y - (m_board.localPosition.y - m_board.anchoredPosition.y);
            Rect available = m_board.rect;
            m_boardLayoutBounds = WaterSortLayout.Apply(bottles, available.width,
                m_boardAnchorY + available.yMax - centerY, centerY - m_boardAnchorY - available.yMin);
            foreach (BottleData bottle in bottles)
            {
                RentBottle(bottle).PlaySlideIn(true);
            }
            FitBoard();

            LevelDefinition level = WaterSortLevelCatalog.Get(m_controller.LevelID);
            m_levelLabel = level.DisplayName;
            m_lastReverse = int.MinValue;
            m_lastHintCount = int.MinValue;
            RefreshLevelInfo();
            RefreshButtons();
        }

        private void FitBoard()
        {
            if (m_board == null)
                return;

            Rect available = m_board.rect;
            if (available.width <= 0f || available.height <= 0f)
                return;

            // 从安全区中心开始布局，只使用关卡的静态边界，避免棋盘跟随倒水动画移动。
            RectTransform safeArea = (RectTransform)m_board.parent;
            Vector2 position = m_board.anchoredPosition;
            float anchorY = m_board.localPosition.y - position.y;
            float centerY = safeArea.rect.center.y - anchorY;
            float bottom = m_boardAnchorY + available.yMin;
            float top = m_boardAnchorY + available.yMax;
            // 固定静止瓶组的中心，分别用中心到上下边缘的净空限制缩放。
            float scale = Mathf.Min(1f, available.width / m_boardLayoutBounds.width);
            scale = Mathf.Min(scale, (top - centerY) / m_boardLayoutBounds.yMax);
            scale = Mathf.Clamp01(Mathf.Min(scale, (centerY - bottom) / -m_boardLayoutBounds.yMin));
            if (!Mathf.Approximately(m_board.localScale.x, scale))
                m_board.localScale = new Vector3(scale, scale, 1f);

            position.y = centerY;
            if (!Mathf.Approximately(m_board.anchoredPosition.y, position.y))
                m_board.anchoredPosition = position;
        }

        private void HandleBottleReplaced(BottleData previous, BottleData replacement)
        {
            // 撤销可能发生在旧瓶滑出途中，先清理相同数据的旧视图。
            for (int index = m_liveCells.Count - 1; index >= 0; index--)
            {
                BottleCell cell = m_liveCells[index];
                if (cell.Data == replacement)
                    HandleReleased(cell);
            }

            if (m_cells.TryGetValue(previous, out BottleCell outgoing))
            {
                m_cells.Remove(previous);
                outgoing.PlaySlideOut(false);
            }
            RentBottle(replacement).PlaySlideIn(false);
        }

        private void RefreshButtons()
        {
            bool canPlay = CanPlay;
            BtnBack.interactable = canPlay || CanLeaveWithoutResult;
            BtnReset.interactable = canPlay;
            BtnReturn.interactable = canPlay && (m_controller.CanReverse || CanOfferReward);
            BtnHint.interactable = CanStartHints;
            bool showHintAd = ShouldShowHintAd;
            if (GoHintad != null && GoHintad.activeSelf != showHintAd)
                GoHintad.SetActive(showHintAd);
            int hintCount = DisplayHintRemaining;
            bool showHintTimes = hintCount != 0;
            if (GoHinttimes != null && GoHinttimes.activeSelf != showHintTimes)
                GoHinttimes.SetActive(showHintTimes);
            if (m_lastHintCount != hintCount)
            {
                m_lastHintCount = hintCount;
                if (TxtHinttimes != null)
                    TxtHinttimes.text = hintCount < 0 ? "∞" : hintCount.ToString();
            }
            bool showUndoAd = m_playing && CanOfferReward;
            if (GoRetrunad != null && GoRetrunad.activeSelf != showUndoAd)
                GoRetrunad.SetActive(showUndoAd);
            bool showReverseTimes = m_playing && m_controller.ReverseRemaining != 0;
            if (GoReturntimes != null && GoReturntimes.activeSelf != showReverseTimes)
                GoReturntimes.SetActive(showReverseTimes);
            if (m_lastReverse != m_controller.ReverseRemaining)
            {
                m_lastReverse = m_controller.ReverseRemaining;
                TxtReturntimes.text = m_lastReverse < 0 ? "∞" : m_lastReverse.ToString();
            }
        }

        private void RefreshLevelInfo()
        {
            if (m_controller.IsStopped)
            {
                string result = m_controller.IsInfinity ? m_controller.Score + " 分" : GetResultTitle();
                TxtLevelInfo.text = $"<size=54><b>{result}</b></size>";
            }
            else
            {
                // 大号数字占据独立一行，最后五秒的颜色与逐秒提示同步。
                m_lastTimerSecond = Mathf.Max(0, Mathf.CeilToInt(m_controller.RemainingTime));
                string timer = $"{m_lastTimerSecond / 60:00}:{m_lastTimerSecond % 60:00}";
                string timerColor = m_lastTimerSecond <= COUNTDOWNSECONDS ? "#FF9081" : "#FFD786";
                string timerLine = $"<size=52><b><color={timerColor}>{timer}</color></b></size>";
                string levelInfo = m_controller.IsInfinity
                    ? $"{m_levelLabel} · {m_controller.Score}分" : GetHintLevelInfo();
                TxtLevelInfo.text = timerLine + "\n" + levelInfo;
            }
        }

        private string GetResultTitle()
        {
            if (m_saveFailed)
                return "本局成绩未保存";
            if (m_controller.IsInfinity)
                return $"挑战结束 · {m_controller.Score} 分";
            if (m_controller.IsTimedOut)
                return "超时失败";
            return "关卡完成";
        }

        private void HandleReverse()
        {
            if (!CanPlay)
                return;

            if (CanOfferReward)
            {
                BeginUndoReward();
                return;
            }

            m_controller.Reverse();
            RefreshLevelInfo();
            RefreshButtons();
        }

        private bool CanOfferReward => WaterSortWeChatAds.UndoRewardAvailable && m_controller.CanEarnReverse;

        private void BeginUndoReward()
        {
            if (CanPlay && CanOfferReward)
            {
                m_rewardIsHint = false;
                m_controller.RewardPending = WaterSortWeChatAds.BeginUndoReward();
                if (m_controller.RewardPending)
                    ShowRewardAdLoadingOverlay();
            }
            RefreshButtons();
        }

        private void BeginHintReward()
        {
            if (CanPlay && WaterSortWeChatAds.HintRewardAvailable)
                PlayHintReward();
        }

        private void PlayHintReward()
        {
            if (!CanPlay)
                return;

            m_rewardIsHint = true;
            m_controller.RewardPending = WaterSortWeChatAds.BeginHintReward();
            if (m_controller.RewardPending)
                ShowRewardAdLoadingOverlay();
            RefreshButtons();
        }

        private void CancelReward()
        {
            HideRewardAdLoadingOverlay();
            if (!m_controller.RewardPending)
                return;

            m_controller.RewardPending = false;
            WaterSortWeChatAds.CancelReward();
        }

        private void HandleReset()
        {
            if (CanPlay)
                OpenConfirmationAsync("重置关卡", "要重新开始当前关卡吗？", ResetWithInterstitial).Forget();
        }

        private void ResetWithInterstitial()
        {
            m_controller.Reset();
            if (m_controller.IsStopped)
                return;

            WaterSortWeChatAds.ShowInterstitial();
            m_controller.InterstitialPending = WaterSortWeChatAds.IsInterstitialActive;
            RefreshButtons();
        }

        private void HandleBack()
        {
            if (CanLeaveWithoutResult)
            {
                ReturnToSelectionAsync().Forget();
                return;
            }

            if (!CanPlay)
                return;

            string description = m_controller.IsInfinity ? "要结束挑战并结算当前得分吗？" : "要返回选关界面吗？";
            OpenConfirmationAsync("返回", description, HandleConfirmedBack).Forget();
        }

        private void HandleConfirmedBack()
        {
            if (m_controller.IsInfinity)
            {
                m_controller.Stop();
                HandleSettlement();
                return;
            }

            ReturnToSelectionAsync().Forget();
        }

        private async UniTask OpenConfirmationAsync(string title, string description, Action onConfirm)
        {
            // 在异步加载前占用请求，并为每次请求绑定独立的回调身份。
            using var loading = new CancellationTokenSource();
            var request = new ConfirmationRequest(this, title, description, onConfirm, loading);
            m_confirmationRequest = request;
            RefreshButtons();
            try
            {
                UIHandle<ConfirmUIController> handle =
                    await UIManager.Instance.OpenAsync(GameUI.ConfirmUI, request.Data, loading.Token);
                if (ReferenceEquals(m_confirmationRequest, request))
                    request.Handle = handle;
                else if (UIManager.Instance != null && handle.IsValid && handle.Controller.IsShowing(request.Data))
                    await handle.CloseAsync();
            }
            catch (OperationCanceledException)
            {
                // 关卡结束或界面关闭后，取消仍在加载的弹窗。
            }
            finally
            {
                request.Loading = null;
                request.Opened.TrySetResult();
                if (request.Handle == null && ReferenceEquals(m_confirmationRequest, request))
                {
                    m_confirmationRequest = null;
                    RefreshButtons();
                }
            }
        }

        private void FinishConfirmation(ConfirmationRequest request, Action action)
        {
            // 弹窗关闭后才收到选择，关卡切换、结算或关页都会先清除旧请求。
            if (!ReferenceEquals(m_confirmationRequest, request))
                return;

            m_confirmationRequest = null;
            RefreshButtons();
            if (CanPlay)
                action?.Invoke();
        }

        private void InvalidateConfirmation()
        {
            DismissConfirmationAsync().Forget();
        }

        private async UniTask DismissConfirmationAsync()
        {
            ConfirmationRequest request = m_confirmationRequest;
            if (request == null)
                return;

            // 先阻止旧回调，再取消加载或按句柄关闭仍显示此请求的弹窗。
            m_confirmationRequest = null;
            request.Loading?.Cancel();
            await request.Opened.Task;

            // 框架退出时单例先清空，剩余弹窗由框架统一释放。
            UIHandle<ConfirmUIController> handle = request.Handle;
            if (UIManager.Instance != null && handle != null && handle.IsValid
                && (handle.State == UIState.Closing || handle.Controller.IsShowing(request.Data)))
                await handle.CloseAsync();
        }

        private void HandleSettlement()
        {
            try
            {
                // 无尽结算保存该关最高分，普通关只在获胜后更新纪录。
                if (m_controller.IsInfinity)
                    Progress.RecordBestScore(m_controller.LevelID, m_controller.Score);
                else if (m_controller.IsCompleted)
                    Progress.RecordCompletion(m_controller.LevelID, m_controller.PourStepCount,
                        (float)m_controller.ElapsedSeconds);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // 继续展示本局统计，写入失败时沿用上次成功保存的解锁状态。
                m_saveFailed = true;
                Debug.LogException(exception);
            }

            ShowResultAsync().Forget();
        }

        private async UniTask ReturnToSelectionAsync()
        {
            // 选关页加载期间阻止重复操作，失败后仍可通过返回按钮重试。
            int version = m_navigationVersion;
            m_navigating = true;
            RefreshButtons();
            try
            {
                await WaterSortNavigation.OpenSelectionAsync(showReturnAd: true);
            }
            finally
            {
                if (m_navigationVersion == version)
                {
                    m_navigating = false;
                    RefreshLevelInfo();
                    RefreshButtons();
                }
            }
        }

        private void OnDestroy()
        {
            CloseSession();
            m_audioScope?.Dispose();
            m_audioScope = null;
            m_rewardAdPopupHandle?.Dispose();
            m_rewardAdPopupHandle = null;
            m_bottlePrefabHandle?.Dispose();
            m_bottlePrefabHandle = null;
            m_bottleAtlasHandle?.Dispose();
            m_bottleAtlasHandle = null;
        }

        private sealed class ConfirmationRequest
        {
            private readonly GamePlayUIView m_owner; // 发起请求的玩法页。
            private readonly Action m_onConfirm; // 确认且仍属于当前关卡时执行的操作。

            internal ConfirmationRequest(
                GamePlayUIView owner,
                string title,
                string description,
                Action onConfirm,
                CancellationTokenSource loading)
            {
                m_owner = owner;
                m_onConfirm = onConfirm;
                Loading = loading;
                Data = new ConfirmUIData(title, description, HandleCancel, HandleConfirm);
            }

            internal ConfirmUIData Data { get; }
            internal UniTaskCompletionSource Opened { get; } = new UniTaskCompletionSource();
            internal CancellationTokenSource Loading { get; set; }
            internal UIHandle<ConfirmUIController> Handle { get; set; }

            private void HandleCancel()
            {
                m_owner.FinishConfirmation(this, null);
            }

            private void HandleConfirm()
            {
                m_owner.FinishConfirmation(this, m_onConfirm);
            }
        }
    }
}
