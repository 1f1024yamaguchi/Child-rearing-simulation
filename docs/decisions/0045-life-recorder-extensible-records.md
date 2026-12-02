---
title: 毎月の記録とできごとの記録（LifeRecorder）を「キーつきの表」と「1項目1クラスの登録」で持つ
updated: 2026-11-25
status: 採用
---

# 毎月の記録とできごとの記録（LifeRecorder）を「キーつきの表」と「1項目1クラスの登録」で持つ

## 背景
振り返り（成長グラフ・できごとの記録）と家庭の結末、親の平均ストレス・平均バランスは、プレイ中の毎月の値の履歴が無いと作れない。今は `EndingResultBuilder` が終わった日の値で代用している。
記録したい項目はこれからも増える（奨学金・ミニゲーム・身長など）ので、項目を足すたびにデータ・セーブ・画面を直す形は避けたい。

## 決定
- 毎月の値は `MonthlyTable`（列の名前 `keys` ＋ 行ごとの `int` の配列）で持つ。値が無い月は `NoValue`。途中で列が増えたら末尾に足し、古い行は NoValue で埋める。
- 項目は `IMonthlyMetric`（キー・表示名・今の値）を1項目1クラスで作り、`MonthlyMetricRegistry` に1行で登録する。
- できごとは `LifeLogEntry`（種類は文字列の定数・表示用の文は記録時に作る）。記録する元は `ILifeLogSource`（購読と解除）を1つ1クラスで作り、`LifeLogSourceRegistry` に1行で登録する。
- `LifeRecorder` は登録された項目と元を回すだけで、中身を知らない。セーブのキーは `"liferecord"`。
- 家計簿（Ledger）とは役割を分ける：お金の費目別の内訳は家計簿の年のまとめを `EndingResult` に写し、LifeRecorder は持たない。

## 検討した他の案と、採らなかった理由
- 項目ごとにフィールドを並べた `MonthlySnapshot`（review-records.md の最初の案）… 足すたびにデータ・セーブ・グラフを直す必要がある
- `Dictionary<string,int>` を毎月持つ … JsonUtility で保存できず、キーの文字列を毎月持つのでセーブが大きくなる
- できごとの種類を enum にする … 足すたびに enum を直す。セーブに数字で残るので並びを変えられない
- 登録をリフレクションで自動で集める … 足しただけで動く反面、何が動いているか見えにくく、WebGL での動きも確かめにくい

## 結果・影響
- 振り返り・家庭の結末・親の平均を正式な値にできる（antigravity-life-recorder.md 依頼L1〜L5）
- review-records.md 6章の `MonthlySnapshot` / `LifeLogKind`（enum）をこの形に置き換える
- 奨学金のできごとは `ScholarshipLogSource` を足すだけで記録に入る
