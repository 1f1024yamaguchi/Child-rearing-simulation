---
title: Antigravity 用プロンプト（LifeRecorder＝毎月の記録とできごとの記録／親の平均／振り返り画面／育成記録）
updated: 2026-11-25
status: 依頼前
related: [docs/design/review-records.md, docs/design/result-scene.md, docs/design/title-screen.md, docs/team/antigravity-result-scene.md, docs/team/request-maruyama-event-notify.md, docs/decisions/0036-review-records-and-family-ending.md, docs/decisions/0045-life-recorder-extensible-records.md]
---

# Antigravity 用プロンプト（LifeRecorder／親の平均／振り返り画面／育成記録）

> **3行まとめ**
> 1. プレイ中に **毎月の値（成長グラフの元）** と **できごと（イベント・特性・昇進など）** を貯める `LifeRecorder` を作る。仕様は [review-records.md](../design/review-records.md) 4〜6章。
> 2. **記録する項目を後から足しやすくする**（決定 [0045](../decisions/0045-life-recorder-extensible-records.md)）。項目1つ＝クラス1つ＋登録1行で足せ、`LifeRecorder`・セーブ・`EndingResult` は直さずに済む形にする。
> 3. 記録を使って **親の平均ストレス・平均バランスを正式な値にし**、家庭の結末の一文 → 振り返り画面 → タイトルの「育成記録」まで、5段階で進める。

**段階ごとに1つずつ渡す。** 毎回「共通の前文」を頭に付けてから、その段階の依頼を貼る。1段階ごとに Unity で確認してから次へ進む。

---

## 0. 家計簿・セーブとの違い（作る前の整理）

3つとも「データを持つ」が、目的と持つものが違う。**LifeRecorder は家計簿やセーブの代わりではなく、足りない部分を埋めるもの。**

| | 家計簿（`Ledger`・既存） | セーブ（`SaveSystem`・既存） | LifeRecorder（今回） |
|---|---|---|---|
| 目的 | お金の出入りを費目ごとに見る | 続きから遊べるようにする | 終わったあとに **20年の移り変わり** を振り返る |
| 持つもの | 費目ごとの金額（月・年のまとめ） | **今この瞬間** の値（所持金・ストレス・日付…） | **毎月の値の履歴**（成績・ストレス・体調・親のバランス…）と **できごとの一覧** |
| 過去の値 | お金だけ。月の行は直近24か月 | 持たない（上書き） | すべての月を持つ |
| 消えるとき | 「タイトルへ」で Clear | 新しいゲームで上書き | 終わったときに `EndingResult` に写して育成記録に残る |

- 所持金のグラフは LifeRecorder の月の記録で描く。**費目ごとの内訳** は家計簿の年のまとめ（`LedgerYearSummary`）を `EndingResult` に写して使う（二重に持たない）。
- LifeRecorder 自身も **セーブの参加者** になる（途中から再開しても履歴が続くように）。セーブ（今の値）の中に、LifeRecorder の履歴が1つのキー `"liferecord"` として入る形。

## 1. 拡張しやすくするための形（全段階で守る）

### 1.1 毎月の値は「列の名前つきの表」で持つ

項目ごとにフィールドを並べる形（`int grade; int childStress; …`）にすると、項目を足すたびにデータクラス・セーブ・グラフを直すことになる。代わりに **列の名前（キー）と値の配列** で持つ。

```
MonthlyTable
  keys : ["grade", "childStress", "health", "money", ...]   ← 列の名前（記録を始めたときの並び）
  rows : [ { ageDays: 30,  values: [NoValue, 20, 80, 300000, ...] },
           { ageDays: 61,  values: [NoValue, 22, 78, 287000, ...] }, ... ]
```

- 値は `int`。値が無いとき（2歳前の成績・途中から足した列の古い月）は **`MonthlyTable.NoValue`（= int.MinValue）**。グラフは NoValue の月は線を引かない。
- 0〜1 の値（バランス）は **0〜100 の整数** にして持つ。
- **途中で列が増えたとき**（古いセーブを読んだあとに新しい項目を足した）は、`keys` の末尾に足し、古い行は NoValue で埋める。列の順番を入れ替えたり消したりしない。
- 読むときは `table.Series("grade")` → `List<(int ageDays, int value)>` のように **キーで引く**。

### 1.2 項目＝クラス1つ（`IMonthlyMetric`）

