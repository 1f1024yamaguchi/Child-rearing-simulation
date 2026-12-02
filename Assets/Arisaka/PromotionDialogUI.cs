using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arisaka
{
    /// <summary>
    /// 昇進イベントダイアログ UI（有坂担当）。
    /// ・「昇進を受け入れる」「昇進を断る」の2択を表示する。
    /// ・表示中は OnEnable / OnDisable で GameClock.I.PushPause() / PopPause() により時間を停止する（Decision 0004 準拠）。
    /// ・専用 Canvas（sortingOrder = 1050）上に表示し、他UIに隠れないようにする。
    /// </summary>
    public class PromotionDialogUI : MonoBehaviour
    {
        public const int TopCanvasSortingOrder = 1050;
        private const string TopCanvasName = "PromotionDialogCanvas";

        private static PromotionDialogUI instance;

        [Header("レイアウト・配色")]
        [SerializeField] private Vector2 windowSize = new Vector2(640f, 400f);
        [SerializeField] private Color panelBgColor = new Color(1.00f, 0.97f, 0.90f, 1f);
        [SerializeField] private Color headerBgColor = new Color(0.20f, 0.45f, 0.72f, 1f);
        [SerializeField] private Color infoBoxBgColor = new Color(0.94f, 0.91f, 0.84f, 1f);
        [SerializeField] private Color acceptBtnColor = new Color(0.20f, 0.60f, 0.36f, 1f);
        [SerializeField] private Color declineBtnColor = new Color(0.55f, 0.55f, 0.58f, 1f);
        [SerializeField] private Color darkTextColor = new Color(0.14f, 0.14f, 0.14f, 1f);

        private RectTransform containerPanel;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI bodyText;
        private TextMeshProUGUI detailText;
        private TextMeshProUGUI noteText;
        private Button acceptButton;
        private Button declineButton;

        private bool isPausedBySelf = false;
        private bool isOpen = false;
        private Action<bool> onDecisionCallback;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            EnsureUIBuilt();
        }

        private void OnEnable()
        {
            if (!isPausedBySelf)
            {
                if (GameClock.I != null)
                {
                    GameClock.I.PushPause();
                }
                isPausedBySelf = true;
                Debug.Log("[PromotionDialogUI] 昇進イベントを表示しました。時間を停止します。");
            }
        }

        private void OnDisable()
        {
            if (isPausedBySelf)
            {
                if (GameClock.I != null)
                {
                    GameClock.I.PopPause();
                }
                isPausedBySelf = false;
                Debug.Log("[PromotionDialogUI] 昇進イベントを閉じました。時間を再開します。");
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>
        /// 昇進確認ダイアログを表示する。
        /// </summary>
        public static PromotionDialogUI Show(
            ParentRole role,
            string parentName,
            JobRank currentRank,
            JobRank nextRank,
            int currentMonthlySalary,
            int nextMonthlySalary,
            Action<bool> onDecision)
        {
            var ui = GetOrCreateInstance();
            ui.Open(role, parentName, currentRank, nextRank, currentMonthlySalary, nextMonthlySalary, onDecision);
            return ui;
        }

        public static bool IsAnyOpen => instance != null && instance.isOpen && instance.gameObject.activeInHierarchy;

        private static PromotionDialogUI GetOrCreateInstance()
        {
            if (instance != null) return instance;

            var existing = FindFirstObjectByType<PromotionDialogUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                instance = existing;
                return existing;
            }

            var canvasGO = new GameObject(TopCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                SceneManager.MoveGameObjectToScene(canvasGO, activeScene);
            }

            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = TopCanvasSortingOrder;

            // シーン内の基準 Canvas と拡大率を合わせる
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            CanvasScaler srcScaler = null;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c != null && c.gameObject != canvasGO && c.isRootCanvas)
                {
                    srcScaler = c.GetComponent<CanvasScaler>();
                    if (srcScaler != null) break;
                }
            }

            if (srcScaler != null)
            {
                scaler.uiScaleMode = srcScaler.uiScaleMode;
                scaler.referenceResolution = srcScaler.referenceResolution;
                scaler.screenMatchMode = srcScaler.screenMatchMode;
                scaler.matchWidthOrHeight = srcScaler.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = srcScaler.referencePixelsPerUnit;
            }
            else
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1440f, 1024f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            var modalGO = new GameObject("PromotionDialog_Modal", typeof(RectTransform));
            modalGO.transform.SetParent(canvasGO.transform, false);
            var rt = modalGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // 先に非アクティブにしてから AddComponent → Open で OnEnable を確実に発火させる
            modalGO.SetActive(false);
            instance = modalGO.AddComponent<PromotionDialogUI>();
            return instance;
        }

        private void Open(
            ParentRole role,
            string parentName,
            JobRank currentRank,
            JobRank nextRank,
            int currentMonthlySalary,
            int nextMonthlySalary,
            Action<bool> onDecision)
        {
            EnsureUIBuilt();

            onDecisionCallback = onDecision;
            isOpen = true;

            string whoLabel = string.IsNullOrEmpty(parentName)
                ? (role == ParentRole.Mother ? "母親" : "父親")
                : parentName;

            if (titleText != null)
                titleText.text = $"昇進のお知らせ（{whoLabel}）";

            if (bodyText != null)
                bodyText.text = $"{whoLabel}の日頃の勤務実績が評価され、\n「{nextRank}」への昇進が打診されました！";

            int salaryDiff = nextMonthlySalary - currentMonthlySalary;
            string diffStr = salaryDiff >= 0 ? $"+{salaryDiff:N0}円" : $"{salaryDiff:N0}円";
            if (detailText != null)
            {
                detailText.text =
                    $"職位　：{currentRank}  ➔  {nextRank}\n" +
                    $"月給　：{currentMonthlySalary:N0}円  ➔  {nextMonthlySalary:N0}円（{diffStr}）";
            }

            if (noteText != null)
            {
                noteText.text =
                    "※昇進すると月給が増えますが、仕事の責任・負担（ストレス）も大きくなります。\n" +
                    "　断った場合でも現在の経験値は維持され、次回以降の昇進機会が残ります。";
            }

            if (acceptButton != null) acceptButton.interactable = true;
            if (declineButton != null) declineButton.interactable = true;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void OnAcceptClicked()
        {
            Resolve(true);
        }

        private void OnDeclineClicked()
        {
            Resolve(false);
        }

        private void Resolve(bool accepted)
        {
            if (!isOpen) return;
            isOpen = false;

            if (acceptButton != null) acceptButton.interactable = false;
            if (declineButton != null) declineButton.interactable = false;

            gameObject.SetActive(false);

            var cb = onDecisionCallback;
            onDecisionCallback = null;
            cb?.Invoke(accepted);
        }

        private void EnsureUIBuilt()
        {
            if (containerPanel != null) return;

            var jpFont = Resources.Load<TMP_FontAsset>("JPFont") ?? TMP_Settings.defaultFontAsset;

            // 全画面モーダル背景（半透明黒）
            var bgImage = GetComponent<Image>();
            if (bgImage == null) bgImage = gameObject.AddComponent<Image>();
            bgImage.color = new Color(0f, 0f, 0f, 0.50f);

            // メインパネル
            var panelGO = new GameObject("PanelContainer", typeof(RectTransform), typeof(Image));
            panelGO.transform.SetParent(transform, false);
            var panelImg = panelGO.GetComponent<Image>();
            panelImg.color = panelBgColor;
            containerPanel = panelGO.GetComponent<RectTransform>();
            SetRect(containerPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, windowSize);

            // ヘッダー帯
            var headerGO = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerGO.transform.SetParent(containerPanel, false);
            headerGO.GetComponent<Image>().color = headerBgColor;
            var headerRt = headerGO.GetComponent<RectTransform>();
            SetRect(headerRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 64f));

            titleText = CreateText(headerRt, "Title", "昇進のお知らせ", 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, jpFont);
            SetStretch(titleText.rectTransform, 16f, 4f);

            // 導入メッセージ
            bodyText = CreateText(containerPanel, "Body", "", 21f, FontStyles.Normal, darkTextColor, TextAlignmentOptions.Center, jpFont);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            SetRect(bodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(windowSize.x - 56f, 68f));

            // 昇進内容ボックス
            var infoBoxGO = new GameObject("InfoBox", typeof(RectTransform), typeof(Image));
            infoBoxGO.transform.SetParent(containerPanel, false);
            infoBoxGO.GetComponent<Image>().color = infoBoxBgColor;
            var infoRt = infoBoxGO.GetComponent<RectTransform>();
            SetRect(infoRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(windowSize.x - 72f, 84f));

            detailText = CreateText(infoRt, "Detail", "", 22f, FontStyles.Bold, darkTextColor, TextAlignmentOptions.Left, jpFont);
            detailText.textWrappingMode = TextWrappingModes.Normal;
            SetStretch(detailText.rectTransform, 24f, 10f);

            // 注意書き
            noteText = CreateText(containerPanel, "Note", "", 15f, FontStyles.Normal, new Color(0.35f, 0.35f, 0.35f, 1f), TextAlignmentOptions.Center, jpFont);
            noteText.textWrappingMode = TextWrappingModes.Normal;
            SetRect(noteText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -256f), new Vector2(windowSize.x - 64f, 52f));

            // ボタン配置（受け入れる / 断る）
            acceptButton = CreateButton(containerPanel, "AcceptButton", "昇進を受け入れる", acceptBtnColor, new Vector2(-135f, 48f), new Vector2(240f, 54f), jpFont, OnAcceptClicked);
            declineButton = CreateButton(containerPanel, "DeclineButton", "昇進を断る", declineBtnColor, new Vector2(135f, 48f), new Vector2(240f, 54f), jpFont, OnDeclineClicked);
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            // TextOverflowModes.Ellipsis は使わない（unity-coding.md 規約）
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            Vector2 anchoredPosFromBottomCenter,
            Vector2 size,
            TMP_FontAsset font,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), anchoredPosFromBottomCenter, size);

            var img = go.GetComponent<Image>();
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var labelTmp = CreateText(rt, "Label", label, 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, font);
            SetStretch(labelTmp.rectTransform, 8f, 4f);

            return btn;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void SetStretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
