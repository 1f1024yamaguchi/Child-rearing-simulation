/// <summary>
/// できごとの記録の種類（文字列の定数。antigravity-life-recorder.md 1.3）。
/// 後から種類を足すたびに enum を直さずに済み、セーブにも文字列で残るので並びが変わっても壊れない。
/// </summary>
public static class LifeLogKinds
{
    public const string Event = "event";
    public const string Trait = "trait";
    public const string Condition = "condition";
    public const string Hobby = "hobby";
    public const string Support = "support";
    public const string Promotion = "promotion";
    public const string Deficit = "deficit";
    public const string Dream = "dream";
    public const string Path = "path";
    public const string Scholarship = "scholarship";
}
