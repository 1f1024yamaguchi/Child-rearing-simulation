using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 育成記録一覧の1行ぶんの表示と押下通知だけを受け持つ（title-screen.md 6章）。
/// 名前・職業（または家出／家計破綻）・年齢・終わった日時を表示する。
/// </summary>
public class RecordRowUI : MonoBehaviour
{
    [Tooltip("行全体の Button。")]
    [SerializeField] private Button button;

    [Tooltip("子どもの名前を入れる TMP。")]
    [SerializeField] private TMP_Text nameText;

    [Tooltip("職業名、または「家出」「家計破綻」を入れる TMP。")]
    [SerializeField] private TMP_Text outcomeText;

    [Tooltip("終わった年齢（○歳○か月）を入れる TMP。")]
    [SerializeField] private TMP_Text ageText;

    [Tooltip("終わった日時（yyyy/MM/dd HH:mm）を入れる TMP。")]
    [SerializeField] private TMP_Text dateText;

    private RecordSummary boundSummary;
    private Action<RecordSummary> onClickCallback;

    public Button Button => button != null ? button : GetComponent<Button>();

    private void OnDestroy()
    {
        var btn = Button;
        if (btn != null)
        {
            btn.onClick.RemoveListener(HandleClicked);
        }
    }

    /// <summary>概要データを1行に反映し、押されたときの通知先を登録する。</summary>
    public void Setup(RecordSummary summary, Action<RecordSummary> onClicked)
    {
        boundSummary = summary;
        onClickCallback = onClicked;

        ResolveFallbackReferences();

        if (summary != null)
        {
            SetText(nameText, string.IsNullOrEmpty(summary.childName) ? "なまえなし" : summary.childName);
            SetText(outcomeText, FormatOutcome(summary));
            SetText(ageText, summary.GetAgeText());
            SetText(dateText, summary.finishedAt ?? "");
        }

        var btn = Button;
        if (btn != null)
        {
            btn.onClick.RemoveListener(HandleClicked);
            btn.onClick.AddListener(HandleClicked);
        }
    }

    /// <summary>プレハブ未設定時にコードから最小限の行を作ったときに参照をつなぐ。</summary>
    internal void BindFallback(Button btn, TMP_Text nameTmp, TMP_Text outcomeTmp, TMP_Text ageTmp, TMP_Text dateTmp)
    {
        button = btn;
        nameText = nameTmp;
        outcomeText = outcomeTmp;
        ageText = ageTmp;
        dateText = dateTmp;
    }

    private void HandleClicked()
    {
        if (boundSummary != null)
        {
            onClickCallback?.Invoke(boundSummary);
        }
    }

    private void ResolveFallbackReferences()
    {
        if (button == null) button = GetComponent<Button>();
        if (nameText == null) nameText = transform.Find("NameText")?.GetComponent<TMP_Text>();
        if (outcomeText == null) outcomeText = transform.Find("OutcomeText")?.GetComponent<TMP_Text>();
        if (ageText == null) ageText = transform.Find("AgeText")?.GetComponent<TMP_Text>();
        if (dateText == null) dateText = transform.Find("DateText")?.GetComponent<TMP_Text>();
    }

    private static string FormatOutcome(RecordSummary s)
    {
        if (s.reason == GameEndReason.Runaway || s.isRunaway) return "家出";
        if (s.reason == GameEndReason.Bankrupt) return "家計破綻";
        return string.IsNullOrEmpty(s.careerName) ? "巣立ち" : s.careerName;
    }

    private static void SetText(TMP_Text tmp, string value)
    {
        if (tmp == null) return;
        tmp.text = value;
        tmp.overflowMode = TextOverflowModes.Overflow;
    }
}
