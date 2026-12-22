using System;
using System.Collections.Concurrent;

namespace VikingLib.Combat.Defense
{
    /// <summary>
    /// Centralized registry for base armor and continuous resistances across all creatures and objects.
    /// Provides data-driven registration with seamless automatic fallback to vanilla definitions.
    /// </summary>
    public static class EntityDefenseRegistry
    {
        private static readonly ConcurrentDictionary<string, EntityDefenseData> _registry = new(StringComparer.OrdinalIgnoreCase);

        // Creature immunity listings are populated by downstream mods (such as VikingFoes).
        private static readonly ConcurrentDictionary<string, byte> _bloodlessPrefabs = new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, byte> _concussionImmunePrefabs = new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, byte> _exposeImmunePrefabs = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Registers a prefab name as a bloodless entity immune to bleed status effects.
        /// </summary>
        public static void RegisterBloodless(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return;
            _bloodlessPrefabs[prefabName.Trim()] = 1;
        }

        /// <summary>
        /// Registers a prefab name as immune to concussion/poise stagger buildup.
        /// </summary>
        public static void RegisterConcussionImmune(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return;
            _concussionImmunePrefabs[prefabName.Trim()] = 1;
        }

        /// <summary>
        /// Registers a prefab name as immune to Exposed weak-point openings.
        /// </summary>
        public static void RegisterExposeImmune(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return;
            _exposeImmunePrefabs[prefabName.Trim()] = 1;
        }

        /// <summary>
        /// Checks whether a prefab or creature name belongs to a bloodless entity.
        /// </summary>
        public static bool IsBloodless(string? nameOrPrefab)
        {
            if (string.IsNullOrWhiteSpace(nameOrPrefab)) return false;
            string clean = nameOrPrefab.Replace("(Clone)", "").Trim();
            return _bloodlessPrefabs.ContainsKey(clean);
        }

