using System;
using System.Collections.Generic;

/// <summary>
/// 制度1つぶんの状態（scholarship.md 3〜5章）。セーブに入る（JsonUtility で保存できる形）。
/// </summary>
[Serializable]
public class ScholarshipEntry
{
    public int kind;                 // ScholarshipKind の数値

    // 申し込み（予約採用・在学採用）
    public bool applied;             // 申し込んだ
    public int requestedMonthly;     // 申し込んだ月額（入学時特別増額は1回の額）

    // 選考
    public bool screened;            // 選考が済んだ
    public bool candidate;           // 採用候補（予約採用）／採用（在学採用）
    public string rejectReason = ""; // 不採用の理由の文

    // 入学後
    public bool active;              // 振り込み中
    public int currentMonthly;       // 今の月額（併給調整・区分の見直しのあと）
    public int tier = -1;            // 給付型の区分（0=第Ⅰ〜2=第Ⅲ。-1=対象外）
    public int warningCount;         // 給付型の警告が続いた回数
    public bool suspended;           // 給付型の停止中
    public bool abolished;           // 給付型の廃止

    // 合計
    public long borrowedTotal;       // 借りた合計（貸与型）
    public long receivedTotal;       // もらった合計（給付型）
    public long receivedThisYear;    // 今年度もらった給付型（廃止・返還のときに使う）

    public ScholarshipKind Kind => (ScholarshipKind)kind;
}

/// <summary>
/// 奨学金の状態をまとめて持つ（ScholarshipManager がセーブキー "scholarship" で保存する。S3 で作る）。
/// </summary>
[Serializable]
public class ScholarshipState
{
    /// <summary>予約した年（何歳の年の5月に申し込んだか＝子の満年齢）。-1 はまだ。</summary>
    public int reservationYear = -1;

    /// <summary>入学が決まった学校の組（ScholarshipSchool の数値）。-1 はまだ。</summary>
    public int school = -1;

    /// <summary>予約を使わずに終わった（就職など）。</summary>
    public bool reservationUnused;

    public List<ScholarshipEntry> entries = new List<ScholarshipEntry>();

    /// <summary>制度の状態。create=true なら無いときに作る。</summary>
    public ScholarshipEntry Get(ScholarshipKind kind, bool create)
    {
        foreach (var e in entries)
            if (e != null && e.kind == (int)kind) return e;
        if (!create) return null;
        var n = new ScholarshipEntry { kind = (int)kind };
        entries.Add(n);
        return n;
    }

    /// <summary>借りた合計（第一種＋第二種＋入学時特別増額）。リザルトの「奨学金（借りたお金）」。</summary>
    public long TotalBorrowed
    {
        get
        {
            long sum = 0;
            foreach (var e in entries)
                if (e != null && e.Kind != ScholarshipKind.Kyufu) sum += e.borrowedTotal;
            return sum;
        }
    }

    /// <summary>もらった合計（給付型）。</summary>
    public long TotalReceived
    {
        get
        {
            var k = Get(ScholarshipKind.Kyufu, false);
            return k != null ? k.receivedTotal : 0;
        }
    }
}

/// <summary>
/// 返済の計画（リザルト用。scholarship.md 6章）。ScholarshipRules.Plan が作る。
/// </summary>
[Serializable]
public class RepaymentPlan
{
    public int kind;              // ScholarshipKind の数値
    public long borrowed;         // 借りた合計
    public int years;             // 返す年数
    public int months;            // 返す回数（年数 × 12）
    public int monthly;           // 毎月の額（最後の回は端数で少し違う）
    public int lastMonthly;       // 最後の回の額
    public long totalRepay;       // 返す合計（利息込み）
    public long interest;         // うち利息
    public float annualRate;      // 年利（無利子は 0）

    public ScholarshipKind Kind => (ScholarshipKind)kind;
}

/// <summary>選考の結果（ScholarshipRules.Screen）。</summary>
public struct ScreeningResult
{
    public bool passed;
    public int tier;          // 給付型の区分（0〜2）。それ以外・不採用は -1
    public string reason;     // 不採用の理由（採用なら空）。理由が2つなら改行でつなぐ
}
