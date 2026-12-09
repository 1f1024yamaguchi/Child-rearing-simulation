---
title: 機能実装ハンドアウト（3人向け）
updated: 2026-09-21
status: 運用中
related: [docs/code/architecture.md]
---

> ⚠ **2026-12-08 追記：このハンドアウトは 9月の古い記録です。** サンプルコードの `GameState.Stress` / `AddStress` は旧仕様（ストレスは `PersonStatus` が人ごとに持つ）、`Effect` / `EffectApplier` などここで「これから作る」としているものは**すべて実装済み**。新しく作らず、[AGENTS.md](../../AGENTS.md) の「すでにあるもの」を見ること。

> 📌 このハンドアウトは「まず1機能を動かす」ための最短手順です。
> 土台の正確な API・時間の流れ・未実装の一覧は [../code/architecture.md](../code/architecture.md) を参照してください。
> ハンドアウト中の `GameHUD` は現在 `MainTestHUD` ほかに分かれています。また親のストレスは `ParentStatus` 側にも存在するため、どちらを使うかは実装前に確認してください。

# 子育てゲーム 機能実装ハンドアウト（3人向け）

土台（GameState / GameClock / GameHUD）はできています。ここから **1人1機能ずつ**、
GameHUD と同じ「GameState を叩くだけ」のやり方で作ります。
他人のコードには触らず、`GameState` の窓口だけを使うので、並行作業しても競合しません。

**担当（2026-09-21 時点。これが最新）：**
- 有坂さん … 食事のランク選択と効果 → [../design/food-system.md](../design/food-system.md)
- 草尾さん … カレンダー機能（申請期限の管理・メモ） → [../design/calendar-system.md](../design/calendar-system.md)
- 丸山さん … メリット／デメリットイベントの発生 → [../design/events.md](../design/events.md)

> ⚠ 下の ②③ のサンプルコードは**担当が変わる前のもの**です。`GameState` の叩き方の見本としては今も有効なので残してありますが、作るものは上の表に従ってください。

---

## 共通ルール（全員必読）

`GameState` が全パラメータの唯一の窓口です。自分でフィールドを持たず、必ずこの窓口を使います。

### 値を変えたいとき（書き込み）

```csharp
GameState.I.AddMoney(-1500);   // お金を1500円減らす（プラスで増やす）
GameState.I.AddStress(+5);     // ストレスを5増やす（マイナスで減らす）
```

- 値は自動でクランプされます（ストレス0〜100、お金は0未満にならない）。
- 変えると `GameHUD` が自動で画面表示を更新します。自分で表示を書く必要はありません。

### 値を表示したいとき（読み取り・購読）

```csharp
GameState.I.OnStressChanged += (stress) => { /* 表示を更新 */ };
int now = GameState.I.Money;   // 今の値を直接読む
```

### 使えるAPI一覧

| やりたいこと | 書くコード |
|---|---|
| お金を増減 | `GameState.I.AddMoney(int)` |
| ストレスを増減 | `GameState.I.AddStress(int)` |
| 今のお金/ストレス/年齢を読む | `GameState.I.Money` / `.Stress` / `.AgeDays` |
| 値の変化を受け取る | `OnMoneyChanged` / `OnStressChanged` / `OnAgeChanged` |

### 守ること
- スクリプトは自分の機能フォルダに置く（例：`Assets/自分の名前/Scripts/`）。
- 自分のUIは**プレハブ化**して、同じシーンファイルを2人が同時に編集しない（Gitの競合防止）。
- ボタンの `OnClick` に自分のメソッドを割り当てて動かす。

---

## ① 有坂さん：食事のランク選択と効果（MealSystem）

> グレードは最安値／普通／高級の3段階。効果の数値は [../design/food-system.md](../design/food-system.md) 1章の表を参照（調整前のたたき台）。

**概要**：食事を選ぶとお金とストレスが変わる。
- いい食事 … ストレスは下がるが、お金が減る
- 安い食事 … お金の減りは緩いが、ストレスが増える

**GameStateとの接点**：`AddMoney` と `AddStress` を呼ぶだけ。

