---
title: Antigravity 用プロンプト（奨学金：大学の学費／予約採用のイベント／入学後の判定／返済のリザルト）
updated: 2026-12-16
status: S1〜S5 済み（Claude が実装）
related: [docs/design/scholarship.md, docs/design/ending.md, docs/design/expenses.md, docs/team/antigravity-ending.md, docs/team/antigravity-life-recorder.md, docs/decisions/0046-scholarship-by-event-with-interest.md]
---

# Antigravity 用プロンプト（奨学金）

> 仕様は [../design/scholarship.md](../design/scholarship.md)。**antigravity-ending.md の依頼7（サポート画面のカードで申請する案）は使わない**（決定 0046 で置き換え）。
> 5段階に分けて渡す。毎回「共通の前文」を付ける。1段階ごとに Unity で確認してから次へ。
> 依頼S5 の「できごとの記録」は LifeRecorder（[antigravity-life-recorder.md](antigravity-life-recorder.md) の依頼L1）ができてから。それ以外は LifeRecorder を待たずに進められる。

## 1. 部品と役割

| 名前 | 種類 | 置き場所 | 役割 |
|---|---|---|---|
| `ScholarshipKind` | enum | Core/Scholarship | 給付型／第一種／第二種／入学時特別増額 |
| `ScholarshipConfig` | ScriptableObject | Core/Scholarship（アセットは Resources） | 金額・年収の境目・評定の線・利率・返還年数算出表・判定の成績の線。**数値はここだけ** |
| `ScholarshipState` | データ | Core/Scholarship | 申し込み・採用・月額・区分・警告の回数・借りた合計・もらった合計（セーブに入る） |
| `ScholarshipRules` | 純粋なクラス | Core/Scholarship | 採用の判定・区分・併給調整・適格認定・返済の計算。**画面もセーブも触らない**（Inspector の右クリックで確かめやすくするため） |
| `ScholarshipManager` | MonoBehaviour・ISaveParticipant | Core/Scholarship | 日付を見て画面を出す・振り込む・判定を呼ぶ。SaveKey `"scholarship"`・RestoreOrder 45 |
| `ScholarshipDialogs` | static | Core/Scholarship | PathPanelUI に出す画面を組み立てる（`PathDialogs` と同じ形） |
| `RepaymentPlan` | データ | Core/Scholarship | リザルト用：借りた合計・年数・毎月・返す合計・利息 |

## 2. 共通の前文

```
あなたは Unity 製の子育てシミュレーションゲームの開発を手伝います。
作業の前に、リポジトリ直下の AGENTS.md、.agents/rules/、docs/design/scholarship.md を読んでください。
- 置き場所は Assets/Yamaguchi/ の中だけ。他のメンバーのフォルダは変更しない。
- お金は支援制度の入金と同じく、Money の Effect を作って EffectApplier.Apply(effects, new LedgerSource(名前, 費目)) で動かす（SupportManager.cs の入金の書き方に合わせる。家計簿にも自動で残る）。GameState.AddMoney を直接呼ばない。
- 数値は ScholarshipConfig にだけ置く（コードに直接書かない）。数値はすべてたたき台。
- 判断画面は PathPanelUI を使う（PathDialogs と同じ形）。文と画像は PathScreens と同じく EventData の id から取り、無いときはコードの既定の文を出す。
- 機能ごとにクラス・ファイルを分ける。コメントは日本語。セーブに入れる型は JsonUtility で保存できる形にする。
- ExpenseCategory は値がセーブに残るので、足すときは必ず末尾に足す（順番を変えない）。
- Unity の MCP ツール（unityMCP）は使わないでください。アセットの作成やシーンの配置が必要なときは、人間が手で行う手順を報告に書いてください。
- 終わったら、変えたファイルと何をしたか1行ずつ、コンパイルが通ったか、人間が Unity で確認する手順を報告してください。
```

## 3. 依頼文

### 依頼S1：大学の学費を家計簿に入れる

> 依頼P1（国公立／私立）と依頼E0（決まった月だけ払う支出）のあとに渡す（どちらも [antigravity-school-ownership.md](antigravity-school-ownership.md)）。専門学校の学費は分野ごと（`SenmonField`）なので依頼P4 で作る。S2 には P3 を足して渡す。
> **12/09：済み（Claude が実装）。** アセットは `Data/Expenses/Expense_UnivPrivate*`・`Expense_UnivPublic*`、条件は `Data/Expenses/Requirements/Req_Univ_*`。
> 12/09 改：段の並べ方を E0 の `chargeMonths` と P1 の `EnrolledPathRequirementSO`（stage 入学前／在学中）で書き直した。支払いは月末に引かれる（「3月1日」は「3月の月末」）。

