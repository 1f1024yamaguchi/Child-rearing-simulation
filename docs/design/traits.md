---
title: 特性（Trait）と状態（Condition）
updated: 2026-12-08
status: 実装済み（TraitSet・ConditionSystem・StatModifier。数値はたたき台）
related: [docs/design/effects.md, docs/design/child-status.md, docs/design/events.md, docs/code/architecture.md]
---

# 特性（Trait）と状態（Condition）

> 「勉強が得意」「ストレスに強い」のような **特殊能力**と、「風邪気味」「絶好調」のような **一時的な状態**の持ち方を決める。
> どちらも母親・父親・子どもの **誰にでも付く**。付けるのは **イベント**（丸山担当）。
> → 経緯は [../decisions/0007-traits-and-conditions.md](../decisions/0007-traits-and-conditions.md)

---

## 1. 考え方

特殊能力も状態も、やっていることは同じ。

> **その人のステータスの動き方を、恒常的にずらす。**

食事やイベントの `Effect` が「その場で1回だけ値を動かす」のに対して、こちらは **掛かりっぱなしの補正**。
なので中身は同じ形にして、**違いは寿命だけ**にする。

| | Trait（特性・特殊能力） | Condition（状態） |
|---|---|---|
| 例 | 勉強が得意、ストレスに強い、要領がいい | 風邪気味、絶好調、寝不足 |
| 寿命 | **永続**（外れない） | **一時**（残り日数が 0 で外れる） |
| 付ける | イベント | イベント |
| UI | ステータス欄の「特性」行 | ステータス欄の「状態」行 |
| セーブ | 付いているものだけ | 付いているもの＋残り日数 |

**永続と一時は別のリストとして持つ。** 1本にまとめて「永続フラグ」で分けると、UI・日数処理・セーブのそれぞれで同じ分岐を書くことになるため。

---

## 2. 補正（StatModifier）の形

`effects.md` の `EffectKind` をそのまま使い、**加算か倍率かの区別**だけを足す。

```csharp
public enum ModifierOp
{
    Add,        // 加算。値をそのまま足す
    Multiply,   // 倍率。+0.05 で 5% 増し、-0.3 で 3割減
}

[Serializable]
public class StatModifier
{
    public EffectKind kind;   // Stress / Money / Grades / Hobby / Health / BadEventRate …
    public ModifierOp op = ModifierOp.Multiply;
    public float      value;
}
```

Trait も Condition も、持ち物は `List<StatModifier>` ひとつ。データとしての違いは **残り日数を持つかどうか**だけ。

### 書ける例

| 名前 | 種別 | 中身 |
|---|---|---|
| 勉強が得意 | 特性 | `Grades × +0.2` |
| ストレスに強い | 特性 | `Stress × −0.3`（上がる分だけ7割に） |
| 要領がいい | 特性 | `Money × +0.05` |
| 病気になりにくい | 特性 | `BadEventRate + −10`（%ポイント） |
| 風邪気味 | 状態（7日） | 補正：`Grades × −0.5`　／　毎日の効果：`Health −1` |
| 絶好調 | 状態（3日） | `Grades × +0.5`、`Hobby × +0.5` |

---

## 3. どこで掛かるか（ここが肝）

補正は **ステータスの書き込み窓口の中**で掛ける。呼ぶ側は補正の存在を知らなくていい。

| 補正 | 掛ける場所 |
|---|---|
| Stress | `PersonStatus.AddStress()` の中。**`delta > 0` のときだけ**掛ける（上がりにくさであって、下がりにくさではない） |
| Grades | `ChildStatus.AddGrade()` の中。同じくプラスのときだけ |
| Hobby | `ChildStatus.AddHobbyExp()` の中。プラスのときだけ |
| Health | `ChildStatus.AddHealth()` の中。プラスのときだけ |
| Money | `ParentStatus.DailyWage` の計算の最後 |
| GoodEventRate / BadEventRate | イベント抽選のときに、家族全員ぶんを合算して使う |

計算の順番は **加算 → 倍率**。

```
最終値 = (元の値 + Add の合計) × (1 + Multiply の合計)
```

### 補正は「値が上がるときだけ」掛ける

補正は **変化量がプラスのときだけ** 掛ける。マイナスのときはそのまま通す。
特性の意味は「伸び方（上がり方）を変える」だから。下がるときにも掛けると、意味が逆になる。

| 特性 | 上がるときだけ掛ける（正しい） | 下がるときにも掛けると（誤り） |
|---|---|---|
| ストレスに強い（Stress × −0.3） | ストレスが溜まりにくい | ストレスが**抜けにくい**（回復も七割になる） |
| 勉強が得意（Grades × +0.2） | 成績が伸びやすい | 成績が**落ちやすい**（下がり幅も 1.2 倍） |

このルールのため、補正は「毎日 体調−1」のような **値を直接動かす効果には使えない**。
体調が下がっている日はマイナスなので補正が掛からず、効かない日が出るため。そういうものは次の「毎日の効果」で表す。

### 状態の「毎日の効果」（dailyEffects）

状態（Condition）は補正とは別に **毎日の効果** を持てる。

