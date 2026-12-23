---
title: 設計判断の履歴（ADR）
updated: 2026-12-21
status: 運用中
---

# 設計判断の履歴（ADR）

「なぜそうなっているか」を1判断1ファイルで残す場所。後から参加した人・AI が、過去の判断を知らずにひっくり返すのを防ぐためのもの。

## 書き方

- ファイル名：`0003-短い英語の要約.md`（連番 + ハイフン区切り）
- テンプレート：[_template.md](_template.md)
- **番号の取り方**：作る前に Pull し、`docs/decisions/` の一番大きい番号＋1 を使う。同じ番号が2本になったら、数字だけで参照されていないほうを空いている番号に振り直す（2026-12-02、0014・0022・0024・0037・0038 の重なりを 0048〜0053 に振り直した）。
- **一度書いた ADR は書き換えない。** 判断を覆すときは新しい ADR を追加し、古い方の frontmatter の `status` を `廃止` にして、新しい ADR へのリンクを追記する。

## 一覧

| # | タイトル | 状態 |
|---|---|---|
| [0001](0001-realtime-time-model.md) | ターン制ではなくリアルタイム進行にする | 採用 |
| [0002](0002-support-systems-have-drawbacks.md) | 支援制度に必ずデメリットを持たせる | 採用 |
| [0003](0003-pause-while-calendar-open.md) | カレンダーを開いている間はゲームの進行を止める | 廃止（0004 に統合） |
| [0004](0004-pause-during-decisions.md) | プレイヤーが判断する画面を開いている間は時間を止める | 採用 |
| [0005](0005-per-person-stress.md) | ストレスは人ごとに持ち、全員に及ぶ効果は一律に適用する | 採用 |
| [0006](0006-effect-model.md) | 効果は共通の Effect リストで表現する | 採用 |
| [0007](0007-traits-and-conditions.md) | 特殊能力は「永続の特性」と「一時の状態」に分け、どちらも補正として扱う | 採用 |
| [0008](0008-calendar-ui-implementation.md) | カレンダー画面のUI構成と時間停止連動の実装 | 採用 |
| [0009](0009-real-calendar-months.md) | 1ヶ月は実際の暦の日数（28〜31日）とし、1年365日で回す | 採用 |
| [0010](0010-calendar-follows-reality.md) | カレンダーの予定と期限切れは現実の制度と同じ扱いにする | 採用 |
| [0011](0011-pause-while-open-component.md) | 時間を止めるのは「画面が表示されている間」とし、画面に PauseWhileOpen を付けるだけにする | 廃止 |
| [0012](0012-birth-day-is-monday.md) | 生まれた日（0歳1月1日）を月曜日とし、7日周期で曜日を回す | 廃止 |
| [0013](0013-child-stress-per-day-and-badge-removal.md) | 子どものストレス計算を1日あたりに変更し、カードのストレス段階バッジを廃止する | 採用 |
| [0014](0014-support-state-in-manager.md) | 制度の状態は SupportManager が一元で持ち、効果は EffectApplier で適用する | 採用 |
| [0015](0015-real-money-and-expenses.md) | お金は実際の円で扱い、無償化は支出を減らす形で作る | 採用 |
| [0016](0016-calendar-shows-only-player-plans.md) | カレンダーにはプレイヤーが書いた予定だけを載せる（制度の締め切りは自動で載せない） | 採用 |
| [0017](0017-company-support-work-mode.md) | 会社の制度は親の「働き方の状態」と給料連動の支給で作り、段階的に実装する | 廃止（0049に統合） |
| [0018](0018-calendar-plan-display-and-hover-popup.md) | 制度カードからのカレンダー追加と期限の簡易表示・ホバー詳細ポップアップ | 採用 |
| [0019](0019-two-save-slots.md) | セーブはオートと手動の2枠にし、「最初から」ではセーブを消さない | 採用 |
| [0020](0020-ending-on-leaving-home.md) | ゲームの終わりを「20歳」から「子どもの巣立ち」に変え、進路で巣立つ年齢を変える | 採用 |
| [0021](0021-yearly-income-tax.md) | 給料の天引きを一律の手取り率から、年単位の税金（源泉徴収・年末調整・確定申告・住民税）に置き換える | 採用 |
| [0022](0022-expense-cover-rules.md) | 無償化（支出の肩代わり）の効き方と家計簿への載せ方 | 採用 |
| [0023](0023-ledger-ui-implementation.md) | 家計簿画面（月ごと・年ごと）の UI 構成とデータ集計方式 | 採用 |
| [0024](0024-bankruptcy-and-game-end-reasons.md) | ゲーム終了理由の共通化（GameEndReason）と家計破綻・赤字警告の導入 | 採用 |
| [0025](0025-hud-visibility-on-panel-open.md) | サポート画面・人物詳細パネル表示時のHUDボタン排他非表示制御 | 採用 |
| [0026](0026-tokyo-018-support-payout-schedule.md) | 018サポートは4・8・12月に対象月分をまとめて支給する | 採用 |
| [0027](0027-postnatal-care-and-child-medical-aid.md) | 産後ケアと子ども医療費助成をゲーム用の簡略モデルとして定義する | 廃止（産後ケアのストレス効果のみ） |
| [0028](0028-postnatal-care-stress-fixed-reduction.md) | 産後ケアのストレス効果を固定値10減少にする | 採用 |
| [0029](0029-event-rate-store-and-conditions.md) | 発生率の補正を EventRateModifiers に預け、発生条件を部品にする | 採用 |
| [0030](0030-monthly-independent-event-lottery.md) | イベントは悪い・良いを別々に月ごとに抽選し、確率はストレスと発生率補正で決める | 採用 |
| [0031](0031-fixed-events-and-event-save.md) | 固定イベントを抽選と別に持ち、イベントの状態をセーブする | 採用 |
| [0032](0032-minigame-schedule-june-december.md) | ミニゲームは毎年6月1日・12月1日（0歳6月1日が1回目）に出す | 採用 |
| [0033](0033-no-runaway-until-elementary-ends.md) | 小学生までは家出しない（中学入学から家出の判定を始める） | 採用 |
| [0034](0034-tutorial-panel.md) | チュートリアルは「画像＋見出し＋説明文」のページをデータで持ち、共通の画面で出す | 採用 |
| [0035](0035-tutorial-timing-in-data.md) | チュートリアルを出すタイミングはデータに持たせ、共通のスケジューラで出す | 採用 |
| [0036](0036-review-records-and-family-ending.md) | リザルトに家庭の結末と振り返り（成長グラフ・できごとの記録）を足し、図鑑と平凡の結末は作らない | 採用 |
| [0037](0037-follow-up-removed-on-choice-and-dream.md) | 続きの予約は選ばれたときに消す／将来の夢を条件の部品で見る | 採用 |
| [0038](0038-school-and-path-with-event-dialogs.md) | 学期末テスト・進路を Core に作り、判断の画面はイベントのダイアログで代用する | 一部置き換え（判断の画面は ADR 0039 で専用パネルになった） |
| [0039](0039-path-panel-and-child-decides.md) | 進路の判断を専用パネルで出し、決めなかったときは子どもが自分の希望で決める | 採用 |
| [0040](0040-monthly-budget-living-expenses.md) | budget01〜12（東京都区部）に基づく月別生活変動支出の導入 | 採用 |
| [0041](0041-ledger-flat-expenses-and-event-only-other.md) | 家計簿の毎月支出の独立表示と「その他」カテゴリのイベント限定化 | 採用 |
| [0042](0042-event-medical-to-other-and-remove-education-budget.md) | イベント医療費の「その他」分類と月別教育費の撤廃 | 採用 |
| [0043](0043-monthly-living-expense-random-variance.md) | 月別変動生活費への±5%ランダム変動幅の導入 | 採用 |
| [0044](0044-washing-machine-event-expense-revision.md) | 洗濯機故障イベントの費用見直しと説明文改定 | 採用 |
| [0045](0045-parent-promotion-system.md) | 父母独立の昇進システム（経験値・勤続期間・職位ストレス補正）の実装 | 採用 |
| [0045](0045-life-recorder-extensible-records.md) | 毎月の記録とできごとの記録（LifeRecorder）を「キーつきの表」と「1項目1クラスの登録」で持つ | 採用 |
| [0046](0046-scholarship-by-event-with-interest.md) | 奨学金を高3の予約採用のイベントで申し込ませ、成績の判定と利息込みの返済まで見せる | 採用 |
| [0047](0047-public-private-schools.md) | 公立／私立の差は大学だけにし、高校は私立ベース（授業料は就学支援金で消え、入学金だけ払う）にする | 採用 |
| [0048](0048-meal-selection-system.md) | 毎月1日の食事選択強制イベントと給料日引き落としの実装 | 採用 |
| [0049](0049-short-time-balance.md) | 時短勤務中のワークライフバランスを0.2に固定する | 採用 |
| [0050](0050-game-speed-control.md) | 倍速機能（通常・2x・3x）の導入と日次処理の完全実行モデル | 採用 |
| [0051](0051-semi-annual-bonus-system.md) | 6月・12月の賞与（ボーナス）支給と源泉徴収税額算出モデル | 採用 |
| [0052](0052-spotlight-interactive-system-tutorial.md) | スポットライト型システムチュートリアル（暗幕くり抜きとプレイヤー操作誘導）の導入 | 採用 |
| [0053](0053-month-end-settlement-for-ledger.md) | 家計簿の収支・支出を月末締めで当月に記録する設計への変更 | 採用 |
| [0056](0056-ronin-yobikou-and-review.md) | 浪人したら予備校に通うかを選ばせ（予備校代・勉強の伸び×1.4）、浪人中の7月に進路を見直せるようにする。専門学校の学費は全分野の平均 | 採用 |
| [0055](0055-charge-months-and-enrolled-path-condition.md) | 入学金・半期払いを「払う月」つきの支出の段で表し、進路の条件で入学前／在学中を見分ける | 採用 |
| [0057](0057-exam-challenge-loan-repayment.md) | 受験チャレンジ支援貸付は対象校に進学すれば免除し、就職時は翌月から無利子で30回返済する | 採用 |
| [0058](0058-scholarship-kijun-from-tax-records.md) | 奨学金の家計の基準を、年収ではなく税金の記録から出す算定基準額（JASSO と同じ式・公表値の基準）で判定する | 採用 |
| [0059](0059-scholarship-grace-interest.md) | 第二種奨学金の返済額に、借り終わってから返し始めるまで（据置期間）の利息を入れる | 採用 |
| [0060](0060-scholarship-in-result.md) | リザルトの奨学金は「借りた分」と「稼いだお金」を分け、増額は第二種と別行で返済の見込みを出す | 採用 |
| [0061](0061-unloadable-old-saves.md) | 読めない古いセーブは、版とゴールの有無で見分けて「続きから」で選べなくする | 採用 |
| [0062](0062-senmon-fee-by-dream.md) | 専門学校の学費は、分野を選ぶ画面を作らず、子どもの夢（職業）ごとの学費表から決める | 採用 |
| [0063](0063-tidying-minigame.md) | 幼児期のミニゲームとして既存の枠組みにお片付けを追加する | 採用 |
| [0064](0064-elementary-minigames.md) | 小学生期のミニゲームになぞり書きと探し物を追加する | 採用 |
| [0065](0065-randomized-multistroke-tracing.md) | なぞり書きの候補から6問を重複なしで選び、複数画を筆順どおり判定する | 採用 |
