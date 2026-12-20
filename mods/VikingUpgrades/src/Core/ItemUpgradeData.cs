#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace VikingUpgrades.Core
{
    /// <summary>
    /// Save-safe per-item persistence for forged upgrade traits in <see cref="ItemDrop.ItemData.m_customData"/>.
    /// </summary>
    public static class ItemUpgradeData
    {
        public const string KeyTraits = "VikingUpgrades_Traits";
        public const string KeyPending = "VikingUpgrades_Pending";
        public const string KeySeed = "VikingUpgrades_Seed";

        public static IReadOnlyList<string> GetTraits(ItemDrop.ItemData? item)
        {
            if (item?.m_customData == null || !item.m_customData.TryGetValue(KeyTraits, out string raw) || string.IsNullOrWhiteSpace(raw))
            {
                return Array.Empty<string>();
            }

            string[] parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    list.Add(trimmed);
                }
            }
            return list;
        }

        public static int GetTraitStacks(ItemDrop.ItemData? item, string traitId)
        {
            if (string.IsNullOrEmpty(traitId)) return 0;

            var traits = GetTraits(item);
            int count = 0;
            for (int i = 0; i < traits.Count; i++)
            {
                if (string.Equals(traits[i], traitId, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }
            return count;
        }

        public static Dictionary<string, int> GetTraitStackCounts(ItemDrop.ItemData? item)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var traits = GetTraits(item);
            for (int i = 0; i < traits.Count; i++)
            {
                string id = traits[i];
                counts[id] = counts.TryGetValue(id, out int current) ? current + 1 : 1;
            }
            return counts;
        }

        public static void AddTrait(ItemDrop.ItemData item, string traitId)
        {
            if (item == null || string.IsNullOrWhiteSpace(traitId)) return;
            EnsureCustomData(item);

            var existing = new List<string>(GetTraits(item)) { traitId.Trim() };
            item.m_customData[KeyTraits] = string.Join(",", existing);
        }

        public static int GetPendingPicks(ItemDrop.ItemData? item)
        {
            if (item?.m_customData == null || !item.m_customData.TryGetValue(KeyPending, out string raw))
            {
                return 0;
            }
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count > 0
                ? count
                : 0;
        }

        public static void SetPendingPicks(ItemDrop.ItemData item, int count)
        {
            if (item == null) return;
            EnsureCustomData(item);

            if (count <= 0)
            {
                item.m_customData[KeyPending] = "0";
            }
            else
            {
                item.m_customData[KeyPending] = count.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static void DecrementPendingPicks(ItemDrop.ItemData item)
        {
            if (item == null) return;
            SetPendingPicks(item, Math.Max(0, GetPendingPicks(item) - 1));
        }

        public static void CopyUpgradeData(ItemDrop.ItemData? source, ItemDrop.ItemData? target)
        {
            if (source?.m_customData == null || target == null) return;

            bool copiedAny = false;
            foreach (string key in new[] { KeyTraits, KeyPending, KeySeed })
            {
                if (source.m_customData.TryGetValue(key, out string val))
                {
                    if (!copiedAny)
                    {
                        EnsureCustomData(target);
                        copiedAny = true;
                    }
                    target.m_customData[key] = val;
                }
            }
        }

        public static int GetOrCreateSeed(ItemDrop.ItemData item)
        {
            if (item == null) return 0;
            EnsureCustomData(item);

            if (item.m_customData.TryGetValue(KeySeed, out string raw) &&
                int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) &&
                seed != 0)
            {
                return seed;
            }

            int newSeed = UnityEngine.Random.Range(1, int.MaxValue);
            item.m_customData[KeySeed] = newSeed.ToString(CultureInfo.InvariantCulture);
            return newSeed;
        }

        public static void AdvanceSeed(ItemDrop.ItemData item)
        {
            if (item == null) return;
            EnsureCustomData(item);

            int current = GetOrCreateSeed(item);
            unchecked
            {
                int next = (current * 1664525) + 1013904223;
                if (next == 0) next = 1;
                item.m_customData[KeySeed] = next.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static void BeginReforge(ItemDrop.ItemData item)
        {
            if (item == null) return;
            EnsureCustomData(item);

            item.m_customData[KeyTraits] = string.Empty;
            SetPendingPicks(item, Math.Max(0, item.m_quality - 1));
            AdvanceSeed(item);
        }

        private static void EnsureCustomData(ItemDrop.ItemData item)
        {
            if (item.m_customData == null)
            {
                item.m_customData = new Dictionary<string, string>();
            }
        }
    }
}
