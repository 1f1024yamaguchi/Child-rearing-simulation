---
title: アーキテクチャ（時間・お金・親ステータス）
updated: 2026-12-08
status: 実装済み（一部未実装）
related: [docs/design/rules-and-stats.md, docs/code/ui-main-test-hud.md, docs/design/taxes.md]
---

# アーキテクチャ（時間・お金・親ステータス）

> **実際のコードを読んで確認した内容。ゲームロジックに触る前に必ず読むこと。**
> 対象：`Assets/Yamaguchi/Scripts/Core/`
> 仕様側の意図は [../design/rules-and-stats.md](../design/rules-and-stats.md)。

---

## 1. 全体の流れ（これだけは覚える）

時間は1本の流れで下に伝わる。**日次・月次の処理を足したいときは、自分で時間を数えずに `DayTicker` / `MonthTicker` を購読する。**

```
GameClock （実時間 1秒 = ゲーム内 1日）
   └─ GameState.AddAgeDays(1)
         └─ OnAgeChanged
              ├─ DayTicker    → OnDayPassed(通算日数)
              │     ├─ WageAccrual        … 各親の日給を積み立て
              │     └─ ParentStressSystem … 各親のストレスを増減
              │     └─ TaxManager         … 11/15 年末調整の書類、2/16〜3/15 確定申告
              └─ MonthTicker  → OnMonthChanged(歳, 月)
                    ├─ HouseholdIncome    … 給料日。TaxManager.Withhold で親ごとに天引きして手取りを GameState.AddMoney
                    └─ SupportManager     … 支援制度の支給。指定月の一括給付は対象月分を積み立ててから支払う
                 → OnMonthSettled(歳, 月)
                    └─ TaxManager         … 12月の給料日のあとに年末調整
```

税金（源泉徴収・年末調整・確定申告・住民税）の仕様は [../design/taxes.md](../design/taxes.md)。

- `DayTicker` / `MonthTicker` はどちらも取りこぼし対策済み（複数日まとまって進んでも1日ずつ処理する）。
- `GameClock.Tick()` は現在 **`AddAgeDays(1f)` を呼ぶだけ**。お金・ストレスの増減はここではなく、上記の各システムが担当している。

---

## 2. 時間まわり

| クラス | 役割 |
|---|---|
| `GameClock` | 実時間 `secondsPerDay`（既定 1秒）ごとに1日進める。`SetRunning(bool)` で一時停止（ゲームオーバー用）。判断画面の一時停止は `PushPause()` / `PopPause()`（停止要求を数える）。止まっているかは `IsRunning`、停止要求の数は `PauseRequests` で読める。1フレームで複数日ぶん進めている途中で止められたら、残りの日はその場で進めない（2026-11-01）。`GameClock.I` でアクセス |
| `GameDate` | 経過日数 ↔ 歳・月・日 を変換する static ユーティリティ。`FromAgeDays()` / `Format()` / `DaysInMonth()` / `ToAgeDays()` |
| `DayTicker` | `OnDayPassed(int 通算日数)` |
| `MonthTicker` | `OnMonthChanged(int 歳, int 月)` |

**`GameDate` の暦**：生まれた日を 0歳1月1日として数える。1年 = 365日で、月の日数は実際の暦（31/28/31/30…）。うるう年は無い。

> **1ヶ月は実際の暦の日数に決定**（[../decisions/0009-real-calendar-months.md](../decisions/0009-real-calendar-months.md)）。この `GameDate` の実装が正。
> ⚠ ただし日給の計算基準 `ParentStatus.WageDaysPerMonth` だけが 30 固定なので、2月は 28日分しか積み立たず月給より少なくなる（31日の月は多くなる）。**30 のまま差を許すと決定**（[../decisions/0009-real-calendar-months.md](../decisions/0009-real-calendar-months.md)）。

---

## 3. GameState（お金・年齢・全体の状態）

`Core/GameState.cs`。シングルトン `GameState.I`（`DontDestroyOnLoad`）。

> 2026-12-08 にコードと照らして直した。

