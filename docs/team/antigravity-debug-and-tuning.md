---
title: Antigravity 用プロンプト（年齢ジャンプの修正・リザルトの文言のアセット化・数値の調整ウィンドウ）
updated: 2026-12-02
status: 運用前
related: [docs/design/ending.md, docs/design/result-scene.md, docs/design/review-records.md, docs/design/child-status.md, docs/decisions/0033-no-runaway-until-elementary-ends.md, docs/decisions/0024-bankruptcy-and-game-end-reasons.md]
---

# Antigravity 用プロンプト（年齢ジャンプの修正・リザルトの文言のアセット化・数値の調整ウィンドウ）

> 進路の流れ（高3の7月の進路パネル → 2月の受験・自動決定 → 巣立ちのリザルト）を**通しで試せるようにする**ことと、
> 職業・進路・家庭の結末の数値と文言を**1つのウィンドウから調整できるようにする**こと。
> **段階ごとに分けて渡す。** 毎回「共通の前文」を頭に付けてから、その段階の指示を貼る。誰が Antigravity に渡してもよい。
> **Unity MCP が使える環境なら、MCP で配置・確認まで行ってよい。** どちらの場合でも、各段階の「人間が手で行う手順」は必ず報告に書いてもらう。

## 先に結論

- 今の年齢ジャンプ（メニュー「子育て → デバッグツール」）は、**12歳5月ごろに必ず家出して止まる**。原因はバグではなく仕様どおりの動き（下の「現状の確認結果」）。そこで、デバッグツールに「終わり方を止める」などを足す。**日付を直接書き換える方式にはしない**（月の変わり目の合図が飛び、進路の流れを試せなくなるため）。
- リザルトの見出し・文（「○○は○○になりました」など）は今 `ResultScreenUI.cs` に直接書いてある。これを**アセットに出す**。
- 数値の調整ウィンドウ（メニュー「子育て → 数値の調整」）を作る。値を**別の場所に移すことはしない**。今ある場所（アセットと GameManager のコンポーネント）を1か所で見て変えられるようにするだけ。

## 現状の確認結果（2026-12-02、リポジトリと Unity を直接確認）

| 項目 | 現状 | 影響 |
|---|---|---|
| 年齢ジャンプ | `DebugTools/DebugTimeJump.cs`。`GameState.AddAgeDays(1)` を1日ずつ呼ぶ。判断画面は `DebugAutoPilot` が自動で処理。ゲームが終わったら止まる | 毎日の処理を全部通すので、この方式は変えない |
| ジャンプが家出で止まる理由 | オートは勉強⇔遊びのスライダーを動かさない。真ん中（0.5）のままだと、`ChildGrowthSystem` の子ストレスは 勉強⇔遊び Lerp(+5,−5,0.5)=0 ＋ 親 Lerp(−1,+2,0.5)=**+0.5/日**。数か月で限界（91）に届き、家出の判定が始まる12歳4月1日から30日で家出する | **ゲームとしてはこのままでよい**（2026-12-02 山口決定。スライダーを触らないと家出する）。デバッグ側で止める |
| 家出の判定 | `Core/RunawayWatcher.cs` の `CheckOneDay`。`dangerDayCount >= runawayDays` で `hasRunAway=true` → `gameClock.SetRunning(false)` → `GameState.EndGame(Runaway)` | ここに1行足す |
| 家計破綻の判定 | `Core/BankruptcyWatcher.cs` の `HandleMonthSettled`。`deficitMonthCount >= maxDeficitMonths` で同じように終わらせる | ここに1行足す |
| 進路の画面のオート | `DebugTools/DebugDialogResolver.cs` の `TryPath()` が `PathPanelUI.I.IsOpen` なら `AutoResolve()` を呼ぶ | 「進路はオートにしない」はここで分ける |
| 判断画面で止まる仕組み | `DebugTimeJump.Update` は `GameClock.IsRunning` が false（画面が PushPause した）の間は進めない | オートで処理しなければ、そのまま画面の前で待つ |
| ジャンプ先の入力 | `Editor/DebugToolsWindow.cs` の `DrawJump`。歳は 0〜20 に制限している | 大学・留年・浪人で23歳まで行くので広げる |
| ジャンプの終わり | `JumpToAgeDays` は目的地を `GameState.GoalAgeDays` で頭打ちにする | 「巣立ち」へのボタンはゴールの日を目的地にすればよい |
| リザルトの文言 | `UI/Result/ResultScreenUI.cs` の `Apply`。見出し3つは `[SerializeField]`、本文・副文・右上の文字は**コードに直接** | 段階2でアセットへ |
| 進路の数値 | `Resources/Paths/` のアセット5つ（`PathDefinition`）と、GameManager の `PathSystem`（ストレス +30/+10/+5/+10・時期の月）、`TermTestSystem.failStress`、`ChildStatus.passLine` | 段階3のウィンドウで見せる |
| 職業の数値 | `Resources/Careers/` のアセット12個（`CareerDefinition`）。判定は `Core/Career/CareerJudge.cs`（`Input` は手で作れる。`Explain` もある） | 段階3で「試し判定」に使う |
| 家庭の結末 | `Resources/FamilyEndingTable.asset`（`FamilyEndingTable`。条件・数値・文の行のリスト） | 段階3で見せる |
| 成長・家出 | GameManager の `ChildGrowthSystem`・`RunawayWatcher`・`BankruptcyWatcher`・`DreamSystem` | 段階3で見せる |
| 体調の重み | 職業の点数から外した（`healthWeight` は全職業 0。2026-12-02 決定。ending.md 5.1） | ウィンドウで重みの欄は見せなくてよい |

