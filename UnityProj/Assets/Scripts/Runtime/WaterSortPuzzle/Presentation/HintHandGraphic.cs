using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Game.WaterSortPuzzle
{
    /// <summary>在棋盘上方绘制从倒出瓶移向接水瓶的手势。</summary>
    public sealed class HintHandGraphic : Image
    {
        private const float CYCLESECONDS = 1.65f; // 含两端停顿，每轮只从源瓶移向目标瓶。
        private RectTransform m_source; // 本步倒出瓶。
        private RectTransform m_target; // 本步接水瓶。
        private float m_startedAt; // 本步开始播放的时间。

        internal void Show(RectTransform source, RectTransform target)
        {
            m_source = source;
            m_target = target;
            m_startedAt = Time.unscaledTime;
            enabled = true;
            SetVerticesDirty();
        }

        internal void Hide()
        {
            enabled = false;
            m_source = null;
            m_target = null;
        }

        private void LateUpdate()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (m_source == null || m_target == null || sprite == null)
                return;

            // 每帧取实际瓶身中心，跟随棋盘缩放、跨行排列和选瓶抬升。
            Vector2 start = rectTransform.InverseTransformPoint(m_source.TransformPoint(m_source.rect.center));
            Vector2 end = rectTransform.InverseTransformPoint(m_target.TransformPoint(m_target.rect.center));
            float phase = Mathf.Repeat(Time.unscaledTime - m_startedAt, CYCLESECONDS);
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 1.1f, phase));
            Vector2 tip = Vector2.Lerp(start, end, travel);
            tip.y += 18f * 4f * travel * (1f - travel);
            float opacity = Mathf.Clamp01(phase / 0.12f) * (1f - Mathf.InverseLerp(1.38f, CYCLESECONDS, phase));

            // 指尖在图案左上方。只绘制四个顶点，不移动承载按钮的现有布局节点。
            const float SIZE = 72f;
            Vector2 lower = tip - new Vector2(SIZE * 0.2f, SIZE * 0.89f);
            Vector4 uv = DataUtility.GetOuterUV(sprite);
            Color tint = color;
            tint.a *= opacity;
            vertices.AddVert(lower, tint, new Vector2(uv.x, uv.y));
            vertices.AddVert(lower + Vector2.up * SIZE, tint, new Vector2(uv.x, uv.w));
            vertices.AddVert(lower + Vector2.one * SIZE, tint, new Vector2(uv.z, uv.w));
            vertices.AddVert(lower + Vector2.right * SIZE, tint, new Vector2(uv.z, uv.y));
            vertices.AddTriangle(0, 1, 2);
            vertices.AddTriangle(2, 3, 0);
        }
    }
}
