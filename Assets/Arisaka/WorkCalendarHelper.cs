using UnityEngine;

namespace Arisaka
{
    /// <summary>
    /// 既存の日付進行システム（GameDate）を使って曜日・日本の祝日・勤務日を判定するユーティリティ（有坂担当）。
    /// ・0歳1月1日（ageDays = 0）を月曜日基準とする。
    /// ・月〜金を通常勤務日、土日および日本の国民の祝日（振替休日・国民の休日含む）を休日と判定する。
    /// ・独立した時間管理は一切持たない。
    /// </summary>
    public static class WorkCalendarHelper
    {
        // ゲーム内 0歳 = 西暦2026年 相当として春分・秋分を計算する
        private const int BaseCalendarYear = 2026;

        /// <summary>
        /// 曜日番号を返す（0=月, 1=火, 2=水, 3=木, 4=金, 5=土, 6=日）。
        /// 0歳1月1日（ageDays = 0）が月曜日。
        /// </summary>
        public static int GetWeekdayIndex(int ageDays)
        {
            return ((ageDays % 7) + 7) % 7;
        }

        /// <summary>土曜日または日曜日か。</summary>
        public static bool IsWeekend(int ageDays)
        {
            int dow = GetWeekdayIndex(ageDays);
            return dow == 5 || dow == 6;
        }

        /// <summary>勤務日（月〜金 かつ 日本の祝日でない日）か。</summary>
        public static bool IsWorkDay(int ageDays)
        {
            if (ageDays < 0) return false;
            if (IsWeekend(ageDays)) return false;
            if (IsJapaneseHoliday(ageDays)) return false;
            return true;
        }

        /// <summary>日本の国民の祝日（振替休日・国民の休日を含む）か。</summary>
        public static bool IsJapaneseHoliday(int ageDays)
        {
            if (ageDays < 0) return false;
            if (IsBaseNationalHoliday(ageDays)) return true;
            if (IsSubstituteHoliday(ageDays)) return true;
            if (IsCitizensHoliday(ageDays)) return true;
            return false;
        }

        /// <summary>国民の祝日（固定祝日・ハッピーマンデー・春分/秋分）か。</summary>
        public static bool IsBaseNationalHoliday(int ageDays)
        {
            if (ageDays < 0) return false;
            GameDate.FromAgeDays(ageDays, out int year, out int month, out int day);
            int dow = GetWeekdayIndex(ageDays); // 0 = 月曜日
            int nthWeekday = ((day - 1) / 7) + 1;

            switch (month)
            {
                case 1:
                    if (day == 1) return true;                          // 元日
                    if (dow == 0 && nthWeekday == 2) return true;       // 成人の日（第2月曜）
                    return false;
                case 2:
                    if (day == 11) return true;                         // 建国記念の日
                    if (day == 23) return true;                         // 天皇誕生日
                    return false;
                case 3:
                    return day == VernalEquinoxDay(BaseCalendarYear + year); // 春分の日
                case 4:
                    return day == 29;                                   // 昭和の日
                case 5:
                    return day == 3 || day == 4 || day == 5;            // 憲法記念日・みどりの日・こどもの日
                case 7:
                    return dow == 0 && nthWeekday == 3;                 // 海の日（第3月曜）
                case 8:
                    return day == 11;                                   // 山の日
                case 9:
                    if (dow == 0 && nthWeekday == 3) return true;       // 敬老の日（第3月曜）
                    return day == AutumnalEquinoxDay(BaseCalendarYear + year); // 秋分の日
                case 10:
                    return dow == 0 && nthWeekday == 2;                 // スポーツの日（第2月曜）
                case 11:
                    return day == 3 || day == 23;                       // 文化の日・勤労感謝の日
                default:
                    return false;
            }
        }

        /// <summary>振替休日（国民の祝日が日曜日に当たった場合、その後の最も近い平日）。</summary>
        private static bool IsSubstituteHoliday(int ageDays)
        {
            if (IsWeekend(ageDays) || IsBaseNationalHoliday(ageDays)) return false;

            // 連続する国民の祝日の先頭に日曜日の祝日があれば振替休日
            for (int back = 1; back <= 7; back++)
            {
                int prev = ageDays - back;
                if (prev < 0) break;
                if (!IsBaseNationalHoliday(prev)) break;
                if (GetWeekdayIndex(prev) == 6) return true; // 日曜日が祝日
            }
            return false;
        }

        /// <summary>国民の休日（前日と翌日がともに国民の祝日である平日）。</summary>
        private static bool IsCitizensHoliday(int ageDays)
        {
            if (ageDays <= 0 || IsWeekend(ageDays) || IsBaseNationalHoliday(ageDays)) return false;
            return IsBaseNationalHoliday(ageDays - 1) && IsBaseNationalHoliday(ageDays + 1);
        }

        private static int VernalEquinoxDay(int calendarYear)
        {
            return Mathf.FloorToInt(20.8431f + 0.242194f * (calendarYear - 1980) - Mathf.FloorToInt((calendarYear - 1980) / 4f));
        }

        private static int AutumnalEquinoxDay(int calendarYear)
        {
            return Mathf.FloorToInt(23.2488f + 0.242194f * (calendarYear - 1980) - Mathf.FloorToInt((calendarYear - 1980) / 4f));
        }
    }
}
