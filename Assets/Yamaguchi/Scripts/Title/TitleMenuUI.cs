using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// タイトル画面のボタンの処理。ボタンの押下は Button の OnClick() に public メソッドを Inspector で登録する
/// （このスクリプトでは AddListener しない）。ボタンの文字はシーンの TMP に直接書き、コードでは触らない。
/// </summary>
public class TitleMenuUI : MonoBehaviour
{
    [Header("ボタン")]
    [Tooltip("「続きから」ボタン。OnClick に OnClickContinue を登録する。セーブが無いときはグレーアウトする。")]
    [SerializeField] private Button continueButton;

    [Tooltip("「最初から」ボタン。OnClick に OnClickNewGame を登録する。")]
    [SerializeField] private Button newGameButton;

    [Tooltip("「育成記録」ボタン。OnClick に OnClickRecords を登録する。記録が1件以上あるときだけ押せる。")]
    [SerializeField] private Button recordsButton;

    [Tooltip("育成記録が0件のときにボタンの下へ出す「まだ記録がありません」表示（シーンの TMP）。空なら実行時に小さく自動生成する。")]
    [SerializeField] private GameObject noRecordsLabel;

    [Tooltip("「終了」ボタン。OnClick に OnClickQuit を登録する。")]
    [SerializeField] private Button quitButton;

    [Header("ダイアログ・パネル")]
    [Tooltip("「最初から」の確認ダイアログ。")]
    [SerializeField] private ConfirmDialogUI confirmDialog;

    [Tooltip("「続きから」で開くセーブ選択パネル。")]
    [SerializeField] private SaveSelectPanelUI saveSelectPanel;

    [Tooltip("「育成記録」で開く一覧パネル。")]
    [SerializeField] private RecordListUI recordListPanel;

    [Header("本編")]
    [Tooltip("本編のシーン名。Build Settings に登録されている必要がある（Start_scene を0番、本編を1番）。")]
    [SerializeField] private string gameSceneName = "Main_test2";

    [Tooltip("「最初から」で最初に開く、子どもの名前を決めるシーン名。決めたあとに gameSceneName へ進む。Build Settings に登録されている必要がある。")]
    [SerializeField] private string nameSceneName = "name_scene";

    private bool loading;

    private void Start()
    {
        bool hasSave = SaveSystem.HasAnyLoadable();   // 読めないセーブ（古い・新しすぎる）だけなら「続きから」は押せない

        if (continueButton != null) continueButton.interactable = hasSave;
        RefreshRecordsButton();

        Select(hasSave ? continueButton : newGameButton);

        if (saveSelectPanel != null) saveSelectPanel.OnClosed += HandleSavePanelClosed;
        if (recordListPanel != null) recordListPanel.OnClosed += HandleRecordListClosed;

        // OnClick の繋ぎ忘れに気付けるように
        OnClickCheck.Warn(continueButton, "続きから", this);
        OnClickCheck.Warn(newGameButton, "最初から", this);
        OnClickCheck.Warn(recordsButton, "育成記録", this);
        OnClickCheck.Warn(quitButton, "終了", this);
        if (confirmDialog != null) confirmDialog.CheckOnClickSetup();
        else Debug.LogWarning("[TitleMenuUI] ConfirmDialogUI が未設定です。", this);
        if (saveSelectPanel != null) saveSelectPanel.CheckOnClickSetup();
        else Debug.LogWarning("[TitleMenuUI] SaveSelectPanelUI が未設定です。", this);
        if (recordListPanel != null) recordListPanel.CheckOnClickSetup();
        else Debug.LogWarning("[TitleMenuUI] RecordListUI が未設定です。", this);
    }

    private void OnDestroy()
    {
        if (saveSelectPanel != null) saveSelectPanel.OnClosed -= HandleSavePanelClosed;
        if (recordListPanel != null) recordListPanel.OnClosed -= HandleRecordListClosed;
    }

    // ---- Button の OnClick() に登録する ----

    public void OnClickContinue()
    {
        if (saveSelectPanel == null) return;
        saveSelectPanel.Open();
    }

    public void OnClickNewGame()
    {
        if (SaveSystem.HasAnySave() && confirmDialog != null)
        {
            confirmDialog.Open(StartNewGame, () => Select(newGameButton));
        }
        else
        {
            StartNewGame();
        }
    }

    public void OnClickRecords()
    {
        if (recordListPanel == null)
        {
            Debug.LogWarning("[TitleMenuUI] RecordListUI が未設定のため育成記録を開けません。", this);
            return;
        }
        recordListPanel.Open();
    }

    public void OnClickQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---- 内部 ----

    private void RefreshRecordsButton()
    {
        bool hasRecords = RecordStore.LoadSummaries().Count > 0;
        if (recordsButton != null) recordsButton.interactable = hasRecords;

        if (!hasRecords && noRecordsLabel == null && recordsButton != null)
        {
            noRecordsLabel = CreateFallbackNoRecordsLabel(recordsButton.transform);
        }
        if (noRecordsLabel != null)
        {
            noRecordsLabel.SetActive(!hasRecords);
        }
    }

    private static GameObject CreateFallbackNoRecordsLabel(Transform recordsButtonTransform)
    {
        var go = new GameObject("NoRecordsLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(recordsButtonTransform, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -4f);
        rt.sizeDelta = new Vector2(220f, 20f);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = Resources.Load<TMP_FontAsset>("JPFont");
        tmp.fontSize = 12f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.45f, 0.42f, 0.38f, 1f);
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        tmp.text = "まだ記録がありません";
        return go;
    }

    private void StartNewGame()
    {
        if (loading) return;
        loading = true;
        GameLaunchRequest.RequestNewGame();   // セーブは消さない
        SceneManager.LoadScene(nameSceneName);
    }

    private void HandleSavePanelClosed()
    {
        Select(continueButton);
    }

    private void HandleRecordListClosed()
    {
        RefreshRecordsButton();
        if (recordsButton != null && recordsButton.interactable)
        {
            Select(recordsButton);
        }
        else
        {
            Select(SaveSystem.HasAnyLoadable() ? continueButton : newGameButton);
        }
    }

    private static void Select(Button button)
    {
        if (button == null || EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(button.gameObject);
    }
}
