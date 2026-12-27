using System;
using System.Collections.Generic;
using System.Linq;

namespace LittleCountdown
{
    internal static class CalendarViewRules
    {
        internal static readonly int[] Horizons = { 0, 1, 7, 30 };
        internal static readonly int[] ReminderHours = { 24, 6, 1 };
        internal static readonly string[] Filters = { "", "活动", "卡池", "商店", "领奖", "循环", "维护" };

        internal static int Horizon(int fixedDays, double height)
        {
            if (fixedDays != 0 && Horizons.Contains(fixedDays)) return fixedDays;
            return height < 560 ? 1 : height < 820 ? 7 : 30;
        }

        internal static string Category(GameEvent item)
        {
            string node = GameEventMerger.Node(item);
            if (node.StartsWith("banner", StringComparison.Ordinal)) return "卡池";
            if (node == "shop") return "商店";
            if (node.EndsWith("claim", StringComparison.Ordinal)) return "领奖";
            if (node == "maintenance") return "维护";
            return item.IsRecurring ? "循环" : "活动";
        }

        internal static bool HasDeadline(GameEvent item, DateTime now)
        {
            return item != null && !item.IsCompleted && item.EndAt > now &&
                (item.EndKind == GameEventTimeCertainty.Explicit || item.EndKind == GameEventTimeCertainty.Recurring);
        }

        internal static bool EndingSoon(GameEvent item, DateTime now)
        {
            return HasDeadline(item, now) && item.EndAt.Value <= now.AddHours(24);
        }

        internal static bool RefreshLocal(IEnumerable<GameEvent> events, DateTime now, DateTime lastCheck)
        {
            // If a tick was missed during sleep, rebuild directly from disk cache
            // and local rules. Keep completion state tied to the old cycle key.
            return now < lastCheck || now - lastCheck > TimeSpan.FromMinutes(2) ||
                events.Any(e => !string.IsNullOrEmpty(e.RecurrenceId) && e.EndAt <= now);
        }

        // Only the nearest crossed threshold is announced after a long sleep.
        // Remember earlier thresholds too, even if they are enabled later.
        internal static List<GameEvent> CollectReminders(IEnumerable<GameEvent> events, DateTime now,
            List<int> hours, List<string> mutedGames, Dictionary<string,long> sent)
        {
            var due = new List<GameEvent>();
            foreach (string key in sent.Where(pair => pair.Value <= now.Ticks).Select(pair => pair.Key).ToList())
                sent.Remove(key);
            if (hours.Count == 0) return due;
            foreach (GameEvent item in events)
            {
                if (!EndingSoon(item, now) || item.IsStale || item.HasTimeConflict || mutedGames.Contains(item.Game)) continue;
                DateTime end = item.EndAt.Value;
                double remaining = (end - now).TotalHours;
                int threshold = ReminderHours.LastOrDefault(h => hours.Contains(h) && remaining <= h);
                if (threshold == 0) continue;
                string key = string.Join("|", item.Game, item.Server, GameEventMerger.Node(item),
                    GameEventMerger.Name(item), item.CycleKey, end.Ticks.ToString(), "");
                if (sent.ContainsKey(key + threshold)) continue;
                due.Add(item);
                foreach (int h in ReminderHours.Where(h => h >= threshold)) sent[key + h] = end.Ticks;
            }
            return due.OrderBy(e => e.EndAt).ToList();
        }
    }
}
