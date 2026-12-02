using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 家族（母・父・子）に一時の状態が付いたときに記録するソース（antigravity-life-recorder.md 2章）。
/// 増えたものだけ記録し、残り日数の変化や外れたときは記録しない。
/// Attach のとき（新規開始・ロード直後も）に今の一覧で初期化する。
/// </summary>
public class ConditionLogSource : ILifeLogSource
{
    private LifeRecorder recorder;

    private PersonStatus mother;
    private PersonStatus father;
    private PersonStatus child;

    private readonly HashSet<string> motherKnown = new HashSet<string>();
    private readonly HashSet<string> fatherKnown = new HashSet<string>();
    private readonly HashSet<string> childKnown = new HashSet<string>();

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        var h = Household.I;
        if (h == null) return;

        mother = h.Mother;
        father = h.Father;
        child = h.Child;

        InitPerson(mother, motherKnown);
        InitPerson(father, fatherKnown);
        InitPerson(child, childKnown);

        if (mother != null && mother.Conditions != null) mother.Conditions.OnChanged += HandleMotherChanged;
        if (father != null && father.Conditions != null) father.Conditions.OnChanged += HandleFatherChanged;
        if (child != null && child.Conditions != null) child.Conditions.OnChanged += HandleChildChanged;
    }

    public void Detach()
    {
        if (mother != null && mother.Conditions != null) mother.Conditions.OnChanged -= HandleMotherChanged;
        if (father != null && father.Conditions != null) father.Conditions.OnChanged -= HandleFatherChanged;
        if (child != null && child.Conditions != null) child.Conditions.OnChanged -= HandleChildChanged;

        mother = null;
        father = null;
        child = null;
        motherKnown.Clear();
        fatherKnown.Clear();
        childKnown.Clear();
        recorder = null;
    }

    private static void InitPerson(PersonStatus person, HashSet<string> known)
    {
        known.Clear();
        if (person == null || person.Conditions == null) return;
        foreach (var c in person.Conditions.All)
        {
            if (c != null && c.definition != null && !string.IsNullOrEmpty(c.definition.id))
                known.Add(c.definition.id);
        }
    }

    private void HandleMotherChanged() => CheckDiff(mother, motherKnown, "mother");
    private void HandleFatherChanged() => CheckDiff(father, fatherKnown, "father");
    private void HandleChildChanged() => CheckDiff(child, childKnown, "child");

    private void CheckDiff(PersonStatus person, HashSet<string> known, string who)
    {
        if (recorder == null || person == null || person.Conditions == null) return;

        var currentIds = new HashSet<string>();
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

        foreach (var c in person.Conditions.All)
        {
            if (c == null || c.definition == null || string.IsNullOrEmpty(c.definition.id)) continue;
            string id = c.definition.id;
            currentIds.Add(id);

            if (!known.Contains(id))
            {
                string disp = string.IsNullOrEmpty(c.definition.displayName) ? c.definition.name : c.definition.displayName;
                string text = StoryTextFormatter.Format(disp);
                recorder.Add(new LifeLogEntry
                {
                    ageDays = ageDays,
                    kind = LifeLogKinds.Condition,
                    who = who,
                    text = text,
                    amount = 0
                });
            }
        }

        known.Clear();
        foreach (var id in currentIds) known.Add(id);
    }
}