## 決めておくこと（たたき台。変えてよい）

- デバッグの「止める」系の設定は、**再生を止めたら元に戻る**（保存しない）。ビルドでは全部 OFF のまま。
- 子ストレスの上限は既定 **80**（家出の限界 91 より下、体調が下がる 70 より上）。最初は OFF。
- 数値の調整ウィンドウは、**シーンの値（GameManager のコンポーネント）を再生中に変えても、再生を止めると戻る**。ウィンドウにその注意を出すだけで、値をアセットに移すことはしない（2026-12-02 決定）。

---

## 段階の全体像

| 段階 | 内容 | 他メンバーのフォルダ | 終わると何ができるか |
|---|---|---|---|
| 1 | 年齢ジャンプの修正（終わり方を止める・子ストレスの上限・進路で止まる・行き先ボタン・画面の印） | 触らない | 0歳から巣立ちのリザルトまで、ジャンプで通して試せる |
| 2 | リザルトの見出し・文をアセットに出す | 触らない | リザルトの文言をアセットで変えられる |
| 3 | 数値の調整ウィンドウ | 触らない | 進路・職業・家庭の結末・成長の数値と文を1つのウィンドウで変えられる。職業の試し判定ができる |

段階2と3は、段階1が終わっていなくても始められる。段階3の「家庭の結末」タブは段階2のアセットを使うので、**2 → 3 の順**にする。

## 始める前にやること（人間）

- [ ] このファイルを `docs/team/antigravity-debug-and-tuning.md` としてリポジトリに置き、AGENTS.md の索引に1行足す（2026-12-02 済）。
- [ ] 11/25 の作業（LifeRecorder・家庭の結末など）がコミットされていること。まだなら Pull → コミット → Push してから渡す。

---

## 共通の前文（毎回、段階の指示の前に付ける）

