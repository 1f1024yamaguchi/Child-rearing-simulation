using UnityEngine;

/// <summary>
/// デバッグ機能の入口。DebugAutoPilot と DebugTimeJump を必要になったときに1つだけ作る。
/// メニュー「子育て → デバッグツール」のウィンドウから使う。MCP の execute_code からも呼べる。
///   例）DebugTools.JumpToAge(10);       // 10歳1月1日まで進める
///       DebugTools.SetAuto(true);       // 全部オート ON
/// 再生中にだけ動く。本編のシーンには置かないので、ビルドには影響しない。
/// </summary>
public static class DebugTools
{
    public static GameObject Ensure()
    {
        if (!Application.isPlaying) return null;

        GameObject go = null;
        if (DebugAutoPilot.I != null) go = DebugAutoPilot.I.gameObject;
        else if (DebugTimeJump.I != null) go = DebugTimeJump.I.gameObject;
        else if (DebugStressCap.I != null) go = DebugStressCap.I.gameObject;
        else if (DebugStatusOverlay.I != null) go = DebugStatusOverlay.I.gameObject;

        if (go == null)
        {
            go = new GameObject("DebugTools");
            Object.DontDestroyOnLoad(go);
        }
        if (DebugAutoPilot.I == null) go.AddComponent<DebugAutoPilot>();
        if (DebugTimeJump.I == null) go.AddComponent<DebugTimeJump>();
        if (DebugStressCap.I == null) go.AddComponent<DebugStressCap>();
        if (DebugStatusOverlay.I == null) go.AddComponent<DebugStatusOverlay>();
        return go;
    }

    /// 全部オートの ON/OFF。
    public static void SetAuto(bool on)
    {
        if (Ensure() == null) return;
        DebugAutoPilot.I.AutoEnabled = on;
        Debug.Log($"[DebugTools] 全部オート：{(on ? "ON" : "OFF")}");
    }

    /// 家出（ゲーム終了）を止める ON/OFF。
    public static void SetBlockRunaway(bool on)
    {
        if (Ensure() == null) return;
        DebugEndGuard.BlockRunaway = on;
        Debug.Log($"[DebugTools] 家出を止める：{(on ? "ON" : "OFF")}");
    }

    /// 家計破綻（ゲーム終了）を止める ON/OFF。
    public static void SetBlockBankrupt(bool on)
    {
        if (Ensure() == null) return;
        DebugEndGuard.BlockBankrupt = on;
        Debug.Log($"[DebugTools] 家計破綻を止める：{(on ? "ON" : "OFF")}");
    }

    /// 子どものストレス上限の ON/OFF と上限値（既定 80）。
    public static void SetStressCap(bool on, int cap = 80)
    {
        if (Ensure() == null) return;
        DebugStressCap.I.Enabled = on;
        DebugStressCap.I.Cap = cap;
        Debug.Log($"[DebugTools] 子ストレスの上限：{(on ? $"ON（上限 {DebugStressCap.I.Cap}）" : "OFF")}");
    }

    /// 進路の画面をオートで処理せず手動で待つ ON/OFF。
    public static void SetManualPath(bool on)
    {
        if (Ensure() == null) return;
        DebugAutoPilot.I.ManualPath = on;
        Debug.Log($"[DebugTools] 進路の画面はオートにしない：{(on ? "ON" : "OFF")}");
    }

    /// 指定の年齢（歳・月・日）まで進める。
    public static bool JumpToAge(int year, int month = 1, int day = 1)
    {
        if (Ensure() == null) return false;
        return DebugTimeJump.I.JumpTo(year, month, day);
    }

    /// ジャンプを止める。
    public static void StopJump()
    {
        if (DebugTimeJump.I != null) DebugTimeJump.I.Stop();
    }
}