```csharp
public interface IMonthlyMetric
{
    string Key   { get; }   // 例 "grade"。セーブに残るので後から変えない
    string Label { get; }   // 例 "成績"（グラフの凡例）
    int Read();              // 今の値。取れないときは MonthlyTable.NoValue
}
```

登録は `MonthlyMetricRegistry.CreateAll()` の1か所に並べる（下の表の10項目から始める）。**足すときはクラスを1つ作って、ここに1行足すだけ。**

| キー | 中身 | 取得元 |
|---|---|---|
| `grade` | 成績（2歳前は NoValue） | `ChildStatus.Grade` / `IsGradeActive` |
| `childStress` | 子ストレス | `ChildStatus.Stress` |
| `health` | 体調 | `ChildStatus.Health` |
| `hobbyLevel` | 趣味の熟練度 | `ChildStatus.HobbyLevel` |
| `studyPlay` | 勉強⇔遊び ×100 | `ChildStatus.StudyPlayBalance` |
| `money` | 所持金（マイナスあり） | `GameState.Money` |
| `motherStress` / `fatherStress` | 親のストレス | `Household.I.Mother/Father.Stress` |
| `motherBalance` / `fatherBalance` | 親のライフ⇔ワーク ×100 | `Household.I.Mother/Father.WorkLifeBalance` |

※ 母と父は同じクラスに `ParentRole` を渡して2つ作ればよい（`ParentStressMetric(ParentRole.Mother)`）。

### 1.3 できごと＝種類は文字列、記録する元はクラス1つ（`ILifeLogSource`）

```csharp
[Serializable] public class LifeLogEntry
{
    public int ageDays;
    public string kind;    // LifeLogKinds の定数（"event" "trait" "condition" "hobby" "support" "promotion" "deficit" "dream" "path" ...）
    public string who;     // "mother" / "father" / "child" / "family"
    public string text;    // 記録した時点で作った表示用の文（例「風邪をひいた」）
    public long amount;    // お金が動いたときの額（無ければ 0）
}

public interface ILifeLogSource
{
    void Attach(LifeRecorder recorder);   // 通知の購読を始める
    void Detach();                        // 購読をやめる（必ず全部解除）
}
```

- 種類は **enum にしない**（足すたびに enum を直さずに済むよう、`LifeLogKinds` の文字列の定数にする）。セーブにも文字列で残るので、後から並びが変わっても壊れない。
- 表示用の文は **記録した時点で作って保存する**（タイトルから開いたときは本編のアセットが無く、ID から引けないため。review-records.md 5.1）。
- 記録する元の登録は `LifeLogSourceRegistry.CreateAll()` の1か所。**足すときはクラスを1つ作って、ここに1行足すだけ。**
- 種類ごとの見た目（見出しの色・アイコン）が欲しくなったら、`LifeLogKindTable`（ScriptableObject。kind → 表示名・色）を後で足す。今は作らない。

### 1.4 他の機能から直接書きたいとき

奨学金（[antigravity-scholarship.md](antigravity-scholarship.md)）のように、通知を作らずに記録したいときは `LifeRecorder.Log(kind, who, text, amount)` を **static で** 呼べるようにする（`LifeRecorder.I` が無ければ何もしない）。ただし基本は ILifeLogSource で購読する形を使う（記録する側が LifeRecorder を知らずに済むため）。

---

## 2. 共通の前文（毎回、頭に付ける）

```
あなたは Unity 製の子育てシミュレーションゲームの開発を手伝います。
作業の前に、リポジトリ直下の AGENTS.md と、そこから参照されている .agents/rules/ のコーディング規約を読んでください。
- 置き場所は Assets/Yamaguchi/ の中だけ。他のメンバーのフォルダ（Arisaka / Kusao / Maruyama）は変更しない。
- お金・ストレスなどの値は GameState.I / Household.I の窓口から読む。記録のために値を書き換えない。
- 機能ごとにクラス・ファイルを分ける（1ファイルに詰め込まない）。コメントは日本語。
- セーブに入れる型は JsonUtility で保存できる形（[Serializable] のクラスと List）にする。Dictionary はそのまま保存できないので使わない。
- static な通知を購読したら OnDisable / Detach で必ず解除する。
- UI の文字は TextMeshPro（Resources の JPFont）を使う。
- Unity の MCP ツール（unityMCP）は使わないでください。シーンやプレハブの配置が必要なときは、人間が手で行う手順（どの GameObject に何を付け、どこに何を割り当てるか）を報告に書いてください。
- 終わったら、変えたファイルとそれぞれ何をしたか1行ずつ、コンパイルが通ったか、人間が Unity で確認する手順、を報告してください。
```

