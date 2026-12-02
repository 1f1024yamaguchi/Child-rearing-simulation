using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// uGUI の Graphic を継承し、OnPopulateMesh で折れ線グラフを描画する部品（review-records.md 4.2・6.3）。
/// 外部パッケージは使わない。既存の GraphReveal の lines（RectMask2D）の中に置いて左から描画する演出に対応。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class LineGraphUI : Graphic
{
    [Header("折れ線の見た目")]
    [Tooltip("折れ線の太さ（px）")]
    [SerializeField] private float lineThickness = 2.5f;

    [Tooltip("前の点との ageDays の差がこの日数を超えたら線を切る（NoValue 欠損月対応）")]
    [SerializeField] private int gapThresholdDays = 45;

    [Header("描画余白（px）")]
    [Tooltip("end シーンの plot（幅576・目盛り30〜530・高さ164/218）に合わせた既定余白")]
    [SerializeField] private float paddingLeft = 30f;
    [SerializeField] private float paddingRight = 46f;
    [SerializeField] private float paddingBottom = 14f;
    [SerializeField] private float paddingTop = 10f;

    [Header("縦線（年齢の区切り）")]
    [SerializeField] private bool drawVerticalLines = true;
    [SerializeField] private int[] verticalLineAges = { 0, 6, 12, 15, 18 };
    [SerializeField] private Color verticalLineColor = new Color(0.86f, 0.83f, 0.78f, 1f);
    [SerializeField] private float verticalLineWidth = 1f;

    [Header("0 の基準線とマイナス表示（お金グラフ向け）")]
    [SerializeField] private bool drawZeroLine = false;
    [SerializeField] private Color zeroLineColor = new Color(0.65f, 0.60f, 0.55f, 1f);
    [SerializeField] private float zeroLineWidth = 1.5f;

    [Tooltip("オンにすると y < 0 の区間を赤色で描き、0 の線との間を薄く赤く塗る")]
    [SerializeField] private bool highlightNegative = false;
    [SerializeField] private Color negativeLineColor = new Color(0.86f, 0.28f, 0.24f, 1f);
    [SerializeField] private bool fillNegativeArea = true;
    [SerializeField] private Color negativeFillColor = new Color(0.88f, 0.30f, 0.26f, 0.20f);

    private readonly List<(string label, Color color, List<Vector2Int> points)> seriesList
        = new List<(string label, Color color, List<Vector2Int> points)>();

    private float xMin;
    private float xMax = 1f;
    private float yMin;
    private float yMax = 100f;

    public float PaddingLeft => paddingLeft;
    public float PaddingRight => paddingRight;
    public float PaddingBottom => paddingBottom;
    public float PaddingTop => paddingTop;
    public float XMin => xMin;
    public float XMax => xMax;
    public float YMin => yMin;
    public float YMax => yMax;

#if UNITY_EDITOR
    protected override void Reset()
    {
        base.Reset();
        raycastTarget = false;
    }
#endif

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    /// <summary>
    /// 折れ線データと軸の範囲を設定して再描画する。
    /// points は MonthlyTable.Series(key) の返り値（x = ageDays, y = 値。NoValue は除外済み）を想定。
    /// </summary>
    public void SetSeries(
        List<(string label, Color color, List<Vector2Int> points)> series,
        float xMin,
        float xMax,
        float yMin,
        float yMax)
    {
        seriesList.Clear();
        if (series != null)
        {
            for (int i = 0; i < series.Count; i++)
            {
                seriesList.Add(series[i]);
            }
        }

        this.xMin = xMin;
        this.xMax = xMax > xMin ? xMax : xMin + 1f;
        this.yMin = yMin;
        this.yMax = yMax > yMin ? yMax : yMin + 1f;

        SyncSizeToParentPlotIfNeeded();
        SetVerticesDirty();
    }

    /// <summary>縦線・0 の線・マイナス赤表示のオンオフをまとめて設定する。</summary>
    public void SetGuideOptions(bool verticalLines, bool zeroLine, bool negativeRed = false, int[] ageTicks = null)
    {
        drawVerticalLines = verticalLines;
        drawZeroLine = zeroLine;
        highlightNegative = negativeRed;
        if (ageTicks != null) verticalLineAges = ageTicks;
        SetVerticesDirty();
    }

    /// <summary>描画余白（px）を設定する。</summary>
    public void SetPadding(float left, float right, float bottom, float top)
    {
        paddingLeft = left;
        paddingRight = right;
        paddingBottom = bottom;
        paddingTop = top;
        SetVerticesDirty();
    }

    /// <summary>描かれている系列をすべて消す。</summary>
    public void Clear()
    {
        seriesList.Clear();
        SetVerticesDirty();
    }

    /// <summary>
    /// GraphReveal の lines（RectMask2D・左下基準）の中に固定サイズで置かれている場合、
    /// 親の親（plot）の幅・高さに合わせてサイズを揃える（lines の幅アニメーションで潰れないようにする）。
    /// </summary>
    public void SyncSizeToParentPlotIfNeeded()
    {
        var rt = rectTransform;
        if (rt == null) return;
        if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.zero) return;

        var parent = rt.parent as RectTransform;
        if (parent == null || parent.GetComponent<RectMask2D>() == null) return;

        var plot = parent.parent as RectTransform;
        if (plot == null) return;

        Rect plotRect = plot.rect;
        if (plotRect.width > 1f && plotRect.height > 1f)
        {
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(plotRect.width, plotRect.height);
        }
    }

    /// <summary>値 x（ageDays）を RectTransform ローカル座標の X に変換する。</summary>
    public float MapX(float x, Rect drawArea)
    {
        float t = Mathf.Clamp01((x - xMin) / (xMax - xMin));
        return Mathf.Lerp(drawArea.xMin, drawArea.xMax, t);
    }

    /// <summary>値 y を RectTransform ローカル座標の Y に変換する。</summary>
    public float MapY(float y, Rect drawArea)
    {
        float t = Mathf.Clamp01((y - yMin) / (yMax - yMin));
        return Mathf.Lerp(drawArea.yMin, drawArea.yMax, t);
    }

    /// <summary>余白を除いたグラフ本体の描画矩形（RectTransform ローカル座標）。</summary>
    public Rect GetDrawArea()
    {
        Rect r = GetPixelAdjustedRect();
        float x0 = r.xMin + paddingLeft;
        float x1 = r.xMax - paddingRight;
        float y0 = r.yMin + paddingBottom;
        float y1 = r.yMax - paddingTop;
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect area = GetDrawArea();
        if (area.width <= 1f || area.height <= 1f) return;
        if (xMax <= xMin || yMax <= yMin) return;

        // 1. 縦線（0・6・12・15・18歳など）
        if (drawVerticalLines && verticalLineAges != null && verticalLineWidth > 0f)
        {
            float halfW = verticalLineWidth * 0.5f;
            for (int i = 0; i < verticalLineAges.Length; i++)
            {
                float ageDays = verticalLineAges[i] * GameDate.DaysPerYear;
                if (ageDays < xMin || ageDays > xMax) continue;
                float px = MapX(ageDays, area);
                AddAxisAlignedQuad(vh, px - halfW, area.yMin, px + halfW, area.yMax, verticalLineColor);
            }
        }

        // 2. マイナス区間の塗りつぶし（0 の線より下）
        if (highlightNegative && fillNegativeArea && yMin < 0f)
        {
            float zeroY = MapY(0f, area);
            for (int s = 0; s < seriesList.Count; s++)
            {
                DrawNegativeFill(vh, seriesList[s].points, area, zeroY);
            }
        }

        // 3. 0 の基準線
        if (drawZeroLine && zeroLineWidth > 0f && yMin <= 0f && yMax >= 0f)
        {
            float zeroY = MapY(0f, area);
            float halfH = zeroLineWidth * 0.5f;
            AddAxisAlignedQuad(vh, area.xMin, zeroY - halfH, area.xMax, zeroY + halfH, zeroLineColor);
        }

        // 4. 各系列の折れ線
        for (int s = 0; s < seriesList.Count; s++)
        {
            var entry = seriesList[s];
            DrawPolyline(vh, entry.points, entry.color, area);
        }
    }

    private void DrawNegativeFill(VertexHelper vh, List<Vector2Int> points, Rect area, float zeroY)
    {
        if (points == null || points.Count < 2) return;

        for (int i = 1; i < points.Count; i++)
        {
            Vector2Int p0 = points[i - 1];
            Vector2Int p1 = points[i];

            // 欠損月（45日超の飛び）はつなげない
            if (p1.x - p0.x > gapThresholdDays || p1.x < p0.x) continue;

            if (p0.y >= 0 && p1.y >= 0) continue;

            float ax = MapX(p0.x, area);
            float ay = MapY(p0.y, area);
            float bx = MapX(p1.x, area);
            float by = MapY(p1.y, area);

            if (p0.y < 0 && p1.y < 0)
            {
                // 両端ともマイナス：0 の線と線分の間を四角形で塗る
                AddQuad(vh, new Vector2(ax, zeroY), new Vector2(bx, zeroY), new Vector2(bx, by), new Vector2(ax, ay), negativeFillColor);
            }
            else
            {
                // 0 をまたぐ区間：交点を求めてマイナス側だけ三角形で塗る
                float t = (0f - p0.y) / (p1.y - p0.y);
                float cx = Mathf.Lerp(ax, bx, t);
                if (p0.y < 0)
                {
                    AddTriangle(vh, new Vector2(ax, zeroY), new Vector2(cx, zeroY), new Vector2(ax, ay), negativeFillColor);
                }
                else
                {
                    AddTriangle(vh, new Vector2(cx, zeroY), new Vector2(bx, zeroY), new Vector2(bx, by), negativeFillColor);
                }
            }
        }
    }

    private void DrawPolyline(VertexHelper vh, List<Vector2Int> points, Color baseColor, Rect area)
    {
        if (points == null || points.Count == 0) return;

        float halfT = Mathf.Max(0.5f, lineThickness * 0.5f);

        // 点が1つだけのときは小さな点だけ描く
        if (points.Count == 1)
        {
            Vector2Int only = points[0];
            Color dotColor = (highlightNegative && only.y < 0) ? negativeLineColor : baseColor;
            AddDot(vh, new Vector2(MapX(only.x, area), MapY(only.y, area)), halfT, dotColor);
            return;
        }

        for (int i = 0; i < points.Count; i++)
        {
            bool hasPrev = i > 0 && points[i].x - points[i - 1].x <= gapThresholdDays && points[i].x >= points[i - 1].x;
            bool hasNext = i + 1 < points.Count && points[i + 1].x - points[i].x <= gapThresholdDays && points[i + 1].x >= points[i].x;

            // 前後どちらも切れている孤立点は点だけ残す
            if (!hasPrev && !hasNext)
            {
                Color dotColor = (highlightNegative && points[i].y < 0) ? negativeLineColor : baseColor;
                AddDot(vh, new Vector2(MapX(points[i].x, area), MapY(points[i].y, area)), halfT, dotColor);
                continue;
            }

            if (!hasPrev) continue;

            Vector2Int p0 = points[i - 1];
            Vector2Int p1 = points[i];

            Vector2 a = new Vector2(MapX(p0.x, area), MapY(p0.y, area));
            Vector2 b = new Vector2(MapX(p1.x, area), MapY(p1.y, area));

            if (highlightNegative && ((p0.y < 0 && p1.y >= 0) || (p0.y >= 0 && p1.y < 0)))
            {
                // 0 をまたぐ区間は交点で2色に分割する
                float t = (0f - p0.y) / (p1.y - p0.y);
                Vector2 c = Vector2.Lerp(a, b, t);
                Color firstColor = p0.y < 0 ? negativeLineColor : baseColor;
                Color secondColor = p1.y < 0 ? negativeLineColor : baseColor;
                AddSegment(vh, a, c, halfT, firstColor);
                AddSegment(vh, c, b, halfT, secondColor);
                AddDot(vh, b, halfT * 0.9f, secondColor);
            }
            else
            {
                Color segColor = (highlightNegative && p0.y < 0 && p1.y < 0) ? negativeLineColor : baseColor;
                AddSegment(vh, a, b, halfT, segColor);
                AddDot(vh, b, halfT * 0.9f, segColor);
            }
        }
    }

    private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float halfThickness, Color c)
    {
        Vector2 dir = b - a;
        float len = dir.magnitude;
        if (len < 0.001f) return;

        Vector2 normal = new Vector2(-dir.y / len, dir.x / len) * halfThickness;
        AddQuad(vh, a - normal, a + normal, b + normal, b - normal, c);
    }

    private static void AddDot(VertexHelper vh, Vector2 center, float halfSize, Color c)
    {
        AddAxisAlignedQuad(vh, center.x - halfSize, center.y - halfSize, center.x + halfSize, center.y + halfSize, c);
    }

    private static void AddAxisAlignedQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax, Color c)
    {
        AddQuad(
            vh,
            new Vector2(xMin, yMin),
            new Vector2(xMin, yMax),
            new Vector2(xMax, yMax),
            new Vector2(xMax, yMin),
            c);
    }

    private static void AddQuad(VertexHelper vh, Vector2 v0, Vector2 v1, Vector2 v2, Vector2 v3, Color c)
    {
        int idx = vh.currentVertCount;
        Color32 c32 = c;

        UIVertex vert = UIVertex.simpleVert;
        vert.color = c32;

        vert.position = v0; vh.AddVert(vert);
        vert.position = v1; vh.AddVert(vert);
        vert.position = v2; vh.AddVert(vert);
        vert.position = v3; vh.AddVert(vert);

        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx + 2, idx + 3, idx);
    }

    private static void AddTriangle(VertexHelper vh, Vector2 v0, Vector2 v1, Vector2 v2, Color c)
    {
        int idx = vh.currentVertCount;
        Color32 c32 = c;

        UIVertex vert = UIVertex.simpleVert;
        vert.color = c32;

        vert.position = v0; vh.AddVert(vert);
        vert.position = v1; vh.AddVert(vert);
        vert.position = v2; vh.AddVert(vert);

        vh.AddTriangle(idx, idx + 1, idx + 2);
    }
}