```
docs/design/scholarship.md の 7章、docs/design/school-ownership.md の 2.2、docs/design/expenses.md を読んでから作業してください。
専門学校の学費はここでは作らない（依頼P4 で作る）。コードの変更は基本的に要らない想定です（E0 と P1 の部品で表す）。足りなければ、既存の支出の動きを変えずに足して報告してください。

1. 大学の学費を ExpenseItem で表す。費目は 学校。進路の条件は EnrolledPathRequirementSO（kinds = 大学・推薦）。
   1つの ExpenseItem に、上から次の段を並べる（ExpenseItem.FindTier は E0 で「今月が chargeMonths に無い段は飛ばす」になっている）：
   - 段A：stage 入学前・chargeMonths [3]（合格した高3（浪人中ならその年）の3月）
   - 段B：stage 在学中・在学1年目・chargeMonths [10]
   - 段C：stage 在学中・在学2年目以上・chargeMonths [4, 10]
   留年した年も在学中なので段C でかかる。巣立ちのあとはかからない。
2. 作る ExpenseItem（人間がアセットを作る手順を報告に書く。金額はたたき台で、アセットで変えられること）：
   - 私立大学の入学金：段A だけ・240,365円（ownership 私立）
   - 私立大学の授業料：段A〜C・1回 484,035円（年 968,069円の半分）（ownership 私立）
   - 私立大学の施設設備費：段A〜C・1回 86,275円（年 172,550円の半分）（ownership 私立）
   - 国公立大学の入学料：段A だけ・282,000円（ownership 公立）
   - 国公立大学の授業料：段A〜C・1回 267,900円（年 535,800円の半分）（ownership 公立）
   ※ 推薦（Path_recommend）は ownership 私立なので、私立の段に当てはまること。
3. 入学金・初年度が払えなくても進路は選べる（入学の条件にしない）。払った結果お金が足りなければ赤字になる（今の家計破綻の判定のまま）。
4. 予備校代（浪人中）はここでは作らない（保留）。
```

**確認（S1）**：行き先ボタンで高3にして私立大学に合格させる → 3月の家計簿の「学校」に入学金 240,365円・授業料 484,035円・施設設備費 86,275円 → 1年目は10月だけ、2年目以降は4月と10月に授業料と施設設備費 → 巣立ち後はかからない。国公立大学なら入学料 282,000円・授業料 267,900円で、施設設備費が出ない。推薦で合格しても私立の額。お金が足りなくても入学でき、赤字になる。高校の学費は今までどおり。

### 依頼S2：データ・設定・判定のルール（画面なし）

> **12/14：済み（Claude が実装）。** 下の依頼文から変えたところ：
> - 家計は年収ではなく **算定基準額**（ADR 0058）。`ScholarshipRules.Screen(kind, kijunGaku, hyoteiAverage, config)`・`TierByKijun`・`CanChooseDaiisshuMax`・`ScreenHeiyo` を足した。算定基準額は `ScholarshipIncome.KijunGaku(今の年 − 1, config)`（中で `TaxManager.ResidentTaxableBase` を使う）。
> - 第一種の最高月額は「併用の基準を満たす家」だけ（別の年収の値は持たない）。`SnapDaiisshu(wanted, school, canChooseMax, config)` で学校の額に合わせる。
> - 確かめは ScholarshipManager の右クリックではなく、メニュー **「子育て/奨学金/確認ツール」**（別ウィンドウ。返済・家計の判定・JASSO の返還例との照合の3タブ。再生しなくても使える）（ScholarshipManager は S3 で作るため）。
> - 第一種の毎月は円未満切り捨て（JASSO と同じ）なので、192万円は **12,307円**（依頼文の 12,308円は誤り）。240万円の第二種は 15年・16,573円・返す合計 2,983,241円。
> - ファイル：`Core/Scholarship/`（ScholarshipKind・ScholarshipConfig・ScholarshipState・ScholarshipRules・ScholarshipIncome）、`Editor/Scholarship/ScholarshipMenu.cs`・`ScholarshipToolWindow.cs`、`Resources/ScholarshipConfig.asset`。`AcademicRecord.HyoteiAverage`、`TaxCalculator.ResidentTaxableBase`、`TaxManager.ResidentTaxableBase` を足した。


