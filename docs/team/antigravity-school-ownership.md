---
title: Antigravity 用プロンプト（大学の国公立／私立の選択と、高校の学費を私立ベースにする）
updated: 2026-11-25
status: 依頼前
related: [docs/design/school-ownership.md, docs/design/scholarship.md, docs/team/antigravity-scholarship.md, docs/decisions/0047-public-private-schools.md]
---

# Antigravity 用プロンプト（大学の国公立／私立・高校は私立ベース）

> 仕様は [../design/school-ownership.md](../design/school-ownership.md)。4段階（P1〜P4）に分けて渡す。毎回 [antigravity-scholarship.md](antigravity-scholarship.md) 2章の「共通の前文」を頭に付ける（読む仕様書の名前だけ school-ownership.md に読み替える）。
> **順番**：P1 → P4（専門学校）→ 奨学金の S1（大学の学費を国公立・私立の2組で）→ S2（＋P3）以降。P2（高校）は P1 と関係なく、いつ渡してもよい。

## 依頼P1：大学の国公立／私立（データと進路の判断画面）

```
docs/design/school-ownership.md の 2・3章、docs/design/ending.md 3章を読んでから作業してください。
高校には公立／私立の選択を作らないこと（school-ownership.md 1章）。

1. SchoolOwnership.cs（enum：公立 = 0, 私立 = 1）。
2. PathDefinition に public SchoolOwnership ownership を足す（既定 私立）。
3. PathSystem に FindAll(PathKind) を足す。Find(kind) は今までどおり（最初の1つ）。
   在学中・入学が決まった進路の ownership を返すプロパティ（EnrolledOwnership）も足す。
4. PathDialogs.ShowDecision：大学は FindAll(PathKind.大学) を全部並べる（国公立大学・私立大学）。sub に「国公立」「私立」、note に合格の目安。
   選び直し（ShowRetry）も同じく全部並べる。子どもが自分で決めるとき（希望）は、希望が大学なら成績が国公立の passLine 以上で国公立、届かなければ私立。
5. EnrolledPathRequirementSO（RequirementSO を継承）：進路の種類と ownership と在学何年目かで判定（大学の学費・奨学金で使う）。
6. アセットを作る手順を報告に書く：国公立大学（kind 大学・ownership 公立・passLine は今の大学 + 15・表示名「国公立大学」）。
   今の大学のアセットは ownership 私立・表示名「私立大学」。推薦・専門学校は私立。
```

**確認（P1）**：高3の7月に国公立大学と私立大学が別々に出て、国公立のほうが合格の目安が厳しい。どちらでも合格・入学・巣立ちまで進む。セーブ → ロードで入学した大学が残る。

## 依頼P2：高校の学費を私立ベースにする（入学金だけ払う）

```
docs/design/school-ownership.md の 1章、docs/design/expenses.md、docs/code/how-to-add-support-scheme.md を読んでから作業してください。

1. Expense_HSTuition（高校授業料）を月 38,100円（年 457,200円）にし、description を「高校の授業料（私立の平均。就学支援金でほぼ全額出る）」にする。
2. Support_HSTuitionSupport（高等学校等就学支援金）の covers の上限を UpTo 38,100円/月にする（年 457,200円＝私立の上限）。
   家計簿で「授業料」と「肩代わり」が並び、実際に払う額が 0 円になること。
3. 新しい ExpenseItem：高校の入学金（id hs_entrance、250,000円、中3の3月1日に1回、費目 学校）。
   1回だけの支出を今の ExpenseItem で表せなければ、既存の支出の動きを変えずに表せる形を足し、報告に書く。
4. 施設整備費は作らない。hs_other（その他の学校教育費）は今のまま。
5. 高校受験：PathSystem.HighSchoolExam で落ちたときに isPrivateHighSchool を立てるのをやめる（ストレスだけ）。
   PathScreens の path_hs_pass / path_hs_fail の既定の文を「第一志望の高校に合格した」「第一志望には届かず、別の高校に通うことになった」に変え、
   「公立」「私立」「入学金や制服代がかかる」を消す。PathKind.公立高校 は合格ラインを持つためにそのまま使う（名前は変えない。セーブに残るため）。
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
   ExpenseItem の金額をアセットの外から読む仕組みが無ければ、既存の支出の動きを変えずに足し、報告に書く。
5. 職業の判定：専門学校を卒業したら、入学した分野の career の条件を見る。満たせば その職業、満たさなければ会社員（今の fallbackCareer）。
6. アセットを作る手順を報告に書く：school-ownership.md 4.2 の4分野。音楽・デザイン美術は仮の値で、名前に「要確認」を付ける。
```

**確認（P4）**：専門学校を選ぶと分野の画面が出て、分野ごとに2年間の学費が違う → 入学すると家計簿に選んだ分野の額が出る → 卒業時の職業がその分野の職業（条件を満たさなければ会社員）。

## 進み具合

| 依頼 | 内容 | 状態 |
|---|---|---|
| P1 | 大学の国公立／私立（データと判断画面） | 未依頼 |
| P2 | 高校の学費を私立ベースに（入学金だけ） | 未依頼（いつでも） |
| P3 | 奨学金の金額を3組に（国公立・私立・専門） | 未依頼（奨学金の S2 と一緒に） |
| P4 | 専門学校の分野ごとの学費 | 未依頼（P1 のあと） |
