using System;

/// <summary>
/// プレイ中に起きたできごとの記録1件（review-records.md 5章・antigravity-life-recorder.md 1.3）。
/// タイトル画面から開くときは本編のアセットが無いので、表示用の文（text）は記録した時点で作って保存する。
/// </summary>
[Serializable]
public class LifeLogEntry
{
    public int ageDays;
    public string kind = "";    // LifeLogKinds の定数（"event" "trait" "condition" "hobby" "support" "promotion" "deficit" "dream" "path" ...）
    public string who = "";     // "mother" / "father" / "child" / "family"
    public string text = "";    // 記録した時点で作った表示用の文（例「風邪気味」）
    public long amount;         // お金が動いたときの額（無ければ 0）
}
