using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;
using VikingFoes.Configuration;
using VikingFoes.Core;
using VikingLib.Combat;

namespace VikingFoes.Registries
{
    /// <summary>
    /// Central thread-safe registry of creature combat definitions and overrides.
    /// </summary>
    public static class FoeRegistry
    {
        private static readonly ConcurrentDictionary<string, FoeDefinition> _definitions =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, string> _aliases =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["GreydwarfBrute"] = "Greydwarf_Elite",
                ["Greydwarf_Brute"] = "Greydwarf_Elite",
                ["SeaSerpent"] = "Serpent"
            };

        private static bool _configHooked;

        static FoeRegistry()
        {
            InitDefaults();
        }

        public static void Init()
        {
            // Forces static constructor execution if not already triggered, then syncs dynamic config values
            SyncConfigOverrides();

            if (!_configHooked && ModConfig.BatDamageMultiplier != null)
            {
                _configHooked = true;
                ModConfig.BatDamageMultiplier.SettingChanged += OnBatDamageMultiplierChanged;
            }
        }

        private static void SyncConfigOverrides()
        {
            if (ModConfig.BatDamageMultiplier != null && TryGet("Bat", out var batDef))
            {
                batDef.SetDamageMultiplier(ModConfig.BatDamageMultiplier.Value);
            }
        }

        private static void OnBatDamageMultiplierChanged(object sender, EventArgs e)
        {
            SyncConfigOverrides();
        }

        /// <summary>
        /// Registers or updates a creature definition.
        /// </summary>
        public static void Register(FoeDefinition definition)
        {
            if (definition == null) return;
            string clean = CleanPrefabName(definition.PrefabName);
            _definitions[clean] = definition;

            foreach (var variant in definition.VariantPrefabs)
            {
                string cleanVariant = CleanPrefabName(variant);
                if (!string.IsNullOrEmpty(cleanVariant) && !string.Equals(cleanVariant, clean, StringComparison.OrdinalIgnoreCase))
                {
                    _aliases[cleanVariant] = clean;
                }
            }
        }

        /// <summary>
        /// Attempts to get a registered FoeDefinition by prefab or alias name.
        /// </summary>
        public static bool TryGet(string prefabName, out FoeDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                definition = null!;
                return false;
            }

            string clean = CleanPrefabName(prefabName);
            if (_aliases.TryGetValue(clean, out string canonical))
            {
                clean = canonical;
            }

