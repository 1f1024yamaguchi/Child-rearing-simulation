using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>ガイド線に沿って文字や数字をなぞる小学生向けミニゲーム。</summary>
public class TracingGame : MiniGame
{
    private const int CurveSubdivisions = 8;

    [Serializable]
    public class Stroke
    {
        public List<Vector2> guidePoints = new List<Vector2>();

        public Stroke() { }

        public Stroke(params Vector2[] guidePoints)
        {
            this.guidePoints = new List<Vector2>(guidePoints);
        }
    }

    [Serializable]
    public class Prompt
    {
        public string character;
        public List<Stroke> strokes = new List<Stroke>();

        public Prompt() { }

        public Prompt(string character, params Stroke[] strokes)
        {
            this.character = character;
            this.strokes = new List<Stroke>(strokes);
        }
    }

    [Serializable]
    public class Settings
    {
        [Header("時間")]
        [Tooltip("制限時間（秒）")] public float timeLimit = 30f;
        [Tooltip("全問正解したとき、残りがこの秒数以上なら大成功")] public float greatRemainingSeconds = 5f;

        [Header("なぞり判定")]
        [Tooltip("ガイド線の太さ（盤面の高さに対する割合）")] public float guideWidthRatio = 0.035f;
        [Tooltip("ガイド線の太さに対する、なぞり位置の許容幅")] public float toleranceInGuideWidths = 1f;
        [Tooltip("1画を正解にするためになぞる必要があるガイドの割合")] [Range(0.1f, 1f)] public float requiredCoverage = 0.8f;
        [Tooltip("候補から重複なしでランダムに選ぶ問題数")] public int questionsPerGame = 6;
        [Tooltip("出題候補の文字と数字。それぞれのガイド線も設定する")]
        public List<Prompt> prompts = TracingGame.CreateDefaultPrompts();

        [Header("結果の変化")]
        public MiniGameEffectTable effects = new MiniGameEffectTable(
            new MiniGameEffect(), new MiniGameEffect(), new MiniGameEffect());
    }

    private static Vector2 P(float x, float y) => new Vector2(x, y);
    private static Stroke S(params Vector2[] points) => new Stroke(points);

