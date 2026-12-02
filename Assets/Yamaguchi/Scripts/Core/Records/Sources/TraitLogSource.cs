using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 家族（母・父・子）に永続の特性が付いたときに記録するソース（antigravity-life-recorder.md 2章）。
/// 前回の一覧を中に持ち、Attach のとき（新規開始・ロード直後も）に今の一覧で初期化して、増えたものだけ記録する。
/// </summary>
public class TraitLogSource : ILifeLogSource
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

        if (mother != null && mother.Traits != null) mother.Traits.OnChanged += HandleMotherChanged;
        if (father != null && father.Traits != null) father.Traits.OnChanged += HandleFatherChanged;
        if (child != null && child.Traits != null) child.Traits.OnChanged += HandleChildChanged;
    }

    public void Detach()
    {
        if (mother != null && mother.Traits != null) mother.Traits.OnChanged -= HandleMotherChanged;
        if (father != null && father.Traits != null) father.Traits.OnChanged -= HandleFatherChanged;
        if (child != null && child.Traits != null) child.Traits.OnChanged -= HandleChildChanged;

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
        if (person == null || person.Traits == null) return;
        foreach (var t in person.Traits.All)
        {
            if (t != null && !string.IsNullOrEmpty(t.id))
                known.Add(t.id);
        }
    }

    private void HandleMotherChanged() => CheckDiff(mother, motherKnown, "mother");
    private void HandleFatherChanged() => CheckDiff(father, fatherKnown, "father");
    private void HandleChildChanged() => CheckDiff(child, childKnown, "child");

    private void CheckDiff(PersonStatus person, HashSet<string> known, string who)
    {
        if (recorder == null || person == null || person.Traits == null) return;

        var currentIds = new HashSet<string>();
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

        foreach (var t in person.Traits.All)
        {
            if (t == null || string.IsNullOrEmpty(t.id)) continue;
            currentIds.Add(t.id);

            if (!known.Contains(t.id))
            {
                string disp = string.IsNullOrEmpty(t.displayName) ? t.name : t.displayName;
                string text = StoryTextFormatter.Format($"『{disp}』が身についた");
                recorder.Add(new LifeLogEntry
                {
                    ageDays = ageDays,
                    kind = LifeLogKinds.Trait,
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