```
docs/design/scholarship.md の 1・4・5・6章を読んでから作業してください。置き場所は Assets/Yamaguchi/Scripts/Core/Scholarship/。

1. ScholarshipKind（enum：Kyufu, Daiisshu, Dainishu, NyugakuZogaku）。
2. ScholarshipConfig（ScriptableObject）：scholarship.md の表の値を全部持つ。
   - 給付型：区分ごとの月額（第Ⅰ〜Ⅲ）、区分の年収の境目、授業料等減免の割合（1, 2/3, 1/3）と上限（私立大学・専門）
   - 第一種：選べる月額の一覧、最高月額、最高月額が選べる年収、年収の境目、評定の線 3.5、併給調整後の月額（区分ごと）
   - 第二種：画面に出す月額の一覧、年収の境目、評定の線 3.0、利率（年 0.030）、入学時特別増額の上乗せ（0.001）
   - 併用貸与（第一種＋第二種）の年収の境目
   - 入学時特別増額：選べる額
   - 返還年数算出表（借りた合計の上限と割賦金の基礎額の行。340万円超は「合計の1/20」）
   - 給付型の判定：警告の成績の線 40、廃止（返還あり）の線 20
   - 予約の案内（5月1日）・選考（9月1日）・区分の見直し（10月1日）・成績の判定（3月）の月と日
   アセットを Assets/Yamaguchi/Resources/ScholarshipConfig.asset に作る手順を報告に書く。
3. AcademicRecord に HyoteiAverage（float。高校の平均点/20 + 1、1.0〜5.0）を足す。既存の Hyotei は変えない。
4. ScholarshipState（[Serializable]）：制度ごとに 申し込んだか／申し込んだ月額／採用候補か／不採用の理由／採用中か／今の月額／区分（給付型）／
   警告の回数・停止中か・廃止か／借りた合計／もらった合計／入学時特別増額の額。予約の年（何年度の入学向けか）。
5. ScholarshipRules（static）：
   - Screen(kind, annualIncome, hyoteiAverage, config) → 採用か・区分・理由の文
   - AdjustDaiisshu(kyufuTier, wantedMonthly, config) → 併給調整後の月額
   - YearEndReview(grade, state, config) → 継続／警告／停止／廃止（返還あり・なし）
   - TierByIncome(annualIncome, config) → 区分（または対象外）
   - Plan(kind, totalBorrowed, config) → RepaymentPlan（年数は返還年数算出表、第一種は均等、第二種は元利均等）
   - Preview(kind, monthly, months, config) → 「借りる合計・返す合計」の目安（画面の note 用）
6. ScholarshipManager に右クリックメニュー「Debug/返済の計算を試す」：240万円の第二種で
   「15年・毎月 約16,574円・返す合計 約2,983,000円」、192万円の第一種で「13年・毎月 12,308円」がログに出ること（scholarship.md 6章の例）。
```

### 依頼S3：予約採用のイベントと選考（高3）

> **12/16：済み（Claude が実装）。** 下の依頼文から変えたところ：
> - 画面0は「申し込みを考える／使わない」の2枚（scholarship.md 3章）。9月の結果は横長のカード1枚に制度ごとの1行。
> - 文と画像の id は scholarship.md 3章の一覧（`scholar_result`・`scholar_heiyo`・`scholar_unused_job`／`_ronin` など）。
> - 時期は月だけ（`reservationMonth` 5・`screeningMonth` 9・`reservationEndMonth` 3）。RestoreOrder は 55（45 は BankruptcyWatcher が使っていた）。
> - 3月の締めで入学していれば `state.school` に学校の組を入れる（S4 が使う）。
> - デバッグ：ScholarshipManager の右クリック「Debug/今すぐ予約の案内」「今すぐ選考」「今すぐ予約を締める」「状態をリセット」。確認ツールの「いまのゲーム」タブにも同じボタンと、いまの家の判定・申し込みの状態を出す。
> - ファイル：`Core/Scholarship/` に ScholarshipManager・ScholarshipBootstrap・ScholarshipDialogs・ScholarshipScreens を追加。
> - 確認したこと：高3の5月1日に自動で出る（ジャンプ→通常の時間で）／画面0〜確認まで（カードが枠に収まる）／9月に自動で選考／併用の基準だけ超えたときの選択／3月に国公立大学で締め／就職で「使わずに終わった」／セーブ・ロード（途中の画面は次のフレームで出し直す）。


