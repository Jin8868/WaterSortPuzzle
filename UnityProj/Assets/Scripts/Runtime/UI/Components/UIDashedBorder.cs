using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 按当前 RectTransform 真实尺寸生成等距圆角虚线边框，避免九宫格拉伸导致虚线疏密不均。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UIDashedBorder : MaskableGraphic
    {
        private const int CORNERSEGMENTS = 5; // 每个圆角的折线分段数。

        [SerializeField] private float m_thickness = 4f; // 虚线线宽。
        [SerializeField] private float m_dashLength = 14f; // 单段虚线长度。
        [SerializeField] private float m_gapLength = 10f; // 虚线间隔长度。
        [SerializeField] private float m_cornerRadius = 14f; // 边框圆角半径。

        private readonly List<Vector2> m_perimeterPoints = new List<Vector2>(32); // 复用的闭合轮廓采样点缓冲。

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f || m_thickness <= 0f || m_dashLength <= 0f)
            {
                return;
            }

            // 沿圆角矩形周长按固定步长绘制虚线段，保证横边与竖边虚线疏密完全一致。
            BuildRoundedRectPerimeter(rect);
            if (m_perimeterPoints.Count < 2)
            {
                return;
            }

            float period = m_dashLength + Mathf.Max(1f, m_gapLength);
            float halfThickness = m_thickness * 0.5f;
            Color32 vertexColor = color;
            float distance = 0f;

            for (int index = 0; index < m_perimeterPoints.Count; index++)
            {
                Vector2 start = m_perimeterPoints[index];
                Vector2 end = m_perimeterPoints[(index + 1) % m_perimeterPoints.Count];
                Vector2 delta = end - start;
                float segmentLength = delta.magnitude;
                if (segmentLength <= 0.001f)
                {
                    continue;
                }

                Vector2 direction = delta / segmentLength;
                Vector2 normal = new Vector2(-direction.y, direction.x) * halfThickness;
                float offset = 0f;
                while (offset < segmentLength)
                {
                    float phase = (distance + offset) % period;
                    if (phase < m_dashLength)
                    {
                        float drawLength = Mathf.Min(m_dashLength - phase, segmentLength - offset);
                        Vector2 p0 = start + direction * offset;
                        Vector2 p1 = start + direction * (offset + drawLength);
                        AddQuad(vh, p0 - normal, p0 + normal, p1 + normal, p1 - normal, vertexColor);
                        offset += drawLength;
                    }
                    else
                    {
                        offset += Mathf.Min(period - phase, segmentLength - offset);
                    }
                }

                distance += segmentLength;
            }
        }

        private void BuildRoundedRectPerimeter(Rect rect)
        {
            m_perimeterPoints.Clear();
            float inset = m_thickness * 0.5f;
            float left = rect.xMin + inset;
            float right = rect.xMax - inset;
            float bottom = rect.yMin + inset;
            float top = rect.yMax - inset;
            if (right <= left || top <= bottom)
            {
                return;
            }

            float radius = Mathf.Clamp(m_cornerRadius, 0f, Mathf.Min(right - left, top - bottom) * 0.5f);
            if (radius <= 0.01f)
            {
                m_perimeterPoints.Add(new Vector2(left, bottom));
                m_perimeterPoints.Add(new Vector2(left, top));
                m_perimeterPoints.Add(new Vector2(right, top));
                m_perimeterPoints.Add(new Vector2(right, bottom));
                return;
            }

            AppendArc(new Vector2(left + radius, top - radius), radius, Mathf.PI, Mathf.PI * 0.5f);
            AppendArc(new Vector2(right - radius, top - radius), radius, Mathf.PI * 0.5f, 0f);
            AppendArc(new Vector2(right - radius, bottom + radius), radius, 0f, -Mathf.PI * 0.5f);
            AppendArc(new Vector2(left + radius, bottom + radius), radius, -Mathf.PI * 0.5f, -Mathf.PI);
        }

        private void AppendArc(Vector2 center, float radius, float startAngle, float endAngle)
        {
            for (int step = 0; step <= CORNERSEGMENTS; step++)
            {
                float angle = Mathf.Lerp(startAngle, endAngle, (float)step / CORNERSEGMENTS);
                m_perimeterPoints.Add(new Vector2(
                    center.x + Mathf.Cos(angle) * radius,
                    center.y + Mathf.Sin(angle) * radius));
            }
        }

        private static void AddQuad(
            VertexHelper vh,
            Vector2 v0,
            Vector2 v1,
            Vector2 v2,
            Vector2 v3,
            Color32 vertexColor)
        {
            int startIndex = vh.currentVertCount;
            vh.AddVert(v0, vertexColor, Vector2.zero);
            vh.AddVert(v1, vertexColor, Vector2.zero);
            vh.AddVert(v2, vertexColor, Vector2.zero);
            vh.AddVert(v3, vertexColor, Vector2.zero);
            vh.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
            vh.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
        }
    }
}
