using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// デバッグ用の「進路シナリオ」。ON の間、オート・ジャンプ中の進路の判断をこの設定どおりに処理し、受験の合否も決める。
/// ・進路を決める画面 → Path の進路を選ぶ（浪人中の7月の見直しでも同じ進路を選ぶ）
/// ・受験の合否 → PathSystem.DebugExamOverride に差し込む（RoninYears 年だけ落としてから Exam の設定に従う）
/// ・落ちたあと → AfterFail、浪人の勉強 → Yobikou
/// 成績などの数値は変えない（合否だけを決める）。高校受験には触らない（いつもどおり乱数）。
/// シーンには置かない。DebugTools.Ensure が作る。再生を止めると消える（設定も既定に戻る）。
/// </summary>
public class DebugPathScenario : MonoBehaviour
{
    public enum PathChoice { 希望どおり, 就職, 専門学校, 国公立大学, 私立大学, 推薦 }
    public enum ExamMode { 乱数, 必ず合格, 必ず不合格 }

    /// <summary>よく使う組み合わせ。ApplyPreset で設定を入れ、行き先の日を返す。</summary>
    public enum Preset
    {
        浪人1年目_予備校,
        浪人1年目_自宅,
        浪人中の7月の見直し,
        浪人中の2月の再受験,
        浪人2年目_予備校,
        国公立大学1年目,
        私立大学1年目,
        専門学校1年目,
    }

    public static DebugPathScenario I { get; private set; }

    public const int MaxRoninYears = 3;

    public bool Enabled;
    public PathChoice Path = PathChoice.私立大学;
    public ExamMode Exam = ExamMode.必ず合格;
    public RetryChoice AfterFail = RetryChoice.浪人;
    public bool Yobikou = true;
    /// <summary>奨学金の申し込み画面で、選べる制度を全部申し込む（既定 ON。OFF なら、いつもの★の希望／最初のカード）。</summary>
    public bool ScholarshipAll = true;
    private int roninYears = 1;

    /// <summary>何年浪人させるか（0〜3）。落ちたあとが「浪人」のときだけ効く。この年数だけ不合格にし、そのあとは Exam の設定に従う。</summary>
    public int RoninYears { get => roninYears; set => roninYears = Mathf.Clamp(value, 0, MaxRoninYears); }

    private readonly List<string> keys = new List<string>();