```
あなたは Unity 製の子育てシミュレーションゲームの実装を担当します。

【必ず最初に読むもの】
1. リポジトリ直下の AGENTS.md（エージェント向けルールとドキュメント索引）
2. docs/code/architecture.md（GameState の API、時間の流れ）
3. docs/team/antigravity-debug-and-tuning.md（今回の依頼の全体。「現状の確認結果」の表を必ず読む）
4. 今回の段階の指示で指定したファイル

【Unity MCP について】
- Unity MCP ツールが使える環境なら、使ってよい。スクリプトを書いたあと、
  シーンへの配置・コンポーネントの追加・Inspector の参照の接続・アセットの作成まで
  MCP で行ってよい。終わったらシーンを保存し、コンソールにエラーが無いことを確認する。
- MCP が使えない環境なら、シーンとプレハブは触らず、人間がやる手順を報告に書いて終える。
- どちらの場合でも、「人間が手で同じことをする手順」を報告に必ず書く。
  MCP で済ませた場合も省略しない（後から別の人が直したり作り直したりするため）。
  手順は「どの GameObject に、何のコンポーネントを付け、Inspector のどの欄に何を入れるか」を
  上から順に書く。
- シーンファイル（.unity）・プレハブのテキストを直接書き換えない。変更は必ず
  Unity（MCP）経由か、人間の手で行う。
- MCP で再生して確認した場合は、何を確認したかを報告に書く。

【守ること】
- 仕様を推測しない。ドキュメントに書かれていないことは「未定」として作業を止め、
  何が分からないかを報告する。勝手に決めない。
- 数値・画面の文言はすべて [SerializeField] またはアセットにして、Inspector から変えられる形にする。
- 機能ごとにクラス・ファイルを分ける。1つのファイルに長々と書かない。
- 作るファイルは Assets/Yamaguchi/Scripts/ の下に置く。
- Assets/Maruyama/・Assets/Arisaka/・Assets/Kusao/ のファイルは変更しない。
- シリアライズしているフィールドの名前は変えない（保存済みの値が外れるため）。
- お金・年齢・ストレスなどの値は、必ず各クラスの書き込み窓口（AddStress / SetStress など）を通して変える。
  フィールドを直接書き換えない。
- デバッグ用の機能は、ビルドでのゲームの動きを変えないこと（既定は全部 OFF）。
- 参照は [SerializeField] で公開し、日本語の [Tooltip] を付ける。
- コメントは日本語で書く。既存コードの文体に合わせる。

【終わったら報告すること】
- 追加・変更したファイルの一覧と、それぞれ何をするものか1行ずつ
- MCP で行ったシーン・アセットの変更の一覧（行っていなければ「なし」）
- 人間が手で配置・接続する手順（MCP で済ませた場合も書く）
- 人間が Unity で確認する手順（上から順に）
- コンパイルが通ること
- 仕様が足りずに判断できなかった点があれば、その一覧
```

---

## 段階1：年齢ジャンプの修正