    private static List<Prompt> CreateDefaultPrompts()
    {
        return new List<Prompt>
        {
            new Prompt("あ",
                S(P(0.32f, 0.68f), P(0.47f, 0.67f), P(0.64f, 0.66f)),
                S(P(0.48f, 0.82f), P(0.50f, 0.70f), P(0.49f, 0.58f), P(0.50f, 0.48f),
                    P(0.53f, 0.40f), P(0.58f, 0.36f), P(0.63f, 0.39f), P(0.64f, 0.45f),
                    P(0.61f, 0.50f), P(0.55f, 0.53f), P(0.48f, 0.52f), P(0.41f, 0.48f)),
                S(P(0.59f, 0.72f), P(0.56f, 0.64f), P(0.54f, 0.56f))),
            new Prompt("い",
                S(P(0.38f, 0.75f), P(0.37f, 0.63f), P(0.37f, 0.50f), P(0.39f, 0.38f), P(0.42f, 0.32f)),
                S(P(0.62f, 0.78f), P(0.62f, 0.67f), P(0.61f, 0.55f), P(0.59f, 0.43f), P(0.55f, 0.34f))),
            new Prompt("う",
                S(P(0.45f, 0.78f), P(0.55f, 0.78f)),
                S(P(0.63f, 0.71f), P(0.61f, 0.61f), P(0.58f, 0.51f),
                    P(0.54f, 0.42f), P(0.48f, 0.35f), P(0.41f, 0.32f))),
            new Prompt("え",
                S(P(0.46f, 0.79f), P(0.55f, 0.78f)),
                S(P(0.35f, 0.64f), P(0.51f, 0.64f), P(0.64f, 0.62f),
                    P(0.56f, 0.56f), P(0.47f, 0.49f), P(0.45f, 0.42f), P(0.50f, 0.36f), P(0.64f, 0.33f))),
            new Prompt("お",
                S(P(0.34f, 0.68f), P(0.65f, 0.67f)),
                S(P(0.51f, 0.82f), P(0.51f, 0.68f), P(0.51f, 0.55f), P(0.52f, 0.45f),
                    P(0.56f, 0.36f), P(0.62f, 0.35f), P(0.65f, 0.40f), P(0.62f, 0.46f),
                    P(0.56f, 0.50f), P(0.49f, 0.49f), P(0.42f, 0.45f)),
                S(P(0.62f, 0.74f), P(0.66f, 0.69f))),
            new Prompt("か",
                S(P(0.34f, 0.66f), P(0.60f, 0.66f)),
                S(P(0.46f, 0.81f), P(0.46f, 0.69f), P(0.46f, 0.56f), P(0.46f, 0.43f), P(0.45f, 0.30f)),
                S(P(0.63f, 0.74f), P(0.60f, 0.63f), P(0.56f, 0.52f), P(0.50f, 0.43f))),
            new Prompt("き",
                S(P(0.34f, 0.71f), P(0.65f, 0.70f)),
                S(P(0.36f, 0.56f), P(0.64f, 0.56f)),
                S(P(0.52f, 0.82f), P(0.52f, 0.70f), P(0.52f, 0.57f), P(0.52f, 0.45f)),
                S(P(0.43f, 0.42f), P(0.48f, 0.35f), P(0.57f, 0.29f), P(0.66f, 0.30f))),
            new Prompt("く",
                S(P(0.62f, 0.75f), P(0.57f, 0.69f), P(0.52f, 0.63f), P(0.46f, 0.57f),
                    P(0.40f, 0.50f), P(0.46f, 0.43f), P(0.52f, 0.37f), P(0.57f, 0.31f), P(0.62f, 0.25f))),
            new Prompt("け",
                S(P(0.38f, 0.80f), P(0.38f, 0.67f), P(0.38f, 0.53f), P(0.38f, 0.40f), P(0.38f, 0.28f)),
                S(P(0.35f, 0.64f), P(0.65f, 0.64f)),
                S(P(0.63f, 0.78f), P(0.63f, 0.65f), P(0.63f, 0.51f), P(0.63f, 0.38f), P(0.63f, 0.29f))),
            new Prompt("こ",
                S(P(0.35f, 0.68f), P(0.50f, 0.68f), P(0.65f, 0.68f)),
                S(P(0.39f, 0.39f), P(0.47f, 0.37f), P(0.57f, 0.35f), P(0.66f, 0.35f))),
            new Prompt("さ",
                S(P(0.33f, 0.67f), P(0.49f, 0.67f), P(0.66f, 0.66f)),
                S(P(0.49f, 0.82f), P(0.49f, 0.69f), P(0.49f, 0.56f)),
                S(P(0.63f, 0.71f), P(0.60f, 0.57f), P(0.56f, 0.46f), P(0.49f, 0.38f), P(0.40f, 0.36f))),
            new Prompt("し",
                S(P(0.40f, 0.78f), P(0.40f, 0.70f), P(0.40f, 0.62f), P(0.40f, 0.54f),
                    P(0.40f, 0.46f), P(0.40f, 0.39f), P(0.41f, 0.34f), P(0.44f, 0.30f),
                    P(0.48f, 0.27f), P(0.53f, 0.25f), P(0.58f, 0.25f))),
            new Prompt("す",
                S(P(0.35f, 0.66f), P(0.50f, 0.66f), P(0.65f, 0.66f)),
                S(P(0.57f, 0.82f), P(0.56f, 0.68f), P(0.55f, 0.55f), P(0.53f, 0.47f),
                    P(0.47f, 0.42f), P(0.43f, 0.36f), P(0.48f, 0.30f), P(0.58f, 0.30f), P(0.62f, 0.35f))),
            new Prompt("せ",
                S(P(0.38f, 0.80f), P(0.38f, 0.66f), P(0.38f, 0.52f), P(0.38f, 0.39f), P(0.38f, 0.28f)),
                S(P(0.34f, 0.64f), P(0.49f, 0.64f), P(0.65f, 0.64f)),
                S(P(0.61f, 0.79f), P(0.61f, 0.66f), P(0.61f, 0.54f), P(0.61f, 0.47f), P(0.66f, 0.42f))),
            new Prompt("そ",
                S(P(0.39f, 0.76f), P(0.49f, 0.76f), P(0.61f, 0.75f), P(0.57f, 0.68f),
                    P(0.52f, 0.62f), P(0.46f, 0.57f), P(0.39f, 0.54f), P(0.62f, 0.53f),
                    P(0.59f, 0.46f), P(0.56f, 0.39f), P(0.51f, 0.33f), P(0.43f, 0.30f))),
            new Prompt("た",
                S(P(0.35f, 0.68f), P(0.50f, 0.68f), P(0.65f, 0.68f)),
                S(P(0.44f, 0.82f), P(0.44f, 0.69f), P(0.44f, 0.55f), P(0.44f, 0.42f)),
                S(P(0.39f, 0.55f), P(0.50f, 0.55f), P(0.59f, 0.55f)),
                S(P(0.62f, 0.55f), P(0.64f, 0.49f), P(0.62f, 0.43f), P(0.56f, 0.41f), P(0.50f, 0.45f))),
            new Prompt("ち",
                S(P(0.34f, 0.71f), P(0.50f, 0.71f), P(0.65f, 0.71f)),
                S(P(0.52f, 0.83f), P(0.52f, 0.70f), P(0.51f, 0.59f), P(0.49f, 0.50f),
                    P(0.44f, 0.43f), P(0.40f, 0.39f), P(0.42f, 0.34f), P(0.50f, 0.31f), P(0.60f, 0.31f))),
            new Prompt("つ",
                S(P(0.34f, 0.64f), P(0.40f, 0.68f), P(0.49f, 0.68f), P(0.58f, 0.66f),
                    P(0.64f, 0.61f), P(0.65f, 0.54f), P(0.62f, 0.45f), P(0.56f, 0.37f))),
            new Prompt("て",
                S(P(0.35f, 0.68f), P(0.50f, 0.68f), P(0.67f, 0.68f), P(0.62f, 0.61f),
                    P(0.56f, 0.54f), P(0.50f, 0.47f), P(0.48f, 0.39f), P(0.50f, 0.32f))),
            new Prompt("と",
                S(P(0.56f, 0.77f), P(0.62f, 0.71f)),
                S(P(0.43f, 0.72f), P(0.44f, 0.61f), P(0.50f, 0.54f), P(0.58f, 0.48f),
                    P(0.62f, 0.42f), P(0.61f, 0.35f), P(0.54f, 0.31f))),
            new Prompt("な",
                S(P(0.34f, 0.68f), P(0.50f, 0.68f), P(0.65f, 0.68f)),
                S(P(0.47f, 0.82f), P(0.47f, 0.68f), P(0.47f, 0.54f), P(0.47f, 0.42f)),
                S(P(0.41f, 0.55f), P(0.54f, 0.55f)),
                S(P(0.63f, 0.55f), P(0.65f, 0.49f), P(0.62f, 0.43f), P(0.56f, 0.41f), P(0.51f, 0.46f))),
            new Prompt("に",
                S(P(0.39f, 0.78f), P(0.39f, 0.66f), P(0.39f, 0.52f), P(0.39f, 0.39f), P(0.39f, 0.31f)),
                S(P(0.35f, 0.66f), P(0.49f, 0.66f)),
                S(P(0.52f, 0.43f), P(0.66f, 0.41f))),
            new Prompt("ぬ",
                S(P(0.36f, 0.75f), P(0.39f, 0.64f), P(0.42f, 0.53f), P(0.45f, 0.44f)),
                S(P(0.40f, 0.61f), P(0.47f, 0.67f), P(0.55f, 0.68f), P(0.62f, 0.64f),
                    P(0.66f, 0.57f), P(0.64f, 0.49f), P(0.60f, 0.42f), P(0.54f, 0.36f),
                    P(0.48f, 0.35f), P(0.44f, 0.40f), P(0.44f, 0.47f), P(0.50f, 0.53f),
                    P(0.58f, 0.60f), P(0.65f, 0.64f))),
            new Prompt("ね",
                S(P(0.38f, 0.78f), P(0.38f, 0.65f), P(0.38f, 0.52f), P(0.38f, 0.42f), P(0.41f, 0.37f)),
                S(P(0.39f, 0.65f), P(0.52f, 0.66f), P(0.64f, 0.65f), P(0.60f, 0.58f),
                    P(0.55f, 0.52f), P(0.50f, 0.46f), P(0.48f, 0.41f), P(0.53f, 0.36f),
                    P(0.60f, 0.37f), P(0.62f, 0.43f), P(0.57f, 0.49f), P(0.50f, 0.52f))),
            new Prompt("の",
                S(P(0.43f, 0.67f), P(0.49f, 0.72f), P(0.56f, 0.71f), P(0.62f, 0.66f),
                    P(0.64f, 0.58f), P(0.62f, 0.49f), P(0.57f, 0.41f), P(0.50f, 0.35f),
                    P(0.43f, 0.35f), P(0.38f, 0.40f), P(0.37f, 0.48f), P(0.40f, 0.55f),
                    P(0.47f, 0.60f), P(0.55f, 0.64f), P(0.62f, 0.66f))),
            new Prompt("は",
                S(P(0.38f, 0.80f), P(0.38f, 0.67f), P(0.38f, 0.54f), P(0.38f, 0.41f), P(0.38f, 0.29f)),
                S(P(0.35f, 0.64f), P(0.50f, 0.64f), P(0.65f, 0.64f)),
                S(P(0.60f, 0.79f), P(0.60f, 0.66f), P(0.60f, 0.54f), P(0.61f, 0.45f),
                    P(0.65f, 0.42f), P(0.67f, 0.47f), P(0.65f, 0.53f), P(0.59f, 0.56f), P(0.53f, 0.54f))),
            new Prompt("ひ",
                S(P(0.39f, 0.73f), P(0.41f, 0.61f), P(0.44f, 0.50f), P(0.49f, 0.42f),
                    P(0.56f, 0.39f), P(0.62f, 0.42f), P(0.65f, 0.49f), P(0.63f, 0.57f),
                    P(0.57f, 0.63f), P(0.48f, 0.65f))),
            new Prompt("ふ",
                S(P(0.43f, 0.79f), P(0.47f, 0.75f)),
                S(P(0.55f, 0.79f), P(0.59f, 0.75f)),
                S(P(0.51f, 0.68f), P(0.51f, 0.57f), P(0.54f, 0.48f), P(0.60f, 0.43f)),
                S(P(0.38f, 0.38f), P(0.44f, 0.34f), P(0.50f, 0.39f), P(0.57f, 0.43f), P(0.64f, 0.39f))),
            new Prompt("へ",
                S(P(0.35f, 0.46f), P(0.42f, 0.52f), P(0.49f, 0.59f),
                    P(0.56f, 0.65f), P(0.62f, 0.67f), P(0.68f, 0.66f))),
            new Prompt("ほ",
                S(P(0.38f, 0.80f), P(0.38f, 0.67f), P(0.38f, 0.54f), P(0.38f, 0.41f), P(0.38f, 0.29f)),
                S(P(0.35f, 0.68f), P(0.50f, 0.68f), P(0.65f, 0.68f)),
                S(P(0.35f, 0.53f), P(0.50f, 0.53f), P(0.65f, 0.53f)),
                S(P(0.61f, 0.80f), P(0.61f, 0.66f), P(0.61f, 0.54f), P(0.61f, 0.45f),
                    P(0.65f, 0.42f), P(0.67f, 0.47f), P(0.64f, 0.51f), P(0.58f, 0.50f))),
            new Prompt("ま",
                S(P(0.35f, 0.70f), P(0.50f, 0.70f), P(0.65f, 0.70f)),
                S(P(0.35f, 0.56f), P(0.50f, 0.56f), P(0.65f, 0.56f)),
                S(P(0.52f, 0.82f), P(0.52f, 0.68f), P(0.52f, 0.54f), P(0.52f, 0.44f),
                    P(0.56f, 0.37f), P(0.62f, 0.36f), P(0.65f, 0.41f), P(0.61f, 0.46f), P(0.54f, 0.47f))),
            new Prompt("み",
                S(P(0.36f, 0.68f), P(0.50f, 0.68f), P(0.62f, 0.68f), P(0.56f, 0.62f),
                    P(0.48f, 0.57f), P(0.41f, 0.52f)),
                S(P(0.39f, 0.43f), P(0.46f, 0.38f), P(0.54f, 0.39f), P(0.61f, 0.43f),
                    P(0.62f, 0.37f), P(0.59f, 0.31f), P(0.53f, 0.29f))),
            new Prompt("む",
                S(P(0.43f, 0.81f), P(0.43f, 0.68f), P(0.43f, 0.55f), P(0.43f, 0.45f)),
                S(P(0.34f, 0.64f), P(0.50f, 0.64f), P(0.65f, 0.64f)),
                S(P(0.57f, 0.58f), P(0.63f, 0.54f), P(0.65f, 0.48f), P(0.62f, 0.42f),
                    P(0.56f, 0.40f), P(0.50f, 0.44f), P(0.49f, 0.50f), P(0.54f, 0.54f),
                    P(0.62f, 0.54f), P(0.66f, 0.50f))),
            new Prompt("め",
                S(P(0.38f, 0.75f), P(0.44f, 0.65f), P(0.50f, 0.55f), P(0.56f, 0.45f), P(0.63f, 0.37f)),
                S(P(0.42f, 0.57f), P(0.48f, 0.64f), P(0.56f, 0.66f), P(0.62f, 0.61f),
                    P(0.64f, 0.53f), P(0.61f, 0.45f), P(0.56f, 0.38f), P(0.49f, 0.36f),
                    P(0.43f, 0.40f), P(0.43f, 0.47f), P(0.50f, 0.52f), P(0.58f, 0.57f), P(0.64f, 0.61f))),
            new Prompt("も",
                S(P(0.35f, 0.70f), P(0.50f, 0.70f), P(0.65f, 0.70f)),
                S(P(0.35f, 0.56f), P(0.50f, 0.56f), P(0.65f, 0.56f)),
                S(P(0.52f, 0.82f), P(0.52f, 0.68f), P(0.52f, 0.54f), P(0.52f, 0.43f),
                    P(0.55f, 0.36f), P(0.62f, 0.35f), P(0.66f, 0.39f))),
            new Prompt("や",
                S(P(0.38f, 0.72f), P(0.44f, 0.66f)),
                S(P(0.44f, 0.80f), P(0.48f, 0.68f), P(0.52f, 0.56f), P(0.56f, 0.44f)),
                S(P(0.64f, 0.76f), P(0.62f, 0.65f), P(0.62f, 0.53f), P(0.64f, 0.46f), P(0.68f, 0.50f))),
            new Prompt("ゆ",
                S(P(0.38f, 0.76f), P(0.38f, 0.64f), P(0.38f, 0.53f), P(0.40f, 0.45f)),
                S(P(0.42f, 0.65f), P(0.49f, 0.69f), P(0.57f, 0.68f), P(0.62f, 0.63f),
                    P(0.62f, 0.56f), P(0.59f, 0.49f), P(0.54f, 0.45f), P(0.49f, 0.48f),
                    P(0.51f, 0.55f), P(0.58f, 0.61f), P(0.67f, 0.62f))),
            new Prompt("よ",
                S(P(0.51f, 0.80f), P(0.51f, 0.67f), P(0.51f, 0.54f), P(0.51f, 0.42f)),
                S(P(0.35f, 0.65f), P(0.50f, 0.65f), P(0.62f, 0.65f)),
                S(P(0.51f, 0.42f), P(0.57f, 0.36f), P(0.65f, 0.36f))),
            new Prompt("ら",
                S(P(0.50f, 0.79f), P(0.57f, 0.75f)),
                S(P(0.40f, 0.63f), P(0.48f, 0.65f), P(0.57f, 0.63f), P(0.63f, 0.58f),
                    P(0.64f, 0.51f), P(0.60f, 0.44f), P(0.53f, 0.39f), P(0.43f, 0.38f))),
            new Prompt("り",
                S(P(0.40f, 0.76f), P(0.40f, 0.65f), P(0.40f, 0.54f), P(0.43f, 0.47f)),
                S(P(0.61f, 0.80f), P(0.61f, 0.67f), P(0.61f, 0.54f), P(0.59f, 0.43f), P(0.52f, 0.34f))),
            new Prompt("る",
                S(P(0.40f, 0.70f), P(0.50f, 0.70f), P(0.60f, 0.70f), P(0.56f, 0.62f),
                    P(0.50f, 0.56f), P(0.45f, 0.50f), P(0.47f, 0.43f), P(0.54f, 0.42f),
                    P(0.61f, 0.45f), P(0.62f, 0.39f), P(0.57f, 0.33f), P(0.48f, 0.30f))),
            new Prompt("れ",
                S(P(0.38f, 0.80f), P(0.38f, 0.67f), P(0.38f, 0.54f), P(0.38f, 0.42f), P(0.41f, 0.37f)),
                S(P(0.42f, 0.64f), P(0.53f, 0.68f), P(0.63f, 0.65f), P(0.63f, 0.57f),
                    P(0.58f, 0.49f), P(0.53f, 0.42f), P(0.56f, 0.36f), P(0.63f, 0.34f), P(0.67f, 0.39f))),
            new Prompt("ろ",
                S(P(0.39f, 0.70f), P(0.50f, 0.70f), P(0.62f, 0.70f), P(0.62f, 0.58f),
                    P(0.56f, 0.52f), P(0.49f, 0.46f), P(0.44f, 0.39f), P(0.48f, 0.32f),
                    P(0.57f, 0.31f), P(0.63f, 0.36f))),
            new Prompt("わ",
                S(P(0.38f, 0.79f), P(0.38f, 0.66f), P(0.38f, 0.53f), P(0.38f, 0.42f), P(0.41f, 0.37f)),
                S(P(0.42f, 0.65f), P(0.52f, 0.69f), P(0.61f, 0.65f), P(0.64f, 0.57f),
                    P(0.62f, 0.49f), P(0.57f, 0.42f), P(0.50f, 0.38f), P(0.45f, 0.42f),
                    P(0.45f, 0.49f), P(0.52f, 0.55f), P(0.62f, 0.61f))),
            new Prompt("を",
                S(P(0.37f, 0.69f), P(0.50f, 0.69f), P(0.64f, 0.69f)),
                S(P(0.40f, 0.57f), P(0.52f, 0.57f), P(0.64f, 0.57f)),
                S(P(0.59f, 0.78f), P(0.56f, 0.67f), P(0.53f, 0.56f), P(0.47f, 0.48f),
                    P(0.42f, 0.40f), P(0.44f, 0.34f), P(0.52f, 0.32f), P(0.61f, 0.34f))),
            new Prompt("ん",
                S(P(0.36f, 0.51f), P(0.42f, 0.61f), P(0.47f, 0.67f), P(0.52f, 0.66f),
                    P(0.56f, 0.60f), P(0.59f, 0.51f), P(0.61f, 0.41f), P(0.65f, 0.36f))),
            new Prompt("ノ",
                S(P(0.62f, 0.78f), P(0.59f, 0.71f), P(0.56f, 0.64f), P(0.53f, 0.57f),
                    P(0.49f, 0.49f), P(0.45f, 0.39f), P(0.40f, 0.28f))),
            new Prompt("1",
                S(P(0.43f, 0.64f), P(0.48f, 0.70f), P(0.54f, 0.76f), P(0.54f, 0.68f),
                    P(0.54f, 0.60f), P(0.54f, 0.52f), P(0.54f, 0.44f), P(0.54f, 0.36f), P(0.54f, 0.25f))),
            new Prompt("2",
                S(P(0.36f, 0.65f), P(0.37f, 0.70f), P(0.39f, 0.74f), P(0.42f, 0.76f),
                    P(0.48f, 0.77f), P(0.55f, 0.77f), P(0.60f, 0.75f), P(0.63f, 0.71f),
                    P(0.65f, 0.66f), P(0.64f, 0.61f), P(0.60f, 0.56f), P(0.55f, 0.51f),
                    P(0.50f, 0.46f), P(0.45f, 0.40f), P(0.40f, 0.35f), P(0.36f, 0.30f),
                    P(0.43f, 0.29f), P(0.51f, 0.29f), P(0.59f, 0.29f), P(0.66f, 0.29f))),
            new Prompt("3",
                S(P(0.38f, 0.73f), P(0.43f, 0.75f), P(0.49f, 0.76f), P(0.55f, 0.75f),
                    P(0.60f, 0.72f), P(0.63f, 0.68f), P(0.65f, 0.64f), P(0.64f, 0.60f),
                    P(0.61f, 0.57f), P(0.57f, 0.55f), P(0.52f, 0.54f), P(0.47f, 0.54f),
                    P(0.53f, 0.53f), P(0.58f, 0.51f), P(0.62f, 0.48f), P(0.65f, 0.44f),
                    P(0.66f, 0.40f), P(0.65f, 0.36f), P(0.62f, 0.32f), P(0.57f, 0.29f),
                    P(0.51f, 0.27f), P(0.44f, 0.28f), P(0.37f, 0.31f))),
        };
    }

