using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 散らかった物を正しい置き場へドラッグして片付ける幼児期向けミニゲーム。
/// </summary>
public class TidyingGame : MiniGame
{
    [Serializable]
    public class Settings
    {
        [Header("時間")]
        [Tooltip("制限時間（秒）")] public float timeLimit = 30f;
        [Tooltip("全て片付けたとき、残りがこの秒数以上なら大成功")] public float greatRemainingSeconds = 8f;

        [Header("結果の変化")]
        public MiniGameEffectTable effects = new MiniGameEffectTable(
            new MiniGameEffect { childStress = 4f, parentStress = 2f },
            new MiniGameEffect { childStress = -3f },
            new MiniGameEffect { childStress = -5f, childHealth = 1f, parentStress = -1f });
    }

    private sealed class TidyItem
    {
        public readonly string itemName;
        public readonly string placeName;

        public TidyItem(string itemName, string placeName)
        {
            this.itemName = itemName;
            this.placeName = placeName;
        }
    }

    private sealed class DropTarget
    {
        public int itemIndex;
        public RectTransform rect;
        public Image background;
        public TMP_Text label;
        public Vector2 homePosition;
        public float shakeRemaining;
    }

    private static readonly TidyItem[] Items =
    {
        new TidyItem("おもちゃ", "おもちゃ箱"),
        new TidyItem("絵本", "本棚"),
        new TidyItem("服", "洋服かご"),
        new TidyItem("お絵かき道具", "文房具箱"),
        new TidyItem("靴", "靴箱"),
        new TidyItem("ブロック", "ブロック箱"),
    };

    private static readonly float[] ColumnX = { 0.10f, 0.26f, 0.42f };
    private static readonly float[] RowY = { 0.68f, 0.32f };

    private static readonly Color Dark = new Color(0.25f, 0.2f, 0.18f);
    private static readonly Color Orange = new Color(0.85f, 0.45f, 0.15f);
    private static readonly Color DropColor = new Color(0.88f, 0.93f, 0.83f);
    private static readonly Color DoneColor = new Color(0.36f, 0.65f, 0.42f);

    private readonly Settings settings;
    private readonly List<DropTarget> targets = new List<DropTarget>();
    private TMP_Text hintText;
    private TMP_Text progressText;
    private int completedCount;

    public TidyingGame(Settings settings, MiniGameArt art) : base(art)
    {
        this.settings = settings;
    }

    public override string Title => "おかたづけ";
    public override string Instruction => "ものをドラッグして、ただしい場所へ！";
    public override float TimeLimit => settings.timeLimit;
    public override string[] HowToSteps => new[]
    {
        "① ものをタッチしたまま、置き場まで動かす",
        "② ものの名前を見て、同じものの置き場へ入れる",
        "③ 6こ全部を時間内に片付けよう！",
    };
    public override string Tip =>
        "使ったものを元の場所へ戻すと、次に使うときに見つけやすくなるよ。";

    public override MiniGameEffect EffectFor(MiniGameRank rank) => settings.effects.Get(rank);

    public override string ResultMessage(MiniGameRank rank)
    {
        switch (rank)
        {
            case MiniGameRank.大成功: return "おへやがぴかぴか！\nとってもじょうずにできたね";
            case MiniGameRank.成功: return "ぜんぶ片付けられたね！";
            default: return "あと少しだったね。\nまた一緒にやってみよう";
        }
    }

