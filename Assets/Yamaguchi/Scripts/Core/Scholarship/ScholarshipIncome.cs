using System.Collections.Generic;

/// <summary>
/// 奨学金の家計の基準に使う「算定基準額」を、税金の記録から集める（ADR 0058）。
/// 親1人ずつ、baseYear（＝何歳の年の1〜12月の給料か）の課税標準額を TaxManager から取り、ScholarshipRules で合計する。
///
/// どの年を見るか（現実に合わせる）：
/// - 予約採用（高3の5月）・在学採用（4月）・区分の見直し（10月）は、どれも「前の年の所得」から出た住民税で見る → baseYear = 今の年 − 1
/// </summary>
public static class ScholarshipIncome
{
    /// <summary>親ごとの課税標準額（母・父）。TaxManager が無ければ null。</summary>
    public static List<int> TaxableBases(int baseYear)
    {
        var tax = TaxManager.I;
        if (tax == null) return null;
        return new List<int>
        {
            tax.ResidentTaxableBase(ParentRole.Mother, baseYear),
            tax.ResidentTaxableBase(ParentRole.Father, baseYear),
        };
    }

    /// <summary>世帯の算定基準額。TaxManager が無ければ -1（呼ぶ側で「判定できない」として扱う）。</summary>
    public static int KijunGaku(int baseYear, ScholarshipConfig c)
    {
        var bases = TaxableBases(baseYear);
        if (bases == null) return -1;
        return ScholarshipRules.KijunGaku(bases, c);
    }
}