    private void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        I = this;
    }

    private System.Func<ExamKind, PathDefinition, bool?> hook;

    private void OnEnable()
    {
        if (hook == null) hook = Override;
        PathSystem.DebugExamOverride = hook;
    }

    private void OnDisable()
    {
        if (PathSystem.DebugExamOverride == hook) PathSystem.DebugExamOverride = null;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    // ─── 進路の画面で選ぶもの ─────────────────────────────────

    /// <summary>Path に当たる進路のアセット。「希望どおり」や、アセットが無いときは null。</summary>
    public PathDefinition ResolvePath(PathSystem ps)
    {
        if (ps == null) return null;
        switch (Path)
        {
            case PathChoice.就職: return ps.Find(PathKind.就職);
            case PathChoice.専門学校: return ps.Find(PathKind.専門学校);
            case PathChoice.推薦: return ps.Find(PathKind.推薦);
            case PathChoice.国公立大学: return ps.FindAll(PathKind.大学).Find(p => p.ownership == SchoolOwnership.公立);
            case PathChoice.私立大学: return ps.FindAll(PathKind.大学).Find(p => p.ownership == SchoolOwnership.私立);
            default: return null;
        }
    }

    /// <summary>
    /// PathPanelUI.AutoResolve に渡す「選びたいカードの印」。開いている画面に合う印だけが効く。
    /// 合うカードが無い・選べない（推薦の出願条件を満たさない など）ときは、いつものオート（★の希望）になる。
    /// </summary>
    public IList<string> PreferKeys()
    {
        keys.Clear();
        var p = ResolvePath(PathSystem.I);
        if (p != null) keys.Add("decide:" + p.id);
        keys.Add("retry:" + AfterFail);
        keys.Add(Yobikou ? "yobikou:1" : "yobikou:0");
        if (ScholarshipAll)
        {
            // 奨学金の申し込み画面：選べる制度を全部申し込む（開いている画面に合う印だけが効く）
            keys.Add("scholar:consider");
            keys.Add("kyufu:1");
            keys.Add("d1:max");
            keys.Add("d1:30000"); keys.Add("d1:20000");
            keys.Add("d2:50000"); keys.Add("d2:30000");
            keys.Add("zogaku:300000"); keys.Add("zogaku:100000");
            keys.Add("confirm:1");
            keys.Add("heiyo:1");
        }
        return keys;
    }

    // ─── 合否 ─────────────────────────────────

    private bool? Override(ExamKind kind, PathDefinition p)
    {
        if (!Enabled || p == null) return null;
        if (kind == ExamKind.高校受験) return null;

        // 落ちたあと専門を受け直す設定なら、その専門は受かる（ずっと落ち続けて先へ進めなくなるのを防ぐ）
        if (AfterFail == RetryChoice.専門 && p.kind == PathKind.専門学校 && Path != PathChoice.専門学校) return true;

        int ronin = PathSystem.I != null ? PathSystem.I.State.roninCount : 0;
        if (AfterFail == RetryChoice.浪人 && ronin < roninYears) return false;

        switch (Exam)
        {
            case ExamMode.必ず合格: return true;
            case ExamMode.必ず不合格: return false;
            default: return null;
        }
    }

    // ─── よく使う組み合わせ ─────────────────────────────────

    /// <summary>設定を入れて ON にし、行き先の日（通算日数）を返す。</summary>
    public int ApplyPreset(Preset preset)
    {
        Enabled = true;
        AfterFail = RetryChoice.浪人;
        Exam = ExamMode.必ず合格;
        Yobikou = true;
        RoninYears = 1;
        Path = PathChoice.私立大学;

        switch (preset)
        {
            case Preset.浪人1年目_予備校:
                return RoninDay(1, 4, 2);   // 4月1日に予備校の入学金・前期分が引かれた次の日
            case Preset.浪人1年目_自宅:
                Yobikou = false;
                return RoninDay(1, 4, 2);
            case Preset.浪人中の7月の見直し:
                return RoninDay(1, 7, 1);   // 進路の画面が開いた状態で止まる（オートが OFF なら）
            case Preset.浪人中の2月の再受験:
                Exam = ExamMode.乱数;        // 再受験の合否はいつもどおり乱数
                return RoninDay(1, 2, 1);   // 受験の結果が出た状態で止まる
            case Preset.浪人2年目_予備校:
                RoninYears = 2;
                return RoninDay(2, 4, 2);
            case Preset.国公立大学1年目:
                Path = PathChoice.国公立大学;
                RoninYears = 0;
                return RoninDay(1, 4, 2);   // 入学した年の4月2日（授業料の前期分が引かれた次の日）
            case Preset.私立大学1年目:
                RoninYears = 0;
                return RoninDay(1, 4, 2);
            case Preset.専門学校1年目:
                Path = PathChoice.専門学校;
                RoninYears = 0;
                return RoninDay(1, 4, 2);
        }
        return -1;
    }

    /// <summary>
    /// 高校卒業後 n 年目（浪人 n 年目・入学 n 年目）の 月・日 を通算日数で返す。
    /// 高3が年度17なので、n 年目の年度は 17+n。1〜3月は次の歳になる。
    /// </summary>
    public static int RoninDay(int n, int month, int day)
    {
        int schoolYear = 17 + n;
        int age = month >= 4 ? schoolYear : schoolYear + 1;
        return GameDate.ToAgeDays(age, month, day);
    }

    public static string PresetLabel(Preset p)
    {
        switch (p)
        {
            case Preset.浪人1年目_予備校: return "浪人1年目・予備校（4月2日）";
            case Preset.浪人1年目_自宅: return "浪人1年目・自宅（4月2日）";
            case Preset.浪人中の7月の見直し: return "浪人中の7月の見直し（画面で止まる）";
            case Preset.浪人中の2月の再受験: return "浪人中の2月の再受験（結果で止まる）";
            case Preset.浪人2年目_予備校: return "浪人2年目・予備校（4月2日）";
            case Preset.国公立大学1年目: return "国公立大学1年目（4月2日）";
            case Preset.私立大学1年目: return "私立大学1年目（4月2日）";
            case Preset.専門学校1年目: return "専門学校1年目（4月2日）";
        }
        return p.ToString();
    }
}