    public override void BuildIntroArt(RectTransform area)
    {
        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.76f));

        var toddler = MiniGameArt.Frame(art.toddlerIdle, 0);
        if (toddler == null) toddler = MiniGameArt.Frame(art.babyAwake, 0);
        MiniGameUIKit.MakePixel("Toddler", area, toddler, 7, new Vector2(0.5f, 0.55f));
        MiniGameUIKit.MakePixel("HappyBubble", area, art.bubbleNote, 4, new Vector2(0.70f, 0.72f));
    }

    protected override void Build(RectTransform area)
    {
        targets.Clear();
        completedCount = 0;
        var bounds = area.rect;

        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.55f));

        hintText = MiniGameUIKit.MakeLabel("Hint", area, "ものをドラッグして、置き場へ！", 20, Dark,
            new Vector2(0.02f, 0.84f), new Vector2(0.52f, 0.98f), TextAlignmentOptions.Left);
        progressText = MiniGameUIKit.MakeLabel("Progress", area, $"あと {Items.Length} こ！", 20, Dark,
            new Vector2(0.54f, 0.84f), new Vector2(0.98f, 0.98f), TextAlignmentOptions.Right);

        for (int i = 0; i < Items.Length; i++)
        {
            int column = i % ColumnX.Length;
            int row = i / ColumnX.Length;
            var targetRect = MiniGameUIKit.MakeCenterRect(
                $"DropTarget_{i}", area,
                new Vector2(0.59f + column * 0.16f, RowY[row]),
                new Vector2(bounds.width * 0.145f, bounds.height * 0.28f));
            var background = targetRect.gameObject.AddComponent<Image>();
            background.color = DropColor;
            background.raycastTarget = false;

            var placeSprite = MiniGameArt.FindSprite(art.tidyingPlaces, Items[i].placeName);
            MiniGameUIKit.MakePixel("Icon", targetRect, placeSprite, 5, new Vector2(0.5f, 0.68f));
            var label = MiniGameUIKit.MakeLabel($"Label_{i}", targetRect, Items[i].placeName, 18, Dark,
                placeSprite == null ? new Vector2(0.04f, 0.12f) : new Vector2(0.04f, 0.03f),
                placeSprite == null ? new Vector2(0.96f, 0.90f) : new Vector2(0.96f, 0.36f));
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 18f;
            targets.Add(new DropTarget
            {
                itemIndex = i,
                rect = targetRect,
                background = background,
                label = label,
                homePosition = targetRect.anchoredPosition,
            });
        }

        var shuffled = new List<int>();
        for (int i = 0; i < Items.Length; i++) shuffled.Add(i);
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            int temp = shuffled[i];
            shuffled[i] = shuffled[j];
            shuffled[j] = temp;
        }

        float itemWidth = bounds.width * 0.14f;
        float itemHeight = bounds.height * 0.26f;
        foreach (int itemIndex in shuffled)
        {
            int positionIndex = shuffled.IndexOf(itemIndex);
            int column = positionIndex % ColumnX.Length;
            int row = positionIndex / ColumnX.Length;
            var itemRect = MiniGameUIKit.MakeCenterRect(
                $"Item_{itemIndex}", area,
                new Vector2(0.5f, 0.5f),
                new Vector2(itemWidth, itemHeight));
            itemRect.anchoredPosition = new Vector2(
                (ColumnX[column] - 0.5f) * bounds.width,
                (RowY[row] - 0.5f) * bounds.height);
            var card = itemRect.gameObject.AddComponent<Image>();
            card.color = new Color(0.96f, 0.88f, 0.70f);
            card.raycastTarget = true;

            var itemSprite = MiniGameArt.FindSprite(art.tidyingItems, Items[itemIndex].itemName);
            MiniGameUIKit.MakePixel("Icon", itemRect, itemSprite, 6, new Vector2(0.5f, 0.68f));
            var itemLabel = MiniGameUIKit.MakeLabel($"Label_{itemIndex}", itemRect, Items[itemIndex].itemName,
                18, Dark,
                itemSprite == null ? new Vector2(0.04f, 0.06f) : new Vector2(0.04f, 0.02f),
                itemSprite == null ? new Vector2(0.96f, 0.94f) : new Vector2(0.96f, 0.34f));
            itemLabel.enableAutoSizing = true;
            itemLabel.fontSizeMin = 12f;
            itemLabel.fontSizeMax = 18f;

            var drag = itemRect.gameObject.AddComponent<TidyingItemDrag>();
            drag.Initialize(area, (screenPosition, camera) => TryDrop(itemIndex, screenPosition, camera));
        }

        var toddler = MiniGameArt.Frame(art.toddlerIdle, 0);
        if (toddler == null) toddler = MiniGameArt.Frame(art.babyAwake, 0);
        MiniGameUIKit.MakePixel("Toddler", area, toddler, 4, new Vector2(0.045f, 0.09f));
    }

    protected override void OnTick(float dt)
    {
        foreach (var target in targets)
        {
            if (target.shakeRemaining <= 0f) continue;
            target.shakeRemaining -= dt;
            if (target.shakeRemaining <= 0f)
            {
                target.rect.anchoredPosition = target.homePosition;
                continue;
            }

            float elapsed = 0.32f - target.shakeRemaining;
            target.rect.anchoredPosition = target.homePosition + new Vector2(Mathf.Sin(elapsed * 55f) * 7f, 0f);
        }
    }

    protected override void OnTimeUp()
    {
        Finish(MiniGameRank.失敗);
    }

    private bool TryDrop(int itemIndex, Vector2 screenPosition, Camera eventCamera)
    {
        foreach (var target in targets)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(target.rect, screenPosition, eventCamera))
                continue;

            if (target.itemIndex != itemIndex)
            {
                target.shakeRemaining = 0.32f;
                hintText.text = $"おしい！「{target.label.text}」ではないみたい。置き場をさがそう";
                hintText.color = Orange;
                return false;
            }

            target.background.color = DoneColor;
            target.label.text = $"✓ {Items[itemIndex].placeName}";
            target.label.color = Color.white;
            completedCount++;
            progressText.text = completedCount == Items.Length ? "ぜんぶできた！" : $"あと {Items.Length - completedCount} こ！";
            hintText.text = "いいね！その調子！";
            hintText.color = new Color(0.2f, 0.55f, 0.3f);

            if (completedCount == Items.Length)
            {
                Finish(Remaining >= settings.greatRemainingSeconds ? MiniGameRank.大成功 : MiniGameRank.成功);
            }
            return true;
        }

        return false;
    }
}

public sealed class TidyingItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private RectTransform dragArea;
    private RectTransform itemRect;
    private Func<Vector2, Camera, bool> onDrop;
    private Vector2 startPosition;

    public void Initialize(RectTransform area, Func<Vector2, Camera, bool> dropHandler)
    {
        dragArea = area;
        itemRect = (RectTransform)transform;
        onDrop = dropHandler;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        startPosition = itemRect.anchoredPosition;
        transform.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dragArea, eventData.position, eventData.pressEventCamera, out var localPoint))
            itemRect.anchoredPosition = localPoint;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        bool placed = onDrop != null && onDrop(eventData.position, eventData.pressEventCamera);
        if (placed)
            gameObject.SetActive(false);
        else
            itemRect.anchoredPosition = startPosition;
    }
}
