using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// デバッグ用。家出・家計破綻によるゲーム終了を止めるフラグだけを持つ。
/// 既定はすべて false で、再生開始時（SubsystemRegistration）に初期化されるため、
/// 再生を止めれば元に戻り、ビルドの挙動にも影響しない。
/// </summary>
public static class DebugEndGuard
{
    private static bool blockRunaway;
    private static bool blockBankrupt;

    // 同じ理由のログを、止めた状態が続いている間は1回だけ出すための記録
    private static readonly HashSet<string> loggedReasons = new HashSet<string>();

    /// <summary>ON の間、RunawayWatcher による家出（ゲーム終了）を止める。</summary>
    public static bool BlockRunaway
    {
        get => blockRunaway;
        set
        {
            blockRunaway = value;
            if (!value) loggedReasons.Remove("家出");
        }
    }

    /// <summary>ON の間、BankruptcyWatcher による家計破綻（ゲーム終了）を止める。</summary>
    public static bool BlockBankrupt
    {
        get => blockBankrupt;
        set
        {
            blockBankrupt = value;
            if (!value) loggedReasons.Remove("家計破綻");
        }
    }

    /// <summary>いずれかの終了ガードが有効か（画面の印などに使う）。</summary>
    public static bool AnyActive => blockRunaway || blockBankrupt;

    /// <summary>
    /// 再生開始時にすべて初期化する。
    /// ドメインリロードを切っている設定でも前回の値が残らないようにするため SubsystemRegistration で実行する。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLoad()
    {
        blockRunaway = false;
        blockBankrupt = false;
        loggedReasons.Clear();
    }

    /// <summary>
    /// 終了を止めたことをコンソールに1回だけログ出力する。
    /// 同じ what については ClearBlocked が呼ばれるまで2回目以降は出さない。
    /// </summary>
    public static void NoteBlocked(string what)
    {
        if (string.IsNullOrEmpty(what)) return;
        if (!loggedReasons.Add(what)) return;

        string date = GameState.I != null ? GameDate.Format(GameState.I.AgeDays) : "日付不明";
        Debug.Log($"[Debug] {what}を止めました（{date}）");
    }

    /// <summary>
    /// 止めた記録を解除する（家出の危険日数カウントや赤字月数カウントが 0 に戻ったときに呼ぶ）。
    /// これにより、次にまた限界に達したときにログを出し直せる。
    /// </summary>
    public static void ClearBlocked(string what)
    {
        if (string.IsNullOrEmpty(what)) return;
        loggedReasons.Remove(what);
    }
}
