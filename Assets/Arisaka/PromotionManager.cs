using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arisaka
{
    /// <summary>
    /// 父母それぞれに独立した昇進システム管理マネージャー（有坂担当）。
    /// ・既存の日付進行（DayTicker.OnDayCompleted / GameDate）を利用して1日1回更新する。
    /// ・月〜金（日本の祝日除く）のみ仕事経験値を加算し、土日祝日は加算しない。
    /// ・時短勤務時は給料と同じ80%倍率、産休・育休時は加算せず過去経験値を減らさない。
    /// ・毎年4月1日・10月1日に昇進判定を行い、条件を満たした場合は昇進イベントを表示する（飛び級禁止）。
    /// ・既存の親・子ストレス計算を置き換えず、職位・子年齢に応じた補正を追加する。
    /// </summary>
    public class PromotionManager : MonoBehaviour, ISaveParticipant
    {
        public static PromotionManager Instance { get; private set; }

        /// <summary>経験値・勤続・職位が変化したときの通知（親カード表示更新用）。</summary>
        public static event Action<ParentRole> OnPromotionStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnPromotionStateChanged = null;
        }

        [Serializable]
        public class ParentPromotionState
        {
            public float experience = 0f;           // 0〜100（内部小数管理）
            public int tenureDaysInRank = 0;        // 現在の職位での勤続期間（日数）
            public int lastKnownRank = 0;           // 職位変更検知用
            public string lastJudgedKey = "";       // "歳_月"（4月・10月の重複判定防止）
            public string lastOfferedKey = "";      // "歳_月"（昇進イベント重複表示防止）
        }

        [Serializable]
        private struct PendingOffer
        {
            public int role;
            public int currentRank;
            public int targetRank;
            public string judgeKey;
        }

        [Header("設定（後から調整可能）")]
        [SerializeField] private PromotionSettings settings = new PromotionSettings();
        [Tooltip("仕事経験値が半分に到達したときに1回だけ出すチュートリアル（未指定時は Resources/Tutorial_Promotion を自動読み込み）")]
        [SerializeField] private TutorialData halfExpTutorial;

        [Header("実行状態（父母独立管理）")]
        [SerializeField] private ParentPromotionState motherState = new ParentPromotionState();
        [SerializeField] private ParentPromotionState fatherState = new ParentPromotionState();
        [SerializeField] private int lastProcessedAgeDay = -1;
        [SerializeField] private bool hasTriggeredHalfExpTutorial = false;
        [SerializeField] private List<PendingOffer> pendingOffers = new List<PendingOffer>();

        public PromotionSettings Settings => settings;

        private DayTicker subscribedTicker;
        private bool isProcessingQueue = false;

        public string SaveKey => "promotion";
        public int RestoreOrder => 110; // FamilySaveParticipant(10) / SupportManager(30) より後

        public ParentPromotionState GetParentState(ParentRole role)
        {
            return role == ParentRole.Mother ? motherState : fatherState;
        }

        private void OnEnable()
        {
            SaveSystem.Register(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SaveSystem.Unregister(this);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            SyncInitialRanks();
            SubscribeToDayTicker();
            PromotionCardRowsUI.AttachToAllParentCards();
        }

        private void OnDestroy()
        {
            UnsubscribeFromDayTicker();
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SubscribeToDayTicker();
            PromotionCardRowsUI.AttachToAllParentCards();
        }

        private void SubscribeToDayTicker()
        {
            if (DayTicker.I == null) return;
            if (subscribedTicker == DayTicker.I) return;

            UnsubscribeFromDayTicker();
            subscribedTicker = DayTicker.I;
            subscribedTicker.OnDayCompleted += HandleDayCompleted;
        }

        private void UnsubscribeFromDayTicker()
        {
            if (subscribedTicker != null)
            {
                subscribedTicker.OnDayCompleted -= HandleDayCompleted;
                subscribedTicker = null;
            }
        }

        private void SyncInitialRanks()
        {
            if (Household.I == null) return;
            if (Household.I.Mother != null) motherState.lastKnownRank = (int)Household.I.Mother.Rank;
            if (Household.I.Father != null) fatherState.lastKnownRank = (int)Household.I.Father.Rank;
        }

        // ─── 日次更新（1日最大1回）──────────────────────────────

        private void HandleDayCompleted(int ageDays)
        {
            if (GameState.I == null || GameState.I.IsGameOver) return;
            if (Household.I == null) return;

            // 1日につき処理は最大1回
            if (ageDays <= lastProcessedAgeDay) return;
            lastProcessedAgeDay = ageDays;

            bool isWorkDay = WorkCalendarHelper.IsWorkDay(ageDays);

            // 1. 父母それぞれの経験値・勤続期間を更新（独立管理）
            UpdateParentDaily(ParentRole.Mother, Household.I.Mother, motherState, isWorkDay);
            UpdateParentDaily(ParentRole.Father, Household.I.Father, fatherState, isWorkDay);

            // 2. 職位による親・子ストレス補正を追加適用（既存計算を置き換えず補正として加算）
            ApplyRankStressModifiers(ageDays);

            // 3. 毎年4月1日・10月1日の昇進判定
            GameDate.FromAgeDays(ageDays, out int year, out int month, out int day);
            if ((month == 4 || month == 10) && day == 1)
            {
                CheckPromotion(ParentRole.Mother, Household.I.Mother, motherState, year, month);
                CheckPromotion(ParentRole.Father, Household.I.Father, fatherState, year, month);

                if (pendingOffers.Count > 0 && !isProcessingQueue)
                {
                    StartCoroutine(ProcessOfferQueueRoutine());
                }
            }
        }

        private void UpdateParentDaily(ParentRole role, ParentStatus parent, ParentPromotionState state, bool isWorkDay)
        {
            if (parent == null || state == null) return;

            // 外部から職位が変わっていた場合の同期
            if (state.lastKnownRank != (int)parent.Rank)
            {
                state.lastKnownRank = (int)parent.Rank;
            }

            // 最終職位（部長）なら経験値蓄積・勤続カウントは不要（勤続表示用には加算してもよいが上限確認のみ）
            state.tenureDaysInRank++;

            // 経験値加算は勤務日（月〜金かつ祝日以外）のみ
            if (isWorkDay && parent.Rank < JobRank.部長)
            {
                float gain = CalculateDailyExperienceGain(parent);
                if (gain > 0f)
                {
                    state.experience = Mathf.Clamp(state.experience + gain, 0f, settings.maxExperience);
                }
            }

            // 両親いずれかの仕事経験値が半分に到達した際に1回だけチュートリアルを表示
            if (!hasTriggeredHalfExpTutorial && state.experience >= settings.maxExperience * 0.5f - 0.0001f)
            {
                TryTriggerHalfExpTutorial();
            }

            OnPromotionStateChanged?.Invoke(role);
        }

        private void TryTriggerHalfExpTutorial()
        {
            if (hasTriggeredHalfExpTutorial) return;

            if (halfExpTutorial == null)
            {
                halfExpTutorial = Resources.Load<TutorialData>("Tutorial_Promotion");
            }
            if (halfExpTutorial == null)
            {
                Debug.LogWarning("[PromotionManager] Tutorial_Promotion アセットが見つかりません（Assets/Arisaka/Resources/Tutorial_Promotion.asset）。");
                return;
            }

            if (TutorialManager.I == null)
            {
                Debug.LogWarning("[PromotionManager] TutorialManager.I が見つからないため、昇進チュートリアルを表示できません。");
                return;
            }

            hasTriggeredHalfExpTutorial = true;
            TutorialManager.I.ShowOnce(halfExpTutorial);
        }

        /// <summary>
        /// WORK割合と勤務状態（通常・時短・産休・育休）から1勤務日あたりの経験値増加量を計算する。
        /// </summary>
        private float CalculateDailyExperienceGain(ParentStatus parent)
        {
            if (parent == null) return 0f;

            // 産休・育休は加算しない（過去の経験値も下げない）
            if (parent.WorkMode == WorkMode.MaternityLeave || parent.WorkMode == WorkMode.ParentalLeave)
            {
                return 0f;
            }

            float baseGain = settings.EvaluateDailyExp(parent.WorkLifeBalance);
            if (baseGain <= 0f) return 0f;

            // 時短勤務は給料と同じ倍率（80%）を掛ける
            if (parent.WorkMode == WorkMode.ShortTime)
            {
                return baseGain * settings.shortTimeExpMultiplier;
            }

            return baseGain;
        }

        // ─── 職位によるストレス補正（親・子）────────────────────

        private void ApplyRankStressModifiers(int ageDays)
        {
            if (Household.I == null) return;

            ApplyParentRankStress(Household.I.Mother);
            ApplyParentRankStress(Household.I.Father);
            ApplyChildRankStress(ageDays);
        }

        private void ApplyParentRankStress(ParentStatus parent)
        {
            if (parent == null) return;

            // 産休・育休もわずかにストレスがかかる
            if (parent.WorkMode == WorkMode.MaternityLeave || parent.WorkMode == WorkMode.ParentalLeave)
            {
                if (settings.leaveDailyStress > 0f)
                {
                    parent.AddStress(settings.leaveDailyStress);
                }
                return;
            }

            // 休み（WORK=0%）のときは仕事負担ストレスを加えない
            if (Mathf.RoundToInt(parent.WorkLifeBalance * 100f) <= 0) return;

            var req = settings.GetRankRequirement(parent.Rank);
            if (req == null || req.dailyParentStressAtMaxWork <= 0f) return;

            float workScale = Mathf.Lerp(settings.minRankStressScale, 1.0f, parent.WorkLifeBalance);
            float extraStress = req.dailyParentStressAtMaxWork * workScale;
            if (extraStress > 0f)
            {
                parent.AddStress(extraStress);
            }
        }

        private void ApplyChildRankStress(int ageDays)
        {
            var child = Household.I.Child;
            if (child == null) return;

            var mother = Household.I.Mother;
            var father = Household.I.Father;

            float mLoad = GetEffectiveParentRankWorkLoad(mother);
            float fLoad = GetEffectiveParentRankWorkLoad(father);
            float combinedLoad = (mLoad + fLoad) * 0.5f;

            float avgWork = Household.I.AverageParentWorkLifeBalance;
            bool anyShortTime = (mother != null && mother.WorkMode == WorkMode.ShortTime) ||
                                (father != null && father.WorkMode == WorkMode.ShortTime);
            bool isNonWorkDay = !WorkCalendarHelper.IsWorkDay(ageDays);

            GameDate.FromAgeDays(ageDays, out int childAgeYears, out _, out _);

            float delta = 0f;
            if (childAgeYears <= 3)
            {
                // 0〜3歳：日常的な世話が多い / LIFEの重要性が高い
                delta += combinedLoad * settings.age0to3WorkLoad;
                if (avgWork <= 0.35f) delta += settings.age0to3LifeRelief;
            }
            else if (childAgeYears <= 6)
            {
                // 4〜6歳：園生活や行事がある / 時短勤務の効果が出やすい
                delta += combinedLoad * settings.age4to6WorkLoad;
                if (anyShortTime) delta += settings.age4to6ShortTimeBonus;
            }
            else if (childAgeYears <= 12)
            {
                // 7〜12歳：学校生活や習い事がある / 家族行事への参加が重要
                delta += combinedLoad * settings.age7to12WorkLoad;
                if (avgWork <= 0.40f || isNonWorkDay) delta += settings.age7to12FamilyRelief;
            }
            else if (childAgeYears <= 15)
            {
                // 13〜15歳：思春期で精神的な支えが必要 / 親子の関わり方が重要
                delta += combinedLoad * settings.age13to15WorkLoad;
                if (avgWork <= 0.45f) delta += settings.age13to15SupportRelief;
            }
            else
            {
                // 16〜18歳以降：自立に向かう時期 / 親の仕事に使える時間が増えやすい
                delta += combinedLoad * settings.age16PlusWorkLoad;
                if (avgWork <= 0.35f) delta += settings.age16PlusLifeRelief;
            }

            if (!Mathf.Approximately(delta, 0f))
            {
                child.AddStress(delta);
            }
        }

        private float GetEffectiveParentRankWorkLoad(ParentStatus parent)
        {
            if (parent == null) return 0f;
            if (parent.WorkMode == WorkMode.MaternityLeave || parent.WorkMode == WorkMode.ParentalLeave) return 0f;

            var req = settings.GetRankRequirement(parent.Rank);
            float factor = req != null ? req.childImpactFactor : 0f;
            return factor * Mathf.Clamp01(parent.WorkLifeBalance);
        }

        // ─── 4月1日・10月1日 昇進判定 ──────────────────────────

        private void CheckPromotion(ParentRole role, ParentStatus parent, ParentPromotionState state, int year, int month)
        {
            if (parent == null || state == null) return;

            string judgeKey = $"{year}_{month}";
            // 同じ判定日（歳・月）に複数回処理しない
            if (state.lastJudgedKey == judgeKey) return;
            state.lastJudgedKey = judgeKey;

            // 条件4：次の職位が存在している（部長は最終職位）
            if (parent.Rank >= JobRank.部長) return;

            // 産休・育休中は昇進判定を行わない（復帰後の次回機会に回す）
            if (parent.WorkMode == WorkMode.MaternityLeave || parent.WorkMode == WorkMode.ParentalLeave) return;

            // 条件1：仕事経験値が100に到達している
            if (state.experience < settings.maxExperience - 0.0001f) return;

            // 条件2：現在の職位で必要な勤続期間を満たしている
            var req = settings.GetRankRequirement(parent.Rank);
            if (req != null && state.tenureDaysInRank < req.requiredTenureDays) return;

            // 重複表示防止
            if (state.lastOfferedKey == judgeKey) return;
            for (int i = 0; i < pendingOffers.Count; i++)
            {
                if (pendingOffers[i].role == (int)role && pendingOffers[i].judgeKey == judgeKey) return;
            }

            // 飛び級禁止：必ず現在職位から +1 段階のみ
            JobRank nextRank = (JobRank)((int)parent.Rank + 1);
            pendingOffers.Add(new PendingOffer
            {
                role = (int)role,
                currentRank = (int)parent.Rank,
                targetRank = (int)nextRank,
                judgeKey = judgeKey
            });
        }

        private IEnumerator ProcessOfferQueueRoutine()
        {
            isProcessingQueue = true;
            try
            {
                while (pendingOffers.Count > 0)
                {
                    if (GameState.I != null && GameState.I.IsGameOver)
                    {
                        pendingOffers.Clear();
                        yield break;
                    }

                    // 1日の他のダイアログ（月初食事選択・イベント・チュートリアル等）が閉じて時間が動くまで待機
                    yield return null;
                    while (GameState.I != null && !GameState.I.IsGameOver &&
                           ((GameClock.I != null && (!GameClock.I.IsRunning || GameClock.I.PauseRequests > 0)) ||
                            PromotionDialogUI.IsAnyOpen))
                    {
                        yield return null;
                    }

                    if (GameState.I != null && GameState.I.IsGameOver)
                    {
                        pendingOffers.Clear();
                        yield break;
                    }

                    if (pendingOffers.Count == 0) break;

                    var offer = pendingOffers[0];
                    pendingOffers.RemoveAt(0);

                    ParentRole role = (ParentRole)offer.role;
                    var parent = Household.I != null ? Household.I.Get(role) : null;
                    var state = GetParentState(role);

                    if (parent == null || state == null) continue;
                    if (state.lastOfferedKey == offer.judgeKey) continue;
                    if (parent.Rank >= JobRank.部長) continue;

                    // 必ず一段階上のみ（飛び級防止の最終ガード）
                    JobRank currentRank = parent.Rank;
                    JobRank targetRank = (JobRank)((int)currentRank + 1);

                    state.lastOfferedKey = offer.judgeKey;

                    int currentSalary = parent.MonthlySalary;
                    int nextSalary = PreviewSalaryForRank(parent, targetRank);

                    bool decisionDone = false;
                    PromotionDialogUI.Show(
                        role,
                        parent.DisplayName,
                        currentRank,
                        targetRank,
                        currentSalary,
                        nextSalary,
                        accepted =>
                        {
                            ApplyPromotionDecision(role, parent, state, currentRank, targetRank, accepted);
                            decisionDone = true;
                        });

                    while (!decisionDone)
                    {
                        yield return null;
                    }
                }
            }
            finally
            {
                isProcessingQueue = false;
            }
        }

        private void ApplyPromotionDecision(
            ParentRole role,
            ParentStatus parent,
            ParentPromotionState state,
            JobRank currentRank,
            JobRank targetRank,
            bool accepted)
        {
            if (parent == null || state == null) return;

            if (accepted)
            {
                // 飛び級防止：1段階のみ昇格
                JobRank safeNext = (JobRank)Mathf.Min((int)JobRank.部長, (int)currentRank + 1);
                parent.SetRank(safeNext);
                state.lastKnownRank = (int)safeNext;
                state.experience = 0f;
                state.tenureDaysInRank = 0;

                Debug.Log($"<color=#29D4F5>[PromotionManager]</color> {parent.DisplayName} が「{safeNext}」に昇進しました！（新月給: {parent.MonthlySalary:N0}円）");
            }
            else
            {
                // 辞退：職位・月給・経験値・勤続を維持し、次回機会を残す
                Debug.Log($"<color=#29D4F5>[PromotionManager]</color> {parent.DisplayName} は「{targetRank}」への昇進を断りました（経験値 {state.experience:F1} を維持）。");
            }

            OnPromotionStateChanged?.Invoke(role);
        }

        /// <summary>
        /// ParentStatus を変更せずに昇進後の月給額を事前プレビュー計算する。
        /// </summary>
        private static int PreviewSalaryForRank(ParentStatus parent, JobRank targetRank)
        {
            if (parent == null) return 0;

            var baseField = typeof(ParentStatus).GetField("baseSalary", BindingFlags.Instance | BindingFlags.NonPublic);
            var multField = typeof(ParentStatus).GetField("rankMultipliers", BindingFlags.Instance | BindingFlags.NonPublic);

            int baseSalary = baseField != null ? (int)baseField.GetValue(parent) : 200000;
            float[] mults = multField != null ? multField.GetValue(parent) as float[] : null;
            if (mults == null || mults.Length == 0)
            {
                mults = new[] { 1.0f, 1.2f, 1.45f, 1.75f, 2.1f };
            }

            int idx = Mathf.Clamp((int)targetRank, 0, mults.Length - 1);
            return Mathf.RoundToInt(baseSalary * mults[idx]);
        }

        // ─── セーブ＆ロード (ISaveParticipant) ───────────────────

        [Serializable]
        private class PromotionSaveData
        {
            public ParentPromotionState mother = new ParentPromotionState();
            public ParentPromotionState father = new ParentPromotionState();
            public int lastProcessedAgeDay = -1;
            public bool hasTriggeredHalfExpTutorial = false;
            public List<PendingOffer> pendingOffers = new List<PendingOffer>();
        }

        public string Capture()
        {
            var data = new PromotionSaveData
            {
                mother = motherState,
                father = fatherState,
                lastProcessedAgeDay = lastProcessedAgeDay,
                hasTriggeredHalfExpTutorial = hasTriggeredHalfExpTutorial,
                pendingOffers = new List<PendingOffer>(pendingOffers)
            };
            return JsonUtility.ToJson(data);
        }

        public void Restore(string json)
        {
            StopAllCoroutines();
            isProcessingQueue = false;

            var openDialog = FindFirstObjectByType<PromotionDialogUI>();
            if (openDialog != null && openDialog.gameObject.activeSelf)
            {
                openDialog.gameObject.SetActive(false);
            }

            if (string.IsNullOrEmpty(json)) return;

            var data = JsonUtility.FromJson<PromotionSaveData>(json);
            if (data != null)
            {
                motherState = data.mother ?? new ParentPromotionState();
                fatherState = data.father ?? new ParentPromotionState();
                lastProcessedAgeDay = data.lastProcessedAgeDay;
                hasTriggeredHalfExpTutorial = data.hasTriggeredHalfExpTutorial;
                pendingOffers = data.pendingOffers ?? new List<PendingOffer>();
            }

            SyncInitialRanks();
            PromotionCardRowsUI.AttachToAllParentCards();
            OnPromotionStateChanged?.Invoke(ParentRole.Mother);
            OnPromotionStateChanged?.Invoke(ParentRole.Father);

            if (pendingOffers.Count > 0 && !isProcessingQueue)
            {
                StartCoroutine(ProcessOfferQueueRoutine());
            }
        }

        // ─── 自動常駐（Mainシーン含む各シーンで動作）────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            EnsureManagerExists();
            SceneManager.sceneLoaded -= OnAnySceneLoaded;
            SceneManager.sceneLoaded += OnAnySceneLoaded;
        }

        private static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureManagerExists();
        }

        private static void EnsureManagerExists()
        {
            if (Instance != null) return;
            if (FindFirstObjectByType<PromotionManager>() != null) return;

            var go = new GameObject("PromotionManager");
            go.AddComponent<PromotionManager>();
        }
    }
}