```
docs/design/scholarship.md の 2〜4章を読んでから作業してください。

1. ScholarshipManager（MonoBehaviour・ISaveParticipant。SaveKey "scholarship"、RestoreOrder 45）：
   - 置き方は SchoolBootstrap と同じく自動で作る（シーンに置かなくてよい）。
   - MonthTicker.OnMonthChanged で日付を見る：
     ・高3（または高校卒業後2年以内の浪人中）の5月1日 → ScholarshipDialogs.ShowReservation()
     ・同じ年の9月1日 → 申し込んだ制度ごとに選考（ScholarshipRules.Screen。家計は ScholarshipIncome.KijunGaku(今の年 − 1)、評定は AcademicRecord.HyoteiAverage）→ お知らせ（採用候補／不採用と理由）。KijunGaku が -1（TaxManager が無い）ならエラーを出して不採用にしない
     ・3月の終わりに、入学が決まっていなければ予約を「使わなかった」にしてお知らせ
2. ScholarshipDialogs：scholarship.md 3章の画面0〜4 を順に出す（PathPanelUI.ShowNotice / Show。前の onSelect の中で次を出す）。
   - 組み合わせは 3.1 のとおり自由に選べる。画面3・4の note に、それまでの選択を合わせた「毎月入る合計」「卒業までに借りる合計」を出す。
   - 最後に確認の画面（［申し込む］［最初から選び直す］）。選び直すと画面1からやり直し、それまでの選択は捨てる。
   - 1つだけ申し込む・どれも申し込まない、も選べること（全部「申し込まない」なら確認の画面で「奨学金を使わない」と出す）。
   - 9月の選考で第一種＋第二種の併用は ScholarshipRules.ScreenHeiyo で併用の基準も見る（4章）。超えていて、それぞれ単独なら通るときは、第一種／第二種のどちらか1つを選ぶ画面を出す（決めなかったら第一種）。
   - 各選択肢の note に、算定基準額（前の年の所得）・評定から見た「通らないかも」の理由、第二種は額ごとの返す合計の目安（ScholarshipRules.Preview）を出す。
   - 条件を満たしていなくても申し込める。押せなくするのは「第一種の最高月額で ScholarshipRules.CanChooseDaiisshuMax が false のとき」だけ（理由を note に）。
   - 文と画像の EventData の id：scholar_intro / scholar_kyufu / scholar_daiisshu / scholar_dainishu / scholar_zogaku /
     scholar_result_pass / scholar_result_fail / scholar_unused（無いときはコードの既定の文）。
3. デバッグ：右クリック「Debug/今すぐ予約の案内」「Debug/今すぐ選考」。
4. セーブ・ロードで、申し込み内容・選考結果が残ること。
```

**確認（S3）**：高3の5月にパネルが順に出る → 収入が高いと給付型の note に「通らない可能性が高い」→ 9月に結果が出る（評定が低いと第一種が不採用・理由つき）→ 就職を選ぶと3月に「使わなかった」。

### 依頼S4：入学後（振り込み・併給調整・減免・在学採用・判定）

> **12/16：済み（Claude が実装）。** 下の依頼文から変えたところ（詳しくは scholarship.md 5.1.1）：
> - 減免は `covers` ではなく、`ExpenseManager.CalcCovered` から `ScholarshipManager.CoveredAmount` を呼ぶ。施設設備費は減らさない（現実どおり）。
> - 5月の還付は家計簿の3月の行から実際に払った額を読む。
> - 家計簿の画面（LedgerMonthView・LedgerYearView）に「奨学金」の行を足した（左の収入側・橙色・「（返すお金）」。下の合計に「＋奨学金」）。足さないと支出の側に出ていた。
> - ファイル：`Core/Scholarship/ScholarshipManager.InSchool.cs`（partial）。`ExpenseCategory.奨学金 = 17`。
> - デバッグ：右クリック「Debug/今すぐ区分の見直し」「今すぐ成績の判定」「今すぐ在学採用の案内」。確認ツール「いまのゲーム」にも同じボタンと、振り込み中の額・借りた合計・もらった合計。
> - 確認したこと：国公立大学・第Ⅲ区分で 4月に 給付型 9,800／第一種 3万→20,300（併給調整）／第二種 5万／増額 30万（1回）、5月に還付 183,300、10月の授業料 267,900 のうち 89,300 が減免、10月の見直しで対象外→第一種が 3万に戻る、廃止（返還あり）で今年度の 78,400 を返す、在学採用で採用済みの制度を飛ばす、家計簿の画面の見え方、セーブ・ロード。