    private static readonly Color Dark = new Color(0.25f, 0.2f, 0.18f);
    private static readonly Color Guide = new Color(0.28f, 0.55f, 0.76f, 0.68f);
    private static readonly Color Retry = new Color(0.82f, 0.38f, 0.18f);
    private static readonly Color Success = new Color(0.18f, 0.55f, 0.3f);

    private readonly Settings settings;
    private readonly List<Vector2> guideSamples = new List<Vector2>();
    private readonly List<Prompt> selectedPrompts = new List<Prompt>();
    private bool[] coveredSamples = Array.Empty<bool>();
    private RectTransform board;
    private RectTransform contentRoot;
    private TMP_Text progressLabel;
    private TMP_Text feedbackLabel;
    private int completedCount;
    private int currentStrokeIndex;
    private Vector2 currentStrokeStart;
    private Vector2 currentStrokeEnd;
    private bool traceStartedAtStart;
    private float guideWidth;
    private float tolerance;

    public TracingGame(Settings settings, MiniGameArt art) : base(art)
    {
        this.settings = settings;
    }

    public override string Title => "なぞり書き";
    public override string Instruction => "ガイドの上を、ゆびでなぞろう！";
    public override float TimeLimit => settings.timeLimit;
    public override string[] HowToSteps => new[]
    {
        "① 緑の丸から始めて、選ばれた文字を筆順どおりになぞる",
        $"② オレンジの丸まで1画ずつ{Mathf.RoundToInt(Mathf.Clamp01(settings.requiredCoverage) * 100f)}%以上なぞる",
        "③ うまくなぞれなかった画は、もう一度なぞろう",
    };
    public override string Tip => "あわてずに、線のはじからゆっくりたどってみよう。";