        /// <summary>
        /// Checks whether a character is bloodless (e.g. Skeletons, Ghosts, Stone Golems, Blobs, Elementals).
        /// </summary>
        public static bool IsBloodless(Character character)
        {
            if ((object)character == null) return false;

            // 1. Check GameObject prefab name
            try
            {
                if (character.gameObject != null)
                {
                    string prefab = global::Utils.GetPrefabName(character.gameObject);
                    if (IsBloodless(prefab)) return true;
                }
            }
            catch { /* In offline testing, gameObject may be uninitialized */ }

            // 2. Check character.m_name
            if (IsBloodless(character.m_name)) return true;

            // 3. Check character.name
            try
            {
                if (IsBloodless(character.name)) return true;
            }
            catch { }

            // 4. Check slash immunity fallback
            try
            {
                if (character.GetDamageModifiers().m_slash == HitData.DamageModifier.Immune)
                {
                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// Determines whether a character is eligible to suffer bleeding damage.
        /// Returns false for bloodless creatures or characters with BleedResistance &lt;= 0.001.
        /// </summary>
        public static bool CanBleed(Character character)
        {
            if ((object)character == null) return false;
            try { if (character.IsDead()) return false; } catch { }
            if (IsBloodless(character)) return false;

            float bleedRes = Stats.CharacterStatManager.Evaluate(character, Stats.CharacterStatType.ResistanceBleed);
            return bleedRes > 0.001f;
        }

        /// <summary>
        /// Checks whether a prefab or creature name is registered as concussion/poise-immune.
        /// </summary>
        public static bool IsConcussionImmune(string? nameOrPrefab)
        {
            if (string.IsNullOrWhiteSpace(nameOrPrefab)) return false;
            string clean = nameOrPrefab.Replace("(Clone)", "").Trim();
            return _concussionImmunePrefabs.ContainsKey(clean);
        }

        /// <summary>
        /// Checks whether a character is immune to concussion/poise buildup (e.g. Blobs/Slimes).
        /// </summary>
        public static bool IsConcussionImmune(Character character) =>
            MatchesPrefabSet(character, _concussionImmunePrefabs);

        /// <summary>
        /// Determines whether a character can accumulate poise/concussion stagger.
        /// </summary>
        public static bool CanBeConcussed(Character character)
        {
            if ((object)character == null) return false;
            try { if (character.IsDead()) return false; } catch { }
            return !IsConcussionImmune(character);
        }

        /// <summary>
        /// Checks whether a prefab or creature name is registered as immune to Exposed weak-point openings.
        /// </summary>
        public static bool IsExposeImmune(string? nameOrPrefab)
        {
            if (string.IsNullOrWhiteSpace(nameOrPrefab)) return false;
            string clean = nameOrPrefab.Replace("(Clone)", "").Trim();
            return _exposeImmunePrefabs.ContainsKey(clean);
        }

        /// <summary>
        /// Checks whether a character is immune to Exposed weak-point openings (e.g. Blobs/Slimes).
        /// </summary>
        public static bool IsExposeImmune(Character character) =>
            MatchesPrefabSet(character, _exposeImmunePrefabs);

        /// <summary>
        /// Determines whether a character can receive the Exposed weak-point debuff.
        /// </summary>
        public static bool CanBeExposed(Character character)
        {
            if ((object)character == null) return false;
            try { if (character.IsDead()) return false; } catch { }
            return !IsExposeImmune(character);
        }

        private static bool MatchesPrefabSet(Character character, ConcurrentDictionary<string, byte> set)
        {
            if ((object)character == null) return false;

            try
            {
                if (character.gameObject != null)
                {
                    string prefab = global::Utils.GetPrefabName(character.gameObject);
                    if (!string.IsNullOrWhiteSpace(prefab) && set.ContainsKey(prefab.Replace("(Clone)", "").Trim()))
                        return true;
                }
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(character.m_name) && set.ContainsKey(character.m_name.Replace("(Clone)", "").Trim()))
                return true;

            try
            {
                if (!string.IsNullOrWhiteSpace(character.name) && set.ContainsKey(character.name.Replace("(Clone)", "").Trim()))
                    return true;
            }
            catch { }

            return false;
        }

        /// <summary>
        /// Registers or updates base defensive statistics for a specific prefab name.
        /// </summary>
        public static void Register(string prefabName, EntityDefenseData defenseData)
        {
            if (string.IsNullOrWhiteSpace(prefabName) || defenseData == null) return;
            _registry[prefabName.Trim()] = defenseData;
        }

        /// <summary>
        /// Attempts to get registered defense data for a prefab name.
        /// </summary>
        public static bool TryGet(string prefabName, out EntityDefenseData data)
        {
            return _registry.TryGetValue(prefabName, out data!);
        }

        /// <summary>
        /// Resolves the effective defense data for a Character (Player or Monster).
        /// Merges any registered overrides on top of the character's live vanilla damage modifiers.
        /// </summary>
        public static EntityDefenseData GetDefense(Character character)
        {
            if (character == null) return new EntityDefenseData();

            string cleanName = global::Utils.GetPrefabName(character.gameObject);

            if (_registry.TryGetValue(cleanName, out var registered))
            {
                // Return a copy with live character state and registered overrides layered on top of vanilla baseline
                return CloneWithLiveCharacterState(registered, character);
            }

            // Fallback: Construct live defense data from vanilla properties
            var fallback = new EntityDefenseData();

            if (character.IsPlayer())
            {
                fallback.PhysicalArmor = character.GetBodyArmor();
                float elementalRatio = Defense.Layers.CombatRulesRegistry.ElementalArmorAbsorptionRatio;
                fallback.MagicArmor = fallback.PhysicalArmor * elementalRatio;
            }
            else if (Game.m_worldLevel > 0 && Game.instance != null)
            {
                fallback.PhysicalArmor = Game.m_worldLevel * Game.instance.m_worldLevelEnemyBaseAC;
                float elementalRatio = Defense.Layers.CombatRulesRegistry.ElementalArmorAbsorptionRatio;
                fallback.MagicArmor = fallback.PhysicalArmor * elementalRatio;
            }

            // Populate resistances from vanilla DamageModifiers
            try
            {
                PopulateFromVanillaModifiers(fallback, GetSafeDamageModifiers(character));
            }
            catch { }

            return fallback;
        }

        /// <summary>
        /// Resolves the effective defense data for a piece or destructible object.
        /// </summary>
        public static EntityDefenseData GetDefense(WearNTear wearNTear)
        {
            if (wearNTear == null) return new EntityDefenseData();

            var data = new EntityDefenseData();
            try { PopulateFromVanillaModifiers(data, wearNTear.m_damages); } catch { }

            string cleanName = global::Utils.GetPrefabName(wearNTear.gameObject);
            if (_registry.TryGetValue(cleanName, out var registered))
            {
                MergeOverrides(data, registered);
            }

            return data;
        }

        /// <summary>
        /// Resolves the effective defense data for any IDestructible entity (TreeBase, TreeLog, Destructible, MineRock, MineRock5).
        /// </summary>
        public static EntityDefenseData GetDefense(IDestructible destructible)
        {
            if (destructible == null) return new EntityDefenseData();

            if (destructible is Character character) return GetDefense(character);
            if (destructible is WearNTear wearNTear) return GetDefense(wearNTear);

            var data = new EntityDefenseData();
            HitData.DamageModifiers? mods = null;

            if (destructible is TreeBase tb) mods = tb.m_damageModifiers;
            else if (destructible is TreeLog tl) mods = tl.m_damages;
            else if (destructible is global::Destructible d) mods = d.m_damages;
            else if (destructible is MineRock mr) mods = mr.m_damageModifiers;
            else if (destructible is MineRock5 mr5) mods = mr5.m_damageModifiers;

            if (mods.HasValue)
            {
                try { PopulateFromVanillaModifiers(data, mods.Value); } catch { }
            }

            if (destructible is UnityEngine.Component comp)
            {
                string cleanName = global::Utils.GetPrefabName(comp.gameObject);
                if (_registry.TryGetValue(cleanName, out var registered))
                {
                    MergeOverrides(data, registered);
                }
            }

            return data;
        }

        /// <summary>
        /// Converts a vanilla discrete DamageModifier enum to a continuous float multiplier.
        /// </summary>
        public static float ToFloatMultiplier(HitData.DamageModifier mod) => (int)mod switch
        {
            3 => 0f,     // Immune
            4 => 0f,     // Ignore
            5 => 0.25f,  // VeryResistant
            1 => 0.5f,   // Resistant
            7 => 0.75f,  // SlightlyResistant
            0 => 1.0f,   // Normal
            8 => 1.25f,  // SlightlyWeak
            2 => 1.5f,   // Weak
            6 => 2.0f,   // VeryWeak
            _ => 1.0f
        };

        /// <summary>
        /// Maps an arbitrary continuous float multiplier to the closest vanilla DamageModifier enum
        /// for floating damage text coloring and native hit feedback.
        /// </summary>
        public static HitData.DamageModifier ToVanillaModifier(float multiplier)
        {
            if (multiplier <= 0.05f) return HitData.DamageModifier.Immune;
            if (multiplier <= 0.35f) return HitData.DamageModifier.VeryResistant;
            if (multiplier <= 0.75f) return HitData.DamageModifier.Resistant;
            if (multiplier >= 1.75f) return HitData.DamageModifier.VeryWeak;
            if (multiplier >= 1.25f) return HitData.DamageModifier.Weak;
            return HitData.DamageModifier.Normal;
        }

        private static void PopulateFromVanillaModifiers(EntityDefenseData data, HitData.DamageModifiers mods)
        {
            data.SetResistance(DamageType.Blunt, ToFloatMultiplier(mods.m_blunt));
            data.SetResistance(DamageType.Slash, ToFloatMultiplier(mods.m_slash));
            data.SetResistance(DamageType.Pierce, ToFloatMultiplier(mods.m_pierce));
            data.SetResistance(DamageType.Chop, ToFloatMultiplier(mods.m_chop));
            data.SetResistance(DamageType.Pickaxe, ToFloatMultiplier(mods.m_pickaxe));
            data.SetResistance(DamageType.Fire, ToFloatMultiplier(mods.m_fire));
            data.SetResistance(DamageType.Frost, ToFloatMultiplier(mods.m_frost));
            data.SetResistance(DamageType.Lightning, ToFloatMultiplier(mods.m_lightning));
            data.SetResistance(DamageType.Poison, ToFloatMultiplier(mods.m_poison));
            data.SetResistance(DamageType.Spirit, ToFloatMultiplier(mods.m_spirit));
        }

        private static EntityDefenseData Clone(EntityDefenseData source)
        {
            var copy = new EntityDefenseData(source.PhysicalArmor, source.MagicArmor);
            foreach (var kvp in source.TypeArmorOverrides) copy.TypeArmorOverrides[kvp.Key] = kvp.Value;
            foreach (var kvp in source.Resistances) copy.Resistances[kvp.Key] = kvp.Value;
            return copy;
        }

        private static HitData.DamageModifiers GetSafeDamageModifiers(Character character)
        {
            try
            {
                if (character.GetSEMan() != null)
                {
                    return character.GetDamageModifiers();
                }
            }
            catch { }

            // If SEMan is uninitialized (e.g. On raw prefab asset), clone base serialized m_damageModifiers directly
            return character.m_damageModifiers.Clone();
        }

        private static EntityDefenseData CloneWithLiveCharacterState(EntityDefenseData registered, Character character)
        {
            var data = new EntityDefenseData();

            // 1. Establish base armor
            float elementalRatio = Defense.Layers.CombatRulesRegistry.ElementalArmorAbsorptionRatio;
            if (character.IsPlayer())
            {
                data.PhysicalArmor = registered.PhysicalArmor + character.GetBodyArmor();
                data.MagicArmor = registered.MagicArmor > 0f ? registered.MagicArmor : data.PhysicalArmor * elementalRatio;
            }
            else
            {
                data.PhysicalArmor = registered.PhysicalArmor;
                data.MagicArmor = registered.MagicArmor;
                if (data.PhysicalArmor <= 0f && Game.m_worldLevel > 0 && Game.instance != null)
                {
                    data.PhysicalArmor = Game.m_worldLevel * Game.instance.m_worldLevelEnemyBaseAC;
                }
                if (data.MagicArmor <= 0f && data.PhysicalArmor > 0f && elementalRatio > 0f)
                {
                    data.MagicArmor = data.PhysicalArmor * elementalRatio;
                }
            }

            // 2. Populate baseline resistances from the character's vanilla modifiers (including Chop: Ignore, Pickaxe: Ignore, Spirit, etc.)
            try
            {
                PopulateFromVanillaModifiers(data, GetSafeDamageModifiers(character));
            }
            catch { }

            // 3. Layer registered overrides on top of the vanilla baseline
            MergeOverrides(data, registered);

            return data;
        }

        private static void MergeOverrides(EntityDefenseData target, EntityDefenseData overrides)
        {
            if (overrides.PhysicalArmor > 0f) target.PhysicalArmor = overrides.PhysicalArmor;
            if (overrides.MagicArmor > 0f) target.MagicArmor = overrides.MagicArmor;

            foreach (var kvp in overrides.TypeArmorOverrides)
            {
                target.TypeArmorOverrides[kvp.Key] = kvp.Value;
            }
            foreach (var kvp in overrides.Resistances)
            {
                target.Resistances[kvp.Key] = kvp.Value;
            }
        }
    }
}