```
docs/design/scholarship.md の 5章を読んでから作業してください。

1. ExpenseCategory の末尾に 奨学金 を足す（家計簿の表示名も足す）。家計簿の画面で「借りたお金」と分かる表示にする。
2. 入学した4月1日から毎月1日：採用された制度の月額を入れる。給付型は 支援制度、第一種・第二種・入学時特別増額は 奨学金。
   入学時特別増額は最初の月に1回。借りた合計・もらった合計を ScholarshipState に足す。
3. 給付型と第一種がどちらも採用なら、第一種を AdjustDaiisshu の額にし、0円ならお知らせ。
4. 授業料等減免：給付型の区分に応じて、S1 の授業料・入学金・施設設備費を covers で肩代わりする（既存の支援制度の covers と同じ仕組み）。
   1年目に3月で払った入学金と前期分は、5月1日に区分の割合で戻す（家計簿は 支援制度「授業料等減免（還付）」）。
5. 在学採用：1年生の4月1日に、予約していない・不採用だった制度があれば、3章と同じ画面をもう一度出す（その年の9月に選考せず、すぐ判定して翌月から）。
6. 毎年10月1日：給付型の区分を算定基準額（ScholarshipIncome.KijunGaku(今の年 − 1)・TierByKijun）で見直し、変わったらお知らせ。対象外になったら止める。
7. 毎年3月の終わり：給付型の判定（YearEndReview）。警告・停止・廃止のお知らせ。廃止（返還あり）はその年度にもらった給付型を引く（家計簿は 奨学金「給付型の返還」）。
   PathSystem.OnRepeatYear で給付型を廃止。
8. 巣立ち・家出・家計破綻で止める（それ以降は振り込まない）。
```

**確認（S4）**：入学 → 毎月の入金が家計簿の「奨学金」「支援制度」に分かれて出る。給付型の第Ⅰ区分にする（デバッグで年収を下げる）と第一種が0円になり、5月に還付が出る。成績を下げて3月 → 警告、もう1年 → 停止。留年 → 廃止。

### 依頼S5：リザルトに返済を出す・できごとの記録

```
docs/design/scholarship.md の 6章、docs/design/result-scene.md を読んでから作業してください。

1. EndingResult に List<RepaymentPlan> loans と long totalKyufu を足す。既存の totalScholarship には借りた合計（第一種＋第二種＋入学時特別増額）を入れる。
2. EndingResultBuilder で ScholarshipManager の状態から作る（ScholarshipRules.Plan）。
3. ResultScreenUI の数字のまとめに「奨学金（借りたお金）」と「もらった奨学金（返さなくてよい）」。
   借りていれば、6章の形で「毎月○○円を○年。返す合計○○円（うち利息○○円）。卒業の7か月後から{name}が返す」の欄を出す（無ければ出さない）。
4. LifeRecorder ができていれば、Records/Sources/ に ScholarshipLogSource を作り LifeLogSourceRegistry に1行足す：
   予約に申し込んだ／採用候補・不採用／借り始めた／給付型の警告・停止・廃止（kind "scholarship"、who "child"）。
```

> **S5 は Claude が実装済み（2026-12-16）**。変えた点：入学時特別増額は第二種と分けて別行／「親が稼いだお金」から奨学金を引く／給付型の返還分を「もらった」から引く（`returnedTotal`）。下の依頼文は当初のもの。

**確認（S5）**：第二種を月5万で4年 → 巣立ちのリザルトに「15年・毎月 約16,574円」と利息が出る。借りていない人には欄が出ない。

## 4. 進み具合

| 依頼 | 内容 | 状態 |
|---|---|---|
| S1 | 大学の学費（国公立・私立） | 済み（12/09・Claude） |
| S2 | データ・設定・ルール | 済み（12/14・Claude。算定基準額で判定＝ADR 0058） |
| S3 | 予約採用のイベントと選考 | 済み（12/16・Claude） |
| S4 | 入学後 | 済み（12/16・Claude） |
| S5 | リザルト・できごと | 済み（12/16・Claude。リザルトに行を複製して追加、`ScholarshipLogSource`、「稼いだお金」から奨学金を除く＝ADR 0060） |
