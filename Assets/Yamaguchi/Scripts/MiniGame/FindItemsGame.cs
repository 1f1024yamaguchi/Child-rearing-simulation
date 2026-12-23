using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>部屋の絵から、お題の品物を探す小学生向けミニゲーム。</summary>
public class FindItemsGame : MiniGame
{
    [Serializable]
    public class Settings
    {
        [Header("時間")]
        [Tooltip("制限時間（秒）")] public float timeLimit = 30f;
        [Tooltip("誤タップで消費する時間（秒）")] public float wrongTapPenalty = 1f;
        [Tooltip("大成功に必要な残り時間（秒）")] public float greatRemainingSeconds = 5f;

        [Header("探し物")]
        [Tooltip("探す品物の種類")] public List<string> targetNames = new List<string> { "くつ", "えほん", "くま" };
        [Tooltip("各種類の品物の数")] public int itemsPerTarget = 2;
        [Tooltip("部屋に置く、探す対象ではない品物の数")] public int distractorCount = 12;
        [Tooltip("探す対象以外の品物")] public List<string> distractorNames = new List<string>
        {
            "ボール", "ブロック", "ぼうし", "かばん", "えんぴつ", "コップ",
            "ミニカー", "クレヨン", "とけい", "タオル", "はさみ", "まくら"
        };

        [Header("結果の変化")]
        public MiniGameEffectTable effects = new MiniGameEffectTable(
            new MiniGameEffect(), new MiniGameEffect(), new MiniGameEffect());
    }

    private sealed class SearchObject
    {
        public string label;
        public int targetIndex;
        public bool found;
        public Sprite sprite;
        public Image background;
        public TMP_Text text;
        public Button button;
    }

    private static readonly Color Dark = new Color(0.25f, 0.2f, 0.18f);
    private static readonly Color Card = new Color(0.96f, 0.9f, 0.77f);
    private static readonly Color Found = new Color(0.35f, 0.65f, 0.42f);
    private static readonly Color Wrong = new Color(0.82f, 0.38f, 0.18f);

    private readonly Settings settings;
    private readonly List<SearchObject> objects = new List<SearchObject>();
    private readonly List<TMP_Text> targetProgressLabels = new List<TMP_Text>();
    private TMP_Text feedbackLabel;
    private int[] foundByTarget;
    private int foundCount;
    private int totalTargets;

    public FindItemsGame(Settings settings, MiniGameArt art) : base(art)
    {
        this.settings = settings;
    }

    public override string Title => "探し物";
    public override string Instruction => "上のお題を見て、へやの中から見つけよう！";
    public override float TimeLimit => settings.timeLimit;
    public override string[] HowToSteps
    {
        get
        {
            int targetTypeCount = settings.targetNames == null ? 0 : settings.targetNames.Count;
            return new[]
            {
                "① 上のお題を見て、部屋の中から同じものを探す",
                $"② {targetTypeCount}種類のお題を、好きな順に見つけよう",
                "③ 違うものをタップすると、少し時間が減るよ",
            };
        }
    }
    public override string Tip => "ひとつずつ、部屋の中をよく見て探してみよう。";

    public override MiniGameEffect EffectFor(MiniGameRank rank) => settings.effects.Get(rank);

    public override string ResultMessage(MiniGameRank rank)
    {
        switch (rank)
        {
            case MiniGameRank.大成功: return "ぜんぶ見つけたね！さがしもの名人！";
            case MiniGameRank.成功: return "たくさん見つけられたね！";
            default: return "よく見て、もう一度さがしてみよう";
        }
    }

