---
title: 入学金・半期払いを「払う月」つきの支出の段で表し、進路の条件で「入学前／在学中」を見分ける
updated: 2026-12-09
status: 採用
---

# 入学金・半期払いを「払う月」つきの支出の段で表し、進路の条件で「入学前／在学中」を見分ける

## 背景
大学・専門の学費は「入学金は合格した年の3月に1回」「授業料は前期・後期の半期払い」（2026-12-02 決定）。ところが支出（`ExpenseItem`／`CostTier`）は「当てはまる段の額を毎月、月末に引く」しか表せなかった。
また `PathSystem.Admit` は合格の時点（一般入試は2月、推薦は11月）で `enrolled = true`・`yearInSchool = 1` にするので、「3月の先払い」と「在学中」を `enrolled` だけでは見分けられなかった。高校の入学金（中3の3月に1回）も同じ問題を持っていた。

## 決定
- `CostTier` に `chargeMonths`（払う月。空なら毎月＝今までどおり）を足す。`ExpenseItem.FindTier` は今月が `chargeMonths` に無い段を飛ばして次の段を見る。月末の引き落としでは `ExpenseManager` がその月を渡す。
- 条件の部品 `EnrolledPathRequirementSO` を足す：進路の種類・国公立／私立・段階（入学前＝合格済みかつ入学年度の4月1日より前／在学中）・在学何年目。
- 大学の学費は1つの支出に段を「入学前3月／1年目10月／2年目以降4月・10月」と並べて表す。進路のデータ（`PathDefinition`）には金額を持たせない。
- 大学は「国公立大学」「私立大学」の2つの進路アセットにし（`PathDefinition.ownership`）、今の `Path_univ`（id univ）は id を変えずに私立大学にする。

## 検討した他の案と、採らなかった理由
- `PathDefinition` に入学金・授業料の欄を足し、進路側の合図（入学した等）でお金を引く（path-money-handoff.md §2 の案）… 支出・肩代わり（就学支援金・授業料等減免）・家計簿の仕組みが二重になる。減免を covers で表せなくなる。
- 支出に「1回だけ払う」専用の種類を足す … 入学金は1回、授業料は年2回で、両方を1つの仕組みで表せる「払う月」のほうが小さい。
- `Admit` を4月1日に遅らせて `enrolled` を入学後だけにする … 合格〜入学の間の画面・セーブ・巣立ちの日の計算に広く効くので、条件側で見分ける。

## 結果・影響
- 既存の支出は `chargeMonths` が空なので動きが変わらない（保育料・高校授業料と就学支援金の肩代わりを確認済み）。
- 追加した支出：高校の入学金（hs_entrance）、私立大学の入学金・授業料・施設設備費、国公立大学の入学料・授業料。金額はたたき台で、アセットで変えられる。
- 専門学校の学費（依頼P4）・奨学金（S2 以降）も同じ段の並べ方を使う。
- 関係する資料：docs/design/expenses.md 3.1、docs/design/school-ownership.md、docs/design/scholarship.md 7章、docs/team/antigravity-school-ownership.md、docs/team/antigravity-scholarship.md
