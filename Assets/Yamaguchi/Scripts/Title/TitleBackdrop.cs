using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// タイトル画面の背景。開くたびに季節（春・夏・秋・冬）を変えて、既存のドット絵だけで
/// 「雲が流れる・電車が通る・木の葉（花びら・雪）が舞う」動きを付ける。
/// backImage（街の絵の Image）に付ける。動かす部品は実行時に backImage の直後へ作る（メニューより奥）。
/// 位置は元の絵（360×200 ドット）の座標で持ち、ドットの升目にそろえて動かす（にじみ防止）。
/// </summary>
[RequireComponent(typeof(Image))]
public class TitleBackdrop : MonoBehaviour
{
    [System.Serializable]
    public class SeasonLook
    {
        [Tooltip("季節（ログ・確認用の名前。順番は自由）")]
        public Season season;

        [Tooltip("街の絵（Season/Town/〇〇_town）。")]
        public Sprite town;

        [Tooltip("雲の絵（Season/Cloud/cloud_〇〇）。")]
        public Sprite cloud;

        [Tooltip("舞うもの（秋＝木の葉3色 / 春＝花びら / 冬＝雪 / 夏＝空にしてよい）。この中からランダムに選ぶ。")]
        public Sprite[] particles;

        [Tooltip("舞うものの数。0なら出さない。")]
        [Min(0)] public int particleCount = 28;

        [Tooltip("落ちる速さ（元の絵の ドット/秒）の最小・最大。")]
        public Vector2 fallSpeed = new Vector2(14f, 26f);

        [Tooltip("横風の強さ（ドット/秒）。向きは開くたびにランダム。")]
        public float wind = 10f;

        [Tooltip("左右にゆらゆらする幅（ドット）。")]
        public float sway = 5f;
    }

    private const string LastSeasonKey = "TitleBackdrop.LastSeasonIndex";

    [Header("季節ごとの絵")]
    [Tooltip("季節ごとの絵と舞うものの設定。開くたびに、前回とは別のものをランダムに選ぶ。")]
    [SerializeField] private SeasonLook[] looks;

    [Header("電車")]
    [Tooltip("電車の絵（Season/Town/train）。")]
    [SerializeField] private Sprite trainSprite;

    [Tooltip("線路の高さ。街の絵の上から何ドット目に電車の底を合わせるか（Autumn_town では 40 の線）。")]
    [SerializeField] private float railRowFromTop = 40f;

    [Tooltip("電車の速さ（ドット/秒）の最小・最大。")]
    [SerializeField] private Vector2 trainSpeed = new Vector2(45f, 90f);

    [Tooltip("次の電車が来るまでの待ち時間（秒）の最小・最大。")]
    [SerializeField] private Vector2 trainInterval = new Vector2(5f, 12f);

    [Tooltip("最初の電車が来るまでの待ち時間（秒）の最小・最大。")]
    [SerializeField] private Vector2 firstTrainDelay = new Vector2(0.4f, 1.5f);

    [Tooltip("2両になる確率。")]
    [Range(0f, 1f)] [SerializeField] private float twoCarChance = 0.4f;

    [Header("雲")]
    [Tooltip("雲の数の最小・最大。")]
    [SerializeField] private Vector2Int cloudCount = new Vector2Int(3, 5);

    [Tooltip("雲が流れる速さ（ドット/秒）の最小・最大。")]
    [SerializeField] private Vector2 cloudSpeed = new Vector2(2f, 6f);

    [Tooltip("雲を出す高さ（上から何ドット目に雲の上端が来るか）の最小・最大。街の絵の空は上から約27ドット。")]
    [SerializeField] private Vector2 cloudTop = new Vector2(1f, 15f);

    [Header("見た目")]
    [Tooltip("電車・雲・舞うものの色。backImage の色（暗め）に合わせる。")]
    [SerializeField] private bool useBackImageTint = true;

    // ---- 実行時 ----

    private class Item
    {
        public RectTransform rt;
        public Image img;
        public Vector2 size;     // 元の絵のドット数
        public float x, y;       // 中心の x / 上端の y（元の絵の座標）
        public float speed;      // 雲・電車: 横の速さ(符号つき) / 舞うもの: 落ちる速さ
        public float baseX;      // 舞うもの: ゆれる前の x
        public float phase, freq;
    }

    private Image backImage;
    private RectTransform container;
    private SeasonLook look;
    private Vector2 sourceSize = new Vector2(360f, 200f);
    private Vector2 lastContainerSize;

    private readonly List<Item> clouds = new List<Item>();
    private readonly List<Item> cars = new List<Item>();
    private readonly List<Item> particles = new List<Item>();

