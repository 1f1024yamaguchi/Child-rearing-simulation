# 子ども育成シミュレーションゲーム

Unity 製の子育てシミュレーションゲーム。**このファイルは AI エージェントとチームメンバーの入口です。作業を始める前に必ず読んでください。**

- エンジン：Unity（URP / 新 Input System / TextMeshPro）
- 共通の土台：`Assets/Yamaguchi/Scripts/Core/`
- 各メンバーの作業場所：`Assets/<自分の名前>/`（Arisaka / Kusao / Maruyama / Yamaguchi）

---

## エージェント向けルール

1. **仕様を推測しない。** ゲームの挙動・数値・ルールに関わる判断は、必ず `docs/design/` の該当ファイルを読んでから行う。書かれていなければ「未定」として人間に確認する。
2. **数値はすべて「たたき台」。** `docs/design/` の表にある数値は調整前の仮値。勝手に「正式な仕様」として扱わない。数値も効果の種類も今後変わる前提で、**後から足せる形**に作る。
3. **効果はデータで持つ。** 食事・イベント・制度の効果は `List<Effect>` として持ち、適用は共通の `EffectApplier` に任せる。各機能から `GameState` を直接叩かない。→ [docs/design/effects.md](docs/design/effects.md)
4. **`GameState` を経由する。** お金・ストレス・年齢を自前のフィールドで持たず、`GameState.I` の窓口メソッドを呼ぶ。詳細は [docs/code/architecture.md](docs/code/architecture.md)。
5. **他のメンバーの担当領域に踏み込まない。** 作業は `Assets/<担当者名>/` の中で完結させ、同じシーンファイルを複数人で同時に編集しない（自分の UI はプレハブ化する）。担当は下の表。
   - 例外：`Assets/Maruyama/Scripts/UI/EventChoiceButtonUI.cs` は、子どもの名前（`{name}`）対応のため山口が変更してよい（家計簿に書く名前の置き換えのみ）。→ [docs/team/antigravity-child-name.md](docs/team/antigravity-child-name.md)
6. **仕様やコードを変えたら、同じ PR で該当ドキュメントも更新する。** 更新したファイルの frontmatter の `updated` を当日の日付にする。
7. **設計判断をしたら `docs/decisions/` に 1 ファイル追加する。**（テンプレート：`docs/decisions/_template.md`）
8. **判断画面を作るときは時間を止める。** 画面の `OnEnable` で `GameClock.I.PushPause()`、`OnDisable` で `PopPause()` を呼ぶ（`CalendarUI` と同じ形）。`GameClock.SetRunning` は画面の開閉に使わない。→ [docs/decisions/0004-pause-during-decisions.md](docs/decisions/0004-pause-during-decisions.md)
9. **コーディング規約は `.agents/rules/` を読む。** 特に Unity / TextMeshPro 固有のハマりどころが書いてある。
10. **新しいクラス・仕組みを作る前に、同じ役割のものがもう無いか探す。** 下の「すでにあるもの」の表と `Assets/` を検索し、あればそれを使う・足す。古い資料に「まだ無い」「未実装」と書いてあっても、コードにあればコードが正（資料の直し忘れ）。迷ったら作らずに人間に確認する。
11. **`GameState.Stress`（世帯にひとつのストレス）は旧仕様の残り。新しいコードでは使わない。** ストレスは人ごとに `PersonStatus`（`ParentStatus` / `ChildStatus`）が持つ。
12. **「シュミレーション」は誤記。** 表記は「シミュレーション」に統一する（Figma のファイル名・タイトルロゴの文字も含む）。

---

## チームと担当

| 担当 | 機能 | 作業フォルダ | 仕様書 |
|---|---|---|---|
| 有坂 | 食事のランク選択と効果 | `Assets/Arisaka/` | [food-system.md](docs/design/food-system.md) |
| 草尾 | カレンダー機能（申請期限の管理・メモ）。実装前に作るもの：`GameDate` の関数3つ／時間を止める仕組み／メモと制度の状態のセーブ（→ calendar-system.md 8章） | `Assets/Kusao/` | [calendar-system.md](docs/design/calendar-system.md) |
| 丸山 | メリット／デメリットイベントの発生 | `Assets/Maruyama/` | [events.md](docs/design/events.md) |
| 山口 | 共通の土台（Core）・HUD・セーブ機能（続きから遊べるようにする） | `Assets/Yamaguchi/` | [architecture.md](docs/code/architecture.md) |