    public override MiniGameEffect EffectFor(MiniGameRank rank) => settings.effects.Get(rank);

    public override string ResultMessage(MiniGameRank rank)
    {
        switch (rank)
        {
            case MiniGameRank.大成功: return "すらすらなぞれたね！";
            case MiniGameRank.成功: return "いい調子！よくがんばったね";
            default: return "線をよく見て、もう一度やってみよう";
        }
    }

    public override void BuildIntroArt(RectTransform area)
    {
        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.72f));
        MiniGameUIKit.MakeLabel("Sample", area, "あ　き　し　く　ノ　1　2　3", 42, Dark,
            new Vector2(0.05f, 0.35f), new Vector2(0.95f, 0.65f));
        MiniGameUIKit.MakeLabel("SampleCaption", area, "ガイドの上をなぞってみよう", 22, Dark,
            new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.34f));
    }

    protected override void Build(RectTransform area)
    {
        completedCount = 0;
        currentStrokeIndex = 0;
        guideSamples.Clear();
        selectedPrompts.Clear();

        if (!ValidatePrompts())
        {
            Finish(MiniGameRank.失敗);
            return;
        }

        SelectPrompts();
        MiniGameUIKit.MakeBackdrop("Backdrop", area, art.roomBackground, Color.white);
        MiniGameUIKit.MakeImage("Veil", area, Vector2.zero, Vector2.one, new Color(0.99f, 0.96f, 0.88f, 0.76f));

        progressLabel = MiniGameUIKit.MakeLabel("Progress", area, "", 22, Dark,
            new Vector2(0.02f, 0.83f), new Vector2(0.35f, 0.98f), TextAlignmentOptions.Left);
        feedbackLabel = MiniGameUIKit.MakeLabel("Feedback", area, "ガイドの上をなぞろう", 22, Dark,
            new Vector2(0.35f, 0.83f), new Vector2(0.98f, 0.98f), TextAlignmentOptions.Right);

        var boardImage = MiniGameUIKit.MakeImage("TraceBoard", area,
            new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.81f), new Color(1f, 1f, 1f, 0.82f));
        board = boardImage.rectTransform;
        contentRoot = MiniGameUIKit.MakeRect("TraceContent", board, Vector2.zero, Vector2.one);

        guideWidth = Mathf.Max(8f, board.rect.height * settings.guideWidthRatio);
        tolerance = guideWidth * Mathf.Max(0.1f, settings.toleranceInGuideWidths);
        UpdatePrompt();

        var input = MiniGameUIKit.MakeImage("TraceInput", board, Vector2.zero, Vector2.one,
            new Color(1f, 1f, 1f, 0.01f), true);
        input.transform.SetAsLastSibling();
        input.gameObject.AddComponent<TracingInputRelay>()
            .Initialize(board, OnTraceBegin, OnTraceSegment, OnTraceEnd);

        UpdateProgress();
    }

    protected override void OnTick(float dt) { }

    protected override void OnTimeUp()
    {
        Finish(GetProgressRank());
    }

    private bool ValidatePrompts()
    {
        if (settings.prompts == null || settings.prompts.Count == 0)
        {
            Debug.LogError("[TracingGame] 出題リストが空です。Inspector の prompts に問題を設定してください。");
            return false;
        }

        if (settings.questionsPerGame < 1 || settings.prompts.Count < settings.questionsPerGame)
        {
            Debug.LogError("[TracingGame] questionsPerGame は1以上、出題候補数以下にしてください。");
            return false;
        }

        var characters = new HashSet<string>();
        foreach (var prompt in settings.prompts)
        {
            if (prompt == null || string.IsNullOrWhiteSpace(prompt.character) ||
                prompt.strokes == null || prompt.strokes.Count == 0)
            {
                Debug.LogError("[TracingGame] 各問題には文字と1画以上のガイド線が必要です。");
                return false;
            }

            if (!characters.Add(prompt.character))
            {
                Debug.LogError($"[TracingGame] 出題候補に「{prompt.character}」が重複しています。");
                return false;
            }

            foreach (var stroke in prompt.strokes)
            {
                if (stroke == null || stroke.guidePoints == null || stroke.guidePoints.Count < 2)
                {
                    Debug.LogError($"[TracingGame] 「{prompt.character}」の各画には2点以上のガイド点が必要です。");
                    return false;
                }

                foreach (var point in stroke.guidePoints)
                {
                    if (point.x < 0f || point.x > 1f || point.y < 0f || point.y > 1f)
                    {
                        Debug.LogError($"[TracingGame] 「{prompt.character}」のガイド点は0〜1の範囲にしてください。");
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private void SelectPrompts()
    {
        var candidates = new List<Prompt>(settings.prompts);
        for (int i = 0; i < settings.questionsPerGame; i++)
        {
            int swapIndex = UnityEngine.Random.Range(i, candidates.Count);
            Prompt candidate = candidates[i];
            candidates[i] = candidates[swapIndex];
            candidates[swapIndex] = candidate;
            selectedPrompts.Add(candidates[i]);
        }
    }

    private void UpdatePrompt()
    {
        MiniGameUIKit.ClearChildren(contentRoot);
        guideSamples.Clear();

        var prompt = selectedPrompts[completedCount];
        var stroke = prompt.strokes[currentStrokeIndex];
        var promptLabel = MiniGameUIKit.MakeLabel("Prompt", contentRoot, prompt.character,
            board.rect.height * 0.62f, new Color(0.35f, 0.4f, 0.45f, 0.2f),
            new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.98f));
        promptLabel.outlineWidth = 0.04f;
        promptLabel.outlineColor = new Color32(255, 255, 255, 100);

        var controlPoints = new List<Vector2>(stroke.guidePoints.Count);
        foreach (var point in stroke.guidePoints)
            controlPoints.Add(NormalizedToLocal(point));
        var points = SmoothStroke(controlPoints);

        for (int i = 0; i < points.Count - 1; i++)
        {
            DrawGuideSegment(i, points[i], points[i + 1]);
            AddGuideSamples(points[i], points[i + 1]);
        }

        currentStrokeStart = points[0];
        currentStrokeEnd = points[points.Count - 1];
        AddMarker("Start", points[0], new Color(0.2f, 0.65f, 0.35f));
        AddMarker("End", points[points.Count - 1], new Color(0.85f, 0.45f, 0.2f));
        coveredSamples = new bool[guideSamples.Count];
        UpdateProgress();
        feedbackLabel.text = "ガイドの上をなぞろう";
        feedbackLabel.color = Dark;
    }

    private static List<Vector2> SmoothStroke(IReadOnlyList<Vector2> controlPoints)
    {
        if (controlPoints.Count < 3)
            return new List<Vector2>(controlPoints);

        var points = new List<Vector2>((controlPoints.Count - 1) * CurveSubdivisions + 1)
        {
            controlPoints[0]
        };

        for (int i = 0; i < controlPoints.Count - 1; i++)
        {
            Vector2 p0 = controlPoints[Mathf.Max(0, i - 1)];
            Vector2 p1 = controlPoints[i];
            Vector2 p2 = controlPoints[i + 1];
            Vector2 p3 = controlPoints[Mathf.Min(controlPoints.Count - 1, i + 2)];

            for (int step = 1; step <= CurveSubdivisions; step++)
            {
                float t = step / (float)CurveSubdivisions;
                float t2 = t * t;
                float t3 = t2 * t;
                points.Add(0.5f * (
                    2f * p1 +
                    (-p0 + p2) * t +
                    (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                    (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }

        return points;
    }

    private Vector2 NormalizedToLocal(Vector2 point)
    {
        return new Vector2((point.x - 0.5f) * board.rect.width, (point.y - 0.5f) * board.rect.height);
    }

    private void DrawGuideSegment(int index, Vector2 start, Vector2 end)
    {
        var delta = end - start;
        var rect = MiniGameUIKit.MakeCenterRect($"Guide_{index}", contentRoot, new Vector2(0.5f, 0.5f),
            new Vector2(delta.magnitude + guideWidth, guideWidth));
        rect.anchoredPosition = (start + end) * 0.5f;
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Guide;
        image.raycastTarget = false;
    }

    private void AddMarker(string name, Vector2 position, Color color)
    {
        var rect = MiniGameUIKit.MakeCenterRect(name, contentRoot, new Vector2(0.5f, 0.5f),
            Vector2.one * guideWidth * 1.5f);
        rect.anchoredPosition = position;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void AddGuideSamples(Vector2 start, Vector2 end)
    {
        float distance = Vector2.Distance(start, end);
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(2f, guideWidth * 0.35f)));
        for (int i = guideSamples.Count == 0 ? 0 : 1; i <= steps; i++)
            guideSamples.Add(Vector2.Lerp(start, end, i / (float)steps));
    }

    private void OnTraceBegin(Vector2 point)
    {
        Array.Clear(coveredSamples, 0, coveredSamples.Length);
        traceStartedAtStart = Vector2.Distance(point, currentStrokeStart) <= tolerance * 1.5f;
        if (!traceStartedAtStart)
        {
            feedbackLabel.text = "みどりの丸からスタートしてね";
            feedbackLabel.color = Retry;
            return;
        }

        MarkSamples(point, point);
        feedbackLabel.text = "そのまま線の上をたどってね";
        feedbackLabel.color = Dark;
    }

    private void OnTraceSegment(Vector2 start, Vector2 end)
    {
        if (!traceStartedAtStart) return;
        MarkSamples(start, end);
    }

    private void OnTraceEnd(Vector2 point)
    {
        if (!traceStartedAtStart) return;
        traceStartedAtStart = false;

        int covered = 0;
        foreach (bool sampleCovered in coveredSamples)
            if (sampleCovered) covered++;

        float coverage = coveredSamples.Length == 0 ? 0f : covered / (float)coveredSamples.Length;
        bool reachedEnd = Vector2.Distance(point, currentStrokeEnd) <= tolerance * 1.5f;
        if (reachedEnd && coverage >= Mathf.Clamp01(settings.requiredCoverage))
        {
            var prompt = selectedPrompts[completedCount];
            currentStrokeIndex++;
            bool promptCompleted = currentStrokeIndex >= prompt.strokes.Count;
            if (promptCompleted)
            {
                completedCount++;
                currentStrokeIndex = 0;
            }

            if (completedCount >= selectedPrompts.Count)
            {
                Finish(GetProgressRank());
                return;
            }

            UpdatePrompt();
            feedbackLabel.text = promptCompleted ? "できた！つぎの文字へ" : "できた！つぎの画へ";
            feedbackLabel.color = Success;
        }
        else
        {
            feedbackLabel.text = reachedEnd
                ? "もう一度、ガイドにそってなぞろう"
                : "オレンジの丸までなぞってね";
            feedbackLabel.color = Retry;
        }

        UpdateProgress();
    }

    private void MarkSamples(Vector2 segmentStart, Vector2 segmentEnd)
    {
        for (int i = 0; i < guideSamples.Count; i++)
        {
            if (!coveredSamples[i] && DistanceToSegment(guideSamples[i], segmentStart, segmentEnd) <= tolerance)
                coveredSamples[i] = true;
        }
    }

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon) return Vector2.Distance(point, start);
        float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
        return Vector2.Distance(point, start + segment * t);
    }

    private void UpdateProgress()
    {
        if (progressLabel != null && completedCount < selectedPrompts.Count)
        {
            var prompt = selectedPrompts[completedCount];
            progressLabel.text =
                $"問題 {completedCount + 1}/{selectedPrompts.Count}　画 {currentStrokeIndex + 1}/{prompt.strokes.Count}";
        }
    }

    private MiniGameRank GetProgressRank()
    {
        int requiredForSuccess = Mathf.CeilToInt(selectedPrompts.Count * 0.5f);
        if (completedCount < requiredForSuccess) return MiniGameRank.失敗;
        if (completedCount == selectedPrompts.Count && Remaining >= settings.greatRemainingSeconds)
            return MiniGameRank.大成功;
        return MiniGameRank.成功;
    }
}

public sealed class TracingInputRelay : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private RectTransform board;
    private Action<Vector2> onBegin;
    private Action<Vector2, Vector2> onSegment;
    private Action<Vector2> onEnd;
    private int activePointerId = int.MinValue;
    private Vector2 lastPoint;

    public void Initialize(RectTransform targetBoard, Action<Vector2> begin,
        Action<Vector2, Vector2> segment, Action<Vector2> end)
    {
        board = targetBoard;
        onBegin = begin;
        onSegment = segment;
        onEnd = end;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != int.MinValue) return;
        if (!TryGetLocalPoint(eventData, out lastPoint)) return;
        activePointerId = eventData.pointerId;
        onBegin?.Invoke(lastPoint);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId || !TryGetLocalPoint(eventData, out var point)) return;
        onSegment?.Invoke(lastPoint, point);
        lastPoint = point;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;
        Vector2 endPoint = lastPoint;
        if (TryGetLocalPoint(eventData, out var point))
        {
            onSegment?.Invoke(lastPoint, point);
            endPoint = point;
        }
        activePointerId = int.MinValue;
        onEnd?.Invoke(endPoint);
    }

    private bool TryGetLocalPoint(PointerEventData eventData, out Vector2 point)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            board, eventData.position, eventData.pressEventCamera, out point);
    }

    private void OnDisable()
    {
        activePointerId = int.MinValue;
    }
}
