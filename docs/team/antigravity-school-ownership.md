---
title: Antigravity 用プロンプト（大学の国公立／私立の選択と、高校の学費を私立ベースにする）
updated: 2026-12-09
status: 依頼前
related: [docs/design/school-ownership.md, docs/design/scholarship.md, docs/team/antigravity-scholarship.md, docs/decisions/0047-public-private-schools.md]
---

# Antigravity 用プロンプト（大学の国公立／私立・高校は私立ベース）

> 仕様は [../design/school-ownership.md](../design/school-ownership.md)。4段階（P1〜P4）に分けて渡す。毎回 [antigravity-scholarship.md](antigravity-scholarship.md) 2章の「共通の前文」を頭に付ける（読む仕様書の名前だけ school-ownership.md に読み替える）。
> **順番（12/09 改）**：P1 → E0（決まった月だけ払う支出）→ 奨学金の S1（大学の学費）→ P4（専門学校）→ S2（＋P3）以降。P2（高校）は E0 のあとならいつでも。

## 12/09 にコードと照らして直した点

11/25 の依頼文のまま渡すと、次が抜ける（2026-12-09 に `PathSystem.cs`・`PathDialogs.cs`・`PathPanelUI.cs`・`ExpenseManager.cs`・`CostTier.cs` を読んで確認）。

- `Find(PathKind.大学)` は `ShowDecision` のほかに **`Wish()`（子の希望）・`Recommendation()`（推薦に出せない／落ちたときの行き先）** でも使っている。大学が2つになると、どちらが返るかはアセットの読み込み順で決まってしまう。→ P1 の 3.
- 合格した時点（一般入試は2月、推薦は11月）で `Admit()` が `enrolled = true`・`yearInSchool = 1` にする。だから「3月に入学金を払う＝入学前」を `enrolled` だけでは見分けられない。→ P1 の 6.
- 今の支出（`ExpenseItem`／`CostTier`）は **「当てはまる月は毎月、月末に引く」しか無い**。入学金（1回）も半期払い（年2回）も表せない。P2・S1・P4 の3つとも同じものが要るので、**先に共通の土台（依頼E0）を1回だけ作る**。
- 支払いは月末（`MonthTicker.OnMonthEnding`）。設計の「3月1日に払う」は **「3月の月末に引く」** になる（家計簿の月は同じ）。

**順番（12/09 改）**：P1 → **E0** → S1（大学の学費）→ P4（専門学校）→ S2（＋P3）以降。P2（高校の入学金）は E0 のあとならいつでも。

## 依頼P1：大学の国公立／私立（データと進路の判断画面）