```csharp
using UnityEngine;

public class MealSystem : MonoBehaviour
{
    // いい食事：ストレス-8 / お金-1500
    public void ChooseGoodMeal()
    {
        GameState.I.AddMoney(-1500);
        GameState.I.AddStress(-8);
    }

    // 安い食事：ストレス+5 / お金-500
    public void ChooseCheapMeal()
    {
        GameState.I.AddMoney(-500);
        GameState.I.AddStress(+5);
    }
}
```

**組み込み方**：空GameObjectにこのスクリプトを付け、「いい食事」ボタンの OnClick に `ChooseGoodMeal`、「安い食事」ボタンに `ChooseCheapMeal` を割り当てる。
**確認**：ボタンを押すと yen と stress の表示が変わればOK。

---

## ② 政府支援システム（SupportSystem）※旧・草尾さん担当

> 現在の草尾さんの担当は**カレンダー機能**（[../design/calendar-system.md](../design/calendar-system.md)）です。以下は `GameState` の呼び出し方の見本として残しています。

**概要**：社会制度を使うと、お金が少し動く代わりにストレスが下がったり支援金が出る。
- 児童手当 … 支援金が入り、少し安心（ストレス減）
- 保育サービス … お金は減るが、ストレスが大きく減る

**GameStateとの接点**：`AddMoney` と `AddStress`。数値バランスは草尾さんが調整。

```csharp
using UnityEngine;

public class SupportSystem : MonoBehaviour
{
    // 児童手当：支援金+10000 / ストレス-5
    public void ApplyChildAllowance()
    {
        GameState.I.AddMoney(+10000);
        GameState.I.AddStress(-5);
    }

    // 保育サービス利用：お金-3000 / ストレス-12
    public void UseNurseryService()
    {
        GameState.I.AddMoney(-3000);
        GameState.I.AddStress(-12);
    }
}
```

**組み込み方**：制度ごとのボタンを作り、OnClick に各メソッドを割り当てる。
**発展**：1回しか使えない制度は `bool used` を持たせてガードする。
**確認**：ボタンを押すと yen / stress が想定どおり動けばOK。

---

## ③ 仕事／勉強タスクシステム（TaskSystem）※旧・丸山さん担当

> 現在の丸山さんの担当は**メリット／デメリットイベントの発生**（[../design/events.md](../design/events.md)）です。以下は `GameState` を読んで判定する書き方の見本として残しています。

**概要**：仕事や勉強のタスクに挑戦する。**ストレスが高いほど失敗しやすい**。
- 成功 … お金が入る（＋少しストレス）
- 失敗 … 報酬なし、ストレスが増える

**GameStateとの接点**：`Stress` を読んで成否判定し、`AddMoney` / `AddStress` を呼ぶ。

```csharp
using UnityEngine;

public class TaskSystem : MonoBehaviour
{
    [SerializeField] private int reward = 8000;  // 成功報酬

    public void TryWorkTask()
    {
        var s = GameState.I;

        // ストレスが高いほど失敗率アップ（stress% の確率で失敗）
        bool success = Random.Range(0, 100) >= s.Stress;

        if (success)
        {
            s.AddMoney(reward);
            s.AddStress(+4);
        }
        else
        {
            s.AddStress(+10);   // 失敗：報酬なし・ストレス増
        }
    }
}
```

**組み込み方**：「仕事する」ボタンの OnClick に `TryWorkTask` を割り当てる。
**発展**：成功／失敗の結果を `OnStressChanged` で受けて、テキストやエフェクトで見せる。
**確認**：ストレスを高くしてから何度も押すと失敗が増える＝判定が効いているのが分かる。

---

## 動作確認の共通手順

1. `GameStateManager` があるシーン（test）を開く。
2. 自分の機能のボタンを配置し、OnClick にメソッドを割り当てる。
3. 再生 → ボタンを押す → yen / stress の表示が動けば成功。
4. 早送りで時間経過を見たいときは `GameClock` の `Seconds Per Day` を 0.1 などに下げる。

> ポイント：3機能とも「GameState を叩くだけ」で完結します。土台の中身を知らなくても作れるので、
> 分からない所はボタン→メソッドの割り当てだけ確認すれば動きます。