```
docs/team/antigravity-debug-and-tuning.md の「現状の確認結果」と、
Assets/Yamaguchi/Scripts/DebugTools/ の全ファイル、Editor/DebugToolsWindow.cs、
Core/RunawayWatcher.cs、Core/BankruptcyWatcher.cs を読んでから作業してください。

【目的】
年齢ジャンプで、家出・家計破綻で止まらずに巣立ちまで進められるようにする。
進路の画面の前で止まって、目で確かめられるようにする。

【作るもの】

Assets/Yamaguchi/Scripts/DebugTools/DebugEndGuard.cs
- static class。デバッグで「終わり方」を止めるフラグだけを持つ。
- bool BlockRunaway / bool BlockBankrupt（既定 false）
- bool AnyActive（何か止めているか。画面の印に使う）
- 再生を止めたら false に戻す（[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] で初期化する。
  ドメインリロードを切っている設定でも前の値が残らないように）
- 止めた判定を1回だけログに出すための窓口：
  void NoteBlocked(string what) … "[Debug] 家出を止めました（○歳○月○日）" のように出す。
  同じものは、止めた状態が続いている間は1回だけ出す（家出なら、カウントが 0 に戻ったら次も出せる）

Assets/Yamaguchi/Scripts/DebugTools/DebugStressCap.cs
- MonoBehaviour。DebugTools.Ensure() で DebugAutoPilot・DebugTimeJump と同じ GameObject に付ける。
- bool Enabled（既定 false）/ int Cap（既定 80、[Range(0,100)]）
- DayTicker.I.OnDayPassed を購読し、Enabled のとき、子どもの Stress が Cap より大きければ
  ChildStatus の書き込み窓口（SetStress。無ければ AddStress で差を引く）で Cap にする。
- ChildGrowthSystem も同じ通知を購読しているので、同じ日のうちに一時的に Cap を少し超えることがある。
  それは許す（家出の限界 91 には届かない差なので）。その旨をコメントに書く。

Assets/Yamaguchi/Scripts/DebugTools/DebugStatusOverlay.cs
- MonoBehaviour。同じ GameObject に付ける。OnGUI で、何かを止めている間だけ、
  ゲーム画面の左下に小さく「デバッグ中：家出OFF／破綻OFF／子ストレス上限80／進路は手動」のように出す
  （止めているものだけ並べる）。何も止めていなければ何も出さない。
- これはデバッグ用の表示なので、TMP ではなく OnGUI でよい（本編の UI には入れない）。

【変更するもの】

Core/RunawayWatcher.cs の CheckOneDay
- 家出が起きる直前（hasRunAway = true にする前）で DebugEndGuard.BlockRunaway を見る。
  true なら終わらせない：hasRunAway は立てない、時間も止めない、EndGame も呼ばない。
  DebugEndGuard.NoteBlocked("家出") を呼び、dangerDayCount は runawayDays − 1 のままにする
  （警告の行「家出まで ○日」は出たままにする。翌日また判定に来る）。
- それ以外の動きは変えない。

Core/BankruptcyWatcher.cs の HandleMonthSettled
- 家計破綻の直前で DebugEndGuard.BlockBankrupt を見る。true なら同じように終わらせず、
  NoteBlocked("家計破綻") を呼ぶ。赤字の警告の画面はこれまでどおり開く（オートが閉じる）。
- それ以外の動きは変えない。

DebugTools/DebugAutoPilot.cs
- bool ManualPath（既定 false）を足す。「進路の画面はオートで処理しない」。

DebugTools/DebugDialogResolver.cs の TryPath
- DebugAutoPilot.I.ManualPath が true なら false を返す（処理しない）。
  ジャンプは時間が止まっている間は進まないので、そのまま進路の画面の前で待つ。
  プレイヤーが選んで閉じれば、ジャンプは続きから進む。

DebugTools/DebugTimeJump.cs
- 行き先を計算する窓口を足す（数字を直接書かず GameDate の関数で求める）：
  - 「次の○月1日」：今日より後で、いちばん近い指定の月の1日（7月・11月・2月で使う）
  - 「高3の4月1日」：GameDate.Stage / GradeInStage / SchoolYear / SchoolYearStart を使って、
    高校3年になる年度の4月1日を求める。もう過ぎていたら行き先にできない（ボタンを押せなくする）
  - 「巣立ち」：GameState.GoalAgeDays（ゴールが延びれば自動で延びる）
- JumpToAgeDays の今の動き（前には戻れない・ゴールで頭打ち・ゲームが終わったら止まる）は変えない。

DebugTools/DebugTools.cs
- Ensure() で DebugStressCap と DebugStatusOverlay も付ける。
- 外から呼べる窓口を足す：SetBlockRunaway(bool) / SetBlockBankrupt(bool) / SetStressCap(bool on, int cap) / SetManualPath(bool)
  （MCP の execute_code からも呼べるように）

Editor/DebugToolsWindow.cs
- 「終わり方を止める」の枠を足す：
  チェック「家出を止める」「家計破綻を止める」「子ストレスの上限」（＋数値欄）「進路の画面はオートにしない」。
  それぞれ Tooltip に何が起きるかを書く。「再生を止めると全部 OFF に戻る」と小さく書く。
- 年齢ジャンプの枠：
  - 歳の入力の上限を 20 → 30 にする。
  - 行き先ボタンを足す：「高3の4月1日」「次の7月1日」「次の11月1日」「次の2月1日」「巣立ち」。
    押すと、その日を行き先の欄に入れる（すぐにはジャンプしない。今の「○歳」ボタンと同じ動き）。
  - 行き先が今日より前のボタンは押せなくする。
- 再生していないときは今と同じ警告を出す。

【触らないもの】
GameState.cs / ChildGrowthSystem.cs / PathSystem.cs / PathPanelUI.cs / シーンファイル / 他メンバーのフォルダ

【確認】
- コンパイルが通ること
- 人間が確認する手順を報告に書くこと。少なくとも次を入れる：
  1. Main_test2 を再生 → デバッグツールを開く → 何も止めずに 13歳 へジャンプ → 12歳5月ごろに家出して止まる（今までどおり）
  2. 再生し直す →「家出を止める」ON → 13歳 へジャンプ → 家出せずに着く。コンソールに「[Debug] 家出を止めました」が1回。
     子どもカードに「家出まで ○日」の行が出たまま。画面の左下に「デバッグ中：家出OFF」
  3. 「進路の画面はオートにしない」ON →「高3の4月1日」→ ジャンプ →「次の7月1日」→ ジャンプ →
     7月に進路パネルが出て、ジャンプがそこで待つ。選ぶとジャンプが続く
  4. 「巣立ち」→ ジャンプ → 2月の受験 → 巣立ちの日に end シーンのリザルトが出る
  5. 「家計破綻を止める」ON で、赤字が続いても終わらないこと（お金をマイナスにする方法は LedgerDebugMenu などを使ってよい。無ければ確認方法を報告に書く）
  6. 再生を止めてもう一度再生 → チェックが全部 OFF に戻っている
```