            return _definitions.TryGetValue(clean, out definition);
        }

        /// <summary>
        /// Gets all currently registered creature definitions.
        /// </summary>
        public static IEnumerable<FoeDefinition> GetAll() => _definitions.Values;

        /// <summary>
        /// Extracts the canonical clean prefab name from a Character instance.
        /// </summary>
        public static string GetCleanPrefabName(Character? character)
        {
            if (character == null) return string.Empty;

            string raw = string.Empty;
            try
            {
                if (character.gameObject != null)
                {
                    raw = global::Utils.GetPrefabName(character.gameObject);
                }
            }
            catch { }

            if (string.IsNullOrEmpty(raw))
            {
                raw = character.m_name;
            }

            if (string.IsNullOrEmpty(raw))
            {
                try { raw = character.name; } catch { }
            }

            return CleanPrefabName(raw ?? string.Empty);
        }

        /// <summary>
        /// Strips "(Clone)" suffixes and whitespace.
        /// </summary>
        public static string CleanPrefabName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;

            string clean = rawName;
            int cloneIndex = clean.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIndex >= 0)
            {
                clean = clean.Substring(0, cloneIndex);
            }

            return clean.Trim();
        }

        private static void InitDefaults()
        {
            // =========================================================================
            // 1. BOAR
            // - Deals slashing damage (tusk gouge)
            // - Increase HP 10 -> 13
            // - Slightly weak (1.25x) against pierce
            // - Poise threshold: 18f
            // - 25% chance to inflict minor bleeding laceration (4 dmg over 4s)
            // =========================================================================
            Register(new FoeDefinition("Boar")
                .SetBaseHealth(13f)
                .SetPhysicalDamageType(DamageType.Slash)
                .SetResistance(DamageType.Pierce, 1.25f)
                .SetPoiseThreshold(18f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 4f, duration: 4f, chance: 0.25f));

            // =========================================================================
            // 2. GREYDWARFS (Root & Branch Wood Anatomy)
            // - Puncturing dry tangled branches/roots with narrow thrusts is inefficient (0.8x Pierce)
            // - Greydwarf Brute (Greydwarf_Elite) delivers crushing bludgeoning blows (Blunt)
            // - Poise threshold: 85f (sturdy brute frame)
            // =========================================================================
            Register(new FoeDefinition("Greydwarf")
                .SetResistance(DamageType.Pierce, 0.8f));

            Register(new FoeDefinition("Greydwarf_Shaman")
                .SetResistance(DamageType.Pierce, 0.8f));

            Register(new FoeDefinition("Greydwarf_Elite")
                .SetPhysicalDamageType(DamageType.Blunt)
                .SetResistance(DamageType.Pierce, 0.8f)
                .SetPoiseThreshold(85f));

            // =========================================================================
            // 3. SERPENT (Ocean Sea Monster)
            // - Deals piercing bite damage
            // - Submerged in saltwater: conducts electricity (1.25x Lightning weak)
            // - Poise threshold: 120f
            // - 100% Cleave (Colossal sea beast sweep)
            // - 75% chance to inflict deep arterial bleeding (12 dmg over 6s)
            // =========================================================================
            Register(new FoeDefinition("Serpent")
                .SetPhysicalDamageType(DamageType.Pierce)
                .SetResistance(DamageType.Lightning, 1.25f)
                .SetPoiseThreshold(120f)
                .SetCleave(1.0f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 12f, duration: 6f, chance: 0.75f));

            // =========================================================================
            // 4. WOLF (Mountain Apex Predator)
            // - Thick arctic winter coat provides natural cold insulation (0.75x Frost)
            // - Poise threshold: 38f
            // - 50% chance to inflict tearing laceration (8 dmg over 5s)
            // =========================================================================
            Register(new FoeDefinition("Wolf")
                .SetResistance(DamageType.Frost, 0.75f)
                .SetPoiseThreshold(38f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 8f, duration: 5f, chance: 0.50f));

            // =========================================================================
            // 5. TROLL (Black Forest Giant)
            // - Heavy giant sweep with massive tree trunk or fists: 100% Cleave
            // =========================================================================
            Register(new FoeDefinition("Troll")
                .SetCleave(1.0f));

            // =========================================================================
            // 6. LOX (Plains Megafauna)
            // - Massive ground stomps and wide bites: 100% Cleave
            // =========================================================================
            Register(new FoeDefinition("Lox")
                .SetCleave(1.0f));

            // =========================================================================
            // 7. SKELETON (Restless Undead)
            // - Brittle bone structure: highly susceptible to blunt crushing (1.5x)
            // - Puncturing thin skeletal frames is inefficient (0.5x Pierce)
            // - Dry ancient bone catches flame easily (1.25x Fire)
            // - Fleshless bone structure ignores hypothermia (0.75x Frost)
            // - Poise threshold: 26f
            // =========================================================================
            Register(new FoeDefinition("Skeleton")
                .WithVariants(
                    "Skeleton_Meadows",
                    "Skeleton_Meadows_noarcher",
                    "Skeleton_Swamps",
                    "Skeleton_Swamps_noarcher",
                    "Skeleton_Mountains",
                    "Skeleton_Mountains_noarcher",
                    "Skeleton_DeepNorth",
                    "Skeleton_NoArcher",
                    "Skeleton_Poison",
                    "Skeleton_Hildir",
                    "Skeleton_Hildir_nochest",
                    "Skeleton_Friendly",
                    "Skeleton_aspect")
                .SetBloodless()
                .SetFlinchImmune()
                .SetResistance(DamageType.Blunt, 1.5f)
                .SetResistance(DamageType.Pierce, 0.5f)
                .SetResistance(DamageType.Fire, 1.25f)
                .SetResistance(DamageType.Frost, 0.75f)
                .SetPoiseThreshold(26f));

            // =========================================================================
            // 8. BLOBS & OOZERS (Swamp Sludge)
            // - Semi-fluid gelatinous mass: piercing and slashing tips pass harmlessly through (0.25x Pierce, 0.5x Slash)
            // - Freezing temperature crystallizes and shatters fluid core (1.5x Frost)
            // - Extreme heat boils and evaporates viscous moisture (1.5x Fire)
            // - Immune to bleed, concussion/poise, Exposed weak points, and pain flinch
            // =========================================================================
            Register(new FoeDefinition("Blob")
                .WithVariants(
                    "BlobTar",
                    "BlobFrost",
                    "BlobLava",
                    "BlobAspect",
                    "BlobMork",
                    "BlobMorkMini")
                .SetBloodless()
                .SetConcussionImmune()
                .SetExposeImmune()
                .SetFlinchImmune()
                .SetPhysicalDamageType(DamageType.Blunt)
                .SetResistance(DamageType.Pierce, 0.25f)
                .SetResistance(DamageType.Slash, 0.5f)
                .SetResistance(DamageType.Frost, 1.5f)
                .SetResistance(DamageType.Fire, 1.5f)
                .SetPoiseThreshold(45f));

            Register(new FoeDefinition("BlobElite")
                .SetBloodless()
                .SetConcussionImmune()
                .SetExposeImmune()
                .SetFlinchImmune()
                .SetPhysicalDamageType(DamageType.Blunt)
                .SetResistance(DamageType.Pierce, 0.25f)
                .SetResistance(DamageType.Slash, 0.5f)
                .SetResistance(DamageType.Frost, 1.5f)
                .SetResistance(DamageType.Fire, 1.5f)
                .SetPoiseThreshold(75f));

            // =========================================================================
            // 9. DRAUGR & DRAUGR ELITE (Sunken Crypt Vikings)
            // - Rotten waterlogged sinew resists piercing thrusts (0.8x Pierce)
            // - Embalmed ancient fat and dry shroud linens catch flame readily (1.25x Fire)
            // - Draugr Elite delivers wide two-handed cleaving sweeps (50% Cleave)
            // - Inflicts lacerating bleed wounds
            // =========================================================================
            Register(new FoeDefinition("Draugr")
                .SetResistance(DamageType.Pierce, 0.8f)
                .SetResistance(DamageType.Fire, 1.25f)
                .SetPoiseThreshold(55f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 6f, duration: 4f, chance: 0.35f));

            Register(new FoeDefinition("Draugr_Elite")
                .SetPhysicalDamageType(DamageType.Slash)
                .SetResistance(DamageType.Pierce, 0.8f)
                .SetResistance(DamageType.Fire, 1.25f)
                .SetPoiseThreshold(110f)
                .SetCleave(0.5f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 10f, duration: 5f, chance: 0.50f));

            // =========================================================================
            // 10. ABOMINATION (Ancient Living Swamp Roots)
            // - Combustible ancient root wood: highly vulnerable to fire (1.5x Fire)
            // - Solid tangled bark absorbs arrows harmlessly (0.5x Pierce)
            // - Dense waterlogged fiber cushions blunt trauma (0.8x Blunt)
            // - Giant sweeping root limbs strike multiple targets (100% Cleave)
            // - Poise threshold: 160f
            // =========================================================================
            Register(new FoeDefinition("Abomination")
                .SetBloodless()
                .SetResistance(DamageType.Fire, 1.5f)
                .SetResistance(DamageType.Pierce, 0.5f)
                .SetResistance(DamageType.Blunt, 0.8f)
                .SetCleave(1.0f)
                .SetPoiseThreshold(160f));

            // =========================================================================
            // 11. DEATHSQUITO (Plains Needle Wing)
            // - Fragile gossamer chitin: staggers instantly upon contact (Poise: 6f)
            // - Needle proboscis delivers pure piercing strikes with deep bleeding laceration
            // =========================================================================
            Register(new FoeDefinition("Deathsquito")
                .SetPhysicalDamageType(DamageType.Pierce)
                .SetPoiseThreshold(6f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 6f, duration: 3f, chance: 0.80f));

            // =========================================================================
            // 12. FENRING (Mountain Lycanthrope)
            // - Thick arctic pelt shields against blizzard cold (0.75x Frost)
            // - Slashing razor claw strikes with tearing bleeding lacerations
            // - Poise threshold: 65f
            // =========================================================================
            Register(new FoeDefinition("Fenring")
                .SetPhysicalDamageType(DamageType.Slash)
                .SetResistance(DamageType.Frost, 0.75f)
                .SetPoiseThreshold(65f)
                .AddOnHitAffliction(VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, value: 10f, duration: 5f, chance: 0.60f));

            // =========================================================================
            // 13. BAT (Frost Cave Swarm)
            // - Outgoing damage reduced by 25% by default (0.75x: 20 -> 15 base Slash) for VikingLib's armor model
            // - Configurable via ModConfig.BatDamageMultiplier
            // =========================================================================
            float batDamageMult = ModConfig.BatDamageMultiplier != null ? ModConfig.BatDamageMultiplier.Value : 0.75f;
            Register(new FoeDefinition("Bat")
                .SetDamageMultiplier(batDamageMult));

            // =========================================================================
            // 14. EIKTHYR (Meadows Forsaken)
            // - Increase HP 500 -> 600 (+20%)
            // - Cushions blunt impacts (0.75x Blunt)
            // - Vulnerable to piercing strikes (1.25x Pierce)
            // =========================================================================
            Register(new FoeDefinition("Eikthyr")
                .SetBaseHealth(600f)
                .SetResistance(DamageType.Blunt, 0.75f)
                .SetResistance(DamageType.Pierce, 1.25f));

            // =========================================================================
            // 15. VALHEIM 1.0 IMMUNITY LISTINGS (Undead, Constructs, Elementals, Bosses)
            // =========================================================================
            Register(new FoeDefinition("Ghost")
                .WithVariants("Ghost_old", "Ghost_sleeping", "Ghost_Void")
                .SetBloodless()
                .SetExposeImmune()
                .SetFlinchImmune());

            Register(new FoeDefinition("Wraith")
                .SetBloodless()
                .SetExposeImmune()
                .SetFlinchImmune());

            Register(new FoeDefinition("StoneGolem")
                .SetBloodless()
                .SetExposeImmune()
                .SetFlinchImmune());

            Register(new FoeDefinition("Surtling")
                .SetBloodless());

            Register(new FoeDefinition("Charred_Melee")
                .WithVariants(
                    "Charred_Melee_Dyrnwyn",
                    "Charred_Melee_Fader",
                    "Charred_Archer",
                    "Charred_Archer_Fader",
                    "Charred_Mage",
                    "Charred_Twitcher",
                    "Charred_Twitcher_Summoned")
                .SetBloodless()
                .SetFlinchImmune());

            Register(new FoeDefinition("Bonemass")
                .SetBloodless()
                .SetExposeImmune()
                .SetFlinchImmune());

            Register(new FoeDefinition("GoblinKing")
                .SetBloodless()
                .SetFlinchImmune());

            Register(new FoeDefinition("Fader")
                .SetBloodless()
                .SetFlinchImmune());
        }
    }
}
