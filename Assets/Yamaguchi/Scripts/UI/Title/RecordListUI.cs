using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// タイトル画面の「育成記録」一覧パネル（title-screen.md 6章・review-records.md 2章・依頼L5）。
/// RecordStore.LoadSummaries() で新しい順に並べ、1件押すと LoadDetail(id) して ReviewScreenUI.Show を呼ぶ。
/// SaveSelectPanelUI と同じく「常に有効な親オブジェクト」に付け、開閉は root の SetActive で行う。
/// </summary>
public class RecordListUI : MonoBehaviour
{
    [Header("パネル参照")]
    [Tooltip("パネル全体のルート（暗幕を含む）。開閉は SetActive で行う。このスクリプト自身とは別のオブジェクトにする。")]
    [SerializeField] private GameObject root;

    [Tooltip("一覧の縦スクロール（開いたときに先頭へ戻す）。")]
    [SerializeField] private ScrollRect scrollRect;

    [Tooltip("RecordRowUI を並べる Content（VerticalLayoutGroup ＋ ContentSizeFitter）。")]
    [SerializeField] private Transform content;

    [Tooltip("一覧の1行ぶんのプレハブ（Button ＋ RecordRowUI）。空なら実行時に仮の行を生成する。")]
    [SerializeField] private RecordRowUI rowPrefab;

    [Header("ボタン・メッセージ")]
    [Tooltip("「もどる」ボタン。OnClick に OnClickBack を登録する。")]
    [SerializeField] private Button backButton;

    [Tooltip("背面の暗幕 Button。OnClick に OnClickBackground を登録する。")]
    [SerializeField] private Button backgroundButton;

    [Tooltip("詳細が読めないときに「この記録は開けません」を出す TMP。")]
    [SerializeField] private TMP_Text errorMessageText;

    [Tooltip("記録が0件のときに表示する「まだ記録がありません」オブジェクト（任意）。")]
    [SerializeField] private GameObject emptyLabel;

    [Header("詳細画面")]
    [Tooltip("1件押したときに開く振り返り画面（ReviewScreen.prefab のインスタンス）。")]
    [SerializeField] private ReviewScreenUI reviewScreen;

    /// <summary>一覧パネルを閉じたとき（もどる・暗幕・Esc）に通知する。</summary>
    public event Action OnClosed;

    public bool IsOpen => root != null && root.activeSelf;

    private readonly List<RecordRowUI> spawnedRows = new List<RecordRowUI>();
    private TMP_FontAsset cachedFont;

    private void Start()
    {
        if (root != null) root.SetActive(false);
        if (reviewScreen != null) reviewScreen.gameObject.SetActive(false);
        HideErrorMessage();
    }

    private void OnDestroy()
    {
        ClearRows();
    }

    /// <summary>概要の一覧を新しい順で読み込んでパネルを開く。</summary>
    public void Open()
    {
        HideErrorMessage();
        ClearRows();

        if (root != null) root.SetActive(true);

        var summaries = RecordStore.LoadSummaries();
        bool hasAny = summaries != null && summaries.Count > 0;

        if (emptyLabel != null) emptyLabel.SetActive(!hasAny);

        if (hasAny && content != null)
        {
            for (int i = 0; i < summaries.Count; i++)
            {
                var summary = summaries[i];
                if (summary == null) continue;

                RecordRowUI row = SpawnRow(content);
                row.Setup(summary, HandleRowClicked);
                spawnedRows.Add(row);
            }
        }

        if (content is RectTransform contentRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        }
        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }

