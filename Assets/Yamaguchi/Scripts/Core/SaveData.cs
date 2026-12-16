using System.Collections.Generic;

/// <summary>
/// セーブファイル（save.json）の中身。JsonUtility でシリアライズするため public フィールドで持つ。
/// </summary>
[System.Serializable]
public class SaveData
{
    /// <summary>いまのゲームが書くセーブの版。データの形を変えたら上げる。2 = 12/16（A9）。それより大きい版は読まない。</summary>
    public const int CurrentVersion = 2;

    public int    version = CurrentVersion;   // 保存した版（古いファイルは書かれた値のまま読まれる）
    public string savedAt;         // 保存した現実の日時（表示用）
    public float  ageDays;         // 先に戻す必要がある（ロードの順番）
    public int    money;
    public bool   isGameOver;
    public int    stress = -1;            // 画面のストレスゲージ（GameState.Stress）。-1 = 古いセーブで値なし
    public float  workLifeBalance = -1f;  // GameState.WorkLifeBalance。-1 = 古いセーブで値なし
    public int    goalAgeDays = -1;       // ゴール（巣立ちの日）。-1 = 古いセーブで値なし（今の値のまま）
    public string goalLabel = "";
    public List<SaveSection> sections = new List<SaveSection>();
}