---

## 3. 依頼文

### 依頼L1：LifeRecorder（記録を貯める・セーブする。画面なし）

```
docs/team/antigravity-life-recorder.md の 0章・1章、docs/design/review-records.md の 4章・5章を読んでから作業してください。
置き場所は Assets/Yamaguchi/Scripts/Core/Records/（新しいフォルダ）。

1. データ（MonoBehaviour にしない）
   - MonthlyTable.cs：const int NoValue = int.MinValue。List<string> keys、List<MonthRow> rows。
     MonthRow { int ageDays; List<int> values; }。
     メソッド：EnsureKey(string key)（無ければ末尾に足し、既存の行を NoValue で埋める）、
     AddRow(int ageDays, Dictionary<string,int> valuesByKey)（keys の順に並べて保存。無いキーは NoValue）、
     Series(string key) → List<Vector2Int>（x=ageDays, y=値。NoValue の行は除く）、
     Average(string key, int fromAgeDays = 0) → float?（NoValue を除いた平均。1件も無ければ null）。
   - LifeLogEntry.cs：ageDays / kind / who / text / amount（1.3 のとおり）。
   - LifeLogKinds.cs：static class。const string Event="event", Trait="trait", Condition="condition", Hobby="hobby",
     Support="support", Promotion="promotion", Deficit="deficit", Dream="dream", Path="path", Scholarship="scholarship"。
   - LifeRecordData.cs：MonthlyTable monthly; List<LifeLogEntry> log。セーブと EndingResult で同じ型を使う。

2. 拡張の口
   - IMonthlyMetric.cs（1.2 のとおり）と、項目のクラス：Metrics/ フォルダに 1項目1ファイル
     （GradeMetric / ChildStressMetric / HealthMetric / HobbyLevelMetric / StudyPlayMetric / MoneyMetric /
       ParentStressMetric(ParentRole) / ParentBalanceMetric(ParentRole)）。キーは 1.2 の表のとおり。
     Household・ChildStatus・GameState が無いときは NoValue を返す（例外を出さない）。
   - MonthlyMetricRegistry.cs：static List<IMonthlyMetric> CreateAll()。上の項目を並べる。
   - ILifeLogSource.cs（1.3 のとおり）と、記録する元のクラス：Sources/ フォルダに 1つ1ファイル。

     | クラス | 購読するもの | 記録する文の例 | kind / who |
     |---|---|---|---|
     | EventLogSource | Maruyama.Events.EventManager.OnEventResolved（static。既にある） | 「{title}：{choiceLabel}」 amount=info.money | event / family |
     | TraitLogSource | 母・父・子の PersonStatus の特性の OnChanged。前の一覧と比べて「増えたもの」だけ | 「『{表示名}』が身についた」 | trait / その人 |
     | ConditionLogSource | 同じく状態（ConditionSet.OnChanged）。増えたものだけ（外れたときは書かない） | 「{表示名}」 | condition / その人 |
     | HobbyLogSource | ChildStatus.OnHobbyChanged（種類が変わったときだけ） | 「{趣味}に夢中になった」 | hobby / child |
     | SupportLogSource | SupportManager.OnStateChanged が Active か Received になったとき | 「{制度名}を受け始めた」「{制度名}を受け取った」 | support / family |
     | PromotionLogSource | 母・父の ParentStatus.OnSalaryChanged | 「{役職}になった（月給 {月給:N0}円）」 | promotion / その人 |
     | DeficitLogSource | BankruptcyWatcher.OnDeficitMonthsChanged が 0→1 になったとき | 「赤字の月が始まった」 | deficit / family |
     | DreamLogSource | DreamSystem.OnDreamDecided | 「将来の夢は{職業名}」 | dream / child |
     | PathLogSource | PathSystem.OnExamResult / OnPathChanged / OnRepeatYear | 「{進路}に合格した」「浪人することになった」など | path / child |

     ※ 特性・状態は「前回の一覧」をソースの中に持ち、Attach のとき（新しいゲーム・ロードの直後も）に今の一覧で初期化する。ロード直後に全部が「増えた」扱いにならないこと。
     ※ 文の中の子どもの名前は、記録した時点の名前で置き換える（{name} の置き換えは既存の仕組みに合わせる）。
   - LifeLogSourceRegistry.cs：static List<ILifeLogSource> CreateAll()。上のソースを並べる。

3. LifeRecorder.cs（MonoBehaviour・ISaveParticipant）
   - static LifeRecorder I。SaveKey "liferecord"、RestoreOrder 60（家族・年収・制度・家出より後）。
   - 置き方：EndingFlow と同じく、本編シーン（EventManager があるシーン）が読み込まれたら自動で作る
     （RuntimeInitializeOnLoadMethod ＋ SceneManager.sceneLoaded。既にあれば作らない）。シーンに置かなくてよい。
   - OnEnable：SaveSystem.Register、MonthTicker.OnMonthSettled を購読、Registry から metrics と sources を作って sources を Attach。
     OnDisable：すべて解除（sources は Detach）。
   - OnMonthSettled：すべての metric の Read() を集めて MonthlyTable.AddRow(GameState.I.AgeDays の切り捨て, …)。
     同じ月に2回呼ばれても2行にしない（最後の行の ageDays の「年月」が同じなら上書き）。
   - public void Add(LifeLogEntry e) と static void Log(string kind, string who, string text, long amount = 0)（I が無ければ何もしない）。
   - public LifeRecordData Data（読み取り用）。
   - Capture / Restore：LifeRecordData を JSON に。Restore のあと、今の metrics のキーを EnsureKey で足す（古いセーブに無い列を NoValue で埋める）。
     sources は Restore のあとに Attach し直して「前回の一覧」を作り直す。
   - 新しいゲームを始めたとき（GameStartup の新規開始）は空にする。どの通知で判断するかは既存コードを読んで決め、報告に書く。
   - 右クリックメニュー：「Debug/記録をログに出す」（月の行数・最後の行・できごとの最後の10件）。

守ること：
- 毎日の値の変化・毎月の入金は記録しない（review-records.md 5.2）。
- LifeRecorder 本体は、どの項目・どのソースがあるかを知らない（Registry から受け取るだけ）。
- EventManager など他の人のファイルは変更しない（購読するだけ）。
```