- 読み取り：`Money`(int) / `AgeDays`(float) / `AgeYears`(float = ageDays/365) / `WorkLifeBalance`(float 0-1) / `GoalAgeDays`(int) / `IsGameOver`(bool) / `Stress`（**旧仕様・使わない**）
- 書き込み窓口：`AddMoney(int)` / `AddAgeDays(float)` / `SetBalance(float)` / `SetGoal(days, label)` / `EndGame(GameEndReason)` / `LoadValues(...)`
- イベント：`OnMoneyChanged` / `OnAgeChanged` / `OnBalanceChanged` / `OnGoalChanged` / **`OnGameEnded(GameEndReason)`**（`OnGameOver` は移行期間用で、巣立ちのときだけ飛ぶ）
- 初期値：money=300000、ageDays=0、workLifeBalance=0.5、goalAgeDays=6660（ラベル「高校卒業」）、daysPerYear=365
- **お金はマイナスになる**（0円止めは外した。赤字2か月で `BankruptcyWatcher` が家計破綻にする）。
- ゴールは固定ではない。進路が決まると `PathSystem` が `SetGoal` で巣立ちの日（18歳／20歳／22歳の3月末、浪人・留年でずれる）に変える。`AgeDays >= GoalAgeDays` で `EndGame(GoalReached)`。
- 終わり方は `GameEndReason`（巣立ち・家出・家計破綻）。`EndGame` は最初の1回しか通らない。

> ⚠ **ストレスは人ごとに持つ（決定済み）**：母親・父親・子どもがそれぞれ 0〜100 のストレスを持つ（[../decisions/0005-per-person-stress.md](../decisions/0005-per-person-stress.md)）。**`ParentStatus.stress` の形が正**で、日次で動かしているのも `ParentStressSystem` → `ParentStatus`。
> 子どものストレスは `ChildStatus`（`PersonStatus` を継承）が持つ。`GameState.Stress`（世帯にひとつ）は**旧仕様の残りで、新しいコードでは使わない**。今も使っているのは `EffectApplier` の `EffectTarget.Household`、`MealSelectionDialogUI` のテスト用の逃げ道（`Household` が無いときだけ）、`Assets/Maruyama/StressUI.cs` の3か所。消すかどうかは未決定（消すならこの3か所を直してから）。ハンドアウトのサンプルコードは `GameState.Stress` を使っているが古い。

---

## 4. 親のステータスと収入

| クラス | 役割 |
|---|---|
| `Household` | 母親・父親の `ParentStatus` を持つ。`Household.I.Get(ParentRole.Mother)` / `TotalMonthlySalary` |
| `ParentStatus` | 親1人ぶんの 役職・月給・日給・ワークライフバランス・働き方・ストレス |
| `WageAccrual` | 毎日、各親の `AccrueDailyWage()` を呼ぶ |
| `HouseholdIncome` | 給料日（月替わり）に各親の `CollectWage()` を回収して `GameState.AddMoney` |
| `ParentStressSystem` | 毎日、バランスに応じて各親のストレスを増減 |

### 給与の計算（実装済み）

```
月給   = 基本給(既定 200,000) × 役職倍率
日給   = 月給 ÷ 30 × バランス倍率
積立   = 毎日 日給を pendingWage に加算（WageAccrual）
給料日 = 月が変わったら pendingWage をまとめて世帯のお金へ（HouseholdIncome）
```

- 役職 `JobRank`：`平社員(×1.0) / 主任(×1.2) / 係長(×1.45) / 課長(×1.75) / 部長(×2.1)`
- バランス倍率 `ParentStatus.BalanceMultiplier()`：0→×0、1–20→×0.8、21–40→×0.9、41–60→×1.0、61–80→×1.2、81–100→×1.5
  （[../design/rules-and-stats.md](../design/rules-and-stats.md) 3章の表をそのまま実装したもの）
- **月給は役職だけで決まり、バランスでは変わらない**（バランスが効くのは日給）。
- `ParentStatus` の `WorkMode`：`Normal` / `MaternityLeave` / `ParentalLeave` / `ShortTime`。産休・育休は日給0・バランス0、時短はバランス0.2（日給×0.8）。Normal に戻ると開始前のバランスへ戻す。
- `ParentStatus` のイベント：`OnSalaryChanged` / `OnDailyWageChanged` / `OnPendingWageChanged` / `OnBalanceChanged` / `OnWorkModeChanged` / `OnStressChanged`

