using System;
using System.Collections.Generic;
using System.Text;
using Maruyama.Events;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// プレイ中に毎月の値（成長グラフの元）とできごと（イベント・特性・昇進など）を貯める記録係（review-records.md 4〜6章・antigravity-life-recorder.md 依頼L1）。
/// - セーブの参加者（SaveKey = "liferecord", RestoreOrder = 80。家族・制度・進路・夢より後）。
/// - 本編シーン（EventManager があるシーン）が読み込まれたら自動で作る（EndingFlow と同じ仕組み）。シーンに手で置かなくてよい。
/// - どの項目・どのソースがあるかは知らず、MonthlyMetricRegistry / LifeLogSourceRegistry から受け取って回すだけ。
/// </summary>
public class LifeRecorder : MonoBehaviour, ISaveParticipant
{
    public static LifeRecorder I { get; private set; }

    public string SaveKey => "liferecord";
    public int RestoreOrder => 80;

    [SerializeField] private LifeRecordData data = new LifeRecordData();

    private List<IMonthlyMetric> metrics = new List<IMonthlyMetric>();
    private List<ILifeLogSource> sources = new List<ILifeLogSource>();
    private bool monthSubscribed;

    /// <summary>読み取り用の記録データ。</summary>
    public LifeRecordData Data => data;

    // ─── 自動配置（EndingFlow と同じ形） ─────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindFirstObjectByType<EventManager>(FindObjectsInactive.Include) == null) return;

        var existing = FindFirstObjectByType<LifeRecorder>(FindObjectsInactive.Include);
        if (existing != null)
        {
            // シーンに既に置いてあった場合、新規開始（NewGame / None）なら空にしてソースを初期化し直す
            if (GameLaunchRequest.CurrentMode != GameLaunchRequest.Mode.Continue)
            {
                existing.ClearForNewGame();
            }
            return;
        }