**確認（L1）**
1. Play → 倍速で1年ほど進める → LifeRecorder の右クリック「記録をログに出す」で、月の行が約12行、2歳前の成績が NoValue（ログでは「-」と出す）になっている。
2. イベントで選択肢を押す → できごとに1件増える。特性・状態が付く／趣味が変わる／昇進する → それぞれ1件。
3. オートセーブ → タイトル → 続きから → 行数とできごとが残っていて、ロード直後に特性が全部「身についた」と出ていない。
4. 最初から → 空になっている。

### 依頼L2：EndingResult に記録を写す・親の平均を正式にする・育成記録を2つのファイルに分ける

```
docs/design/review-records.md の 3.3・3.4・6章、docs/design/result-scene.md の 3章・5章を読んでから作業してください。

1. EndingResult に足す（既存の項目は消さない）：
   - LifeRecordData record（月の表とできごと）
   - List<LedgerYearSummary> ledgerYears（Ledger の年ごとのまとめを 0歳〜終わった歳まで写す。家計のページ用）
   - int deficitMonths（月の表の money が 0 未満の月の数）
   - string familyLine / parentingLine（中身は L3 で入れる。ここでは空）
   - ParentResult に float avgStress / avgBalance（0〜1）を足す
2. FamilyStats.cs（Core/Ending。純粋なクラス。画面・セーブを触らない）：
   LifeRecordData から平均を出す。
   - ParentAverage(role) → (avgStress, avgBalance)。月の表の motherStress / motherBalance などの平均（バランスは /100 して 0〜1）。
   - ChildStudyPlayAverage() → 成績が動き出した月（grade が NoValue でない月）だけで studyPlay を平均（review-records.md 3.3 の b）。
   - ChildStressAverage() → childStress の平均（s）。
   - ParentsBalanceAverage() → 母・父の balance を合わせた平均（w）。
   - 記録が1件も無いときは、今の値（ParentStatus.Stress / WorkLifeBalance など）を返す（途中から作り直したセーブでも動くように）。
3. EndingResultBuilder を直す：
   - LifeRecorder.I.Data を EndingResult.record に写す（コピーを作る。参照を渡さない）。
   - ParentOf の「本来は月の記録の平均…終わった日の値」のコメントと仮の計算を消し、
     workStyle を FamilyStats の avgBalance で決める（0.35 以下＝ライフ寄り／0.65 以上＝ワーク寄り／それ以外＝半々。境目の数値は今のコードの LifeSide / WorkSide を使う）。
     avgStress / avgBalance も入れる。表の「ストレス」（stress）は仕様どおり終わった日の値のまま。
   - ledgerYears と deficitMonths を入れる。
4. RecordStore を2つのファイルに分ける（review-records.md 6.2）：
   - records.json：概要だけ（RecordSummary：id / finishedAt / childName / reason / careerName / endAgeDays / totalChildCost / 家出したか）。
   - records/<id>.json：EndingResult 全部。id は finishedAt から yyyyMMdd_HHmmss（同じ秒なら _2 を付ける）。
   - LoadSummaries()（新しい順）、LoadDetail(id) → EndingResult（無い・壊れているときは null と LogWarning）。
   - 今ある records.json（EndingResult を丸ごと並べた古い形）を読んだときは、1回だけ新しい形に移す（詳細ファイルを作り、概要に置き換える）。移し替えに失敗しても元のファイルは消さない。
   - 既存の LoadAll() を使っている所は、読んで直し、報告に書く。
```

