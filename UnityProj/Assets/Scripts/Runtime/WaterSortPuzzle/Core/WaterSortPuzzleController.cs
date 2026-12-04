using System;
using System.Collections.Generic;
using AlloyFramework;
using UnityEngine;

namespace Game.WaterSortPuzzle
{
    public sealed class WaterSortPuzzleController
    {
        private const int REWARDEDUNDOCOUNT = 3; // 完整观看激励视频后获得的撤销次数。

        private readonly List<BottleData> m_bottles = new List<BottleData>(); // 当前关卡的瓶子。
        private readonly List<PourCommand> m_commands = new List<PourCommand>(); // 按开始顺序保存的撤销栈。
        private readonly HashSet<PourCommand> m_activeCommands = new HashSet<PourCommand>(); // 尚未通知结束的命令。
        private readonly Dictionary<BottleData, int> m_incomingCounts = new Dictionary<BottleData, int>(); // 接水计数。
        private readonly Dictionary<BottleData, int> m_outgoingCounts = new Dictionary<BottleData, int>(); // 倒水计数。
        private readonly InfinityBottleGenerator m_generator = new InfinityBottleGenerator(); // 无尽颜色生成器。
        // 完成动画令牌，用于过滤撤销后的晚完成回调。
        private readonly Dictionary<BottleData, PourCommand> m_completionTokens =
            new Dictionary<BottleData, PourCommand>();
        private BottleData m_selectedBottle; // 当前选中源瓶。
        private bool m_resetting; // 阻止重置期间事件重新发起命令。
        private int m_timeLimit; // 配置的整关耗时上限，重置也计入累计用时。

        public event Action<PourCommand> BeginPour;
        public event Action<PourCommand> DoPour;
        public event Action<PourCommand> FinishPour;
        public event Action<PourCommand> InterruptPour;
        public event Action<PourCommand> SyncData;
        public event Action<BottleData> BottleSelectChange;
        public event Action<BottleData> BottleCompleted;
        public event Action<BottleData, BottleData> BottleReplaced;
        public event Action ScoreChanged;
        public event Action TimeChanged;
        public event Action LevelLoaded;
        public event Action Stopped;
        public event Action Completed;
        public event Action TimedOut;

        public IReadOnlyList<BottleData> Bottles => m_bottles;
        public BottleData SelectedBottle => m_selectedBottle;
        public int LevelID { get; private set; }
        public bool IsInfinity { get; private set; }
        public int Score { get; private set; }
        public int SortedBottleCount { get; private set; }
        public int ResetCount { get; private set; }
        /// <summary>本关累计完成的倒水操作数，一次连续倒出多层计为一步。</summary>
        public int PourStepCount { get; private set; }
        public double ElapsedSeconds { get; private set; }
        public float RemainingTime { get; private set; }
        public int ReverseRemaining { get; private set; }
        internal bool RewardPending { get; set; }
        internal bool InterstitialPending { get; set; }
        internal bool CanEarnReverse => !RewardPending && !InterstitialPending && !IsStopped && !m_resetting
            && ReverseRemaining == 0 && m_commands.Count > 0 && m_activeCommands.Count == 0;