実装の進め方は [docs/team/handout.md](docs/team/handout.md)。
他のメンバーの合意待ちの項目は [docs/team/agreements-needed.md](docs/team/agreements-needed.md)。
※ ハンドアウトのサンプルコードは担当が変わる前のもの。担当の対応はこの表が正。

---

## ドキュメント索引

### ゲーム仕様 — `docs/design/`

| ファイル | 内容 | こんなときに読む |
|---|---|---|
| [concept.md](docs/design/concept.md) | コンセプト、親子UI、決まっていること／未決定の一覧 | 企画の全体像を掴みたい |
| [rules-and-stats.md](docs/design/rules-and-stats.md) | 時間の流れ、ゴール／ゲームオーバー条件、全ステータス定義と数値 | ゲームロジックを実装する |
| [ending.md](docs/design/ending.md) | 進路と巣立ちエンディング（テスト・受験の時期、進路ごとの合格ライン、奨学金・修学支援、職業の判定、将来の夢、リザルト） | 進路・受験・エンディング・リザルトを作る |
| [school-ownership.md](docs/design/school-ownership.md) | 大学の国公立／私立の選択（合格ライン・学費の平均・支援と奨学金の差）と、高校を私立ベース（入学金だけ）にすること | 大学の選び方や高校・大学の学費を触る |
| [scholarship.md](docs/design/scholarship.md) | 奨学金（給付型・第一種・第二種）：高3の予約採用のイベント、選考、入学後の判定、利息込みの返済のリザルト | 奨学金・大学の学費を作る |
| [review-records.md](docs/design/review-records.md) | 振り返り（成長グラフ・できごとの記録）と家庭の結末（家計・親の一文） | リザルト・育成記録・プレイ中の記録を作る |
| [food-system.md](docs/design/food-system.md) | 食事グレードの効果、安い／高い食事のリアルな影響 | 食事まわりを実装する（有坂） |
| [events.md](docs/design/events.md) | メリット／デメリットイベントの一覧と発生条件 | イベントの発生を実装する（丸山） |
| [calendar-system.md](docs/design/calendar-system.md) | カレンダー画面、申請期限の管理、予定の種類と状態 | カレンダー機能を実装する（草尾） |
| [effects.md](docs/design/effects.md) | 効果（Effect）の共通モデル。食事・イベント・制度が共通で使う | **3機能のどれを実装するときも必ず** |
| [child-status.md](docs/design/child-status.md) | 子どものステータス（成績・趣味・体調・勉強⇔遊び）と子どもカードのUI | 子どもの値やカードを実装する |
| [traits.md](docs/design/traits.md) | 特性（永続）と状態（一時）。風邪気味・特殊能力の持ち方 | イベントで特性・状態を付ける |
| [support-systems.md](docs/design/support-systems.md) | 子育て支援制度のカテゴリ、メリットとデメリットの型、制度一覧画面の設計 | 制度データを扱う（草尾・丸山の共通の土台） |
| [support-apply.md](docs/design/support-apply.md) | 制度の申請→状態管理→効果の反映、申請前後のカード表示（期限・受給状況） | サポート画面の申請・制度の状態を実装する |
| [expenses.md](docs/design/expenses.md) | 毎月の支出（固定費・保育料・学費・塾）、無償化の肩代わり、家計簿 | お金の出入りに関わる機能を実装する |
| [taxes.md](docs/design/taxes.md) | 税金（所得税・住民税・社会保険料）、年末調整・確定申告、控除の申請 | 給料の天引き・税金・控除を触る |
| [company-support.md](docs/design/company-support.md) | 会社の制度（育休・時短）。親の働き方の状態と給料連動の支給、段階的な作り方 | 会社タブの制度や親の働き方を実装する |
| [save-system.md](docs/design/save-system.md) | セーブ（保存するもの一覧・参加者の仕組み・ロードの順番・オート／手動の2枠） | セーブに関わる値を持つ機能を作る |
| [title-screen.md](docs/design/title-screen.md) | タイトル画面（続きから／最初から／セーブ選択／育成記録） | タイトル画面・育成記録を作る |
| [minigames.md](docs/design/minigames.md) | 半年ごとの30秒ミニゲーム（いつ出るか・出番表・3本の判定・結果の反映・ドット絵の差し替え） | ミニゲームを足す・調整する |

### 調査メモ — `docs/research/`（仕様ではない）

