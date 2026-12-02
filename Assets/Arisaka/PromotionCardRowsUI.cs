using System.Reflection;
using UnityEngine;

namespace Arisaka
{
    /// <summary>
    /// 既存の ParentCardUI 配下の StatusListUI に「職位」「経験値（整数）」「勤続」の行を
    /// 外部から追加・更新するコンポーネント（有坂担当）。
    /// 山口さん側の ParentCardUI.cs を変更せずに表示連携を行う。
    /// </summary>
    public class PromotionCardRowsUI : MonoBehaviour
    {
        private ParentRole role;
        private StatusListUI statusList;
        private bool bound;

        private string lastRankText = "";
        private string lastExpText = "";
        private string lastTenureText = "";

        public void Bind(ParentRole targetRole, StatusListUI list)
        {
            role = targetRole;
            statusList = list;
            bound = statusList != null;
            lastRankText = "";
            lastExpText = "";
            lastTenureText = "";
            Refresh();
        }

        private void OnEnable()
        {
            PromotionManager.OnPromotionStateChanged += HandleStateChanged;
            Refresh();
        }

        private void OnDisable()
        {
            PromotionManager.OnPromotionStateChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(ParentRole changedRole)
        {
            if (changedRole == role)
            {
                Refresh();
            }
        }

        public void Refresh()
        {
            if (!bound || statusList == null || PromotionManager.Instance == null) return;
            if (Household.I == null) return;

            var parent = Household.I.Get(role);
            if (parent == null) return;

            var state = PromotionManager.Instance.GetParentState(role);
            if (state == null) return;

            string rankText = parent.Rank.ToString();
            if (rankText != lastRankText)
            {
                lastRankText = rankText;
                statusList.SetStatus("rank", "職位", rankText);
            }

            // 仕様：経験値は小数で内部管理し、画面上は整数表示（切り捨てで100到達時のみ100表示）
            int expInt = Mathf.Clamp(Mathf.FloorToInt(state.experience + 0.0001f), 0, 100);
            string expText = $"{expInt}/100";
            if (expText != lastExpText)
            {
                lastExpText = expText;
                statusList.SetStatus("workExp", "経験値", expText);
            }

            var req = PromotionManager.Instance.Settings.GetRankRequirement(parent.Rank);
            string tenureText;
            if (parent.Rank < JobRank.部長 && req != null && req.requiredTenureDays > 0)
            {
                float curYears = state.tenureDaysInRank / 365f;
                float reqYears = req.requiredTenureDays / 365f;
                tenureText = $"{curYears:F1}/{reqYears:0.#}年";
            }
            else
            {
                float curYears = state.tenureDaysInRank / 365f;
                tenureText = $"{curYears:F1}年";
            }

            if (tenureText != lastTenureText)
            {
                lastTenureText = tenureText;
                statusList.SetStatus("tenure", "勤続", tenureText);
            }
        }

        /// <summary>
        /// シーン内の全 ParentCardUI を検出し、PromotionCardRowsUI を自動接続する。
        /// </summary>
        public static void AttachToAllParentCards()
        {
            var cards = FindObjectsByType<ParentCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var roleField = typeof(ParentCardUI).GetField("role", BindingFlags.Instance | BindingFlags.NonPublic);
            var listField = typeof(ParentCardUI).GetField("statusList", BindingFlags.Instance | BindingFlags.NonPublic);

            foreach (var card in cards)
            {
                if (card == null) continue;

                ParentRole cardRole = ParentRole.Mother;
                if (roleField != null)
                {
                    cardRole = (ParentRole)roleField.GetValue(card);
                }
                else if (card.gameObject.name.ToLowerInvariant().Contains("father"))
                {
                    cardRole = ParentRole.Father;
                }

                StatusListUI list = listField != null ? listField.GetValue(card) as StatusListUI : null;
                if (list == null)
                {
                    list = card.GetComponentInChildren<StatusListUI>(true);
                }
                if (list == null) continue;

                var rows = card.GetComponent<PromotionCardRowsUI>();
                if (rows == null)
                {
                    rows = card.gameObject.AddComponent<PromotionCardRowsUI>();
                }
                rows.Bind(cardRole, list);
            }
        }
    }
}