        public bool CanReverse => !InterstitialPending && !IsStopped && !m_resetting
            && ReverseRemaining != 0 && m_commands.Count > 0;
        public bool IsStopped { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool IsTimedOut { get; private set; }

        internal void GrantRewardedReverse()
        {
            if (CanEarnReverse)
                SetReverseRemaining(ReverseRemaining + REWARDEDUNDOCOUNT);
        }

        /// <summary>加载配置关卡并使旧命令失效。</summary>
        /// <param name="levelID">关卡配置编号。</param>
        /// <exception cref="ArgumentOutOfRangeException">关卡编号超出范围。</exception>
        public void LoadLevel(int levelID)
        {
            LevelDefinition level = WaterSortLevelCatalog.Get(levelID);
            ElapsedSeconds = 0d;
            ResetCount = 0;
            PourStepCount = 0;
            StartAttempt(level);
        }

        private void StartAttempt(LevelDefinition level)
        {
            m_resetting = true;
            Stop();
            m_commands.Clear();
            m_activeCommands.Clear();
            m_incomingCounts.Clear();
            m_outgoingCounts.Clear();
            m_completionTokens.Clear();
            m_bottles.Clear();
            m_bottles.AddRange(level.CreateBottles());
            LevelID = level.ID;
            IsInfinity = level.IsInfinity;
            if (IsInfinity)
                m_generator.FillInfinityTemplate(m_bottles);
            SortedBottleCount = 0;
            Score = 0;
            m_timeLimit = level.MaxDurationSeconds;
            float availableTime = (float)Math.Max(0d, m_timeLimit - ElapsedSeconds);
            RemainingTime = IsInfinity ? Math.Min(level.InfinityStartSeconds, availableTime) : availableTime;
            ReverseRemaining = ModelManager.Instance.Get<WaterSortProgressModel>().GetReverseRemaining(level);
            IsStopped = false;
            IsCompleted = false;
            IsTimedOut = false;
            SetSelection(null);
            m_resetting = false;
            LevelLoaded?.Invoke();
            ScoreChanged?.Invoke();
            TimeChanged?.Invoke();
            CheckCompleted();
        }

        private void SetReverseRemaining(int remaining)
        {
            // 本次悔棋或广告奖励已生效，写盘异常不能阻断后续的棋盘刷新。
            ReverseRemaining = remaining;
            try
            {
                ModelManager.Instance.Get<WaterSortProgressModel>().SaveReverseRemaining(LevelID, remaining);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>重新加载当前关卡。</summary>
        public void Reset()
        {
            if (LevelID == 0 || IsStopped) return;

            // 重置重新摆瓶，保留本关累计耗时并记录已确认的重置操作。
            ResetCount++;
            StartAttempt(WaterSortLevelCatalog.Get(LevelID));
        }

        /// <summary>按选瓶规则切换选择或发起倒水。</summary>
        /// <param name="bottle">被点击的瓶子。</param>
        /// <returns>输入被处理时返回真。</returns>
        public bool TrySelect(BottleData bottle)
        {
            if (RewardPending || InterstitialPending || IsStopped || m_resetting
                || bottle == null || !m_bottles.Contains(bottle))
                return false;
            if (bottle == m_selectedBottle || bottle.IsFinish())
            {
                SetSelection(null);
                return true;
            }
            if (m_selectedBottle != null && TryPour(m_selectedBottle, bottle))
                return true;
            SetSelection(CanSource(bottle) ? bottle : null);
            return true;
        }

        /// <summary>预占目标容量并广播开始搬移。</summary>
        /// <param name="source">源瓶。</param>
        /// <param name="target">目标瓶。</param>
        /// <returns>命令创建成功时返回真。</returns>
        public bool TryPour(BottleData source, BottleData target)
        {
            if (RewardPending || InterstitialPending || IsStopped || m_resetting
                || source == null || target == null || source == target
                || !m_bottles.Contains(source) || !m_bottles.Contains(target) || !CanSource(source)
                || target.IsFull() || HasOutgoing(target)
                || (target.State != EBottleState.Idle && target.State != EBottleState.BeingPour)
                || (target.EffectiveColor != 0 && target.EffectiveColor != source.TopColor))
                return false;

            // 只允许顶端连续可见层参与本次搬移。
            int count = 0;
            int available = BottleData.CAPACITY - target.Colors.Count - target.LockCount;
            for (int index = source.Colors.Count - 1; index >= source.InvisibleCount && count < available; index--)
            {
                if (source.Colors[index] != source.TopColor)
                    break;
                count++;
            }
            if (count == 0)
                return false;
            PourCommand command = new PourCommand(this, source, target, count);
            m_commands.Add(command);
            m_activeCommands.Add(command);
            IncrementCount(m_incomingCounts, target);
            IncrementCount(m_outgoingCounts, source);
            SetSelection(null);
            BeginPour?.Invoke(command);
            return true;
        }

        /// <summary>由源瓶移动到位后请求目标接水。</summary>
        /// <param name="command">本次倒水命令。</param>
        public void NotifyMovingFinished(PourCommand command)
        {
            if (CanAdvance(command) && command.State == EPourCommandState.Started)
                DoPour?.Invoke(command);
        }

        /// <summary>由源瓶提交搬水后广播倒水结束。</summary>
        /// <param name="command">已经提交的命令。</param>
        public void NotifyPourFinished(PourCommand command)
        {
            if (!CanAdvance(command) || command.State != EPourCommandState.Finished)
                return;
            RemoveActive(command);
            PourStepCount++;
            if (command.Target.IsFinish() && !HasIncoming(command.Target))
                m_completionTokens[command.Target] = command;
            FinishPour?.Invoke(command);
            if (m_completionTokens.TryGetValue(command.Target, out PourCommand token) && token == command)
                BottleCompleted?.Invoke(command.Target);
            CheckCompleted();
        }

        /// <summary>使用动画进入时的命令令牌提交完成，拒绝撤销后的过期回调。</summary>
        /// <param name="bottle">完成动画对应的瓶子。</param>
        /// <param name="command">进入完成动画时的命令。</param>
        public void NotifyBottleComplete(BottleData bottle, PourCommand command)
        {
            if (IsStopped || bottle == null || !m_bottles.Contains(bottle) || !bottle.IsFinish()
                || HasIncoming(bottle) || command == null
                || !m_completionTokens.TryGetValue(bottle, out PourCommand token) || token != command)
                return;
            // 动画由最后结束的命令触发，奖励归属最后开始的命令，确保按开始顺序撤销时一并扣回。
            PourCommand owner = FindCompletionOwner(bottle);
            if (owner == null || owner.CompletionAwarded)
                return;

            // 奖励绑定命令，撤销及过期回调都可按所有权验证。
            owner.CompletionAwarded = true;
            SortedBottleCount++;
            m_completionTokens.Remove(bottle);
            owner.AwardScore = WaterSortSettings.COMPLETIONSCORE;
            Score += owner.AwardScore;
            if (IsInfinity)
            {
                owner.AwardTime = WaterSortSettings.COMPLETIONTIME;
                float availableTime = (float)Math.Max(0d, m_timeLimit - ElapsedSeconds);
                owner.AwardTime = Math.Min(owner.AwardTime, Math.Max(0f, availableTime - RemainingTime));
                RemainingTime += owner.AwardTime;
                BottleData replacement = m_generator.CreateReplacement(m_bottles, Score, m_activeCommands);
                replacement.LocalPos = bottle.LocalPos;
                replacement.LocalScale = bottle.LocalScale;
                owner.Replacement = replacement;
                m_bottles[m_bottles.IndexOf(bottle)] = replacement;
                BottleReplaced?.Invoke(bottle, replacement);
            }
            ScoreChanged?.Invoke();
            TimeChanged?.Invoke();
            CheckCompleted();
        }

        /// <summary>撤销最后一条命令及其完成奖励。</summary>
        /// <returns>成功撤销时返回真。</returns>
        public bool Reverse()
        {
            if (!CanReverse)
                return false;
            PourCommand command = m_commands[m_commands.Count - 1];
            m_commands.RemoveAt(m_commands.Count - 1);
            // 回滚前从活动索引移除，历史命令只用于撤销和少量完成归属查询。
            RemoveActive(command);
            m_completionTokens.Remove(command.Target);
            SetSelection(null);

            // 先回滚水层，再将状态已经恢复的旧瓶交给视图。
            command.Reverse();
            if (command.Replacement != null)
            {
                int replacementIndex = m_bottles.IndexOf(command.Replacement);
                if (replacementIndex >= 0)
                {
                    command.Target.State = EBottleState.Idle;
                    m_bottles[replacementIndex] = command.Target;
                    BottleReplaced?.Invoke(command.Replacement, command.Target);
                }
            }
            if (command.CompletionAwarded)
            {
                SortedBottleCount--;
                Score -= command.AwardScore;
                RemainingTime = Math.Max(0f, RemainingTime - command.AwardTime);
            }
            if (ReverseRemaining > 0)
                SetReverseRemaining(ReverseRemaining - 1);
            InterruptPour?.Invoke(command);
            SyncData?.Invoke(command);
            ScoreChanged?.Invoke();
            TimeChanged?.Invoke();
            return true;
        }

        /// <summary>推进关卡倒计时，达到配置的耗时上限时结算失败。</summary>
        /// <param name="deltaTime">本帧经过的秒数。</param>
        public void Tick(float deltaTime)
        {
            if (IsStopped || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
                return;
            // 最后一次倒水已提交时，封瓶表现耗时不影响通关判定。
            if (!IsInfinity && m_completionTokens.Count > 0 && IsBoardSorted())
                return;

            double available = Math.Max(0d, m_timeLimit - ElapsedSeconds);
            double remaining = IsInfinity ? Math.Min(available, RemainingTime) : available;
            ElapsedSeconds += Math.Min(deltaTime, remaining);
            RemainingTime = (float)Math.Max(0d, remaining - deltaTime);
            if (RemainingTime <= 0f)
            {
                IsTimedOut = true;
                Stop();
                TimedOut?.Invoke();
            }
            TimeChanged?.Invoke();
        }

        /// <summary>冻结当前所有瓶子和后续动画数据提交。</summary>
        public void Stop()
        {
            IsStopped = true;
            SetSelection(null);
            Stopped?.Invoke();
        }

        internal bool CanAdvance(PourCommand command)
        {
            return !IsStopped && !m_resetting && command != null && m_activeCommands.Contains(command)
                && command.State != EPourCommandState.Reversed;
        }

        private bool CanSource(BottleData bottle)
        {
            return !bottle.IsEmpty() && !bottle.IsFinish() && !HasIncoming(bottle) && !HasOutgoing(bottle)
                && bottle.State == EBottleState.Idle;
        }

        private bool HasOutgoing(BottleData bottle)
        {
            return m_outgoingCounts.ContainsKey(bottle);
        }

        private bool HasIncoming(BottleData bottle)
        {
            return m_incomingCounts.ContainsKey(bottle);
        }

        private static void IncrementCount(Dictionary<BottleData, int> counts, BottleData bottle)
        {
            counts.TryGetValue(bottle, out int count);
            counts[bottle] = count + 1;
        }

        private static void DecrementCount(Dictionary<BottleData, int> counts, BottleData bottle)
        {
            if (counts[bottle] == 1)
                counts.Remove(bottle);
            else
                counts[bottle]--;
        }

        private void RemoveActive(PourCommand command)
        {
            if (!m_activeCommands.Remove(command))
                return;
            DecrementCount(m_incomingCounts, command.Target);
            DecrementCount(m_outgoingCounts, command.Source);
        }

        private PourCommand FindCompletionOwner(BottleData bottle)
        {
            for (int index = m_commands.Count - 1; index >= 0; index--)
            {
                PourCommand command = m_commands[index];
                if (command.Target == bottle && command.State == EPourCommandState.Finished)
                    return command;
            }
            return null;
        }

        internal void ClearSelection()
        {
            if (m_selectedBottle != null)
                SetSelection(null);
        }

        private void SetSelection(BottleData bottle)
        {
            m_selectedBottle = bottle;
            BottleSelectChange?.Invoke(bottle);
        }

        private void CheckCompleted()
        {
            if (!IsInfinity && !IsStopped && m_completionTokens.Count == 0 && IsBoardSorted())
                Complete();
        }

        private bool IsBoardSorted()
        {
            if (m_activeCommands.Count != 0)
                return false;
            for (int index = 0; index < m_bottles.Count; index++)
            {
                BottleData bottle = m_bottles[index];
                if (!bottle.IsEmpty() && !bottle.IsFinish())
                    return false;
            }
            return true;
        }

        private void Complete()
        {
            if (IsCompleted)
                return;
            IsCompleted = true;
            Stop();
            Completed?.Invoke();
        }
    }
}