メンバーが現実の制度・お金について調べたことを書き込む場所。**実装の根拠に使わない。** ゲームに入れる値は `docs/design/` に転記されたものだけが正。書き方は [docs/research/README.md](docs/research/README.md)。

| ファイル | 内容 |
|---|---|
| [support-systems.md](docs/research/support-systems.md) | 支援制度・手当・助成の調査（国／自治体／会社／民間） |
| [expenses.md](docs/research/expenses.md) | 子育てにかかるお金の調査（固定費／段階ごと／選択制／その時だけ） |
| [events.md](docs/research/events.md) | 子育て中に起きるイベントの調査（体調／成長・学校／家庭・仕事／季節・行事） |

### 実装メモ — `docs/code/`

| ファイル | 内容 | こんなときに読む |
|---|---|---|
| [architecture.md](docs/code/architecture.md) | 時間の流れ（GameClock→DayTicker/MonthTicker）、GameState の API、給与・親ストレスの計算、まだ無いものの一覧（2026-12-08 更新） | **ゲームロジックに触る前に必ず** |
| [ui-main-test-hud.md](docs/code/ui-main-test-hud.md) | Main_test シーンの HUD 構成と `MainTestHUD` の動作方式 | HUD を触る |
| [ui-scroll-patterns.md](docs/code/ui-scroll-patterns.md) | uGUI スクロールの作り方、ステータス行プレハブ、TMP のハマりどころ | 一覧・スクロール UI を作る |
| [ui-support-card.md](docs/code/ui-support-card.md) | 制度カード（SupportCard）の階層・状態ごとの表示・使い方 | サポート画面やカレンダーで制度の情報を表示する |
| [ui-support-toast.md](docs/code/ui-support-toast.md) | 通知（SupportToast）が何をきっかけに何を出すか、仕組みと判断 | 申請・期限切れの通知を触る／通知を足す |
| [ui-start-scene.md](docs/code/ui-start-scene.md) | スタート画面（Start_scene）の GameObject 階層、OnClick 配線、設定手順 | スタート画面を構築・確認する |
| [sound-system.md](docs/code/sound-system.md) | サウンド（SE・BGM・音量設定パネル）のスクリプト構成と Unity 設定手順 | SE・BGM・音量設定画面を設定・利用する |
| [how-to-add-support-scheme.md](docs/code/how-to-add-support-scheme.md) | 支援制度（カード）の足し方と、制度アセットの各項目（年齢の日付・期限・支給表・条件）の意味 | 制度を追加・調整する |
| [ui-tutorial.md](docs/code/ui-tutorial.md) | チュートリアル画面（画像＋見出し＋説明文・スワイプでページ送り）、新しいチュートリアルの足し方、編集ツール | チュートリアルを足す・画面を調整する |
| [ui-tutorial-guide.md](docs/code/ui-tutorial-guide.md) | スポットライト型スタートガイド（暗幕くり抜き・操作誘導・画面解説チュートリアル） | スタート直後のチュートリアルを調整する（草尾） |
| [support-editor.md](docs/code/support-editor.md) | 支援制度の編集ウィンドウ（メニュー「子育て/支援制度/編集ウィンドウ」）の使い方、各欄の仕様、チェック項目、テンプレ | 制度を作る・直す・登録する／編集ウィンドウを直す |
| [event-editor-window.md](docs/code/event-editor-window.md) | イベントの編集ウィンドウ（メニュー「子育て/イベント/編集ウィンドウ」）の使い方、出方・条件・選択肢、チェック項目 | イベントを作る・直す／条件部品を足す |

### チーム — `docs/team/`