        var go = new GameObject("LifeRecorder");
        SceneManager.MoveGameObjectToScene(go, scene);
        var rec = go.AddComponent<LifeRecorder>();
        if (GameLaunchRequest.CurrentMode != GameLaunchRequest.Mode.Continue)
        {
            rec.ClearForNewGame();
        }
    }

    // ─── ライフサイクル ─────────────────────────────────────────

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }
        I = this;
        EnsureDataInitialized();
    }

    private void OnEnable()
    {
        if (I == null) I = this;
        EnsureDataInitialized();

        SaveSystem.Register(this);
        SaveSystem.OnLoaded -= HandleSaveLoaded;
        SaveSystem.OnLoaded += HandleSaveLoaded;

        metrics = MonthlyMetricRegistry.CreateAll();
        EnsureAllMetricKeys();

        SubscribeMonthTicker();
        RebuildAndAttachSources();
    }

    private void Start()
    {
        // OnEnable 時点で MonthTicker.I や他のシングルトンがまだ Awake していなかった場合の再接続
        SubscribeMonthTicker();
        ReattachSources();
    }

    private void OnDisable()
    {
        SaveSystem.OnLoaded -= HandleSaveLoaded;
        SaveSystem.Unregister(this);
        UnsubscribeMonthTicker();
        DetachSources();
    }

    private void HandleSaveLoaded()
    {
        // 古いセーブ（liferecord セクション無し）や他参加者の復元後に、ソースの「前回の一覧」を確実に同期し直す
        EnsureAllMetricKeys();
        ReattachSources();
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void SubscribeMonthTicker()
    {
        if (monthSubscribed || MonthTicker.I == null) return;
        MonthTicker.I.OnMonthSettled += HandleMonthSettled;
        monthSubscribed = true;
    }

    private void UnsubscribeMonthTicker()
    {
        if (!monthSubscribed) return;
        if (MonthTicker.I != null) MonthTicker.I.OnMonthSettled -= HandleMonthSettled;
        monthSubscribed = false;
    }

    private void RebuildAndAttachSources()
    {
        DetachSources();
        sources = LifeLogSourceRegistry.CreateAll();
        foreach (var s in sources)
        {
            s?.Attach(this);
        }
    }

    private void ReattachSources()
    {
        if (sources == null || sources.Count == 0)
        {
            RebuildAndAttachSources();
            return;
        }
        foreach (var s in sources)
        {
            s?.Detach();
            s?.Attach(this);
        }
    }

    private void DetachSources()
    {
        if (sources == null) return;
        foreach (var s in sources)
        {
            s?.Detach();
        }
    }

    private void EnsureDataInitialized()
    {
        if (data == null) data = new LifeRecordData();
        if (data.monthly == null) data.monthly = new MonthlyTable();
        if (data.log == null) data.log = new List<LifeLogEntry>();
    }

    private void EnsureAllMetricKeys()
    {
        EnsureDataInitialized();
        if (metrics == null) return;
        foreach (var m in metrics)
        {
            if (m != null && !string.IsNullOrEmpty(m.Key))
                data.monthly.EnsureKey(m.Key);
        }
    }

    /// <summary>
    /// 新しいゲームを始めたときに記録を空にし、列とソースを初期化する。
    /// </summary>
    public void ClearForNewGame()
    {
        EnsureDataInitialized();
        data.Clear();
        EnsureAllMetricKeys();
        ReattachSources();
    }

    // ─── 毎月の記録 ─────────────────────────────────────────────

    private void HandleMonthSettled(int year, int month)
    {
        EnsureDataInitialized();
        if (metrics == null || metrics.Count == 0)
            metrics = MonthlyMetricRegistry.CreateAll();

        EnsureAllMetricKeys();

        // 複数日まとめて進んだ場合でも、通知された (year, month) の月末日をそのまま記録する
        int ageDays = GameDate.ToAgeDays(year, month, GameDate.DaysInMonth(month));

        var valuesByKey = new Dictionary<string, int>();
        foreach (var m in metrics)
        {
            if (m == null || string.IsNullOrEmpty(m.Key)) continue;
            valuesByKey[m.Key] = m.Read();
        }

        // 同じ月に2回呼ばれても2行にしない（最後の行の ageDays の「年月」が同じなら消して上書き）
        var rows = data.monthly.rows;
        if (rows.Count > 0)
        {
            var last = rows[rows.Count - 1];
            if (last != null)
            {
                GameDate.FromAgeDays(last.ageDays, out int ly, out int lm, out _);
                GameDate.FromAgeDays(ageDays, out int cy, out int cm, out _);
                if (ly == cy && lm == cm)
                {
                    rows.RemoveAt(rows.Count - 1);
                }
            }
        }

        data.monthly.AddRow(ageDays, valuesByKey);
    }

    // ─── できごとの記録 ─────────────────────────────────────────

    /// <summary>できごとを1件追加する（セーブのロード中に他コンポーネントから飛んだ復元通知は無視する）。</summary>
    public void Add(LifeLogEntry e)
    {
        if (e == null || SaveSystem.IsLoading) return;
        EnsureDataInitialized();
        data.log.Add(e);
    }

    /// <summary>他の機能から直接できごとを記録する窓口（LifeRecorder.I が無ければ何もしない）。</summary>
    public static void Log(string kind, string who, string text, long amount = 0)
    {
        if (I == null) return;
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
        I.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = kind ?? "",
            who = who ?? "",
            text = StoryTextFormatter.Format(text ?? ""),
            amount = amount
        });
    }

    // ─── セーブ・ロード（ISaveParticipant） ─────────────────────

    public string Capture()
    {
        EnsureDataInitialized();
        return JsonUtility.ToJson(data);
    }

    public void Restore(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            data = new LifeRecordData();
        }
        else
        {
            data = JsonUtility.FromJson<LifeRecordData>(json) ?? new LifeRecordData();
        }

        EnsureDataInitialized();
        if (metrics == null || metrics.Count == 0)
            metrics = MonthlyMetricRegistry.CreateAll();

        // 古いセーブに無い列を EnsureKey で足し、NoValue で埋める
        EnsureAllMetricKeys();

        // 家族などの復元が終わった今の状態でソースを繋ぎ直し、「前回の一覧」を作り直す
        ReattachSources();
    }

    // ─── デバッグ確認（Inspector 右クリックメニュー） ───────────

    [ContextMenu("Debug/記録をログに出す")]
    private void DebugLogRecords()
    {
        EnsureDataInitialized();
        var table = data.monthly;
        var rows = table.rows;
        var keys = table.keys;

        var sb = new StringBuilder();
        sb.AppendLine($"[LifeRecorder] 月の行数: {rows.Count} 行 / 列数: {keys.Count} 列 / できごと: {data.log.Count} 件");

        if (rows.Count > 0)
        {
            var last = rows[rows.Count - 1];
            sb.Append($"  最後の行: {GameDate.Format(last.ageDays)} (ageDays={last.ageDays}) -> ");
            for (int i = 0; i < keys.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                int v = (last.values != null && i < last.values.Count) ? last.values[i] : MonthlyTable.NoValue;
                string vStr = v == MonthlyTable.NoValue ? "-" : v.ToString();
                sb.Append($"{keys[i]}={vStr}");
            }
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("  最後の行: （なし）");
        }

        int logCount = data.log.Count;
        int start = Mathf.Max(0, logCount - 10);
        sb.AppendLine($"  できごと（最後の {logCount - start} 件 / 全 {logCount} 件）:");
        for (int i = start; i < logCount; i++)
        {
            var e = data.log[i];
            if (e == null) continue;
            string amtStr = e.amount != 0 ? $" ({e.amount:+#,0;-#,0;0}円)" : "";
            sb.AppendLine($"    [{GameDate.Format(e.ageDays)}] ({e.kind}/{e.who}) {e.text}{amtStr}");
        }

        Debug.Log(sb.ToString());
    }
}
