using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.WaterSortPuzzle;

namespace Game.UI
{
    public sealed partial class GamePlayUIView
    {
        private CancellationTokenSource m_deadEndSearch; // 本次稳定局面的后台判定。
        private bool m_deadEndPending; // 最近一次倒水已提交，等待归位后检查。
        private bool m_knownDeadEnd; // 当前局面已经穷尽全部可行走法。

        private void ObserveDeadEnds()
        {
            m_controller.BeginPour += InvalidateDeadEndAfterMove;
            m_controller.FinishPour += QueueDeadEndCheck;
            m_controller.SyncData += InvalidateDeadEndAfterMove;
            m_controller.Stopped += ClearDeadEndCheck;
            m_controller.LevelLoaded += ClearDeadEndCheck;
        }

        private void StopObservingDeadEnds()
        {
            ClearDeadEndCheck();
            m_controller.BeginPour -= InvalidateDeadEndAfterMove;
            m_controller.FinishPour -= QueueDeadEndCheck;
            m_controller.SyncData -= InvalidateDeadEndAfterMove;
            m_controller.Stopped -= ClearDeadEndCheck;
            m_controller.LevelLoaded -= ClearDeadEndCheck;
        }

        private void InvalidateDeadEndAfterMove(PourCommand command)
        {
            ClearDeadEndCheck();
        }

        private void ClearDeadEndCheck()
        {
            m_deadEndSearch?.Cancel();
            m_deadEndPending = false;
            m_knownDeadEnd = false;
        }

        private void QueueDeadEndCheck(PourCommand command)
        {
            m_deadEndPending = !m_controller.IsInfinity;
        }

        private void CheckPendingDeadEnd()
        {
            // 主动请求提示时优先让出搜索预算。若提示超时，仍可继续判定局面。
            if (m_hintSearch != null)
            {
                if (m_deadEndSearch != null && !m_deadEndSearch.IsCancellationRequested)
                {
                    m_deadEndPending = true;
                    m_deadEndSearch.Cancel();
                }
                return;
            }

            if (!m_deadEndPending || m_deadEndSearch != null || !CanPlay)
                return;

            // 指引中的剩余合法解已经证明局面可解；重新选瓶时会丢弃失效的路线。
            if (m_hintPlan != null || m_knownDeadEnd)
            {
                m_deadEndPending = false;
                return;
            }

            foreach (BottleData bottle in m_controller.Bottles)
            {
                if (bottle.State != EBottleState.Idle || bottle.LockCount != 0)
                    return;
            }

            m_deadEndPending = false;
            CheckDeadEndAsync().Forget();
        }

        private async UniTask CheckDeadEndAsync()
        {
            using var search = new CancellationTokenSource();
            m_deadEndSearch = search;
            try
            {
                // 求解器在首次让帧前就将瓶子打包成独立快照，每帧只占约一毫秒。
                var solution = await WaterSortSolver.SolveHintAsync(
                    m_controller.Bottles, int.MaxValue, search.Token, frameMilliseconds: 1);
                if (!search.IsCancellationRequested && solution != null && solution.MinimumSteps < 0)
                {
                    // 仅记录当前局面无解，不自动弹提示，等玩家主动点击提示按钮时再告知。
                    m_knownDeadEnd = true;
                }
            }
            catch (OperationCanceledException) when (search.IsCancellationRequested)
            {
                // 局面改变，或旧界面正在退出。
            }
            finally
            {
                m_deadEndSearch = null;
            }
        }
    }
}
