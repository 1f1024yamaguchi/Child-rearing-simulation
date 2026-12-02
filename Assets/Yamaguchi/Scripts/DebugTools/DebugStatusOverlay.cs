using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// デバッグ用。家出・破綻の停止や子ストレス上限・進路手動などのガードが有効な間だけ、
/// ゲーム画面の左下に小さく現在の状態を表示する。
/// 本編の UI には入れず、デバッグ専用の OnGUI で描画する。
/// </summary>
public class DebugStatusOverlay : MonoBehaviour
{
    public static DebugStatusOverlay I { get; private set; }

    [Header("表示位置")]
    [Tooltip("画面左端からの余白（ピクセル）")]
    [SerializeField] private float marginLeft = 8f;

    [Tooltip("画面下端からの余白（ピクセル）")]
    [SerializeField] private float marginBottom = 8f;

    [Tooltip("文字サイズ")]
    [SerializeField] private int fontSize = 13;

    private readonly List<string> activeLabels = new List<string>(4);
    private GUIStyle boxStyle;
    private Texture2D bgTexture;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(this);
            return;
        }
        I = this;
    }

    private void OnDestroy()
    {
        if (bgTexture != null)
        {
            Destroy(bgTexture);
            bgTexture = null;
        }
        if (I == this) I = null;
    }

    private void OnGUI()
    {
        activeLabels.Clear();

        if (DebugEndGuard.BlockRunaway)
            activeLabels.Add("家出OFF");

        if (DebugEndGuard.BlockBankrupt)
            activeLabels.Add("破綻OFF");

        if (DebugStressCap.I != null && DebugStressCap.I.Enabled)
            activeLabels.Add($"子ストレス上限{DebugStressCap.I.Cap}");

        if (DebugAutoPilot.I != null && DebugAutoPilot.I.ManualPath)
            activeLabels.Add("進路は手動");

        // 何も止めていなければ何も出さない
        if (activeLabels.Count == 0) return;

        EnsureStyle();

        string text = "デバッグ中：" + string.Join("／", activeLabels);
        var content = new GUIContent(text);
        Vector2 size = boxStyle.CalcSize(content);
        float y = Mathf.Max(0f, Screen.height - size.y - marginBottom);
        var rect = new Rect(marginLeft, y, size.x, size.y);

        GUI.Box(rect, content, boxStyle);
    }

    private void EnsureStyle()
    {
        if (boxStyle != null) return;

        bgTexture = new Texture2D(1, 1);
        bgTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
        bgTexture.Apply();

        boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            padding = new RectOffset(8, 8, 4, 4)
        };
        boxStyle.normal.textColor = new Color(1f, 0.92f, 0.45f, 1f);
        boxStyle.normal.background = bgTexture;
    }
}