| ファイル | 内容 |
|---|---|
| [handout.md](docs/team/handout.md) | 3機能の実装ハンドアウト（担当・サンプルコード・組み込み手順） |
| [antigravity-child-status.md](docs/team/antigravity-child-status.md) | 子どもステータス・特性・状態を AI に実装依頼するための段階別プロンプト |
| [antigravity-title-screen.md](docs/team/antigravity-title-screen.md) | タイトル画面とセーブ2枠を AI に実装依頼するためのプロンプト |
| [antigravity-ending.md](docs/team/antigravity-ending.md) | 進路・受験・職業の判定・リザルト・奨学金を AI に実装依頼するための段階別プロンプト |
| [antigravity-life-recorder.md](docs/team/antigravity-life-recorder.md) | 毎月の記録とできごとの記録（LifeRecorder）・親の平均・家庭の結末・振り返り画面・タイトルの育成記録を AI に実装依頼するための段階別プロンプト |
| [antigravity-school-ownership.md](docs/team/antigravity-school-ownership.md) | 大学の国公立／私立の選択と、高校の学費を私立ベースにする実装を AI に依頼するための段階別プロンプト |
| [antigravity-scholarship.md](docs/team/antigravity-scholarship.md) | 大学・専門の学費と奨学金（予約採用のイベント・入学後の判定・返済のリザルト）を AI に実装依頼するための段階別プロンプト |
| [senmon-fee-research.md](docs/team/senmon-fee-research.md) | 専門学校の職業ごとの入学金・学費を調べて学費表（SenmonFeeTable）に入れる手順（調べる人・AI 向け） |
| [antigravity-child-name.md](docs/team/antigravity-child-name.md) | 開始直後に子どもの名前を決める画面と、名前の保存・画面への反映を AI に実装依頼するための段階別プロンプト |
| [antigravity-debug-and-tuning.md](docs/team/antigravity-debug-and-tuning.md) | 年齢ジャンプの修正（家出・破綻を止める・進路で止まる・行き先ボタン）、リザルトの文言のアセット化、数値の調整ウィンドウを AI に実装依頼するための段階別プロンプト |

### 設計判断の履歴 — `docs/decisions/`

「なぜそうなっているか」の記録。過去の判断を覆す提案をする前に必ず目を通すこと。

**新しい ADR の番号は、作る前に Pull して `docs/decisions/` の一番大きい番号＋1 にする。** 別の人と同じ番号になっていたら、数字だけ（「ADR 0038」など）で参照されていないほうを空いている番号に振り直す。

全件の一覧は [docs/decisions/README.md](docs/decisions/README.md)。下は主なものだけ。

