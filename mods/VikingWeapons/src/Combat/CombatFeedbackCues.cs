using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using VikingWeapons.Configuration;

namespace VikingWeapons.Combat
{
    /// <summary>
    /// Subtle, strictly diegetic visual cues for reactive weapon mechanics:
    /// - Warm blade glow on 1H Swords while the Duelist Riposte window is active.
    /// - Clean native <c>fx_crit</c> on Mace Stagger Executioner hits.
    /// </summary>
    public static class CombatFeedbackCues
    {
        private static readonly AccessTools.FieldRef<VisEquipment, GameObject> RightItemInstanceRef =
            AccessTools.FieldRefAccess<VisEquipment, GameObject>("m_rightItemInstance");

        public static void PlayRiposteReady(Humanoid defender, float duration)
        {
            if (!CanPlay() || defender == null || duration <= 0f) return;

            var vis = defender.GetVisEquipment();
            if (vis == null) return;

            var rightItem = RightItemInstanceRef(vis);
            if (rightItem == null) return;

            var glow = rightItem.GetComponent<RiposteBladeGlow>() ?? rightItem.AddComponent<RiposteBladeGlow>();
            glow.Activate(duration);
        }

        public static void FadeOutRiposteGlow(Humanoid? defender, float fadeDuration = 0.85f)
        {
            if (defender == null) return;
            var vis = defender.GetVisEquipment();
            if (vis == null) return;

            var rightItem = RightItemInstanceRef(vis);
            if (rightItem == null) return;

            var glow = rightItem.GetComponent<RiposteBladeGlow>();
            if (glow != null)
            {
                glow.BeginFadeOut(fadeDuration);
            }
        }

        public static void ClearRiposteGlow(Humanoid? defender)
        {
            if (defender == null) return;
            var vis = defender.GetVisEquipment();
            if (vis == null) return;

            var rightItem = RightItemInstanceRef(vis);
            if (rightItem == null) return;

            var glow = rightItem.GetComponent<RiposteBladeGlow>();
            if (glow != null)
            {
                glow.Deactivate();
            }
        }

        public static void PlayStaggerExecutionerHit(Vector3 hitPoint, Vector3 hitDir)
        {
            if (!CanPlay() || hitPoint == Vector3.zero) return;

            Quaternion rot = hitDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(hitDir) : Quaternion.identity;
            SpawnEffect("fx_crit", hitPoint, rot);
        }

        private static bool CanPlay()
        {
            return ModConfig.ModEnabled.Value &&
                   ModConfig.EnableCombatFeedbackCues.Value &&
                   SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null &&
                   ZNetScene.instance != null;
        }

        private static void SpawnEffect(string prefabName, Vector3 pos, Quaternion rot)
        {
            if (pos == Vector3.zero || ZNetScene.instance == null) return;
            var prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null) return;

            var inst = Object.Instantiate(prefab, pos, rot);
            if (inst.GetComponent<TimedDestruction>() == null)
            {
                Object.Destroy(inst, 5f);
            }
        }
    }

    public sealed class RiposteBladeGlow : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color BaseGlowColor = new Color(0.95f, 0.72f, 0.25f) * 1.2f;

        private Renderer[]? _renderers;
        private MaterialPropertyBlock? _mpb;
        private Light? _light;
        private float _expiresAt;
        private float _fadeDuration = 0.3f;
        private bool _active;

        public void Activate(float duration)
        {
            _renderers ??= GetComponentsInChildren<Renderer>(true);
            _mpb ??= new MaterialPropertyBlock();

            if (_light == null)
            {
                var lightGo = new GameObject("RiposteGlowLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                _light = lightGo.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.color = new Color(1.0f, 0.78f, 0.32f);
                _light.range = 1.5f;
            }

            _light.enabled = true;
            _light.intensity = 0.7f;
            _fadeDuration = 0.3f;
            _expiresAt = Time.time + duration;
            _active = true;
            ApplyIntensity(1f);
        }

        public void BeginFadeOut(float fadeDuration)
        {
            if (!_active) return;
            _fadeDuration = Mathf.Max(0.05f, fadeDuration);
            _expiresAt = Time.time + _fadeDuration;
        }

        public void Deactivate()
        {
            if (!_active) return;
            _active = false;

            if (_light != null)
            {
                _light.enabled = false;
            }

            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                    {
                        _renderers[i].SetPropertyBlock(null);
                    }
                }
            }
        }

        private void Update()
        {
            if (!_active) return;

            float remaining = _expiresAt - Time.time;
            if (remaining <= 0f)
            {
                Deactivate();
                return;
            }

            float t = remaining < _fadeDuration ? Mathf.Clamp01(remaining / _fadeDuration) : 1f;
            float fade = t * t * (3f - 2f * t);
            ApplyIntensity(fade);
        }

        private void ApplyIntensity(float factor)
        {
            if (_light != null)
            {
                _light.intensity = 0.7f * factor;
            }

            if (_renderers == null || _mpb == null) return;
            _mpb.SetColor(EmissionColorId, BaseGlowColor * factor);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(_mpb);
                }
            }
        }

        private void OnDestroy()
        {
            Deactivate();
            if (_light != null)
            {
                Destroy(_light.gameObject);
                _light = null;
            }
        }
    }
}
