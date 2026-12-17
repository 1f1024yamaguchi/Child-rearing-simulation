using UnityEditor;
using UnityEngine;

/// <summary>
/// ミニゲームの確認ウィンドウの［再生して試す］用。
/// 再生していないときに押されたら、試したいミニゲーム（と結果）を覚えて再生を始め、
/// MiniGameManager ができたところで画面に出す。開いているシーンのまま再生する（タイトル画面でも動く）。
/// </summary>
[InitializeOnLoad]
public static class MiniGamePreviewLauncher
{
    private const string KeyKind = "Kosodate.MiniGamePreview.Kind";
    private const string KeyRank = "Kosodate.MiniGamePreview.Rank";       // -1 = 説明画面から遊ぶ
    private const string KeyPreview = "Kosodate.MiniGamePreview.Preview";
    private const double TimeoutSeconds = 30.0;
    private static double startedAt;

    static MiniGamePreviewLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    /// <summary>rank が null なら説明画面から、値があればその結果の画面を出す。</summary>
    public static void Run(MiniGameKind kind, MiniGameRank? rank, bool preview)
    {
        if (EditorApplication.isPlaying)
        {
            RunNow(kind, rank, preview);
            return;
        }
        SessionState.SetInt(KeyKind, (int)kind);
        SessionState.SetInt(KeyRank, rank.HasValue ? (int)rank.Value : -1);
        SessionState.SetBool(KeyPreview, preview);
        EditorApplication.isPlaying = true;
    }

    /// <summary>再生中にすぐ出す。開いているものがあれば閉じてから出す。</summary>
    public static bool RunNow(MiniGameKind kind, MiniGameRank? rank, bool preview)
    {
        var m = MiniGameManager.I;
        if (m == null)
        {
            Debug.LogWarning("[ミニゲーム確認] MiniGameManager がまだありません。少し待ってからもう一度押してください。");
            return false;
        }
        m.ForceClose();
        m.PreviewMode = preview;
        return rank.HasValue ? m.ShowResultPreview(kind, rank.Value) : m.StartGame(kind);
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            if (SessionState.GetInt(KeyKind, -1) < 0) return;
            startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Poll;
            Clear();
        }
    }

    private static void Poll()
    {
        int kind = SessionState.GetInt(KeyKind, -1);
        if (kind < 0 || !EditorApplication.isPlaying)
        {
            EditorApplication.update -= Poll;
            return;
        }
        if (EditorApplication.timeSinceStartup - startedAt > TimeoutSeconds)
        {
            Debug.LogWarning("[ミニゲーム確認] MiniGameManager が見つからないため、ミニゲームを出せませんでした。");
            EditorApplication.update -= Poll;
            Clear();
            return;
        }
        // シーンの読み込み・初期化が落ち着くまで少し待つ
        if (MiniGameManager.I == null || Time.timeSinceLevelLoad < 0.5f) return;

        EditorApplication.update -= Poll;
        int rank = SessionState.GetInt(KeyRank, -1);
        bool preview = SessionState.GetBool(KeyPreview, true);
        Clear();
        RunNow((MiniGameKind)kind, rank < 0 ? (MiniGameRank?)null : (MiniGameRank)rank, preview);
    }

    private static void Clear()
    {
        SessionState.EraseInt(KeyKind);
        SessionState.EraseInt(KeyRank);
        SessionState.EraseBool(KeyPreview);
    }
}