---

## 段階2：リザルトの見出し・文をアセットに出す

```
docs/design/result-scene.md と、Assets/Yamaguchi/Scripts/UI/Result/ResultScreenUI.cs、
Core/Ending/EndingResult.cs、Core/Ending/FamilyEndingTable.cs を読んでから作業してください。

【目的】
リザルトの見出し・本文・副文・右上の文字を、コードではなくアセットで変えられるようにする。
FamilyEndingTable と同じ作り（Resources に置いた ScriptableObject）にする。

【作るもの】

Assets/Yamaguchi/Scripts/Core/Ending/ResultTextTable.cs
- ScriptableObject。[CreateAssetMenu(menuName = "子育て/リザルトの文言")]。
  ResourcePath = "ResultTextTable"、static LoadFromResources()（FamilyEndingTable と同じ形）。
- 項目（既定値は今の ResultScreenUI の文と同じにする。[TextArea] と日本語の [Tooltip] を付ける）：
  見出し：headingGoal「巣立ちの日」／ headingRunaway「家出」／ headingBankrupt「家計破綻」
  巣立ち：goalMainWithCareer「{name} は {career} になりました」／ goalMainNoCareer「{name} は 巣立っていきました」／ goalSub「{age}で巣立ちました」
  家出：runawayMain「{name} は {age}で、家を出ていきました」／ runawaySub「ストレスが限界のまま {days}日 が過ぎました（最後のストレス {value}）」
  家計破綻：bankruptMain「{age}のとき、家計が立ち行かなくなりました」／ bankruptSub「赤字が {days}か月 続きました（最後の不足額 {value}円）」
  右上：cornerGoal「巣立ちの日」／ cornerOther「終わった日」
- 置き換えの窓口を1つだけ作る：string Fill(string template, EndingResult r)
  {name}=r.childName、{career}=r.careerName、{age}=r.GetAgeText()、{days}=r.causeDays、
  {value}=r.causeValue（家計破綻のときは 3桁区切り N0）。
  ※ end シーンには Household が無いので、{name} は StoryTextFormatter ではなく EndingResult の名前を使う
    （ここだけの例外。理由をコメントに書く）。
- Tooltip に使える置き換え文字（{name} など）を書く。

Assets/Yamaguchi/Resources/ResultTextTable.asset
- 上の既定値で作る（MCP が使えなければ、人間がメニュー「子育て/リザルトの文言」から作る手順を書く）。

【変更するもの】

UI/Result/ResultScreenUI.cs
- Apply の見出し・本文・副文・右上の文字を ResultTextTable から取る。
- アセットが見つからないときは、警告を1回出して今の文で表示する（ゲームを止めない）。
- 今の headingGoal / headingRunaway / headingBankrupt の [SerializeField] は消さずに残し、
  [Tooltip] に「使われていません。Resources/ResultTextTable を使う」と書く（シーンの保存値を壊さないため）。

【触らないもの】
EndingResultBuilder.cs / FamilyEndingJudge.cs / シーンファイル / 他メンバーのフォルダ

【確認】
- コンパイルが通ること
- 人間が確認する手順：ResultTextTable の goalMainWithCareer を「{name} は {career} の道へ」に変えて、
  デバッグツールで巣立ちまでジャンプ → リザルトの本文が変わっていること。
  家出（段階1の「家出を止める」を OFF にして13歳へ）でも本文と副文が出ること。
  end シーンを単独で再生しても、今までどおり見本のまま表示されること。
```

