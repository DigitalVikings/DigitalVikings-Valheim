using System;
using System.Linq.Expressions;
using System.Reflection;
using UnityEngine;
using VikingWards.Conduits;

namespace VikingWards.Integration
{
    /// <summary>
    /// Zero-hard-dependency reflection bridge to VikingQoL.API.FeatureGate.
    /// Registers VikingWards as a claimant for all ward-delegable QoL features.
    /// </summary>
    public static class VikingQoLBridge
    {
        public const string ClaimantId = "com.digitalvikings.vikingwards";

        public static readonly string[] DelegableFeatures =
        {
            "CraftFromContainers",
            "BuildFromContainers",
            "QuickStack",
            "Restock",
            "VehicleUnload",
            "ChestVisibility",
            "ChestSearchHighlight",
            "RecipeSearch",
            "CraftableFilter",
            "AutoRepairGear",
            "RadiusBuildingRepair",
            "StationQuickFill",
            "ProductionHoverTimers",
            "GridFarming",
            "RadiusHarvest",
            "AutoDoors",
            "InventorySorting",
            "ItemFavoriting",
            "MapAndCartography"
        };

        private static bool _initialized;
        private static bool _registered;
        private static MethodInfo? _registerClaimantMethod;
        private static MethodInfo? _unregisterClaimantMethod;
        private static Type? _allowanceType;
        private static ConstructorInfo? _allowanceCtor;
        private static object? _deniedAllowance;

        public static bool IsAvailable
        {
            get
            {
                EnsureInitialized();
                return _registerClaimantMethod != null && _allowanceType != null && _allowanceCtor != null && _deniedAllowance != null;
            }
        }

        public static void RegisterAllClaimants()
        {
            if (_registered || !IsAvailable)
            {
                return;
            }

            _registered = true;

            try
            {
                Type funcType = typeof(Func<,,>).MakeGenericType(typeof(Player), typeof(Vector3), _allowanceType!);
                MethodInfo evalHelper = typeof(VikingQoLBridge).GetMethod(nameof(EvaluateFeatureBoxed), BindingFlags.NonPublic | BindingFlags.Static)!;

                for (int i = 0; i < DelegableFeatures.Length; i++)
                {
                    string featureId = DelegableFeatures[i];
                    Delegate provider = BuildTypedProvider(funcType, evalHelper, featureId);
                    _registerClaimantMethod!.Invoke(null, new object[] { featureId, ClaimantId, provider });
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VikingWards] Failed to register VikingQoL claimants: {ex.Message}");
            }
        }

        public static void UnregisterAllClaimants()
        {
            if (!_registered || _unregisterClaimantMethod == null)
            {
                return;
            }

            _registered = false;

            try
            {
                for (int i = 0; i < DelegableFeatures.Length; i++)
                {
                    _unregisterClaimantMethod.Invoke(null, new object[] { DelegableFeatures[i], ClaimantId });
                }
            }
            catch
            {
                // Ignore shutdown unregistration errors.
            }
        }

        private static Delegate BuildTypedProvider(Type funcType, MethodInfo evalHelper, string featureId)
        {
            ParameterExpression playerParam = Expression.Parameter(typeof(Player), "player");
            ParameterExpression originParam = Expression.Parameter(typeof(Vector3), "origin");
            ConstantExpression featureConst = Expression.Constant(featureId, typeof(string));

            MethodCallExpression call = Expression.Call(evalHelper, playerParam, originParam, featureConst);
            UnaryExpression cast = Expression.Convert(call, _allowanceType!);
            return Expression.Lambda(funcType, cast, playerParam, originParam).Compile();
        }

        private static object EvaluateFeatureBoxed(Player player, Vector3 origin, string featureId)
        {
            if (player == null || !WardConduitManager.TryGetQoLAllowance(player, origin, featureId, out float range))
            {
                return _deniedAllowance!;
            }

            return _allowanceCtor!.Invoke(new object[] { true, range, true, 10, false });
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (!string.Equals(asm.GetName().Name, "VikingQoL", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type? gateType = asm.GetType("VikingQoL.API.FeatureGate", throwOnError: false);
                _allowanceType = asm.GetType("VikingQoL.API.FeatureAllowance", throwOnError: false);
                if (gateType != null && _allowanceType != null)
                {
                    _registerClaimantMethod = gateType.GetMethod("RegisterClaimant", BindingFlags.Public | BindingFlags.Static);
                    _unregisterClaimantMethod = gateType.GetMethod("UnregisterClaimant", BindingFlags.Public | BindingFlags.Static);
                    _allowanceCtor = _allowanceType.GetConstructor(new[] { typeof(bool), typeof(float), typeof(bool), typeof(int), typeof(bool) });
                    FieldInfo? deniedField = _allowanceType.GetField("Denied", BindingFlags.Public | BindingFlags.Static);
                    _deniedAllowance = deniedField?.GetValue(null);
                }
                break;
            }
        }
    }
}
