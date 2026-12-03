using AlloyFramework.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class ResultUIView : UIView
    {
        [SerializeField] private Button m_replayButton; // 从初始棋盘重玩当前关卡。
        [SerializeField] private WaterSortStarRow m_starRow; // 当前一局的结算星级。
        [SerializeField] private WaterSortStarGoalList m_starGoalList; // 结算三行三星达成条件列表。

        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnNext;

        public UnityEngine.UI.Button BtnNext => m_btnNext;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Text m_txtBottleNum;

        public UnityEngine.UI.Text TxtBottleNum => m_txtBottleNum;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Text m_txtStepNum;

        public UnityEngine.UI.Text TxtStepNum => m_txtStepNum;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Text m_txtUseTime;

        public UnityEngine.UI.Text TxtUseTime => m_txtUseTime;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Text m_txtResultTitle;

        public UnityEngine.UI.Text TxtResultTitle => m_txtResultTitle;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>

        internal Button ReplayButton => m_replayButton;
        internal WaterSortStarRow StarRow => m_starRow;
        internal WaterSortStarGoalList StarGoalList => m_starGoalList;
    }
}
