using System;
using System.Collections.Generic;
using Maruyama.Core;
using Maruyama.Events;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 通い事（塾・予備校・習い事）を動かす（docs/design/lessons.md・ADR 0057）。セーブキー "lesson"。
/// 本編シーン（EventManager があるシーン）では LessonBootstrap が自動で作る。通い事のアセットは Resources/Lessons から読む。
///
/// - Join / Leave：通い始める・やめる（イベントの効果・進路の画面・デバッグから呼ぶ）
/// - 月末（MonthTicker.OnMonthEnding）：払う月なら月謝を引き、毎月の効果をかける。通った月数を数える
/// - 毎日：通い続けられる条件を満たさなくなった通い事をやめる。状態（バッジ）を付け直す
/// - StudyMultiplier：ChildGrowthSystem が勉強の伸びにかける倍率（通っている通い事のうち最大）
/// </summary>
public class LessonSystem : MonoBehaviour, ISaveParticipant
{
    public const string ResourcePath = "Lessons";
    /// <summary>状態に入れる残り日数。毎日付け直すので実際には減らない。</summary>
    private const int ConditionDays = 36500;

    public static LessonSystem I { get; private set; }

    [Serializable]
    public class Attendance
    {
        public string id;
        public int joinedAgeDays;
        public int months;          // 通った月数（月末を何回迎えたか）
    }

    private readonly List<Attendance> attending = new List<Attendance>();
    private readonly List<LessonDefinition> defs = new List<LessonDefinition>();
    private bool loaded, subscribedMonth, subscribedDay;

    /// <summary>通い始めた・やめた（やめた理由：自動なら true）。</summary>
    public event Action<LessonDefinition> OnJoined;
    public event Action<LessonDefinition, bool> OnLeft;

    public string SaveKey => "lesson";
    public int RestoreOrder => 65;   // 進路（60）のあと。古いセーブの予備校を引き継ぐため

    public IReadOnlyList<Attendance> Attending => attending;
    public IReadOnlyList<LessonDefinition> All { get { Load(); return defs; } }