```
docs/design/school-ownership.md の 2・3章、docs/design/ending.md 3章、docs/code/architecture.md を読んでから作業してください。
高校には公立／私立の選択を作らないこと（school-ownership.md 1章）。

1. SchoolOwnership.cs（enum：公立 = 0, 私立 = 1。セーブに残るので順番を変えない）。
2. PathDefinition に public SchoolOwnership ownership = SchoolOwnership.私立 を足す。
3. PathSystem
   a. FindAll(PathKind kind) を足す（AllPaths から kind が同じものを passLine の高い順で）。Find(kind) は消さない。
   b. 大学を1つに決める UniversityFor(ChildStatus child)：成績が国公立大学の passLine 以上なら国公立、届かなければ私立。
      大学のアセットが1つしか無いときはそれを返す（今のアセットのままでも動くこと）。
   c. 今 Find(PathKind.大学) を使っている所を直す：
      - Wish()：夢の職業で探すところは、大学は FindAll で全部見て、夢の職業を候補に持つ大学のうち UniversityFor の結果を優先する。
        夢が無いときの「成績が大学のライン以上なら大学」は、私立大学の passLine 以上なら UniversityFor の結果。
      - Recommendation()：出願できない／不合格のときの行き先（state.targetPathId）は UniversityFor の結果。
      - ContextMenu「Debug/大学に決める」は私立大学。「Debug/国公立大学に決める」を足す。
   d. EnrolledOwnership（合格済み・在学中の進路の ownership。無ければ null）を足す。
   e. 一般入試・浪人・留年・巣立ちの日・セーブは進路の id で持っているので変えない。
      今の Path_univ（id "univ"）は id を変えずに「私立大学」として使う（古いセーブがそのまま読めるように）。
4. PathDialogs.ShowDecision：大学は FindAll(PathKind.大学) の全部を1枚ずつ並べる（就職／専門学校／国公立大学／私立大学／推薦の5枚）。
   sub は「国公立・4年通う」「私立・4年通う」。note と合格の目安（A〜E）は今と同じ作り。
   ★（本人の希望）は ps.Wish() と同じアセットだけに付くこと。
   カードが5枚になる。1280×720 と 4:3（1024×768）で、カードの文字がはみ出さないか確かめて報告する。
   はみ出すときは PathPanelUI の中で文字を自動で縮める（TMP の enableAutoSizing と最小サイズ）。PathPanelUI を使う他の画面の見た目を変えないこと。
5. PathDialogs.ShowRetry は今のまま（浪人・就職・専門）。浪人したら同じ大学をもう一度受ける（targetPathId を変えない）。国公立に落ちて私立に切り替える選択肢は今回作らない。
6. EnrolledPathRequirementSO（RequirementSO を継承。CreateAssetMenu）：
   - kinds（PathKind の一覧。例：大学と推薦）
   - ownership（どちらでも／公立／私立）
   - stage（入学前／在学中／どちらでも）
     入学前 = 合格済み（State.enrolled）かつ 今日が GameDate.SchoolYearStart(State.enrolledSchoolYear) より前
     在学中 = State.enrolled かつ 今日がその日以降
   - minYear / maxYear（在学何年目。0 は問わない）
   GameContext の年齢と PathSystem.I.State で判定する。PathSystem.I が無いときは false。Admit() は変えない。
   Describe があるなら「私立の大学・推薦に合格済み（入学前）」のように読める文を返す。
7. 数値の調整ウィンドウ（TuningCareerTab）で大学が2つ並ぶこと、試し判定が両方で動くことを確認して報告する。
8. アセットを作る手順を報告に書く（人間が作る）：
   - Path_univ_public：id univ_public・表示名「国公立大学」・kind 大学・ownership 公立・years 4・passLine は私立大学の値 + 15・
     ほかの値と careers は Path_univ と同じ。
   - Path_univ：ownership 私立・表示名を「私立大学」に。id は変えない。
   - Path_recommend・Path_senmon：ownership 私立。
```

**確認（P1）**：行き先ボタンで高3の4月へ → 7月のパネルに国公立大学と私立大学が別々に出て、国公立のほうが判定が厳しい（同じ成績で1〜2段下）。4:3 でもカードの文字が切れない。成績が国公立のライン以上で放っておくと、2月に子どもが国公立を選ぶ。どちらでも合格 → 入学 → 巣立ちまで進む。推薦に落ちると、行き先が成績に合う大学になる。セーブ → ロードで入学した大学が残る。

## 依頼E0：決まった月だけ払う支出（P2・S1・P4 の共通の土台）

> P1 のあと。S1・P2・P4 の前に1回だけ。