---

## 段階3：数値の調整ウィンドウ

```
docs/team/antigravity-debug-and-tuning.md の「現状の確認結果」、docs/design/ending.md の 3.4・3.5・5.1・5.5、
docs/design/review-records.md 3章、docs/design/child-status.md 3・4章 と、次のファイルを読んでから作業してください：
Core/Path/PathDefinition.cs・PathSystem.cs・AdmissionCalc.cs、Core/Career/CareerDefinition.cs・CareerJudge.cs・DreamSystem.cs、
Core/Ending/FamilyEndingTable.cs・ResultTextTable.cs（段階2）、Core/ChildGrowthSystem.cs・RunawayWatcher.cs・
BankruptcyWatcher.cs・ChildStatus.cs、Core/School/TermTestSystem.cs、Editor/DebugToolsWindow.cs。

【目的】
職業・進路・家庭の結末・成長と家出の数値と文言を、メニュー「子育て → 数値の調整」の
1つのウィンドウで見て変えられるようにする。値の置き場所は今のまま（移さない）。

【作るもの】（Assets/Yamaguchi/Scripts/Editor/Tuning/ の下。すべて Editor 専用）

TuningWindow.cs
- EditorWindow。メニュー「子育て/数値の調整」。タブの切り替えだけを持つ。
- タブは ITuningTab のリストで持ち、タブを足すときは「クラスを1つ作って、リストに1行足す」だけで済むようにする。

ITuningTab.cs
- string Title { get; } / void OnEnable() / void Draw()

TuningSceneLookup.cs
- 開いているシーンから GameManager のコンポーネント（PathSystem・TermTestSystem・ChildStatus・
  ChildGrowthSystem・RunawayWatcher・BankruptcyWatcher・DreamSystem）を探す窓口。
  非表示のものも探す。見つからなければ null。
- 見つからないとき、タブには「本編のシーン（Main_test2）を開いてください」と出す。

TuningUi.cs（共通の小物）
- シーンの値の枠には、再生中だけ黄色の注意「再生中に変えた値は、再生を止めると戻ります。
  決めた値は再生を止めてから入れて、シーンを保存してください」を出す。
- アセットの枠には「アセットの値は再生中に変えても残ります」と出す。

値の表示と変更は、すべて SerializedObject と EditorGUILayout.PropertyField で行う
（Undo が効き、保存の印（dirty）が付くように）。値を直接代入しない。

TuningPathTab.cs（タブ「進路」）
- シーンの値：PathSystem のストレス（希望違い・高校不合格・浪人・留年）と時期の月、
  TermTestSystem.failStress、ChildStatus.passLine（学期末テストの合格ライン）
- アセットの値：Resources/Paths/ の PathDefinition を1つずつ折りたたみで。
  表示名・在学年数・合格ライン・合格率の4つ（基準・傾き・下限・上限）・在学中のライン・推薦の出願条件。
  職業の候補（careers）は名前の一覧だけ表示する（変更は職業タブか Inspector で）。
- 各進路の下に「合格率の目安」を1行で出す：成績 40/50/60/70/80 のときの合格率。
  計算は AdmissionCalc の既存の関数を使う（同じ式を新しく書かない。無ければ未定として報告）。

TuningCareerTab.cs（タブ「職業」）
- Resources/Careers/ の CareerDefinition を表にする（1行1職業）：
  表示名・必要な成績・必要な体調・趣味の種類・必要な趣味Lv・不合格回数の上限・成績の重み・趣味の重み・エピローグ。
  体調の重み（healthWeight）は出さない（2026-12-02 に点数から外した。ending.md 5.1）。
  表の上に「体調は条件だけに使う（点数には入れない）」と小さく書く。
- 職業がどの進路の候補に入っているかを、行の右に出す（例：「大学・推薦」）。
- 「試し判定」の枠：成績・体調・趣味の種類・趣味Lv・不合格回数・特性（任意、複数）を入力すると、
  進路ごと（就職・専門・大学・推薦）に「なる職業」と、候補ごとの点数を出す。
  CareerJudge.Input を手で作り、CareerJudge.Judge と CareerJudge.Explain を使う（判定の式を新しく書かない）。
  context は null でよい（requirements は満たしたものとして扱われる。その旨を表示する）。
  再生していなくても使えること。

TuningEndingTab.cs（タブ「家庭の結末・リザルト」）
- Resources/FamilyEndingTable.asset の familyRows・parentingRows を、上から順の並べ替えができるリストで出す
  （上から順に見て最初に当てはまった行が使われる、と書く）。
- Resources/ResultTextTable.asset（段階2）の項目を出す。使える置き換え文字を表示する。

TuningGrowthTab.cs（タブ「成長・家出」）
- シーンの値：ChildGrowthSystem の全項目（見出しごとに折りたたみ）、RunawayWatcher（限界ストレス・家出までの日数・
  判定を始める歳と月）、BankruptcyWatcher（何か月で破綻）、DreamSystem（夢を決める歳・月・日）。
- 上に「勉強⇔遊び・親の働き方が真ん中のときの、子ストレスの1日の増え方」を計算して出す
  （ChildGrowthSystem の値から。親の平均ストレスによる上乗せは除く）。今の値なら +0.5/日。
  スライダーを触らないと何日で限界に届くかの目安にする。

【触らないもの】
ゲーム本体のスクリプト（Core・UI・Story・DebugTools）は変更しない。
読み取りに足りない窓口があれば、変更せずに「何が足りないか」を報告する。
シーンファイル / 他メンバーのフォルダ

【確認】
- コンパイルが通ること
- 人間が確認する手順を報告に書くこと。少なくとも次を入れる：
  1. Main_test2 を開いて（再生しない）ウィンドウを開く → 4つのタブに値が出る
  2. 進路タブで大学の合格ラインを 65 → 70 に変える → Ctrl+Z で戻る → Project の Path_univ.asset にも反映されている
  3. 職業タブの試し判定（2026-12-02 時点の値の場合。値を変えていたら結果は変わる）：
     成績60・体調85・趣味なし → 就職は「公務員」、大学は「エンジニア」
     成績45・体調85・趣味なし → 就職は「職人」
     成績57・体調85・趣味なし → 大学は「教員」
  4. シーンを閉じた状態で開くと、シーンの値の枠に「本編のシーンを開いてください」と出る
  5. 再生中に成長タブの値を変える → 黄色の注意が出ている → 再生を止めると戻る
```

---

## 段階のあとに人間がやること（まとめ）

| 段階 | やること |
|---|---|
| 1 | 確認の手順 1〜6。通しで巣立ちまで行けたら、open-decisions の B8（進路の流れの通し確認）に取りかかる |
| 2 | ResultTextTable.asset が Resources にあること。Git に入れる |
| 3 | ウィンドウで値を変えたら、アセットとシーンの両方をコミットする（シーンの変更は他の人とぶつかりやすいので、変える前に一声かける） |

## 他の依頼文との関係

- 年齢ジャンプとオートの元の仕様：デバッグツール（Project の `game-design/debug-tools.md`）
- リザルトの作り：[antigravity-result-scene.md](antigravity-result-scene.md)、[../design/result-scene.md](../design/result-scene.md)
- 家庭の結末の表：[antigravity-life-recorder.md](antigravity-life-recorder.md)（依頼L3）

## 将来の拡張メモ（今は作らない）

- シーンの値（PathSystem のストレスなど）をアセットに移す。再生中に試した値が残り、シーンのぶつかりも減る。移すときは調整ウィンドウのタブの中身を差し替えるだけで済む。
- 調整ウィンドウに「今の値を表にして書き出す」ボタン（ending.md の表を手で直す手間を減らす）。