    // ─── ライフサイクル ─────────────────────────────────
    private void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        I = this;
        Load();
    }

    private void OnEnable() => SaveSystem.Register(this);
    private void OnDisable() => SaveSystem.Unregister(this);

    private void Start() => Subscribe();

    private void Update()
    {
        // ティッカーが後から作られる場合に備えて
        if (!subscribedMonth || !subscribedDay) Subscribe();
    }

    private void Subscribe()
    {
        if (!subscribedMonth && MonthTicker.I != null) { MonthTicker.I.OnMonthEnding += HandleMonthEnding; subscribedMonth = true; }
        if (!subscribedDay && DayTicker.I != null) { DayTicker.I.OnDayPassed += HandleDay; subscribedDay = true; }
    }

    private void OnDestroy()
    {
        if (subscribedMonth && MonthTicker.I != null) MonthTicker.I.OnMonthEnding -= HandleMonthEnding;
        if (subscribedDay && DayTicker.I != null) DayTicker.I.OnDayPassed -= HandleDay;
        if (I == this) I = null;
    }

    private void Load()
    {
        if (loaded) return;
        loaded = true;
        defs.Clear();
        foreach (var d in Resources.LoadAll<LessonDefinition>(ResourcePath))
        {
            if (d == null) continue;
            if (string.IsNullOrEmpty(d.id)) { Debug.LogWarning($"[LessonSystem] 通い事「{d.name}」の id が空です。使えません。"); continue; }
            if (defs.Exists(x => x.id == d.id)) { Debug.LogWarning($"[LessonSystem] 通い事の id「{d.id}」が重なっています（{d.name}）。後のほうを使いません。"); continue; }
            defs.Add(d);
        }
    }

    // ─── 読む ─────────────────────────────────────────
    public LessonDefinition Find(string id)
    {
        Load();
        return string.IsNullOrEmpty(id) ? null : defs.Find(d => d.id == id);
    }

    public bool IsAttending(string id) => !string.IsNullOrEmpty(id) && attending.Exists(a => a.id == id);
    public bool IsAttending(LessonDefinition def) => def != null && IsAttending(def.id);

    /// <summary>その通い事に通った月数。通っていなければ -1。</summary>
    public int MonthsOf(string id)
    {
        var a = attending.Find(x => x.id == id);
        return a != null ? a.months : -1;
    }

    /// <summary>その種類の通い事のどれかに通っているか。</summary>
    public bool IsAttendingKind(LessonKind kind)
    {
        foreach (var a in attending)
        {
            var d = Find(a.id);
            if (d != null && d.kind == kind) return true;
        }
        return false;
    }

    /// <summary>勉強の伸びの倍率（通っている通い事のうち最大。通っていなければ 1）。ChildGrowthSystem が使う。</summary>
    public static float StudyMultiplier
    {
        get
        {
            if (I == null) return 1f;
            float m = 1f;
            foreach (var a in I.attending)
            {
                var d = I.Find(a.id);
                if (d != null) m = Mathf.Max(m, d.studyMultiplier);
            }
            return m;
        }
    }

    // ─── 通い始める・やめる ─────────────────────────────────
    /// <summary>
    /// 通い始める。通い始められる条件を満たしていなければ何もしない（false）。すでに通っていれば何もしない（true）。
    /// force = true なら条件を見ない（進路の画面・デバッグ・古いセーブの引き継ぎ）。chargeEntrance = false なら入学金を引かない。
    /// </summary>
    public bool Join(LessonDefinition def, bool force = false, bool chargeEntrance = true)
    {
        if (def == null || string.IsNullOrEmpty(def.id)) return false;
        if (IsAttending(def.id)) return true;
        var ctx = GameContext.Current();
        if (!force && !def.CanJoin(ctx))
        {
            Debug.Log($"[LessonSystem] 「{def.DisplayNameOrName}」は通い始められる条件を満たしていません（{LessonDefinition.DescribeAll(def.joinRequirements)}）");
            return false;
        }

        attending.Add(new Attendance { id = def.id, joinedAgeDays = ctx.ChildAgeDays, months = 0 });
        if (chargeEntrance && def.entranceFee > 0)
        {
            EffectApplier.Apply(new[] { new Effect { kind = EffectKind.Money, target = EffectTarget.Household, value = -def.entranceFee } },
                                new LedgerSource(def.DisplayNameOrName + "の入学金", def.ledgerCategory));
        }
        ApplyCondition(def);
        Debug.Log($"[LessonSystem] 「{def.DisplayNameOrName}」に通い始めた（入学金 {(chargeEntrance ? def.entranceFee : 0):N0}円・{def.ChargeText()} {def.feePerCharge:N0}円）");
        OnJoined?.Invoke(def);
        return true;
    }

    /// <summary>やめる。通っていなければ何もしない。auto = 条件を満たさなくなって自動でやめた。</summary>
    public void Leave(LessonDefinition def, bool auto = false)
    {
        if (def == null) return;
        int idx = attending.FindIndex(a => a.id == def.id);
        if (idx < 0) return;
        attending.RemoveAt(idx);
        RemoveCondition(def);
        Debug.Log($"[LessonSystem] 「{def.DisplayNameOrName}」をやめた{(auto ? "（通い続けられる条件を満たさなくなった）" : "")}");
        if (auto) SchoolNotice.Toast($"{def.DisplayNameOrName}に通うのをやめた");
        OnLeft?.Invoke(def, auto);
    }

    public void LeaveAll()
    {
        for (int i = attending.Count - 1; i >= 0; i--) Leave(Find(attending[i].id));
        attending.Clear();
    }

    // ─── 毎日・毎月 ─────────────────────────────────────
    private void HandleDay(int day)
    {
        if (attending.Count == 0) return;
        var ctx = GameContext.Current();
        for (int i = attending.Count - 1; i >= 0; i--)
        {
            var def = Find(attending[i].id);
            if (def == null) { attending.RemoveAt(i); continue; }   // アセットが消された
            if (!def.CanStay(ctx)) { Leave(def, true); continue; }
            ApplyCondition(def);
        }
    }

    private void HandleMonthEnding(int year, int month)
    {
        if (attending.Count == 0) return;
        foreach (var a in attending.ToArray())
        {
            var def = Find(a.id);
            if (def == null) continue;
            a.months++;
            var effects = new List<Effect>();
            if (def.feePerCharge > 0 && def.ChargesIn(month))
                effects.Add(new Effect { kind = EffectKind.Money, target = EffectTarget.Household, value = -def.feePerCharge });
            if (def.monthlyEffects != null)
                foreach (var e in def.monthlyEffects) if (e != null) effects.Add(e);
            if (effects.Count > 0) EffectApplier.Apply(effects, new LedgerSource(def.DisplayNameOrName, def.ledgerCategory));
        }
    }

    // ─── 状態（バッジ） ─────────────────────────────────────
    private static void ApplyCondition(LessonDefinition def)
    {
        if (def.condition == null) return;
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null) return;
        child.AddCondition(def.condition, ConditionDays);
    }

    private static void RemoveCondition(LessonDefinition def)
    {
        if (def.condition == null) return;
        var child = Household.I != null ? Household.I.Child : null;
        if (child != null) child.RemoveCondition(def.condition.id);
    }

    // ─── セーブ ─────────────────────────────────────────
    [Serializable]
    private class SaveData { public List<Attendance> attending = new List<Attendance>(); }

    public string Capture()
    {
        var data = new SaveData();
        data.attending.AddRange(attending);
        return JsonUtility.ToJson(data);
    }

    public void Restore(string json)
    {
        attending.Clear();
        var data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SaveData>(json);
        if (data != null && data.attending != null)
            foreach (var a in data.attending)
                if (a != null && Find(a.id) != null) attending.Add(a);
        foreach (var a in attending) ApplyCondition(Find(a.id));
    }

    /// <summary>
    /// "lesson" が無い古いセーブ用：進路の「予備校に通う」（ChildPath.yobikou）を通い事に引き継ぐ（入学金は引かない）。
    /// SaveSystem は キーが無いと Restore を呼ばないので、ロードのあと PathSystem から呼ぶ。
    /// </summary>
    public void AdoptLegacyYobikou()
    {
        var ps = PathSystem.I;
        if (ps == null || !ps.IsRonin || !ps.State.yobikou) return;
        var def = YobikouLesson;
        if (def != null && !IsAttending(def)) Join(def, force: true, chargeEntrance: false);
    }

    /// <summary>進路の画面で選ぶ予備校（kind が予備校の通い事のうち最初のもの）。</summary>
    public LessonDefinition YobikouLesson
    {
        get
        {
            Load();
            return defs.Find(d => d.id == "yobikou") ?? defs.Find(d => d.kind == LessonKind.予備校);
        }
    }
}

/// <summary>本編シーンに LessonSystem を自動で作る（SchoolBootstrap と同じ考え方）。</summary>
public static class LessonBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindFirstObjectByType<EventManager>(FindObjectsInactive.Include) == null) return;
        if (UnityEngine.Object.FindFirstObjectByType<LessonSystem>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("Lessons");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LessonSystem>();
    }
}