        SelectInitialButton();
    }

    /// <summary>［もどる］ボタン用（Inspector の OnClick に登録）。</summary>
    public void OnClickBack() => Close();

    /// <summary>背面暗幕クリック用（Inspector の OnClick に登録）。</summary>
    public void OnClickBackground() => Close();

    /// <summary>OnClick の繋ぎ忘れを警告する（TitleMenuUI.Start から呼ぶ）。</summary>
    public void CheckOnClickSetup()
    {
        OnClickCheck.Warn(backButton, "育成記録一覧の「もどる」", this);
        OnClickCheck.Warn(backgroundButton, "育成記録一覧の暗幕", this);
    }

    private void Update()
    {
        if (!IsOpen) return;

        var kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

        // 振り返り画面が開いているときは、先にそちら（または中の家計簿）を閉じて一覧に戻る
        if (reviewScreen != null && reviewScreen.gameObject.activeInHierarchy)
        {
            var ledger = reviewScreen.GetComponentInChildren<LedgerPanelUI>(false);
            if (ledger != null && ledger.gameObject.activeInHierarchy)
            {
                ledger.Close();
            }
            else
            {
                reviewScreen.gameObject.SetActive(false);
                SelectInitialButton();
            }
            return;
        }

        Close();
    }

    private void HandleRowClicked(RecordSummary summary)
    {
        HideErrorMessage();

        if (summary == null || string.IsNullOrEmpty(summary.id))
        {
            ShowCannotOpenMessage();
            return;
        }

        var detail = RecordStore.LoadDetail(summary.id);
        if (detail == null)
        {
            ShowCannotOpenMessage();
            return;
        }

        if (reviewScreen == null)
        {
            Debug.LogWarning("[RecordListUI] ReviewScreenUI が未設定のため詳細を開けません。", this);
            ShowCannotOpenMessage();
            return;
        }

        reviewScreen.Show(detail);
    }

    private void ShowCannotOpenMessage()
    {
        if (errorMessageText == null && root != null)
        {
            errorMessageText = CreateFallbackErrorMessage(root.transform);
        }

        if (errorMessageText != null)
        {
            errorMessageText.gameObject.SetActive(true);
            errorMessageText.text = "この記録は開けません";
            errorMessageText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private void HideErrorMessage()
    {
        if (errorMessageText != null)
        {
            errorMessageText.text = "";
            errorMessageText.gameObject.SetActive(false);
        }
    }

    private void Close()
    {
        if (!IsOpen) return;
        HideErrorMessage();
        if (reviewScreen != null && reviewScreen.gameObject.activeSelf)
        {
            reviewScreen.gameObject.SetActive(false);
        }
        root.SetActive(false);
        OnClosed?.Invoke();
    }

    private void ClearRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null) Destroy(spawnedRows[i].gameObject);
        }
        spawnedRows.Clear();
    }

    private void SelectInitialButton()
    {
        if (EventSystem.current == null) return;
        Button target = spawnedRows.Count > 0 && spawnedRows[0] != null && spawnedRows[0].Button != null
            ? spawnedRows[0].Button
            : backButton;
        if (target == null) return;

        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    private RecordRowUI SpawnRow(Transform parent)
    {
        if (rowPrefab != null)
        {
            var inst = Instantiate(rowPrefab, parent);
            inst.gameObject.SetActive(true);
            return inst;
        }
        return CreateFallbackRow(parent);
    }

    private TMP_FontAsset GetFont()
    {
        if (cachedFont == null) cachedFont = Resources.Load<TMP_FontAsset>("JPFont");
        return cachedFont;
    }

    private RecordRowUI CreateFallbackRow(Transform parent)
    {
        var go = new GameObject("RecordRow", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(HorizontalLayoutGroup), typeof(RecordRowUI));
        go.transform.SetParent(parent, false);

        var img = go.GetComponent<Image>();
        img.color = new Color(0.98f, 0.96f, 0.92f, 1f);

        var le = go.GetComponent<LayoutElement>();
        le.preferredHeight = 44f;

        var hlg = go.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(12, 12, 6, 6);
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        var nameTmp = CreateCell(go.transform, "NameText", 110f, 0f, 15f, TextAlignmentOptions.Left);
        var outcomeTmp = CreateCell(go.transform, "OutcomeText", 0f, 1f, 15f, TextAlignmentOptions.Left);
        var ageTmp = CreateCell(go.transform, "AgeText", 90f, 0f, 14f, TextAlignmentOptions.Right);
        var dateTmp = CreateCell(go.transform, "DateText", 130f, 0f, 12f, TextAlignmentOptions.Right);
        dateTmp.color = new Color(0.45f, 0.42f, 0.38f, 1f);

        var row = go.GetComponent<RecordRowUI>();
        row.BindFallback(btn, nameTmp, outcomeTmp, ageTmp, dateTmp);
        return row;
    }

    private TMP_Text CreateCell(Transform parent, string cellName, float preferredWidth, float flexibleWidth, float fontSize, TextAlignmentOptions align)
    {
        var go = new GameObject(cellName, typeof(RectTransform), typeof(LayoutElement), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        if (preferredWidth > 0f) le.preferredWidth = preferredWidth;
        le.flexibleWidth = flexibleWidth;

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = GetFont();
        tmp.fontSize = fontSize;
        tmp.color = new Color(0.22f, 0.20f, 0.18f, 1f);
        tmp.alignment = align;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private TMP_Text CreateFallbackErrorMessage(Transform parent)
    {
        var go = new GameObject("ErrorMessage", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 24f);
        rt.sizeDelta = new Vector2(400f, 26f);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = GetFont();
        tmp.fontSize = 14f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.82f, 0.24f, 0.22f, 1f);
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }
}
