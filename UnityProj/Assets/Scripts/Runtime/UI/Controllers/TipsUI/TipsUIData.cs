namespace Game.UI
{
    /// <summary>一次横幅提示要显示的文字。</summary>
    public sealed class TipsUIData
    {
        public string Message { get; }

        /// <summary>创建一条横幅提示。</summary>
        /// <param name="message">要显示的文字。</param>
        public TipsUIData(string message)
        {
            Message = message ?? string.Empty;
        }
    }
}