**確認（L2）**
1. EndingFlow の右クリック「今すぐ巣立ち」→ persistentDataPath に records.json と records/<id>.json ができる。
2. 詳細ファイルに record.monthly の行とできごと、ledgerYears が入っている。
3. 働き方がライフ寄りのままずっと遊んだあとに巣立ち → 親の workStyle が「ライフ寄り」。終わる直前だけワークに振っても「ライフ寄り」のまま（平均になっている）。
4. 古い records.json がある状態で起動 → 新しい形に移っている。

### 依頼L3：家庭の結末の一文（FamilyEndingTable / FamilyEndingJudge）

```
docs/design/review-records.md の 3章を読んでから作業してください。置き場所は Assets/Yamaguchi/Scripts/Core/Ending/。

1. FamilyEndingTable.cs（ScriptableObject。CreateAssetMenu）：
   家計の一文の行（3.2 の表）と子育ての一文の行（3.3 の表）を、上から順に「条件の種類＋数値＋文」の List で持つ。
   条件の種類は enum（家計破綻 / 所持金がX以下 / 赤字の月がX以上 / 支援が子育て費のX倍以上 / 所持金が子育て費のX倍以上 / それ以外、
   家出 / 子の希望と違う進路 / 子ストレス平均X以上 / 勉強遊び平均X以上 / 勉強遊び平均X以下 / 親バランス平均X以下 / 親バランス平均X以上 / それ以外）。
   条件の種類は後から足せるよう、判定は switch 1か所にまとめる。
   アセットを Assets/Yamaguchi/Resources/FamilyEndingTable.asset に作り、3.2・3.3 のたたき台の数値と文を入れる。
2. FamilyEndingJudge.cs（純粋なクラス）：Judge(EndingResult r, FamilyEndingTable t) で familyLine と parentingLine を決める（最初に当てはまった行）。
   平均は L2 の FamilyStats を使う。「子の希望と違う進路」は PathSystem の記録（親が選んだか）を EndingResult に写して使う。項目が無ければ足す。
3. EndingResultBuilder の最後で Judge を呼んで入れる。
4. ResultScreenUI：「LifeRecorder ができるまで隠すもの」のうち、家族のこと（家計の一文・子育ての一文）と親の最終状態の表を表示する。
   ResultScreenUI.cs の該当する古いコメント（LifeRecorder がまだ無いので隠す）を直す。振り返り（グラフ・できごと）は L4 まで隠したまま。
```

**確認（L3）**：巣立ち・家出・家計破綻をそれぞれ右クリックで出し、一文がそれぞれ変わる。アセットの文を変えると画面の文も変わる。

### 依頼L4：振り返り画面（LineGraphUI / ReviewScreenUI）

