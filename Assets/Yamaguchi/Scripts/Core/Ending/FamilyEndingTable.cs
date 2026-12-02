using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 家計の一文の判定条件の種類（review-records.md 3.2・antigravity-life-recorder.md 依頼L3）。
/// </summary>
public enum FamilyLineCondition
{
    家計破綻,
    所持金がX以下,
    赤字の月がX以上,
    支援が子育て費のX倍以上,
    所持金が子育て費のX倍以上,
    それ以外
}

/// <summary>
/// 子育ての一文の判定条件の種類（review-records.md 3.3・antigravity-life-recorder.md 依頼L3）。
/// </summary>
public enum ParentingLineCondition
{
    家出,
    子の希望と違う進路,
    子ストレス平均X以上,
    勉強遊び平均X以上,
    勉強遊び平均X以下,
    親バランス平均X以下,
    親バランス平均X以上,
    それ以外
}

/// <summary>
/// 家庭の結末（家計の一文・子育ての一文）の条件と文を上から順に持つテーブル（review-records.md 3章）。
/// アセット置き場：Assets/Yamaguchi/Resources/FamilyEndingTable.asset
/// </summary>
[CreateAssetMenu(fileName = "FamilyEndingTable", menuName = "子育て/家庭の結末テーブル")]
public class FamilyEndingTable : ScriptableObject
{
    public const string ResourcePath = "FamilyEndingTable";

    [Serializable]
    public class FamilyRow
    {
        [Tooltip("判定する条件の種類")]
        public FamilyLineCondition condition = FamilyLineCondition.それ以外;

        [Tooltip("条件に使う数値 X（円・月数・倍率など。条件によって意味が変わる）")]
        public float threshold = 0f;

        [Tooltip("条件に当てはまったときに出す一文")]
        [TextArea(1, 2)]
        public string text = "";
    }

    [Serializable]
    public class ParentingRow
    {
        [Tooltip("判定する条件の種類")]
        public ParentingLineCondition condition = ParentingLineCondition.それ以外;

        [Tooltip("条件に使う数値 X（ストレス平均 0〜100、バランス平均 0〜1 など）")]
        public float threshold = 0f;

        [Tooltip("条件に当てはまったときに出す一文")]
        [TextArea(1, 2)]
        public string text = "";
    }

    [Header("家計の一文（上から順に見て最初に当てはまった行）")]
    public List<FamilyRow> familyRows = new List<FamilyRow>
    {
        new FamilyRow { condition = FamilyLineCondition.家計破綻, threshold = 0f, text = "家計が立ち行かなくなってしまいました" },
        new FamilyRow { condition = FamilyLineCondition.所持金がX以下, threshold = 0f, text = "借金を抱えたまま、この日を迎えました" },
        new FamilyRow { condition = FamilyLineCondition.赤字の月がX以上, threshold = 3f, text = "毎月がぎりぎりの家計でした" },
        new FamilyRow { condition = FamilyLineCondition.赤字の月がX以上, threshold = 1f, text = "赤字の月もありましたが、なんとか乗り切りました" },
        new FamilyRow { condition = FamilyLineCondition.支援が子育て費のX倍以上, threshold = 0.25f, text = "支援制度をうまく使って、家計を支えました" },
        new FamilyRow { condition = FamilyLineCondition.所持金が子育て費のX倍以上, threshold = 0.5f, text = "ゆとりのある家計で、子どもを育てあげました" },
        new FamilyRow { condition = FamilyLineCondition.それ以外, threshold = 0f, text = "堅実にやりくりして、この日を迎えました" },
    };

    [Header("子育ての一文（上から順に見て最初に当てはまった行）")]
    public List<ParentingRow> parentingRows = new List<ParentingRow>
    {
        new ParentingRow { condition = ParentingLineCondition.家出, threshold = 0f, text = "子どもの気持ちに、気づいてあげられませんでした" },
        new ParentingRow { condition = ParentingLineCondition.子の希望と違う進路, threshold = 0f, text = "進む道は、親が決めました" },
        new ParentingRow { condition = ParentingLineCondition.子ストレス平均X以上, threshold = 60f, text = "子どもに無理をさせてしまうこともありました" },
        new ParentingRow { condition = ParentingLineCondition.勉強遊び平均X以上, threshold = 0.65f, text = "好きなことを、のびのびやらせてあげた親でした" },
        new ParentingRow { condition = ParentingLineCondition.勉強遊び平均X以下, threshold = 0.35f, text = "勉強に力を入れて、しっかり支えた親でした" },
        new ParentingRow { condition = ParentingLineCondition.親バランス平均X以下, threshold = 0.35f, text = "子どもとの時間を、たくさん作った親でした" },
        new ParentingRow { condition = ParentingLineCondition.親バランス平均X以上, threshold = 0.65f, text = "仕事をがんばって、家計を支えた親でした" },
        new ParentingRow { condition = ParentingLineCondition.それ以外, threshold = 0f, text = "勉強も遊びも、バランスよく見守った親でした" },
    };

    /// <summary>Resources/FamilyEndingTable を読み込む。</summary>
    public static FamilyEndingTable LoadFromResources()
    {
        return Resources.Load<FamilyEndingTable>(ResourcePath);
    }
}
