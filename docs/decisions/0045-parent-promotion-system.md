---
title: 父母独立の昇進システム（経験値・勤続期間・職位ストレス補正）の実装
updated: 2026-12-09
status: 採用
---

# 父母独立の昇進システム（経験値・勤続期間・職位ストレス補正）の実装

## 背景
既存の親ステータス（`ParentStatus`）には `JobRank`（平社員・主任・係長・課長・部長）および `SetRank()` による月給更新の土台が存在していたが、実際に職位が上がる条件・経験値管理・昇進判定・職位に応じたストレス負荷の仕組みが未実装であった。
そこで既存の WORK・LIFE システム、ストレス管理、産休・育休・時短勤務を維持したまま、`Assets/Arisaka/` 内で完結する昇進システムを追加することとした。

## 決定
1. **職位は既存の `ParentStatus.JobRank`（5段階）を使用**
   - 順番は `平社員(0) → 主任(1) → 係長(2) → 課長(3) → 部長(4)` とし、`部長` を最終職位としてそれ以上の判定を行わない。
   - 「仕事評価」の概念は設けず、「仕事経験値」と「現職位での勤続期間」で判定する。
2. **ゲーム内時間・勤務日判定（`WorkCalendarHelper`）**
   - 既存の日付システム（`GameDate`・`DayTicker.OnDayCompleted`）を利用し、独立した時間管理は作らない。
   - 0歳1月1日（`ageDays = 0`）を月曜日基準とし、月〜金を勤務日、土日および日本の国民の祝日（固定祝日・ハッピーマンデー・春分/秋分・振替休日・国民の休日）を休日として経験値を加算しない。
3. **仕事経験値（0〜100・小数内部管理・整数表示）**
   - 勤務日にのみ1日1回加算し、100で上限保持する。
   - 初期設定値（WORK割合 20/40/60/80/100%）：`0.02 / 0.05 / 0.08 / 0.11 / 0.14`（調整可能）。
   - 時短勤務（`WorkMode.ShortTime`）は給料と同じ **80%（0.8倍）** の経験値補正。
   - 産休・育休は加算せず、過去の経験値や勤続も減少しない。
4. **昇進判定（毎年4月1日・10月1日）と飛び級禁止**
   - 年度と判定月を記録し各日1回のみ判定。
   - 経験値 100 到達・必要勤続期間（日本の一般企業を参考に 平社員→主任 3年 / 主任→係長 3年 / 係長→課長 4年 / 課長→部長 5年）・`部長` 未満・休業中でない、をすべて満たした場合に昇進イベントダイアログを表示（`GameClock.PushPause()` で時間停止）。
   - 「昇進を受け入れる」で必ず1段階のみ昇格し経験値・現職位勤続を0へリセット。「昇進を断る」で現状維持（経験値・勤続を減らさず次回機会を残す）。
5. **職位によるストレス補正（親・子）**
   - 既存の `ParentStressSystem`・`ChildGrowthSystem` は変更せず、`DayTicker.OnDayCompleted` で補正分を追加加算する。
   - 親：職位が高いほど WORK 割合に応じた負担を増やす。産休・育休中もわずかなストレス（+0.8/日）を加算する。
   - 子：5つの年齢帯（0〜3歳 / 4〜6歳 / 7〜12歳 / 13〜15歳 / 16〜18歳以上）ごとの特徴に応じて、親の職位・WORK/LIFE・時短勤務によるストレス補正を追加する。
6. **昇進機能のチュートリアル（[ui-tutorial.md](../code/ui-tutorial.md) 準拠）**
   - `Assets/Arisaka/Resources/Tutorial_Promotion.asset`（`TutorialData`、`id = "promotion"`、`timing.kind = Manual`、1ページ構成・見出し「昇進」＋ドット絵 `Assets/Arisaka/Images/tutorial_promotion.png`）を作成。
   - 両親いずれかの仕事経験値が半分（`maxExperience * 0.5f` = `50`）に到達した際、`PromotionManager` から `TutorialManager.I.ShowOnce` を1回だけ呼び出す。

## 検討した他の案と、採らなかった理由
- **`ParentStatus.JobRank` に「役員」を追加して Core ファイルを編集する案**
  - 採らなかった理由：他メンバーの担当領域（`Assets/Yamaguchi/`）および既存シーンのシリアライズ配列に影響を与えず、`Assets/Arisaka/` 内で完結させるため。

## 結果・影響
- 新規追加（すべて `Assets/Arisaka/` 内）：
  - `PromotionSettings.cs`
  - `WorkCalendarHelper.cs`
  - `PromotionManager.cs`
  - `PromotionDialogUI.cs`
  - `PromotionCardRowsUI.cs`
  - `Resources/Tutorial_Promotion.asset`
  - `Images/tutorial_promotion.png`
- 既存の `ParentStatus.SetRank` を通じて月給・日給・税金・賞与・親カード・エンディングが自動連動する。