- [0001-realtime-time-model.md](docs/decisions/0001-realtime-time-model.md) — ターン制ではなくリアルタイム進行にした理由
- [0002-support-systems-have-drawbacks.md](docs/decisions/0002-support-systems-have-drawbacks.md) — 支援制度にデメリットを持たせる理由
- [0004-pause-during-decisions.md](docs/decisions/0004-pause-during-decisions.md) — 判断画面で時間を止める方法（`OnEnable` / `OnDisable` で `PushPause` / `PopPause`）
- [0007-traits-and-conditions.md](docs/decisions/0007-traits-and-conditions.md) — 特殊能力を「永続の特性」と「一時の状態」に分けた理由
- [0013-child-stress-per-day-and-badge-removal.md](docs/decisions/0013-child-stress-per-day-and-badge-removal.md) — 子どものストレス計算を1日あたりに変更し、カードのストレス段階バッジを廃止した理由
- [0019-two-save-slots.md](docs/decisions/0019-two-save-slots.md) — セーブをオートと手動の2枠にし、「最初から」ではセーブを消さない理由
- [0020-ending-on-leaving-home.md](docs/decisions/0020-ending-on-leaving-home.md) — ゲームの終わりを「20歳」から「子どもの巣立ち」に変え、進路で巣立つ年齢を変えた理由
- [0021-yearly-income-tax.md](docs/decisions/0021-yearly-income-tax.md) — 給料の天引きを一律の手取り率から、年単位の税金（年末調整・確定申告・住民税）にした理由
- [0025-hud-visibility-on-panel-open.md](docs/decisions/0025-hud-visibility-on-panel-open.md) — サポート画面・人物詳細パネル表示時のHUDボタン排他非表示制御
- [0026-tokyo-018-support-payout-schedule.md](docs/decisions/0026-tokyo-018-support-payout-schedule.md) — 018サポートを4・8・12月にまとめて支給する理由
- [0027-postnatal-care-and-child-medical-aid.md](docs/decisions/0027-postnatal-care-and-child-medical-aid.md) — 産後ケア・子ども医療費助成のゲーム用モデルと、特別支援教育就学奨励費を保留する理由
- [0029-event-rate-store-and-conditions.md](docs/decisions/0029-event-rate-store-and-conditions.md) — 発生率の補正を EventRateModifiers に預け、発生条件（年齢帯・ストレス段階）を部品にした理由
- [0030-monthly-independent-event-lottery.md](docs/decisions/0030-monthly-independent-event-lottery.md) — イベントを悪い・良いで別々に月ごとに抽選し、確率をストレスと発生率補正で決めた理由
- [0031-fixed-events-and-event-save.md](docs/decisions/0031-fixed-events-and-event-save.md) — 固定イベント（誕生日など）を抽選と別に持ち、イベントの状態（起きた記録・予約・補正）をセーブする理由
- [0032-minigame-schedule-june-december.md](docs/decisions/0032-minigame-schedule-june-december.md) — ミニゲームを毎年6月1日・12月1日（0歳6月1日が1回目）に出し、取りこぼしても同じ月のうちに出す理由
- [0033-no-runaway-until-elementary-ends.md](docs/decisions/0033-no-runaway-until-elementary-ends.md) — 小学生まではルールを覚える期間として家出させず、中学入学（12歳4月1日）から家出を判定する理由
- [0034-tutorial-panel.md](docs/decisions/0034-tutorial-panel.md) — チュートリアルを「画像＋見出し＋説明文」のページのデータにして共通の画面で出す理由と、家出のチュートリアルを12歳4月1日に出す理由
- [0035-tutorial-timing-in-data.md](docs/decisions/0035-tutorial-timing-in-data.md) — チュートリアルを出すタイミングをデータ（TutorialData）に持たせ、共通の TutorialScheduler で出す理由
- [0036-review-records-and-family-ending.md](docs/decisions/0036-review-records-and-family-ending.md) — 振り返り（成長グラフ・できごとの記録）と家庭の結末（家計・親の一文）の設計
- [0037-follow-up-removed-on-choice-and-dream.md](docs/decisions/0037-follow-up-removed-on-choice-and-dream.md) — 続きの予約を選ばれたときに消す理由と、将来の夢（DreamSystem）をストーリーの条件（DreamCondition）で見る理由
- [0038-school-and-path-with-event-dialogs.md](docs/decisions/0038-school-and-path-with-event-dialogs.md) — 学期末テスト・進路を Core に作り、判断の画面をイベントのダイアログで代用する理由
- [0039-path-panel-and-child-decides.md](docs/decisions/0039-path-panel-and-child-decides.md) — 進路の判断を専用パネルで出し、決めなかったときは子どもが自分の希望で決める理由
- [0040-monthly-budget-living-expenses.md](docs/decisions/0040-monthly-budget-living-expenses.md) — budget01〜12（東京都区部）に基づく月別生活変動支出の導入
- [0041-ledger-flat-expenses-and-event-only-other.md](docs/decisions/0041-ledger-flat-expenses-and-event-only-other.md) — 家計簿の毎月支出の独立表示と「その他」カテゴリのイベント限定化
- [0042-event-medical-to-other-and-remove-education-budget.md](docs/decisions/0042-event-medical-to-other-and-remove-education-budget.md) — イベント医療費の「その他」分類と月別教育費の撤廃
- [0043-monthly-living-expense-random-variance.md](docs/decisions/0043-monthly-living-expense-random-variance.md) — 月別変動生活費への±5%ランダム変動幅の導入
- [0044-washing-machine-event-expense-revision.md](docs/decisions/0044-washing-machine-event-expense-revision.md) — 洗濯機故障イベントの費用見直しと説明文改定
- [0054-school-age-supports-and-forgivable-loans.md](docs/decisions/0054-school-age-supports-and-forgivable-loans.md) — 中学・高校期の家計・学習支援と、受験合格時の貸付免除
- [0057-exam-challenge-loan-repayment.md](docs/decisions/0057-exam-challenge-loan-repayment.md) — 受験貸付の対象校進学による免除と、就職選択後の返済
- [0065-randomized-multistroke-tracing.md](docs/decisions/0065-randomized-multistroke-tracing.md) — なぞり書きの候補から6問を重複なしで選び、複数画を筆順どおり判定

---

## すでにあるもの（作る前にここを見る・2026-12-08 時点）

「まだ無い」と書いてある古い資料があっても、ここにあるものは**作り直さない**。