```
docs/design/expenses.md と、Assets/Yamaguchi/Scripts/Core/Expense/ の ExpenseItem・CostTier・ExpenseManager を読んでから作業してください。
今の支出は「当てはまる段（CostTier）の monthlyCost を毎月、月末に引く」だけです。入学金（1回）と半期払い（年2回）を表せるようにします。

1. CostTier に public List<int> chargeMonths を足す（1〜12。空 = 今までどおり毎月）。
   monthlyCost は名前を変えずに「その月に引く額」として使う。Tooltip に「chargeMonths があるときは1回に引く額」と書く。
2. ExpenseItem.FindTier：chargeMonths が空でなく今月を含まない段は「当てはまらない段」として飛ばし、次の段を見る。
   今月は GameContext の年齢（ChildAgeDays）から GameDate.FromAgeDays で出す。
   OnMonthEnding のときの年齢がまだその月の中にあることを確かめて報告する（月末の処理で翌月になっていないか）。
   こうすると、同じ ExpenseItem に「入学前は3月」「1年目は10月」「2年目以降は4月と10月」のように段を並べられる。
3. 肩代わり（covers）・家計簿の行・LogThisMonthExpenses（今月の見込み）も同じ段を使うので、対象外の月は 0円で行も出ないこと。
4. monthlyCost を「毎月の額」として画面に出している所があれば洗い出して報告する（直すのは「年2回 ○円」「1回 ○円」の表示だけ。範囲が大きければ報告だけでよい）。
   Assets/Arisaka/MonthlyLivingExpenseManager.cs は ExpenseItem を使っていないので触らない。
5. 今ある ExpenseItem（保育料・高校授業料・就学支援金の肩代わり など）は chargeMonths が空なので、金額も家計簿も前と同じであること。セーブは変えない。
```

**確認（E0）**：0歳〜高3まで行き先ボタンで飛んで、保育料・給食費・高校の授業料と肩代わりが前と同じ額で家計簿に出る。試しに Expense_HSOther の段に chargeMonths [4] を入れると4月だけ引かれる（確かめたら元に戻す）。

## 依頼P2：高校の学費を私立ベースにする（入学金だけ払う）

```
docs/design/school-ownership.md の 1章、docs/design/expenses.md、docs/code/how-to-add-support-scheme.md を読んでから作業してください。

1. Expense_HSTuition（高校授業料）を月 38,100円（年 457,200円）にし、description を「高校の授業料（私立の平均。就学支援金でほぼ全額出る）」にする。
2. Support_HSTuitionSupport（高等学校等就学支援金）の covers の上限を UpTo 38,100円/月にする（年 457,200円＝私立の上限）。
   家計簿で「授業料」と「肩代わり」が並び、実際に払う額が 0 円になること。
3. 新しい ExpenseItem：高校の入学金（id hs_entrance、250,000円、費目 学校）。依頼E0 の chargeMonths を使い、
   段は「中3の年度（14歳4月1日〜15歳3月31日）・chargeMonths [3]・250,000円」の1つだけ（中3の3月の月末に1回）。
4. 施設整備費は作らない。hs_other（その他の学校教育費）は今のまま。
5. 高校受験：PathSystem.HighSchoolExam で落ちたときに isPrivateHighSchool を立てるのをやめる（ストレスだけ）。
   PathScreens の path_hs_pass / path_hs_fail の既定の文を「第一志望の高校に合格した」「第一志望には届かず、別の高校に通うことになった」に変え、
   「公立」「私立」「入学金や制服代がかかる」を消す。
   Assets/Yamaguchi/Resources/Events/Path/Path_hs_pass.asset・Path_hs_fail.asset にも同じ文が入っていて既定の文より優先されるので、人間が直す手順を報告に書く（12/09 時点で両方とも「公立」「私立」の文のまま）。PathKind.公立高校 は合格ラインを持つためにそのまま使う（名前は変えない。セーブに残るため）。
6. アセットの値の変え方は報告に書く（人間が変える）。
```

**確認（P2）**：中3の3月に入学金 250,000円が家計簿の「学校」に出る。高校の3年間、授業料は毎月「肩代わり」で 0 円になる。受験に落ちても学費は同じで、お知らせに公立・私立の言葉が出ない。

## 依頼P3：奨学金の金額を国公立・私立・専門の3組にする

奨学金の依頼 S2 を渡すときに、次を足して渡す（S2 のあとに別に頼んでもよい）。

