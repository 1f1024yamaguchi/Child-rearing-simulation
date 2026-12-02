using UnityEngine;

/// <summary>
/// 進路決定・受験の合否・浪人・留年を記録するソース（antigravity-life-recorder.md 2章）。
/// </summary>
public class PathLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private PathSystem pathSystem;
    private int lastRoninCount;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        pathSystem = PathSystem.I != null ? PathSystem.I : Object.FindFirstObjectByType<PathSystem>(FindObjectsInactive.Include);
        if (pathSystem == null) return;

        lastRoninCount = pathSystem.State != null ? pathSystem.State.roninCount : 0;

        pathSystem.OnExamResult += HandleExamResult;
        pathSystem.OnPathChanged += HandlePathChanged;
        pathSystem.OnRepeatYear += HandleRepeatYear;
        if (GameState.I != null) GameState.I.OnGoalChanged += HandleGoalChanged;
    }

    public void Detach()
    {
        if (pathSystem != null)
        {
            pathSystem.OnExamResult -= HandleExamResult;
            pathSystem.OnPathChanged -= HandlePathChanged;
            pathSystem.OnRepeatYear -= HandleRepeatYear;
            pathSystem = null;
        }
        if (GameState.I != null) GameState.I.OnGoalChanged -= HandleGoalChanged;
        recorder = null;
    }

    private void HandleExamResult(ExamRecord rec)
    {
        if (recorder == null || rec == null) return;

        var p = pathSystem != null ? pathSystem.Find(rec.pathId) : null;
        string pathName = p != null ? p.DisplayNameOrName : rec.pathId;
        string rawText;
        if (rec.kind == ExamKind.推薦)
        {
            rawText = rec.passed ? $"{pathName}に推薦で合格した" : $"{pathName}の推薦は不合格だった";
        }
        else
        {
            rawText = rec.passed ? $"{pathName}に合格した" : $"{pathName}に不合格だった";
        }

        Record(rawText);
    }

    private void HandlePathChanged(PathDefinition p)
    {
        if (recorder == null || p == null) return;

        // 受験合格（Admit）による OnPathChanged は直後の OnExamResult で「〜に合格した」と記録するので二重に書かない
        if (pathSystem != null && pathSystem.IsEnrolled && pathSystem.CurrentPath == p)
        {
            return;
        }

        Record($"進路を{p.DisplayNameOrName}に決めた");
    }

    private void HandleRepeatYear()
    {
        if (recorder == null) return;
        var cur = pathSystem != null ? pathSystem.CurrentPath : null;
        string rawText = cur != null ? $"{cur.DisplayNameOrName}で留年することになった" : "留年することになった";
        Record(rawText);
    }

    private void HandleGoalChanged(int goalAgeDays, string label)
    {
        if (recorder == null || pathSystem == null || pathSystem.State == null) return;
        int currentRonin = pathSystem.State.roninCount;
        if (currentRonin > lastRoninCount)
        {
            lastRoninCount = currentRonin;
            Record("浪人することになった");
        }
        else
        {
            lastRoninCount = currentRonin;
        }
    }

    private void Record(string rawText)
    {
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Path,
            who = "child",
            text = StoryTextFormatter.Format(rawText),
            amount = 0
        });
    }
}
