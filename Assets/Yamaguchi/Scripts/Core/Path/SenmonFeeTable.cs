using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 専門学校の、職業（子どもの夢）ごとの入学金・学費の表（ADR 0062）。
/// 置き場所：Assets/Yamaguchi/Resources/SenmonFeeTable.asset（Resources から読む）。
///
/// ・専門学校の入学金・学費の支出（Expense_SenmonEntrance / Expense_SenmonTuition）を引くとき、
///   ExpenseManager がここに「この支出の額を変えるか」を聞く。
/// ・使う行は、引く時点の子どもの夢（DreamSystem.Dream）の行。夢が無い・行が無い・額が 0（未入力）なら、
///   支出アセットの額（全分野の平均）をそのまま使う。
/// ・分野を選ぶ画面は作らない（専門に進む時点で夢が決まっているため。2026-12-16）。
/// 値の編集：メニュー「子育て/数値の調整」のタブ「専門学校の学費」、またはこのアセットの Inspector。
/// </summary>
[CreateAssetMenu(fileName = "SenmonFeeTable", menuName = "子育て/専門学校の学費表")]
public class SenmonFeeTable : ScriptableObject
{
    [Serializable]
    public class Row
    {
        [Tooltip("この行を使う職業（子どもの夢）。Resources/Careers の職業アセット")]
        public CareerDefinition career;

        [Tooltip("分野の名前（メモ・ツールの表示用。例：ゲーム・CG）")]
        public string fieldName = "";

        [Tooltip("入学金（円・1回）。0 なら全分野の平均（Expense_SenmonEntrance の額）を使う")]
        [Min(0)] public int entranceFee;

        [Tooltip("学費（円・1年分）。授業料＋実習費＋設備費などの合計。前期・後期に半分ずつ引く。0 なら全分野の平均（Expense_SenmonTuition の額）を使う")]
        [Min(0)] public int tuitionPerYear;

        [Tooltip("出典（調べた資料の名前・年度・URL など）。空なら未確認の値")]
        [TextArea(1, 3)] public string source = "";
    }

    [Tooltip("入学金の支出の id（ExpenseItem.id）")]
    public string entranceExpenseId = "senmon_entrance";

    [Tooltip("学費の支出の id（ExpenseItem.id）")]
    public string tuitionExpenseId = "senmon_tuition";

    [Tooltip("学費を1年に何回に分けて引くか（前期・後期なら 2）。Expense_SenmonTuition の段の払う月と合わせる")]
    [Min(1)] public int tuitionPaymentsPerYear = 2;

    [Tooltip("職業ごとの行。同じ職業が2行あるときは上の行を使う")]
    public List<Row> rows = new List<Row>();

    private static SenmonFeeTable cached;
    private static bool loaded;

    /// <summary>Resources/SenmonFeeTable を読む（無ければ null。そのときは平均のまま）。</summary>
    public static SenmonFeeTable Load()
    {
        if (!loaded || cached == null)
        {
            cached = Resources.Load<SenmonFeeTable>("SenmonFeeTable");
            loaded = true;
        }
        return cached;
    }

    /// <summary>職業の行。無ければ null。</summary>
    public Row RowFor(CareerDefinition career)
    {
        if (career == null || rows == null) return null;
        foreach (var r in rows)
            if (r != null && r.career == career) return r;
        return null;
    }

    /// <summary>この支出がこの表の対象か（入学金・学費の支出）。</summary>
    public bool Handles(ExpenseItem item) =>
        item != null && (item.id == entranceExpenseId || item.id == tuitionExpenseId);

    /// <summary>
    /// 職業を指定して、この支出の1回分の額を返す。表の値を使わない（行が無い・0）なら false。
    /// 学費は「1年分 ÷ 1年に払う回数」。
    /// </summary>
    public bool TryGetAmount(ExpenseItem item, CareerDefinition career, out int amount)
    {
        amount = 0;
        if (!Handles(item)) return false;
        var row = RowFor(career);
        if (row == null) return false;
        if (item.id == entranceExpenseId)
        {
            if (row.entranceFee <= 0) return false;
            amount = row.entranceFee;
            return true;
        }
        if (row.tuitionPerYear <= 0) return false;
        amount = row.tuitionPerYear / Mathf.Max(1, tuitionPaymentsPerYear);
        return true;
    }

    /// <summary>
    /// ExpenseManager が呼ぶ：いまの子どもの夢で、この支出の額を変えるか。
    /// 表が無い・夢が無い・行が無い・0 なら false（支出アセットの額＝平均のまま）。
    /// </summary>
    public static bool TryOverride(ExpenseItem item, out int amount)
    {
        amount = 0;
        var table = Load();
        if (table == null || !table.Handles(item)) return false;
        var dream = DreamSystem.I != null ? DreamSystem.I.Dream : null;
        return table.TryGetAmount(item, dream, out amount);
    }
}
