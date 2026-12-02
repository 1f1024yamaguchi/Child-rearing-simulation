using UnityEngine;

/// <summary>
/// 母・父の役職（月給）が上がったときに記録するソース（antigravity-life-recorder.md 2章）。
/// </summary>
public class PromotionLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private ParentStatus mother;
    private ParentStatus father;
    private JobRank motherLastRank;
    private JobRank fatherLastRank;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        var h = Household.I;
        if (h == null) return;

        mother = h.Mother;
        father = h.Father;

        if (mother != null)
        {
            motherLastRank = mother.Rank;
            mother.OnSalaryChanged += HandleMotherSalaryChanged;
        }
        if (father != null)
        {
            fatherLastRank = father.Rank;
            father.OnSalaryChanged += HandleFatherSalaryChanged;
        }
    }

    public void Detach()
    {
        if (mother != null) mother.OnSalaryChanged -= HandleMotherSalaryChanged;
        if (father != null) father.OnSalaryChanged -= HandleFatherSalaryChanged;

        mother = null;
        father = null;
        recorder = null;
    }

    private void HandleMotherSalaryChanged(int salary) => RecordPromotion(mother, ref motherLastRank, "mother", salary);
    private void HandleFatherSalaryChanged(int salary) => RecordPromotion(father, ref fatherLastRank, "father", salary);

    private void RecordPromotion(ParentStatus parent, ref JobRank lastRank, string who, int salary)
    {
        if (recorder == null || parent == null) return;
        if (parent.Rank == lastRank) return;

        lastRank = parent.Rank;
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
        string text = StoryTextFormatter.Format($"{parent.Rank}になった（月給 {salary:N0}円）");

        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Promotion,
            who = who,
            text = text,
            amount = 0
        });
    }
}