    private float trainTimer;
    private int trainDir;
    private float trainHeadX;
    private float trainCarWidth;
    private bool trainRunning;
    private float windDir;
    private float time;

    private void Start()
    {
        backImage = GetComponent<Image>();
        if (looks == null || looks.Length == 0)
        {
            Debug.LogWarning("[TitleBackdrop] 季節の設定（looks）が空です。", this);
            return;
        }

        int index = PickSeasonIndex();
        look = looks[index];
        if (look.town != null)
        {
            backImage.sprite = look.town;
            sourceSize = new Vector2(look.town.rect.width, look.town.rect.height);
        }

        BuildContainer();
        BuildClouds();
        BuildTrain();
        BuildParticles();
        RefreshSizes();
        trainTimer = Random.Range(firstTrainDelay.x, firstTrainDelay.y);
    }

    private void OnDestroy()
    {
        if (container != null) Destroy(container.gameObject);
    }

    private void Update()
    {
        if (container == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        time += dt;

        var size = container.rect.size;
        if (size != lastContainerSize) RefreshSizes();

        UpdateClouds(dt);
        UpdateTrain(dt);
        UpdateParticles(dt);
    }

    // ---- 季節 ----

    private int PickSeasonIndex()
    {
        int n = looks.Length;
        if (n <= 1) return 0;
        int last = PlayerPrefs.GetInt(LastSeasonKey, -1);
        int index;
        do { index = Random.Range(0, n); } while (index == last);   // 前回と同じ季節は続けて出さない
        PlayerPrefs.SetInt(LastSeasonKey, index);
        PlayerPrefs.Save();
        return index;
    }

    // ---- 部品づくり ----

    private void BuildContainer()
    {
        var go = new GameObject("BackdropFX", typeof(RectTransform));
        container = (RectTransform)go.transform;
        container.SetParent(transform.parent, false);
        container.SetSiblingIndex(transform.GetSiblingIndex() + 1);   // backImage の直後＝文字・メニューより奥
        container.anchorMin = Vector2.zero;
        container.anchorMax = Vector2.one;
        container.offsetMin = Vector2.zero;
        container.offsetMax = Vector2.zero;
        container.localScale = Vector3.one;
    }

    private Item CreateItem(string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(container, false);
        rt.pivot = new Vector2(0.5f, 1f);   // 中心の x・上端の y で置く（左右反転しても位置がずれない）

        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;          // ボタンを邪魔しない
        img.preserveAspect = false;

        return new Item
        {
            rt = rt,
            img = img,
            size = sprite != null ? new Vector2(sprite.rect.width, sprite.rect.height) : Vector2.one,
        };
    }

    private Color TintFor(float strength)
    {
        if (!useBackImageTint || backImage == null) return Color.white;
        return Color.Lerp(Color.white, backImage.color, strength);
    }

    private void BuildClouds()
    {
        if (look.cloud == null) return;
        int n = Random.Range(cloudCount.x, cloudCount.y + 1);
        for (int i = 0; i < n; i++)
        {
            var c = CreateItem("Cloud", look.cloud, TintFor(1f));
            c.x = Random.Range(0f, sourceSize.x);
            c.y = Random.Range(cloudTop.x, cloudTop.y);
            c.speed = Random.Range(cloudSpeed.x, cloudSpeed.y);
            clouds.Add(c);
        }
    }

    private void BuildTrain()
    {
        if (trainSprite == null) return;
        // 最大2両ぶんの Image を用意しておき、通るたびに両数を決めて使う
        for (int i = 0; i < 2; i++)
        {
            var car = CreateItem("TrainCar" + i, trainSprite, TintFor(1f));
            car.img.enabled = false;
            cars.Add(car);
        }
        trainCarWidth = cars[0].size.x;
    }

    private void BuildParticles()
    {
        if (look.particles == null || look.particles.Length == 0 || look.particleCount <= 0) return;
        windDir = Random.value < 0.5f ? -1f : 1f;
        for (int i = 0; i < look.particleCount; i++)
        {
            var sprite = look.particles[Random.Range(0, look.particles.Length)];
            if (sprite == null) continue;
            var p = CreateItem("Particle", sprite, TintFor(0.3f));
            bool big = Random.value < 0.3f;
            p.size = big ? new Vector2(4f, 4f) : new Vector2(3f, 3f);   // 元の絵は2×2ドット。見やすいよう少し大きく
            p.speed = Random.Range(look.fallSpeed.x, look.fallSpeed.y) * (big ? 1.25f : 1f);
            p.phase = Random.Range(0f, Mathf.PI * 2f);
            p.freq = Random.Range(0.6f, 1.6f);
            p.baseX = Random.Range(0f, sourceSize.x);
            p.y = Random.Range(0f, sourceSize.y);   // 最初から画面全体に散らしておく
            particles.Add(p);
        }
    }

    // ---- 大きさ（画面サイズが変わったときだけ） ----

    private void RefreshSizes()
    {
        lastContainerSize = container.rect.size;
        var scale = new Vector2(lastContainerSize.x / sourceSize.x, lastContainerSize.y / sourceSize.y);
        foreach (var it in clouds) it.rt.sizeDelta = Vector2.Scale(it.size, scale);
        foreach (var it in cars) it.rt.sizeDelta = Vector2.Scale(it.size, scale);
        foreach (var it in particles) it.rt.sizeDelta = Vector2.Scale(it.size, scale);
    }

    /// 元の絵の座標（中心x・上端y）に置く。ドットの升目にそろえる。
    private void Place(Item it, float x, float y)
    {
        x = Mathf.Round(x);
        y = Mathf.Round(y);
        var a = new Vector2(x / sourceSize.x, 1f - y / sourceSize.y);
        it.rt.anchorMin = a;
        it.rt.anchorMax = a;
        it.rt.anchoredPosition = Vector2.zero;
    }

    // ---- 動き ----

    private void UpdateClouds(float dt)
    {
        foreach (var c in clouds)
        {
            c.x += c.speed * dt;
            float half = c.size.x * 0.5f;
            if (c.x - half > sourceSize.x)
            {
                c.x = -half;                                        // 右へ抜けたら左から出す
                c.y = Random.Range(cloudTop.x, cloudTop.y);
                c.speed = Random.Range(cloudSpeed.x, cloudSpeed.y);
            }
            Place(c, c.x, c.y);
        }
    }

    private void UpdateTrain(float dt)
    {
        if (cars.Count == 0) return;

        if (!trainRunning)
        {
            trainTimer -= dt;
            if (trainTimer <= 0f) StartTrain();
            return;
        }

        trainHeadX += trainDir * trainSpeedNow * dt;

        int carsInUse = activeCars;
        float top = railRowFromTop - cars[0].size.y;
        for (int i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            bool used = i < carsInUse;
            if (car.img.enabled != used) car.img.enabled = used;
            if (!used) continue;
            Place(car, trainHeadX - trainDir * i * trainCarWidth, top);
        }

        float tail = trainHeadX - trainDir * (carsInUse - 1) * trainCarWidth;
        bool gone = trainDir > 0 ? tail - trainCarWidth * 0.5f > sourceSize.x : tail + trainCarWidth * 0.5f < 0f;
        if (gone)
        {
            trainRunning = false;
            foreach (var car in cars) car.img.enabled = false;
            trainTimer = Random.Range(trainInterval.x, trainInterval.y);
        }
    }

    private float trainSpeedNow;
    private int activeCars = 1;

    private void StartTrain()
    {
        trainRunning = true;
        trainDir = Random.value < 0.5f ? -1 : 1;
        activeCars = Random.value < twoCarChance ? 2 : 1;
        trainSpeedNow = Random.Range(trainSpeed.x, trainSpeed.y);
        trainHeadX = trainDir > 0 ? -trainCarWidth * 0.5f : sourceSize.x + trainCarWidth * 0.5f;

        foreach (var car in cars)
            car.rt.localScale = new Vector3(trainDir, 1f, 1f);   // 左へ走るときは絵を左右反転
    }

    private void UpdateParticles(float dt)
    {
        foreach (var p in particles)
        {
            p.y += p.speed * dt;
            p.baseX += windDir * look.wind * dt;

            if (p.y > sourceSize.y + 2f)
            {
                p.y = -p.size.y - Random.Range(0f, 20f);
                p.baseX = Random.Range(0f, sourceSize.x);
            }
            float wrap = sourceSize.x + 12f;
            if (p.baseX > sourceSize.x + 6f) p.baseX -= wrap;
            else if (p.baseX < -6f) p.baseX += wrap;

            float x = p.baseX + Mathf.Sin(time * p.freq + p.phase) * look.sway;
            Place(p, x, p.y);
        }
    }

    [ContextMenu("テスト：背景を選び直す（再生中）")]
    private void ReselectForTest()
    {
        if (!Application.isPlaying) return;
        if (container != null) Destroy(container.gameObject);
        clouds.Clear(); cars.Clear(); particles.Clear();
        trainRunning = false;
        Start();
    }
}
