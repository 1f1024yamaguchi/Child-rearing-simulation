using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 振り返り画面（縦に1本のスクロール。review-records.md 3.4・3.5・4.2・5.3・6.3）。
/// end シーンの結果発表の下と、タイトル画面の「育成記録」の両方で同じプレハブとして使う。
/// 公開口は Show(EndingResult r) のみ。各欄の描画は小さなクラスに委譲する。
/// </summary>
public class ReviewScreenUI : MonoBehaviour
{
    [Header("スクロールと各欄の参照（空なら名前で自動検索）")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform content;
    [SerializeField] private Transform reviewDivider;
    [SerializeField] private Transform growthSectionRoot;
    [SerializeField] private Transform moneyGraphRoot;
    [SerializeField] private Transform ledgerSummaryRoot;
    [SerializeField] private Transform motherSectionRoot;
    [SerializeField] private Transform fatherSectionRoot;
    [SerializeField] private Transform logSectionRoot;

    [Header("家計簿と閉じるボタン（任意）")]
    [SerializeField] private LedgerPanelUI ledgerPanel;
    [SerializeField] private Button extraLedgerButton;
    [Tooltip("タイトルの育成記録からオーバーレイ表示したときに閉じるためのボタン（end シーンでは空でよい）")]
    [SerializeField] private Button closeButton;

    [Header("子どもの成長グラフ（キー一覧・Inspector で列を追加可能）")]
    [SerializeField] private List<GraphSeriesConfig> childGraphSeries = new List<GraphSeriesConfig>
    {
        new GraphSeriesConfig("grade", "成績", new Color(0.33f, 0.55f, 0.85f, 1f)),
        new GraphSeriesConfig("childStress", "ストレス", new Color(0.86f, 0.38f, 0.34f, 1f)),
        new GraphSeriesConfig("health", "体調", new Color(0.36f, 0.66f, 0.42f, 1f)),
    };

    [Header("お金グラフ（キー一覧・Inspector で列を追加可能）")]
    [SerializeField] private List<GraphSeriesConfig> moneyGraphSeries = new List<GraphSeriesConfig>
    {
        new GraphSeriesConfig("money", "所持金", new Color(0.95f, 0.62f, 0.25f, 1f)),
    };

    [Header("母の20年グラフ（キー一覧・Inspector で列を追加可能）")]
    [SerializeField] private List<GraphSeriesConfig> motherGraphSeries = new List<GraphSeriesConfig>
    {
        new GraphSeriesConfig("motherStress", "ストレス", new Color(0.85f, 0.40f, 0.60f, 1f)),
        new GraphSeriesConfig("motherBalance", "働き方（上ほどワーク）", new Color(0.55f, 0.45f, 0.30f, 1f)),
    };

    [Header("父の20年グラフ（キー一覧・Inspector で列を追加可能）")]
    [SerializeField] private List<GraphSeriesConfig> fatherGraphSeries = new List<GraphSeriesConfig>
    {
        new GraphSeriesConfig("fatherStress", "ストレス", new Color(0.35f, 0.50f, 0.75f, 1f)),
        new GraphSeriesConfig("fatherBalance", "働き方（上ほどワーク）", new Color(0.55f, 0.45f, 0.30f, 1f)),
    };

    private ReviewGrowthSection growthSection;
    private ReviewMoneySection moneySection;
    private ReviewParentSection motherSection;
    private ReviewParentSection fatherSection;
    private ReviewLogSection logSection;
    private bool initialized;

    private void OnDestroy()
    {
        moneySection?.Detach();
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
        }
    }

    /// <summary>
    /// EndingResult の中身を振り返りの各欄（成長・お金・母・父・できごと）に反映して表示する。
    /// </summary>
    public void Show(EndingResult r)
    {
        if (r == null)
        {
            Debug.LogWarning("[ReviewScreenUI] EndingResult が null のため表示できません。");
            return;
        }

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        EnsureInitialized();

        if (reviewDivider != null) reviewDivider.gameObject.SetActive(true);

        // 初回フレームでも plot の Rect サイズが確定するようレイアウトを先に更新する
        Canvas.ForceUpdateCanvases();

        int xMin = 0;
        int xMax = ReviewGraphHelper.ResolveXMax(r);

        var resolvedLedger = ledgerPanel != null
            ? ledgerPanel
            : FindFirstObjectByType<LedgerPanelUI>(FindObjectsInactive.Include);

        growthSection?.Show(r, childGraphSeries, xMin, xMax);
        moneySection?.Show(r, moneyGraphSeries, xMin, xMax, resolvedLedger);
        motherSection?.Show(r, motherGraphSeries, xMin, xMax);
        fatherSection?.Show(r, fatherGraphSeries, xMin, xMax);
        logSection?.Show(r);

        // レイアウトを即時更新し、タイトルからの単独表示なら先頭へスクロールする
        if (content is RectTransform contentRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        }
        if (scrollRect != null && closeButton != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        ResolveReferences();

        growthSection = new ReviewGrowthSection(growthSectionRoot);
        moneySection = new ReviewMoneySection(moneyGraphRoot, ledgerSummaryRoot, extraLedgerButton);
        motherSection = new ReviewParentSection(ParentRole.Mother, motherSectionRoot);
        fatherSection = new ReviewParentSection(ParentRole.Father, fatherSectionRoot);
        logSection = new ReviewLogSection(logSectionRoot);

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(HandleCloseClicked);
            closeButton.onClick.AddListener(HandleCloseClicked);
        }
    }

    private void ResolveReferences()
    {
        if (scrollRect == null)
        {
            scrollRect = GetComponentInChildren<ScrollRect>(true);
        }

        if (content == null)
        {
            content = transform.Find("result_scroll/Viewport/Content");
            if (content == null && scrollRect != null) content = scrollRect.content;
            if (content == null) content = transform;
        }

        if (reviewDivider == null) reviewDivider = content.Find("review_divider");
        if (growthSectionRoot == null) growthSectionRoot = content.Find("sec_graph_child");
        if (moneyGraphRoot == null) moneyGraphRoot = content.Find("sec_graph_money");
        if (ledgerSummaryRoot == null) ledgerSummaryRoot = content.Find("sec_ledger");
        if (motherSectionRoot == null) motherSectionRoot = content.Find("sec_mother");
        if (fatherSectionRoot == null) fatherSectionRoot = content.Find("sec_father");
        if (logSectionRoot == null) logSectionRoot = content.Find("sec_lifelog");

        if (extraLedgerButton == null && GetComponent<ResultScreenUI>() == null)
        {
            var t = content.Find("sec_money/btn_open_ledger_row/btn_open_ledger");
            if (t != null) extraLedgerButton = t.GetComponent<Button>();
        }

        if (closeButton == null)
        {
            var t = transform.Find("btn_close") ?? content.Find("btn_close_row/btn_close");
            if (t != null) closeButton = t.GetComponent<Button>();
        }

        if (ledgerPanel == null)
        {
            ledgerPanel = GetComponentInChildren<LedgerPanelUI>(true);
        }
    }

    private void HandleCloseClicked()
    {
        gameObject.SetActive(false);
    }
}