```
docs/design/review-records.md の 3.4・3.5・4.2・5.3・6.3 を読んでから作業してください。置き場所は Assets/Yamaguchi/Scripts/UI/Review/。
振り返りは「縦に1本のスクロール」（タブにしない。2026-11-09 決定）。

1. LineGraphUI.cs（uGUI の Graphic を継承し、OnPopulateMesh で折れ線を描く。外部パッケージは使わない）：
   SetSeries(List<(string label, Color color, List<Vector2Int> points)>, xMin, xMax, yMin, yMax)。
   NoValue の月は MonthlyTable.Series の時点で除かれているので、点が飛んだところは線をつながない（前の点との ageDays の差が 45日を超えたら切る）。
   縦線（0・6・12・15・18歳）と 0 の線を引けるようにする。既存の GraphReveal（左から描いていく演出）の lines の入れ物の中に置いて使えること。
2. ReviewScreenUI.cs：Show(EndingResult r) だけを公開。中で欄ごとの小さなクラスに分ける
   （ReviewGrowthSection / ReviewMoneySection / ReviewParentSection(role) / ReviewLogSection）。
   - 子どもの成長：grade / childStress / health
   - お金：money（マイナスは赤）。［家計簿で1年ずつ見る］は既存の LedgerPanel を開く。タイトルから開いたとき（Ledger が空）は r.ledgerYears を渡して見せる。LedgerPanelUI に渡す口が無ければ足す
   - 母の20年／父の20年：その親の stress / balance。横軸の文字は「0年・6年…」（3.5）。役職の移り変わりは log の promotion から作る
   - できごとの記録：年齢の区切りごとに見出し。同じ文が続いたら「風邪をひいた ×3（4歳）」にまとめて表示（記録はまとめない）
   - グラフに描く列はキーの一覧（文字列）で指定し、Inspector で足せるようにする（列を足したときにコードを直さずに済むように）。
3. end シーンの仮のグラフ（細い Image の集まり）を、LineGraphUI に置き換える手順を報告に書く（シーンは人間が直す）。
4. ReviewScreenUI をプレハブにする手順を書く（タイトルからも同じものを使うため）。
```

**確認（L4）**：巣立ち → 結果発表の下に振り返りが縦に続き、グラフが記録どおりに描かれ、できごとが年齢順に並ぶ。

### 依頼L5：タイトルの「育成記録」を押せるようにする

```
docs/design/title-screen.md の 6章と docs/design/review-records.md 2章を読んでから作業してください。

1. TitleMenuUI：育成記録が1件以上あるとき（RecordStore.LoadSummaries().Count > 0）だけ recordsButton を押せるようにする。
   0件のときは押せないまま、ボタンの下に小さく「まだ記録がありません」と出す。
   Tooltip の「本編ができるまでは押せない」と、OnClickRecords の「本編ができてから作ります」のログを消す。
2. RecordListUI.cs（UI/Title）：概要の一覧（新しい順。名前・職業／家出／家計破綻・年齢・終わった日時）。1件押すと LoadDetail(id) して ReviewScreenUI.Show。
   詳細が読めないときは「この記録は開けません」と出し、一覧に戻る。［もどる］で一覧を閉じる。
3. Start_scene に一覧パネルと ReviewScreenUI のプレハブを置く手順を報告に書く。
```

**確認（L5）**：記録0件で押せない → 1回巣立ちまで遊ぶ（右クリック「今すぐ巣立ち」でよい）→ タイトルで押せる → 一覧 → 1件 → 振り返りが end シーンと同じ見た目で開く。

---

## 4. 記録する項目を後から足すとき（チーム向け）

| 足したいもの | やること | 直さなくてよいもの |
|---|---|---|
| 毎月の値（例：子どもの身長、親の役職の段階） | `Records/Metrics/` に `IMonthlyMetric` のクラスを1つ作り、`MonthlyMetricRegistry` に1行。グラフに出すなら ReviewScreenUI の Inspector でキーを足す | LifeRecorder・セーブ・EndingResult・古いセーブ（古い月は NoValue になる） |
| できごと（例：奨学金を借り始めた、ミニゲームで1位） | `Records/Sources/` に `ILifeLogSource` のクラスを1つ作り、`LifeLogSourceRegistry` に1行。種類が新しければ `LifeLogKinds` に定数を1つ | LifeRecorder・セーブ・振り返りの画面 |

- キー・kind の文字はセーブに残るので **後から名前を変えない**。

## 5. 進み具合

| 依頼 | 内容 | 状態 |
|---|---|---|
| L1 | LifeRecorder（毎月の表・できごと・セーブ） | 未依頼 |
| L2 | EndingResult に写す・親の平均を正式に・育成記録を2ファイルに | 未依頼（L1 のあと） |
| L3 | 家庭の結末の一文 | 未依頼（L2 のあと） |
| L4 | 振り返り画面（LineGraphUI / ReviewScreenUI） | 未依頼（L2 のあと。L3 と順不同） |
| L5 | タイトルの育成記録 | 未依頼（L4 のあと） |

- 丸山さんへの依頼（M4：`EventManager.OnEventResolved`）は **実装済み**（コミット 8552325「イベントツール制作」）。L1 の EventLogSource はこれを購読するだけでよい。
