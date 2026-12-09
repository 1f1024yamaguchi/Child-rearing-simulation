---
title: 通しプレイ（誕生〜独り立ち・リザルト）に必要な残りの基礎項目
updated: 2026-12-09
status: 整理メモ
related: [docs/code/architecture.md, docs/design/ending.md, docs/design/review-records.md, docs/design/school-ownership.md, docs/design/scholarship.md]
---

# 通しプレイ（誕生〜独り立ち・リザルト）に必要な残りの基礎項目

> 2026-12-08 時点のコードとシーンを照合した整理メモ。§1 と §2 は 2026-12-09 に更新（§1 は全部シーンに置き済み。§2 の実装手順は依頼文を改訂）。

---

## 0. 現状どこまで通っているか

**「0歳から育てて巣立ち（独り立ち）し、`end` シーンのリザルト画面へ遷移してタイトルへ戻る」という1本のシステム導線自体はすでに動作する。**

- **シーン遷移**（Build Settings 登録済み）
  - `Assets/Yamaguchi/scenes/Start_scene.unity`（タイトル）
  - → `Assets/Yamaguchi/scenes/Main_test2.unity`（本編）
  - → `Assets/Yamaguchi/scenes/end.unity`（リザルト）
- **すでに動いている土台**
  - タイトル → 名前のシーン（`name_scene`、12/09）→ 本編。食事・支援制度・税金・イベント・ミニゲーム・セーブ2枠
  - `SchoolBootstrap` による自動起動（`TermTestSystem` / `PathSystem` / `PathPanelUI`）：学期末テスト・高校受験・高3の進路選択・一般／推薦入試・浪人・留年・進路に応じた巣立ち日（`GoalAgeDays`）の更新
  - `LifeRecorder` による自動記録：毎月のステータス推移とできごとログの収集・セーブ
  - `EndingFlow` による終了処理：巣立ち・家出・家計破綻で `EndingResult` を組み立て、`RecordStore` に保存して `end` シーンへ遷移
  - `ResultScreenUI` による結果表示：なった職業・将来の夢・家庭の結末（家計の一文／子育ての一文／親の最終状態）・お金のまとめ・年別家計簿（`LedgerPanel` 配置済み）

そのうえで、**「子育てシミュレーションとして通しプレイ〜リザルトが基礎として成立する」ために残っている項目**は以下の2段階（計6項目）＋通しバランス確認。

---

## 1. スクリプトは実装済みだが「シーン未配置」の UI（すぐ繋げる基礎）

> **12/09：3つとも配置済み**（`ReviewScreen` プレハブを end とタイトルに、`RecordListUI` をタイトルに、`GrowthGaugeLabelUI` を本編に）。Unity で動きを確かめた記録はまだ無い（§3 の通し確認で見る）。下の説明は経緯として残す。

コードは完成しているが、各シーンにまだ置かれていないため画面に出ていないもの（[../code/architecture.md](../code/architecture.md) 7章）。

- [x] **1. リザルト画面の「振り返り」欄の有効化（`end.unity`）**
  - `ReviewScreenUI`（成長グラフ・所持金グラフ・母／父の20年・できごとの記録）は実装済みだが、`end.unity` に未配置。
  - 未配置の間は `ResultScreenUI` が振り返り欄（`review_divider` 以下）を自動で非表示にしている。
  - ※ `LedgerPanel.prefab` は `end.unity` に配置済み。
- [x] **2. タイトル画面の「育成記録」一覧パネル（`Start_scene.unity`）**
  - クリア時に `RecordStore` へ記録は保存されるが、`Start_scene.unity` に `RecordListUI` と詳細表示用の `ReviewScreenUI` が未配置のため、タイトル画面から過去の独り立ち記録を開けない。
- [x] **3. 本編 HUD の成長ゲージのゴール表記（`Main_test2.unity`）**
  - 進路決定後にゴールが「高校卒業（18歳3月末）」から「巣立ち（20歳／22歳…）」へ伸びたことを表示する `GrowthGaugeLabelUI` が `Main_test2.unity` に未配置。

---

## 2. 高校卒業〜独り立ちまでの「進路とお金」の基礎ロジック（設計済み・未実装）

現在 `Assets/Yamaguchi/Data/Expenses/` にある支出データは**高校まで**しか無く、**専門・大学に進学して20〜22歳までプレイが伸びても学費が0円で親の給料が貯まり続けるだけ**になる。後半のゲーム性を成立させるには以下の3つが必要。

- [ ] **4. 進学・在学にかかるお金（12/09：高校の入学金・大学の学費は済み。専門学校と予備校代が残り）（入学金・授業料・予備校代）**
  - 高校の入学金（中3・3月）、大学・専門の入学金（高3・3月先払い）と半期ごとの授業料・施設設備費、浪人中の予備校代。
  - 現在 `PathDefinition` には費用の項目がまだ無い。
  - 参照：[path-money-handoff.md](path-money-handoff.md)・[../design/school-ownership.md](../design/school-ownership.md)
- [ ] **5. 大学の「国公立／私立」選択（12/09：大学と高校は済み。専門学校の分野が残り）と、専門学校の分野選択（＋高校の私立ベース統一）**
  - 現在 `Resources/Paths/` の大学アセットは `Path_univ.asset` の1つのみ。
  - 合格ラインと学費が異なる「国公立大学／私立大学」への分割、専門学校の分野（`SenmonField`）選択、高校を私立ベース（月38,100円を就学支援金で全額肩代わり＋入学金のみ自己負担）に統一する変更が未実装。
  - 参照：[../design/school-ownership.md](../design/school-ownership.md)／実装手順：[antigravity-school-ownership.md](antigravity-school-ownership.md)（依頼 P1・E0・P2〜P4。12/09 にコードと照合して改訂）
- [ ] **6. 奨学金・修学支援新制度と、リザルトでの返済表示**
  - 高3・5月の予約採用イベント（給付型・第一種・第二種）、高3・9月の選考結果、在学中の毎月振込・適格認定（成績／年収見直し）。
  - リザルト画面での **「借りた総額・卒業後の毎月返済額と年数（利息込み）」** の表示（現状 `EndingResult.totalScholarship` は常に `0`）。
  - 参照：[../design/scholarship.md](../design/scholarship.md)／実装手順：[antigravity-scholarship.md](antigravity-scholarship.md)（依頼 S1〜S5）

---

## 3. 進める順番と通し確認

1. **シーン配置の接続（§1 の 1〜3）**
   - スクリプトを作り直さず、既存の `ReviewScreenUI` / `RecordListUI` / `GrowthGaugeLabelUI` を各シーンに配置・配線して動作確認する。
2. **進路の分岐と学費 → 奨学金の順で実装（§2 の 4〜6）**
   - 奨学金を先に入れると学費が無いためただのお小遣いになってしまう。[antigravity-school-ownership.md](antigravity-school-ownership.md) の順序どおり **P1（国公立／私立）→ E0（決まった月だけ払う支出）→ S1（大学の学費）→ P4（専門分野）→ S2以降（奨学金）**（P2 の高校入学金は E0 のあと任意のタイミング。12/09 改）で進める。
3. **通しプレイでの基礎バランス・テンポ確認**
   - 倍速 UI（`Assets/Arisaka/GameSpeedUI.cs`）を使って 0歳〜独り立ちまで複数ルート（高卒就職／専門／国公立大／私立大）を通し、家計破綻・家出の起きやすさ、テスト合格ライン、実プレイ時間（等速だと約2時間＋判断停止）のテンポを調整する。