### 親ストレス（実装済み）

`ParentStressSystem` が毎日、完全ライフ寄り `-5` 〜 完全ワーク寄り `+5` を線形補間して各親の `ParentStatus.stress` に加算（Inspector で調整可）。0〜100 にクランプされる。

---

## 5. セーブ

`Core/SaveSystem.cs`。2枠の JSON ファイル + `JsonUtility`。`Save()` / `Load()` / `HasSave()` / `Delete()`。

`SaveData` は世帯共通の基本値を保存し、`ISaveParticipant` が機能ごとのデータを sections に保存する。`FamilySaveParticipant` は親の役職・バランス・働き方・休業前給与・積立給与・特性・状態を保存する。支援制度の状態・未支給給付は `SupportManager` の `SupportSchemeRuntime` が保存する。

**追加が決まっているもの**：カレンダーのメモ（`calendarMemos`）と、制度の状態（`SupportScheme.id` ごと）。この2つを保存用の形にする部分は草尾が作る。メモはオートセーブで、書いたときに `SaveSystem.Save()` を呼んでゲーム全体をまとめて保存する。→ [../design/calendar-system.md](../design/calendar-system.md) 8.3

---

## 6. 実装済みのシーン

Build Settings に入っている順（2026-12-08 確認）：

| シーン | 内容 | ドキュメント |
|---|---|---|
| `Assets/Yamaguchi/scenes/Start_scene.unity` | タイトル（続きから／最初から／育成記録） | [ui-start-scene.md](ui-start-scene.md)・[../design/title-screen.md](../design/title-screen.md) |
| `Assets/Yamaguchi/scenes/Main_test2.unity` | **本編**（HUD・親子カード・サポート・カレンダー・家計簿・部屋など全部） | — |
| `Assets/Yamaguchi/scenes/end.unity` | リザルト（結果発表・家庭の結末・振り返り） | [../design/result-scene.md](../design/result-scene.md) |

`Main_test.unity`（9月の HUD の試作。[ui-main-test-hud.md](ui-main-test-hud.md)）と `Assets/Scenes/test.unity`（ハンドアウトの検証用）は Build に入っていない古いシーン。

---

## 7. まだ無いもの（2026-12-08 にコードと照らして書き直した）

以前ここにあった「子どものステータス・家出・エンディングの分岐・食事とイベントの月次処理・昇進・Effect」は**すべて実装済み**。作り直さないこと（どこにあるかは [AGENTS.md](../../AGENTS.md) の「すでにあるもの」）。

本当にまだ無いもの：

- **進路のお金**：大学・専門の授業料（半期払い）・入学金（高3の3月に先払い）・予備校代。`PathDefinition` に費用の欄も無い。→ [../team/path-money-handoff.md](../team/path-money-handoff.md)
- **大学の国公立／私立の選択**：`ChildPath` には高校の `isPrivateHighSchool` だけ。→ [../design/school-ownership.md](../design/school-ownership.md)
- **奨学金**（`ScholarshipManager` など）。→ [../design/scholarship.md](../design/scholarship.md)
- **振り返り画面・タイトルの育成記録の配置**：`ReviewScreenUI` / `RecordListUI` のスクリプトはあるが、end シーン・Start シーンに置かれていない（作り直さず、置くだけで済むかをまず確かめる）。
- **成長ゲージのゾーン表示**：`GrowthGaugeLabelUI` のスクリプトはあるが、どのシーンにも置かれていない。
- **`GameState.Stress` の整理**：旧仕様の残り（3章）。

### 数値の扱い

[../design/rules-and-stats.md](../design/rules-and-stats.md) / [../design/food-system.md](../design/food-system.md) の数値はすべて調整前のたたき台。
`ParentStatus` のように `[SerializeField]` で Inspector に出すか、ScriptableObject に外出しすること。**コードにハードコードしない。**