| 役割 | クラス | 場所 |
|---|---|---|
| 効果のデータと適用 | `Effect` / `EffectKind` / `EffectApplier`（家計簿つき `Apply(effects, LedgerSource)`） | `Assets/Maruyama/Scripts/Core/`・`Core/EffectKind.cs` |
| 人ごとのステータス・ストレス | `PersonStatus` → `ParentStatus` / `ChildStatus`、`Household` | `Core/` |
| 子の成長（勉強⇔遊び） | `ChildGrowthSystem` | `Core/` |
| 特性（永続）・状態（一時）・補正 | `TraitDefinition` / `TraitSet` / `ConditionDefinition` / `ConditionSet` / `ConditionSystem` / `StatModifier` | `Core/` |
| 時間 | `GameClock`（`PushPause`/`PopPause`）/ `DayTicker` / `MonthTicker` / `GameDate` | `Core/` |
| 終わり方 | `GameState.EndGame(GameEndReason)`・`OnGameEnded`、`RunawayWatcher`（家出）、`BankruptcyWatcher`（家計破綻） | `Core/` |
| 学校・進路・職業 | `TermTestSystem` / `AcademicRecord`、`PathSystem` / `PathDefinition` / `AdmissionCalc`、`CareerDefinition` / `CareerJudge` / `DreamSystem` | `Core/School/`・`Core/Path/`・`Core/Career/` |
| 結末・リザルト | `EndingFlow` / `EndingResultBuilder` / `FamilyEndingJudge` / `ResultTextTable`、`ResultScreenUI` | `Core/Ending/`・`UI/Result/` |
| 記録 | `LifeRecorder`（毎月の表・できごと。項目は `IMonthlyMetric` / `ILifeLogSource` を足す） | `Core/Records/` |
| お金 | `Ledger`（家計簿）/ `ExpenseManager` / `TaxManager` / `HouseholdIncome` / `WageAccrual`、昇進 `PromotionManager`・賞与 `BonusManager`・生活費 `MonthlyLivingExpenseManager`（有坂） | `Core/`・`Assets/Arisaka/` |
| 支援制度 | `SupportScheme` / `SupportManager` / `SupportPanelController` | `Core/`・`UI/` |
| イベント | `EventData` / `EventManager`（`OnEventResolved`）/ 条件 `EventConditionSO` 系、ストーリー `StoryState` / `StoryFlag` | `Assets/Maruyama/Scripts/Events/`・`Yamaguchi/Scripts/Story/` |
| セーブ | `SaveSystem`（2枠）＋ 各機能の `ISaveParticipant` | `Core/` |
| チュートリアル・ミニゲーム | `TutorialManager` / `TutorialScheduler`、`MiniGameManager` | `Core/Tutorial/`・`MiniGame/` |
| 編集ウィンドウ | メニュー「子育て」：支援制度／イベント／ストーリー／チュートリアル／デバッグ／数値の調整 | `Scripts/Editor/` |

`Core/` は `Assets/Yamaguchi/Scripts/Core/`。

**旧仕様の残り（新しいコードで使わない）**：`GameState.Stress` / `AddStress` / `OnStressChanged`。今も `EffectApplier` の `EffectTarget.Household`、`MealSelectionDialogUI` のテスト用の逃げ道、`Assets/Maruyama/StressUI.cs` だけが使っている。`GameState.OnGameOver` も移行期間用（巣立ちのときだけ）。新しいコードは `OnGameEnded` を使う。

---

## 未決定のまま残っている論点

実装で判断に迷ったらここを見る。勝手に決めず、人間に確認すること。

> 2026-12-08 更新：以前ここにあった「Effect の土台・ストレスの持ち方・特性の土台を誰が作るか」は、**どれも実装済み**なので消した（下の「すでにあるもの」）。

**仕様として未決定**

- **子どものステータス**：`ChildStatus` に実装済み。数値（伸び方・ストレス量）はたたき台。→ [docs/design/child-status.md](docs/design/child-status.md)
- **進路とエンディング**：仕組みは実装済み。職業の候補と重み・合格ラインは「たたき台のまま進める」と決定（2026-10-19）。学費・入学金・奨学金・大学の国公立／私立は**設計済み・未実装**。→ [docs/design/ending.md](docs/design/ending.md) 10章
- **家出までの日数**：`RunawayWatcher.runawayDays`（既定30日・Inspector）で実装済み。値は仮。→ [docs/design/child-status.md](docs/design/child-status.md) 4章
- **カレンダー機能の仕様**：主要な仕様は決定済み（[docs/decisions/0010-calendar-follows-reality.md](docs/decisions/0010-calendar-follows-reality.md)）。残りは状態の色と画面サイズ（たたき台）だけ。→ [docs/design/calendar-system.md](docs/design/calendar-system.md) 7章
- **家族構成**：**父・母・子ども1人に決定。** ひとり親・子どもの人数は、基礎ができてから追加する。
- **テンポ**：巣立ちまで高卒ルートで約1時間50分、大卒ルートで約2時間15分。判断画面で止まるぶんさらに長くなる。速度設定でどう調整するか。
