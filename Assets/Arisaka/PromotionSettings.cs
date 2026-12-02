using System;
using UnityEngine;

namespace Arisaka
{
    /// <summary>
    /// 昇進システムの設定値テーブル（有坂担当）。
    /// すべての数値は後から Inspector やコードで調整できるよう一元管理する。
    /// 職位は既存の ParentStatus.JobRank（平社員〜部長）を使用する。
    /// </summary>
    [Serializable]
    public class PromotionSettings
    {
        [Serializable]
        public class RankRequirement
        {
            public JobRank rank;
            [Tooltip("この職位での必要勤続期間（日数・日本の一般企業を参考に 1年=365日 基準）")]
            public int requiredTenureDays;
            [Tooltip("通常勤務・WORK100%時に1日あたり追加される職位負担ストレス")]
            public float dailyParentStressAtMaxWork;
            [Tooltip("子どものストレス計算に使う職位の忙しさ係数（0〜1）")]
            public float childImpactFactor;
        }

        [Serializable]
        public class WorkExpEntry
        {
            [Range(0f, 1f)] public float workRatio;
            public float expPerWorkDay;
        }

        [Header("経験値設定")]
        [Tooltip("経験値の上限（この値に到達すると100で保持）")]
        public float maxExperience = 100f;

        [Tooltip("時短勤務時の経験値倍率（給料と同じ 80% = 0.8倍）")]
        [Range(0f, 1f)] public float shortTimeExpMultiplier = 0.8f;

        [Tooltip("WORK割合ごとの1勤務日あたり経験値（初期設定値）")]
        public WorkExpEntry[] workExpTable = new WorkExpEntry[]
        {
            new WorkExpEntry { workRatio = 0.00f, expPerWorkDay = 0.00f },
            new WorkExpEntry { workRatio = 0.20f, expPerWorkDay = 0.02f },
            new WorkExpEntry { workRatio = 0.40f, expPerWorkDay = 0.05f },
            new WorkExpEntry { workRatio = 0.60f, expPerWorkDay = 0.08f },
            new WorkExpEntry { workRatio = 0.80f, expPerWorkDay = 0.11f },
            new WorkExpEntry { workRatio = 1.00f, expPerWorkDay = 0.14f },
        };

        [Header("職位別設定（日本の一般企業を参考にした勤続期間・負担補正）")]
        public RankRequirement[] rankRequirements = new RankRequirement[]
        {
            // 平社員 → 主任：3年（1,095日）
            new RankRequirement { rank = JobRank.平社員, requiredTenureDays = 1095, dailyParentStressAtMaxWork = 0.00f, childImpactFactor = 0.00f },
            // 主任 → 係長：3年（1,095日）
            new RankRequirement { rank = JobRank.主任,   requiredTenureDays = 1095, dailyParentStressAtMaxWork = 0.25f, childImpactFactor = 0.25f },
            // 係長 → 課長：4年（1,460日）
            new RankRequirement { rank = JobRank.係長,   requiredTenureDays = 1460, dailyParentStressAtMaxWork = 0.50f, childImpactFactor = 0.50f },
            // 課長 → 部長：5年（1,825日）
            new RankRequirement { rank = JobRank.課長,   requiredTenureDays = 1825, dailyParentStressAtMaxWork = 0.85f, childImpactFactor = 0.75f },
            // 部長：最終職位（昇進なし）
            new RankRequirement { rank = JobRank.部長,   requiredTenureDays = 0,    dailyParentStressAtMaxWork = 1.20f, childImpactFactor = 1.00f },
        };

        [Header("親ストレス補正")]
        [Tooltip("産休・育休中に1日あたりわずかに加算されるストレス")]
        public float leaveDailyStress = 0.8f;

        [Tooltip("WORK=0%（休み除く最低WORK）時の職位負担割合の基準")]
        [Range(0f, 1f)] public float minRankStressScale = 0.35f;

        [Header("子どもストレス補正（親の職位 × 子どもの年齢ステージ）")]
        [Tooltip("0〜3歳：日常的な世話が多い / WORK高負荷時の影響")]
        public float age0to3WorkLoad = 0.60f;
        [Tooltip("0〜3歳：LIFE重視時（WORK<=0.35）の緩和")]
        public float age0to3LifeRelief = -0.25f;

        [Tooltip("4〜6歳：園生活や行事 / WORK高負荷時の影響")]
        public float age4to6WorkLoad = 0.45f;
        [Tooltip("4〜6歳：時短勤務の親がいる場合の効果（ストレス軽減）")]
        public float age4to6ShortTimeBonus = -0.45f;

        [Tooltip("7〜12歳：学校生活や習い事 / WORK高負荷時の影響")]
        public float age7to12WorkLoad = 0.40f;
        [Tooltip("7〜12歳：家族行事・LIFE余裕（WORK<=0.40または休日）時の軽減")]
        public float age7to12FamilyRelief = -0.25f;

        [Tooltip("13〜15歳：思春期で精神的な支えが必要 / WORK高負荷時の影響")]
        public float age13to15WorkLoad = 0.55f;
        [Tooltip("13〜15歳：親子の関わりが十分な場合（WORK<=0.45）の軽減")]
        public float age13to15SupportRelief = -0.30f;

        [Tooltip("16〜18歳以降：自立に向かう時期 / WORK高負荷時の影響（軽減）")]
        public float age16PlusWorkLoad = 0.15f;
        [Tooltip("16〜18歳以降：LIFE重視時のわずかな緩和")]
        public float age16PlusLifeRelief = -0.10f;

        /// <summary>
        /// WORK割合（0〜1）に応じた1勤務日あたりの基本経験値を算出する。
        /// バランス0（休み）は0。設定値間は線形補間し、20/40/60/80/100%で定義通りの値を返す。
        /// </summary>
        public float EvaluateDailyExp(float workLifeBalance)
        {
            int pos = Mathf.RoundToInt(Mathf.Clamp01(workLifeBalance) * 100f);
            if (pos <= 0) return 0f;

            if (workExpTable == null || workExpTable.Length == 0) return 0f;

            float w = Mathf.Clamp01(workLifeBalance);
            if (w <= workExpTable[0].workRatio) return workExpTable[0].expPerWorkDay;

            for (int i = 1; i < workExpTable.Length; i++)
            {
                var prev = workExpTable[i - 1];
                var curr = workExpTable[i];
                if (w <= curr.workRatio)
                {
                    float t = Mathf.InverseLerp(prev.workRatio, curr.workRatio, w);
                    return Mathf.Lerp(prev.expPerWorkDay, curr.expPerWorkDay, t);
                }
            }

            return workExpTable[workExpTable.Length - 1].expPerWorkDay;
        }

        public RankRequirement GetRankRequirement(JobRank rank)
        {
            if (rankRequirements != null)
            {
                foreach (var req in rankRequirements)
                {
                    if (req != null && req.rank == rank) return req;
                }
            }
            return new RankRequirement { rank = rank, requiredTenureDays = 1095, dailyParentStressAtMaxWork = 0f, childImpactFactor = 0f };
        }
    }
}
