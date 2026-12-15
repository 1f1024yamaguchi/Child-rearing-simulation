/// <summary>
/// 奨学金の制度の種類（scholarship.md 1章）。値はセーブに残るので、順番を変えない（足すときは末尾）。
/// </summary>
public enum ScholarshipKind
{
    Kyufu = 0,          // 給付型奨学金（＋授業料等減免）。返さなくてよい
    Daiisshu = 1,       // 第一種奨学金（貸与・無利子）
    Dainishu = 2,       // 第二種奨学金（貸与・有利子）
    NyugakuZogaku = 3,  // 入学時特別増額（第二種と同じ有利子・1回）
}

/// <summary>
/// 奨学金の額の組（school-ownership.md 2.3）。進路から決まる。推薦は私立大学、専門学校は私立。
/// 値はセーブに残るので、順番を変えない。
/// </summary>
public enum ScholarshipSchool
{
    国公立大学 = 0,
    私立大学 = 1,
    専門学校 = 2,
}

/// <summary>給付型の年度末の成績の判定（適格認定（学業）。scholarship.md 5.2）。</summary>
public enum KyufuReviewResult
{
    継続 = 0,
    警告 = 1,
    停止 = 2,
    廃止 = 3,          // 打ち切り。返還なし
    廃止_返還 = 4,     // 打ち切り。その年度にもらった給付型を返す
}