    public override void BuildIntroArt(RectTransform area)
    {
        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.76f));
        string targetText = settings.targetNames == null ? "" : string.Join("　", settings.targetNames);
        MiniGameUIKit.MakeLabel("Targets", area, targetText, 32, Dark,
            new Vector2(0.05f, 0.4f), new Vector2(0.95f, 0.64f));
        MiniGameUIKit.MakeLabel("Caption", area, "お題と同じものを見つけよう", 22, Dark,
            new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.36f));
    }

    protected override void Build(RectTransform area)
    {
        objects.Clear();
        targetProgressLabels.Clear();
        foundCount = 0;

        if (!ValidateSettings())
        {
            Finish(MiniGameRank.失敗);
            return;
        }

        totalTargets = settings.targetNames.Count * settings.itemsPerTarget;
        foundByTarget = new int[settings.targetNames.Count];

        var bounds = area.rect;
        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.72f));

        BuildTargetChecklist(area, bounds);
        feedbackLabel = MiniGameUIKit.MakeLabel("Feedback", area, "お題を見つけてタップ！", 20, Dark,
            new Vector2(0.04f, 0.01f), new Vector2(0.96f, 0.08f));
        BuildSearchCards(area, bounds);
    }

    protected override void OnTick(float dt) { }

    protected override void OnTimeUp()
    {
        Finish(GetProgressRank());
    }

    private bool ValidateSettings()
    {
        if (settings.targetNames == null || settings.targetNames.Count == 0 ||
            settings.targetNames.Exists(string.IsNullOrWhiteSpace))
        {
            Debug.LogError("[FindItemsGame] targetNames に空でないお題を1つ以上設定してください。");
            return false;
        }
        if (settings.itemsPerTarget < 1 || settings.distractorCount < 0)
        {
            Debug.LogError("[FindItemsGame] itemsPerTarget は1以上、distractorCount は0以上にしてください。");
            return false;
        }
        if (settings.distractorCount > 0 &&
            (settings.distractorNames == null || settings.distractorNames.Count == 0 ||
             settings.distractorNames.Exists(string.IsNullOrWhiteSpace)))
        {
            Debug.LogError("[FindItemsGame] distractorNames に空でない品物を設定してください。");
            return false;
        }
        return true;
    }

    private void BuildTargetChecklist(RectTransform area, Rect bounds)
    {
        float width = bounds.width / settings.targetNames.Count;
        for (int i = 0; i < settings.targetNames.Count; i++)
        {
            var chipRect = MiniGameUIKit.MakeCenterRect($"Target_{i}", area,
                new Vector2((i + 0.5f) / settings.targetNames.Count, 0.86f),
                new Vector2(width * 0.88f, bounds.height * 0.12f));
            var chip = chipRect.gameObject.AddComponent<Image>();
            chip.color = Card;
            var sprite = MiniGameArt.FindSprite(art.searchItems, settings.targetNames[i]);
            MiniGameUIKit.MakePixel("Icon", chipRect, sprite, 2, new Vector2(0.16f, 0.5f));
            var label = MiniGameUIKit.MakeLabel("Progress", chip.transform,
                $"{settings.targetNames[i]}  0/{settings.itemsPerTarget}", 19, Dark,
                sprite == null ? new Vector2(0.03f, 0.05f) : new Vector2(0.32f, 0.05f),
                new Vector2(0.97f, 0.95f));
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 19f;
            targetProgressLabels.Add(label);
        }
    }

    private void BuildSearchCards(RectTransform area, Rect bounds)
    {
        for (int targetIndex = 0; targetIndex < settings.targetNames.Count; targetIndex++)
        {
            for (int item = 0; item < settings.itemsPerTarget; item++)
            {
                objects.Add(new SearchObject
                {
                    label = settings.targetNames[targetIndex],
                    targetIndex = targetIndex,
                    sprite = MiniGameArt.FindSprite(art.searchItems, settings.targetNames[targetIndex])
                });
            }
        }

        for (int i = 0; i < settings.distractorCount; i++)
        {
            string label = settings.distractorNames[UnityEngine.Random.Range(0, settings.distractorNames.Count)];
            objects.Add(new SearchObject
            {
                label = label,
                targetIndex = -1,
                sprite = MiniGameArt.FindSprite(art.searchItems, label)
            });
        }

        Shuffle(objects);
        const int columns = 6;
        int rows = Mathf.CeilToInt(objects.Count / (float)columns);
        float gridTop = 0.78f;
        float gridHeight = 0.67f;
        float cellWidth = bounds.width / columns;
        float cellHeight = bounds.height * gridHeight / Mathf.Max(1, rows);
        float cardWidth = cellWidth * 0.88f;
        float cardHeight = cellHeight * 0.82f;

        for (int i = 0; i < objects.Count; i++)
        {
            int row = i / columns;
            int column = i % columns;
            var item = objects[i];
            var rect = MiniGameUIKit.MakeCenterRect($"Item_{i}", area,
                new Vector2((column + 0.5f) / columns, gridTop - (row + 0.5f) * gridHeight / rows),
                new Vector2(cardWidth, cardHeight));
            var background = rect.gameObject.AddComponent<Image>();
            background.color = Card;
            background.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            MiniGameUIKit.MakePixel("Icon", rect, item.sprite, 5, new Vector2(0.5f, 0.69f));
            var label = MiniGameUIKit.MakeLabel("Label", rect, item.label, 20, Dark,
                item.sprite == null ? new Vector2(0.03f, 0.05f) : new Vector2(0.03f, 0.02f),
                item.sprite == null ? new Vector2(0.97f, 0.95f) : new Vector2(0.97f, 0.37f));
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 18f;

            item.background = background;
            item.text = label;
            item.button = button;
            button.onClick.AddListener(() => OnItemSelected(item));
        }
    }

    private void OnItemSelected(SearchObject item)
    {
        if (IsFinished || item.found) return;
        if (item.targetIndex < 0)
        {
            Penalty(Mathf.Max(0f, settings.wrongTapPenalty));
            feedbackLabel.text = $"ちがうみたい！ あと {Mathf.CeilToInt(Remaining)} 秒";
            feedbackLabel.color = Wrong;
            if (Remaining <= 0f) Finish(GetProgressRank());
            return;
        }

        item.found = true;
        item.button.interactable = false;
        item.background.color = Found;
        item.text.text = "✓ " + item.label;
        item.text.color = Color.white;
        foundByTarget[item.targetIndex]++;
        foundCount++;
        targetProgressLabels[item.targetIndex].text =
            $"{settings.targetNames[item.targetIndex]}  {foundByTarget[item.targetIndex]}/{settings.itemsPerTarget}";
        if (foundByTarget[item.targetIndex] >= settings.itemsPerTarget)
        {
            targetProgressLabels[item.targetIndex].color = Color.white;
            targetProgressLabels[item.targetIndex].transform.parent.GetComponent<Image>().color = Found;
        }
        feedbackLabel.text = $"みつけた！ {foundCount}/{totalTargets}";
        feedbackLabel.color = Found;

        if (foundCount >= totalTargets)
            Finish(GetProgressRank());
    }

    private MiniGameRank GetProgressRank()
    {
        int requiredForSuccess = Mathf.CeilToInt(totalTargets * 0.5f);
        if (foundCount < requiredForSuccess) return MiniGameRank.失敗;
        if (foundCount == totalTargets && Remaining >= settings.greatRemainingSeconds)
            return MiniGameRank.大成功;
        return MiniGameRank.成功;
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T value = list[i];
            list[i] = list[j];
            list[j] = value;
        }
    }
}
