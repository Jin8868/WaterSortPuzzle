using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.UI
{
    public static class WaterSortTips
    {
        private const string UNSOLVABLEMESSAGE = "当前局面已无解，请撤销或重开。"; // 棋局无解时的处理提示。

        /// <summary>在游戏界面显示一条自动消失的横幅提示。</summary>
        /// <param name="message">要显示的文字。</param>
        public static void Show(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            OpenAsync(message).Forget(Debug.LogException);
        }

        /// <summary>提醒玩家当前局面已无解，可以撤销操作或重开关卡。</summary>
        public static void ShowUnsolvable()
        {
            Show(UNSOLVABLEMESSAGE);
        }

        private static async UniTask OpenAsync(string message)
        {
            try
            {
                await AlloyFramework.UI.UIManager.Instance.OpenAsync(GameUI.TipsUI, new TipsUIData(message));
            }
            catch (OperationCanceledException)
            {
                // 场景或界面在加载中关闭时，提示随当前会话一起过期。
            }
        }
    }
}