```
docs/design/school-ownership.md の 2.3 を読んでください。
ScholarshipConfig の、給付型の月額・授業料等減免の上限・第一種の選べる月額と最高月額・併給調整の月額を、
「国公立大学」「私立大学」「専門学校」の3組で持つ（同じ構造のクラスを3つ持つ）。どれを使うかは、入学する／している進路
（大学なら PathDefinition.ownership、専門学校なら専門学校の組）で決める。
予約採用（高3の5月）の時点では進路が決まっていないので、画面の note では「国公立なら ○円／私立なら ○円／専門なら ○円」と並べて出し、
金額は入学した進路で確定する（第一種で予約した額がその進路に無いとき（例：4万を選んで国公立に入った）は、直近の下の額にしてお知らせ）。
```

**確認（P3）**：給付型・第一種を予約 → 国公立大学に入ると月額が国公立の額（第Ⅰ区分 29,200円・第一種の上限 45,000円）、私立なら私立の額、専門学校なら第一種の上限が 53,000円。

## 依頼P4：専門学校の分野ごとの学費

```
docs/design/school-ownership.md の 4章、docs/design/ending.md 5章を読んでから作業してください。

1. SenmonField.cs（ScriptableObject・CreateAssetMenu）：id / 分野名 / CareerDefinition career / 入学金 / 学費（年） / 年数 / 合う趣味（HobbyKind の一覧）。
2. PathDefinition に List<SenmonField> senmonFields を足す（専門学校のときだけ使う）。ChildPath に senmonFieldId を足す（セーブに残す）。
3. 進路の画面で専門学校を選んだら、PathDialogs.ShowSenmonFieldChoice() で分野を選ぶ画面を続けて出す。
   - 各分野の note に「2年間でおよそ ○○万円」（入学金＋学費（年）×年数）。夢 → 趣味 の順で合う分野に ★。
   - 子どもが自分で決めるときは、夢 → 趣味 の順で合う分野、無ければ学費がいちばん安い分野。
   - 年数は選んだ分野の値を使う（巣立ちの日の計算も）。
4. 専門学校の学費の ExpenseItem を1つ作り、金額を入学した分野の SenmonField から読む（入学金は合格後の高3の3月に1回、学費（年）は前期・後期に半分ずつ。大学と同じ時期）。
   時期は依頼E0 の chargeMonths と依頼P1 の EnrolledPathRequirementSO（kinds 専門学校・stage 入学前／在学中）で、大学の学費（依頼S1）と同じ段の並べ方にする。
   金額をアセットの外（SenmonField）から読む仕組みは今の CostTier に無いので、既存の支出の動きを変えずに足し、報告に書く。
5. 職業の判定：専門学校を卒業したら、入学した分野の career の条件を見る。満たせば その職業、満たさなければ会社員（今の fallbackCareer）。
6. アセットを作る手順を報告に書く：school-ownership.md 4.2 の4分野。音楽・デザイン美術は仮の値で、名前に「要確認」を付ける。
```

**確認（P4）**：専門学校を選ぶと分野の画面が出て、分野ごとに2年間の学費が違う → 入学すると家計簿に選んだ分野の額が出る → 卒業時の職業がその分野の職業（条件を満たさなければ会社員）。

## 進み具合

| 依頼 | 内容 | 状態 |
|---|---|---|
| P1 | 大学の国公立／私立（データと判断画面） | **済み（12/09 Claude が実装）** |
| E0 | 決まった月だけ払う支出（P2・S1・P4 の土台） | **済み（12/09 Claude が実装）** |
| P2 | 高校の学費（私立ベース・入学金だけ） | **済み（12/09。入学金 Expense_HSEntrance・受験の文）** |
| P3 | 奨学金の金額を3組に（国公立・私立・専門） | 未依頼（奨学金の S2 と一緒に） |
| P4 | 専門学校の分野ごとの学費 | 平均の学費は済み（12/09）。分野を選ぶ画面・分野ごとの額は未着手（足し方は ADR 0056） |