- 状態が付いている間、`ConditionSystem` が **1日に1回だけ** その値を足す
- 足すときも書き込み窓口（`AddHealth` など）を通す。マイナスなら補正は掛からない
- 形は `EffectKind` と値の組のリスト（加算のみ。倍率は持たない）
- その人が持っていない値（親の成績など）は無視する
- 適用してから残り日数を減らす（7日の状態なら、毎日の効果はちょうど7回）

つまり：

| | 補正（modifiers） | 毎日の効果（dailyEffects） |
|---|---|---|
| 意味 | 伸び方を変える | 値を直接動かす |
| 効くタイミング | 値が上がるとき | 毎日1回 |
| 持てるもの | 特性・状態 | 状態のみ |

補正を集めるのは `PersonStatus` の1メソッド（Traits と Conditions の両方をなめて合計する）。
`effects.md` 3章にある継続効果の登録先（`ModifierRegistry` など）と同じ仕組みに乗せる。**Trait は「期限が来ない継続効果」でしかない。**

> **この窓口を迂回して値を直接書き換えると、特殊能力が黙って効かなくなる。**
> 各機能から `AddStress` などを必ず通すこと。AGENTS.md ルール4と同じ理由。

---

## 4. 付け方（イベントから）

特性も状態も、入手経路は **イベント** に一本化する。

`effects.md` の `EffectKind` に2つ足す。

```csharp
public enum EffectKind
{
    // 既存 …
    AddTrait,       // 特性を付ける
    AddCondition,   // 状態を付ける（days で日数を指定）
}
```

対象は既存の `EffectTarget`（`Mother` / `Father` / `Child` / `Parents` / `Everyone`）がそのまま使える。
どの特性・状態を付けるかは、Effect に **定義アセットへの参照**を1つ持たせて指定する。

```
「部活の大会で優勝した」 : [ AddTrait 自信がついた → Child, Stress -10 → Child ]
「家族で風邪をもらった」 : [ AddCondition 風邪気味(7日) → Everyone ]
「資格を取った」         : [ AddTrait 要領がいい → Mother, Money -50000 ]
```

残り日数を毎日1つ減らして、0 になったら外す処理は **1箇所にまとめる**（家族全員の Conditions をなめる）。Traits はなめる必要がない。

> **イベントと繋ぐときの注意：** ステータスの変化を受けて状態を付け外しする処理を入れると、
> `ConditionSystem` が状態リストを回している最中にリストが変わり例外になる。
> その段階で「写しを回す」形に直すこと。手順は [../team/antigravity-child-status.md](../team/antigravity-child-status.md) 末尾。

---

## 5. データの持ち方

`TraitDefinition` / `ConditionDefinition` を **ScriptableObject** にする。アセットを1つ増やすだけで新しい特性・状態が足せる。

| 項目 | Trait | Condition |
|---|---|---|
| id（プログラム用） | ○ | ○ |
| 表示名 | ○ | ○ |
| 説明 | ○ | ○ |
| 補正のリスト | ○ | ○ |
| 既定の持続日数 | — | ○ |
| 毎日の効果（dailyEffects） | — | ○ |
| バッジ色 | — | ○（将来カードに出す場合） |

**数値効果は定義アセットが持ち、`EffectApplier` 側には書かない。** 効果の種類を足すときに触るのは `EffectKind` と `EffectApplier` の1箇所だけ、という `effects.md` 4章の方針を崩さないため。

---

## 6. UI

画面での表示名は **「特性」**とする（「メリット」ではない。デメリットの特性も付けられるため）。

親カードの月給・日給・積立と同じ **スクロール欄**（`status_scroll` / `StatusListUI`）に入れる。
ゲームが進むにつれて特性・状態は増えるので、固定の枠にはしない。

### 行の書式

**1件につき1行。左に名前、右に効果（状態は残り日数）。**

```
月給       300,000      ← 既存の行
日給        10,000
積立        40,000
勉強が得意   成績+20%   ← 特性
要領がいい   給料+5%
風邪気味     あと53日    ← 状態
```

- 行のキーは `trait_<id>` / `condition_<id>` のように1件ごとに分ける。
  `StatusListUI.SetStatus` で追加し、外れたら `RemoveStatus` で消す。
- 0件のときは行を出さない（「なし」という行も出さない）。
- 右に出す効果の文字列は、補正のリストから組み立てる。倍率は `+20%`、加算は `+15` の形。
  補正が複数ある特性は代表の1つを出し、残りは `他+1` のように添える。

`effects.md` 5章の「チップは Effect から自動生成」と同じ考え方で、効果の文字列を作る処理は1箇所にまとめる。

---

## 7. 決めないといけないこと

- 名前を `Trait` / `Condition` / `StatModifier` / `ModifierOp` で確定してよいか。`effects.md` 6章の名前決めと一緒に。
- **バランス**：特性は強すぎると他の要素が意味を失う。倍率の上限（例：±30%まで）を決めるか。
- 同じ特性が重複して付いたときの扱い（重ねる／無視する）。
- セーブ対象にするか。現在の `SaveSystem` は4項目しか保存していない。→ [../code/architecture.md](../code/architecture.md) 5章
- ゲーム開始時に特性を持たせるか（いまは「イベントからのみ」で確定）。
