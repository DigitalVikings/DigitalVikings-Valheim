using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DigitalVikings.AssetPipeline
{
    /// <summary>
    /// Headless Unity batchmode AssetBundle compiler driven by `build_manifest.json`.
    /// Run via:
    /// Unity.exe -batchmode -quit -nographics -projectPath ... -executeMethod DigitalVikings.AssetPipeline.AssetBundleBuilder.BuildFromCli
    /// </summary>
    public static class AssetBundleBuilder
    {
        [Serializable]
        private class BuildManifest
        {
            public string bundleName = "custom_assets";
            public PrefabSpec[] prefabs = Array.Empty<PrefabSpec>();
            public AnimationSpec[] animations = Array.Empty<AnimationSpec>();
            public VfxSpec[] vfx = Array.Empty<VfxSpec>();
            public AvatarMaskSpec[] avatarMasks = Array.Empty<AvatarMaskSpec>();
            public string[] extraAssets = Array.Empty<string>();
        }

        [Serializable]
        private class PrefabSpec
        {
            public string name = "";
            public string kind = "generic"; // weapon, item, piece, generic
            public string fbxFile = "";
            public string shaderSoftRef = "Creature"; // Creature, Piece, Player, AlphaParticle, LitParticles, WeaponGlow
            public ColliderSpec collider = new ColliderSpec();
            public bool includeTrail = false;
            public string[] snapPoints = Array.Empty<string>();
        }

        [Serializable]
        private class ColliderSpec
        {
            public float[] center = new float[] { 0f, 0f, 0f };
            public float[] size = new float[] { 0.5f, 0.5f, 0.5f };
        }

        [Serializable]
        private class AnimationSpec
        {
            public string clipName = "";
            public string fbxFile = "";
            public string rigType = "Humanoid"; // Humanoid | Generic
            public bool loop = false;
            public AnimEventSpec[] events = Array.Empty<AnimEventSpec>();
        }

        [Serializable]
        private class AnimEventSpec
        {
            public string functionName = "Hit";
            public float time = 0.5f; // normalized 0..1 if <= 1.0 and normalizedTime=true
            public bool normalizedTime = true;
            public float floatParameter = 0f;
            public string stringParameter = "";
        }

        [Serializable]
        private class VfxSpec
        {
            public string name = "vfx_custom";
            public int layer = 8; // effect
            public string shaderSoftRef = "AlphaParticle";
            public float duration = 1.5f;
            public bool loop = false;
            public float startLifetime = 0.8f;
            public float startSpeed = 2.5f;
            public float startSize = 0.25f;
            public float emissionRate = 20f;
            public int burstCount = 15;
            public float gravityModifier = -0.1f;
            public float[] color = new float[] { 1f, 0.6f, 0.2f, 1f };
            public float[] emissionColor = new float[] { 1f, 0.5f, 0.1f, 1f };
            public string shapeType = "Sphere"; // Sphere | Cone | Hemisphere | Circle
            public float shapeRadius = 0.25f;
            public float shapeAngle = 25f;
            public string textureFile = "";
            public string renderMode = "Billboard"; // Billboard | Stretch
            public float endSizeMultiplier = 0.25f;
            public float endAlpha = 0f;
            public string meshFile = "";
            // Valheim runtime metadata: Unity Project has no Assembly_Valheim reference, so
            // ModAssetLoader.AttachVfxComponents(prefab, timeoutSeconds, networked) wires
            // ZNetView (m_persistent = false) & TimedDestruction (m_triggerOnAwake = true) at runtime.
            public bool networked = true;
            public float timeoutSeconds = 5f;
            public bool addPointLight = false;
            public float lightRange = 4f;
            public float lightIntensity = 1.5f;
            public VfxChildSpec[] children = Array.Empty<VfxChildSpec>();
        }

        [Serializable]
        private class VfxChildSpec
        {
            public string name = "Layer";
            public int layer = 8;
            public string shaderSoftRef = "AlphaParticle";
            public float duration = 1.2f;
            public bool loop = false;
            public float startLifetime = 0.75f;
            public float startSpeed = 2.5f;
            public float startSize = 0.25f;
            public float emissionRate = 0f;
            public int burstCount = 15;
            public float gravityModifier = -0.1f;
            public float[] color = new float[] { 1f, 0.6f, 0.2f, 1f };
            public float[] emissionColor = new float[] { 1f, 0.5f, 0.1f, 1f };
            public string shapeType = "Sphere";
            public float shapeRadius = 0.25f;
            public float shapeAngle = 25f;
            public string textureFile = "";
            public string renderMode = "Billboard";
            public float endSizeMultiplier = 0.25f;
            public float endAlpha = 0f;
            public string meshFile = "";
        }

        [Serializable]
        private class AvatarMaskSpec
        {
            public string name = "UpperBodyMask";
            public string preset = "UpperBody"; // UpperBody | FullBody
        }

        public static void BuildFromCli()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string stagingAssetDir = GetArg(args, "-stagingAssetDir", "Assets/_Staging");
                string outputDir = GetArg(args, "-outputDir", "BuildOutput");
                string manifestPath = GetArg(args, "-manifestPath", Path.Combine(stagingAssetDir, "build_manifest.json"));

                if (!File.Exists(manifestPath))
                {
                    throw new FileNotFoundException($"Missing build_manifest.json at: {manifestPath}");
                }

                string json = File.ReadAllText(manifestPath);
                BuildManifest manifest = JsonUtility.FromJson<BuildManifest>(json);
                if (manifest == null || string.IsNullOrWhiteSpace(manifest.bundleName))
                {
                    throw new InvalidOperationException("Invalid build_manifest.json: bundleName is required.");
                }

                string bundleName = manifest.bundleName.Trim().ToLowerInvariant();
                string generatedDir = Path.Combine(stagingAssetDir, "_Generated").Replace("\\", "/");
                EnsureAssetFolder(generatedDir);

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var bundleAssets = new List<string>();

                // 1. Animations
                if (manifest.animations != null)
                {
                    foreach (AnimationSpec anim in manifest.animations)
                    {
                        string clipAsset = BuildAnimationClip(stagingAssetDir, generatedDir, anim);
                        if (!string.IsNullOrEmpty(clipAsset))
                        {
                            bundleAssets.Add(clipAsset);
                        }
                    }
                }

                // 2. AvatarMasks
                if (manifest.avatarMasks != null)
                {
                    foreach (AvatarMaskSpec mask in manifest.avatarMasks)
                    {
                        string maskAsset = BuildAvatarMask(generatedDir, mask);
                        if (!string.IsNullOrEmpty(maskAsset))
                        {
                            bundleAssets.Add(maskAsset);
                        }
                    }
                }

                // 3. Prefabs (Weapons, Items, Pieces, Generic)
                if (manifest.prefabs != null)
                {
                    foreach (PrefabSpec prefab in manifest.prefabs)
                    {
                        string prefabAsset = BuildPrefab(stagingAssetDir, generatedDir, prefab);
                        if (!string.IsNullOrEmpty(prefabAsset))
                        {
                            bundleAssets.Add(prefabAsset);
                        }
                    }
                }

                // 4. Procedural VFX Prefabs
                if (manifest.vfx != null)
                {
                    foreach (VfxSpec vfx in manifest.vfx)
                    {
                        string vfxAsset = BuildVfxPrefab(stagingAssetDir, generatedDir, vfx);
                        if (!string.IsNullOrEmpty(vfxAsset))
                        {
                            bundleAssets.Add(vfxAsset);
                        }
                    }
                }

                // 5. Extra raw assets (sprites, textures, audio clips)
                if (manifest.extraAssets != null)
                {
                    foreach (string relPath in manifest.extraAssets)
                    {
                        string assetPath = CombineAssetPath(stagingAssetDir, relPath);
                        if (File.Exists(assetPath))
                        {
                            ConfigureExtraAssetImporter(assetPath);
                            bundleAssets.Add(assetPath);
                        }
                    }
                }

                // Clear old bundle names and assign target bundleName
                foreach (string existing in AssetDatabase.GetAllAssetBundleNames())
                {
                    AssetDatabase.RemoveAssetBundleName(existing, true);
                }

                foreach (string assetPath in bundleAssets)
                {
                    AssetImporter importer = AssetImporter.GetAtPath(assetPath);
                    if (importer != null)
                    {
                        importer.assetBundleName = bundleName;
                    }
                    else
                    {
                        Debug.LogWarning($"[AssetBundleBuilder] Could not get AssetImporter for {assetPath}");
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                AssetBundleManifest result = BuildPipeline.BuildAssetBundles(
                    outputDir,
                    BuildAssetBundleOptions.ChunkBasedCompression,
                    BuildTarget.StandaloneWindows64
                );

                if (result == null)
                {
                    throw new Exception("BuildPipeline.BuildAssetBundles returned null.");
                }

                string builtBundlePath = Path.Combine(outputDir, bundleName);
                if (!File.Exists(builtBundlePath))
                {
                    throw new FileNotFoundException($"Expected bundle output missing at: {builtBundlePath}");
                }

                Debug.Log($"[AssetBundleBuilder] SUCCESS: Built AssetBundle '{bundleName}' ({new FileInfo(builtBundlePath).Length} bytes) with {bundleAssets.Count} asset(s).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AssetBundleBuilder] FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static string BuildAnimationClip(string stagingAssetDir, string generatedDir, AnimationSpec spec)
        {
            string fbxPath = CombineAssetPath(stagingAssetDir, spec.fbxFile);
            if (!File.Exists(fbxPath))
            {
                throw new FileNotFoundException($"Animation FBX not found: {fbxPath}");
            }

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"Not a ModelImporter: {fbxPath}");
            }

            importer.importAnimation = true;
            importer.animationType = string.Equals(spec.rigType, "Generic", StringComparison.OrdinalIgnoreCase)
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.clipAnimations;
            }

            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].loopTime = spec.loop;
                    clips[i].loopPose = spec.loop;

                    if (spec.events != null && spec.events.Length > 0)
                    {
                        var animEvents = new AnimationEvent[spec.events.Length];
                        for (int e = 0; e < spec.events.Length; e++)
                        {
                            AnimEventSpec ev = spec.events[e];
                            animEvents[e] = new AnimationEvent
                            {
                                functionName = ev.functionName,
                                time = ev.time,
                                floatParameter = ev.floatParameter,
                                stringParameter = ev.stringParameter,
                            };
                        }
                        clips[i].events = animEvents;
                    }
                }
                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();

            // Extract first AnimationClip into standalone .anim asset for unambiguous bundle loading
            AnimationClip sourceClip = null;
            foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    sourceClip = clip;
                    break;
                }
            }

            if (sourceClip == null)
            {
                throw new InvalidOperationException($"No AnimationClip found inside FBX: {fbxPath}");
            }

            string clipName = string.IsNullOrWhiteSpace(spec.clipName) ? sourceClip.name : spec.clipName;
            AnimationClip copy = UnityEngine.Object.Instantiate(sourceClip);
            copy.name = clipName;
            string outAssetPath = $"{generatedDir}/{clipName}.anim";
            AssetDatabase.CreateAsset(copy, outAssetPath);
            Debug.Log($"[AssetBundleBuilder] Created AnimationClip asset: {outAssetPath}");
            return outAssetPath;
        }

        private static string BuildAvatarMask(string generatedDir, AvatarMaskSpec spec)
        {
            var mask = new AvatarMask();
            mask.name = spec.name;

            bool isUpperOnly = string.Equals(spec.preset, "UpperBody", StringComparison.OrdinalIgnoreCase);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, !isUpperOnly);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, !isUpperOnly);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, !isUpperOnly);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, !isUpperOnly);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, !isUpperOnly);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);

            string outAssetPath = $"{generatedDir}/{spec.name}.mask";
            AssetDatabase.CreateAsset(mask, outAssetPath);
            Debug.Log($"[AssetBundleBuilder] Created AvatarMask asset: {outAssetPath}");
            return outAssetPath;
        }

        private static string BuildPrefab(string stagingAssetDir, string generatedDir, PrefabSpec spec)
        {
            string fbxPath = CombineAssetPath(stagingAssetDir, spec.fbxFile);
            if (!File.Exists(fbxPath))
            {
                throw new FileNotFoundException($"Prefab FBX not found: {fbxPath}");
            }

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.SaveAndReimport();
            }

            GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxPrefab == null)
            {
                throw new InvalidOperationException($"Failed to load FBX GameObject: {fbxPath}");
            }

            // Prepare root prefab matching Valheim layer & hierarchy conventions
            string safeName = spec.name.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            string kind = (spec.kind ?? "generic").ToLowerInvariant();
            int targetLayer = kind switch
            {
                "weapon" or "item" => 12, // item
                "piece" => 10,            // piece
                "character" => 9,         // character
                _ => 0                    // Default
            };
            root.layer = targetLayer;

            GameObject instance = UnityEngine.Object.Instantiate(fbxPrefab);
            instance.name = "Model";
            ApplyValheimStubShaders(instance, spec.shaderSoftRef, generatedDir, safeName);

            if (kind == "weapon" || kind == "item")
            {
                // Weapon / Item: Root (Layer 12) -> attach (Layer 12) -> mesh + collider + optional equiped
                var attach = new GameObject("attach");
                attach.layer = 12;
                attach.transform.SetParent(root.transform, false);

                instance.transform.SetParent(attach.transform, false);
                SetLayerRecursively(instance, 12);

                var colObj = new GameObject("collider");
                colObj.layer = 12;
                colObj.transform.SetParent(attach.transform, false);
                var box = colObj.AddComponent<BoxCollider>();
                ApplyColliderSpec(box, spec.collider);

                if (spec.includeTrail)
                {
                    var equiped = new GameObject("equiped");
                    equiped.layer = 12;
                    equiped.transform.SetParent(attach.transform, false);
                    equiped.SetActive(false);

                    var trailObj = new GameObject("trail");
                    trailObj.layer = 12;
                    trailObj.transform.SetParent(equiped.transform, false);

                    var tr = trailObj.AddComponent<TrailRenderer>();
                    tr.time = 0.28f;
                    tr.minVertexDistance = 0.08f;
                    tr.autodestruct = false;
                    tr.widthCurve = new AnimationCurve(
                        new Keyframe(0f, 0.22f),
                        new Keyframe(0.7f, 0.08f),
                        new Keyframe(1f, 0f)
                    );
                    var grad = new Gradient();
                    grad.SetKeys(
                        new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.9f, 1f), 1f) },
                        new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
                    );
                    tr.colorGradient = grad;

                    Shader trailStub = Shader.Find("JVLmock_AlphaParticle") ?? Shader.Find("JVLmock_WeaponGlow");
                    if (trailStub != null)
                    {
                        var trailMat = new Material(trailStub) { name = $"JVLmock_AlphaParticle_{safeName}_Trail" };
                        trailMat.SetColor("_Color", Color.white);
                        string trailMatPath = $"{generatedDir}/{safeName}_trail_mat.mat";
                        AssetDatabase.CreateAsset(trailMat, trailMatPath);
                        tr.sharedMaterial = trailMat;
                    }

                    var baseAnchor = new GameObject("_base");
                    baseAnchor.layer = 12;
                    baseAnchor.transform.SetParent(trailObj.transform, false);
                    baseAnchor.transform.localPosition = Vector3.zero;

                    var tipAnchor = new GameObject("_tip");
                    tipAnchor.layer = 12;
                    tipAnchor.transform.SetParent(trailObj.transform, false);
                    tipAnchor.transform.localPosition = new Vector3(0f, 0f, 0.85f);
                }
            }
            else if (kind == "piece")
            {
                // Piece: Root (Layer 10) -> BoxCollider + New (Layer 10, LODGroup) + $hud_snappoint_*
                var box = root.AddComponent<BoxCollider>();
                ApplyColliderSpec(box, spec.collider);

                var newState = new GameObject("New");
                newState.layer = 10;
                newState.transform.SetParent(root.transform, false);
                var lodGroup = newState.AddComponent<LODGroup>();

                instance.transform.SetParent(newState.transform, false);
                SetLayerRecursively(instance, 10);

                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    lodGroup.SetLODs(new LOD[] { new LOD(0.08f, renderers) });
                    lodGroup.RecalculateBounds();
                }

                // Preserve any $hud_snappoint_* exported inside FBX or requested in manifest
                foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("$hud_snappoint_", StringComparison.Ordinal))
                    {
                        t.SetParent(root.transform, true);
                        t.gameObject.layer = 10;
                        t.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                instance.transform.SetParent(root.transform, false);
                SetLayerRecursively(instance, targetLayer);
            }

            string prefabPath = $"{generatedDir}/{safeName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[AssetBundleBuilder] Created Prefab asset: {prefabPath} (kind={kind}, layer={targetLayer})");
            return prefabPath;
        }

        private static string BuildVfxPrefab(string stagingAssetDir, string generatedDir, VfxSpec spec)
        {
            string safeName = spec.name.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.layer = spec.layer;

            ConfigureVfxEmitter(
                root,
                stagingAssetDir,
                generatedDir,
                safeName,
                spec.shaderSoftRef,
                spec.duration,
                spec.loop,
                spec.startLifetime,
                spec.startSpeed,
                spec.startSize,
                spec.emissionRate,
                spec.burstCount,
                spec.gravityModifier,
                spec.color,
                spec.emissionColor,
                spec.shapeType,
                spec.shapeRadius,
                spec.shapeAngle,
                spec.textureFile,
                spec.renderMode,
                spec.endSizeMultiplier,
                spec.endAlpha,
                spec.meshFile
            );

            if (spec.children != null)
            {
                for (int i = 0; i < spec.children.Length; i++)
                {
                    VfxChildSpec childSpec = spec.children[i];
                    if (childSpec == null) continue;
                    string childName = string.IsNullOrWhiteSpace(childSpec.name) ? $"Layer_{i}" : childSpec.name;
                    var childObj = new GameObject(childName);
                    childObj.layer = childSpec.layer;
                    childObj.transform.SetParent(root.transform, false);

                    ConfigureVfxEmitter(
                        childObj,
                        stagingAssetDir,
                        generatedDir,
                        $"{safeName}_{childName}",
                        childSpec.shaderSoftRef,
                        childSpec.duration,
                        childSpec.loop,
                        childSpec.startLifetime,
                        childSpec.startSpeed,
                        childSpec.startSize,
                        childSpec.emissionRate,
                        childSpec.burstCount,
                        childSpec.gravityModifier,
                        childSpec.color,
                        childSpec.emissionColor,
                        childSpec.shapeType,
                        childSpec.shapeRadius,
                        childSpec.shapeAngle,
                        childSpec.textureFile,
                        childSpec.renderMode,
                        childSpec.endSizeMultiplier,
                        childSpec.endAlpha,
                        childSpec.meshFile
                    );
                }
            }

            if (spec.addPointLight)
            {
                var lightObj = new GameObject("Point light");
                lightObj.layer = 8; // effect
                lightObj.transform.SetParent(root.transform, false);
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = spec.lightRange;
                light.intensity = spec.lightIntensity;
                light.color = ToColor(spec.color, Color.white);
            }

            // Note: Valheim-only components (ZNetView with m_persistent=false when spec.networked=true,
            // TimedDestruction with m_timeout=spec.timeoutSeconds, and LightFlicker) are wired at
            // runtime via ModAssetLoader.AttachVfxComponents(...) since UnityProject has no Assembly_Valheim.
            string prefabPath = $"{generatedDir}/{safeName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log($"[AssetBundleBuilder] Created VFX Prefab asset: {prefabPath} (layer={spec.layer}, children={spec.children?.Length ?? 0}, networked={spec.networked}, timeout={spec.timeoutSeconds}s)");
            return prefabPath;
        }

        private static void ConfigureVfxEmitter(
            GameObject targetObj,
            string stagingAssetDir,
            string generatedDir,
            string assetPrefix,
            string shaderSoftRef,
            float duration,
            bool loop,
            float startLifetime,
            float startSpeed,
            float startSize,
            float emissionRate,
            int burstCount,
            float gravityModifier,
            float[] colorRgba,
            float[] emissionRgba,
            string shapeType,
            float shapeRadius,
            float shapeAngle,
            string textureFile,
            string renderMode,
            float endSizeMultiplier,
            float endAlpha,
            string meshFile)
        {
            var ps = targetObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = duration;
            main.loop = loop;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.gravityModifier = gravityModifier;
            main.startColor = ToColor(colorRgba, Color.white);
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = emissionRate;
            if (burstCount > 0)
            {
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
            }

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParseShapeType(shapeType);
            shape.radius = Mathf.Max(0.01f, shapeRadius);
            shape.angle = Mathf.Clamp(shapeAngle, 0f, 89f);

            if (Mathf.Abs(endSizeMultiplier - 1f) > 0.001f)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                var sizeCurve = new AnimationCurve(
                    new Keyframe(0f, 1f),
                    new Keyframe(1f, Mathf.Max(0f, endSizeMultiplier))
                );
                sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var alphaGrad = new Gradient();
            alphaGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.35f),
                    new GradientAlphaKey(Mathf.Clamp01(endAlpha), 1f)
                }
            );
            col.color = new ParticleSystem.MinMaxGradient(alphaGrad);

            var psRenderer = targetObj.GetComponent<ParticleSystemRenderer>();
            string resolvedSoftRef = string.IsNullOrWhiteSpace(shaderSoftRef) ? "AlphaParticle" : shaderSoftRef;
            Shader stubShader = Shader.Find($"JVLmock_{resolvedSoftRef}") ?? Shader.Find("JVLmock_AlphaParticle");
            var mat = new Material(stubShader);
            mat.name = $"JVLmock_{resolvedSoftRef}_{assetPrefix}";
            mat.SetColor("_Color", ToColor(colorRgba, Color.white));
            mat.SetColor("_EmissionColor", ToColor(emissionRgba, Color.black));

            if (!string.IsNullOrWhiteSpace(textureFile))
            {
                Texture2D spriteTex = LoadParticleTexture(stagingAssetDir, textureFile);
                if (spriteTex != null)
                {
                    mat.SetTexture("_MainTex", spriteTex);
                }
            }

            string matPath = $"{generatedDir}/{assetPrefix}_mat.mat";
            AssetDatabase.CreateAsset(mat, matPath);
            psRenderer.sharedMaterial = mat;

            if (!string.IsNullOrWhiteSpace(meshFile))
            {
                Mesh vfxMesh = LoadVfxMesh(stagingAssetDir, meshFile);
                if (vfxMesh != null)
                {
                    psRenderer.renderMode = ParticleSystemRenderMode.Mesh;
                    psRenderer.mesh = vfxMesh;
                    psRenderer.alignment = ParticleSystemRenderSpace.Local;
                }
            }
            else if (string.Equals(renderMode, "Stretch", StringComparison.OrdinalIgnoreCase))
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                psRenderer.lengthScale = 2.5f;
                psRenderer.velocityScale = 0.25f;
            }
            else
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private static ParticleSystemShapeType ParseShapeType(string shapeType)
        {
            if (string.IsNullOrWhiteSpace(shapeType)) return ParticleSystemShapeType.Sphere;
            return shapeType.Trim().ToLowerInvariant() switch
            {
                "cone" => ParticleSystemShapeType.Cone,
                "hemisphere" => ParticleSystemShapeType.Hemisphere,
                "circle" => ParticleSystemShapeType.Circle,
                _ => ParticleSystemShapeType.Sphere,
            };
        }

        private static Texture2D LoadParticleTexture(string stagingAssetDir, string textureFile)
        {
            string texPath = CombineAssetPath(stagingAssetDir, textureFile);
            if (!File.Exists(texPath))
            {
                Debug.LogWarning($"[AssetBundleBuilder] VFX textureFile not found: {texPath}");
                return null;
            }
            if (AssetImporter.GetAtPath(texPath) is TextureImporter texImp)
            {
                bool dirty = false;
                if (texImp.textureType != TextureImporterType.Default) { texImp.textureType = TextureImporterType.Default; dirty = true; }
                if (!texImp.alphaIsTransparency) { texImp.alphaIsTransparency = true; dirty = true; }
                if (texImp.wrapMode != TextureWrapMode.Clamp) { texImp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (dirty) texImp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Mesh LoadVfxMesh(string stagingAssetDir, string meshFile)
        {
            string meshPath = CombineAssetPath(stagingAssetDir, meshFile);
            if (!File.Exists(meshPath))
            {
                Debug.LogWarning($"[AssetBundleBuilder] VFX meshFile not found: {meshPath}");
                return null;
            }
            Mesh direct = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (direct != null) return direct;
            foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(meshPath))
            {
                if (obj is Mesh m) return m;
            }
            return null;
        }

        private static void ApplyValheimStubShaders(GameObject root, string defaultSoftRef, string generatedDir, string prefix)
        {
            string fallbackShaderName = $"JVLmock_{(string.IsNullOrWhiteSpace(defaultSoftRef) ? "Creature" : defaultSoftRef)}";
            var matCache = new Dictionary<Material, Material>();
            int index = 0;

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null) continue;
                    if (!matCache.TryGetValue(src, out Material cloned))
                    {
                        string targetShaderName = src.name.StartsWith("JVLmock_", StringComparison.Ordinal)
                            ? ExtractStubShaderName(src.name, fallbackShaderName)
                            : fallbackShaderName;
                        Shader stub = Shader.Find(targetShaderName) ?? Shader.Find("JVLmock_Creature");
                        cloned = new Material(src);
                        if (stub != null)
                        {
                            cloned.shader = stub;
                        }
                        string matPath = $"{generatedDir}/{prefix}_mat_{index++}.mat";
                        AssetDatabase.CreateAsset(cloned, matPath);
                        matCache[src] = cloned;
                    }
                    mats[i] = cloned;
                    changed = true;
                }
                if (changed)
                {
                    renderer.sharedMaterials = mats;
                }
            }
        }

        private static string ExtractStubShaderName(string materialName, string fallback)
        {
            // E.g. "JVLmock_Creature_Steel" -> "JVLmock_Creature"
            string[] parts = materialName.Split('_');
            if (parts.Length >= 2)
            {
                string candidate = $"JVLmock_{parts[1]}";
                if (Shader.Find(candidate) != null)
                {
                    return candidate;
                }
            }
            return fallback;
        }

        private static void ConfigureExtraAssetImporter(string assetPath)
        {
            if (assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                assetPath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            {
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter texImporter)
                {
                    texImporter.textureType = TextureImporterType.Sprite;
                    texImporter.SaveAndReimport();
                }
            }
        }

        private static void ApplyColliderSpec(BoxCollider box, ColliderSpec spec)
        {
            if (spec == null) return;
            if (spec.center != null && spec.center.Length == 3)
                box.center = new Vector3(spec.center[0], spec.center[1], spec.center[2]);
            if (spec.size != null && spec.size.Length == 3)
                box.size = new Vector3(spec.size[0], spec.size[1], spec.size[2]);
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static Color ToColor(float[] rgba, Color fallback)
        {
            if (rgba == null || rgba.Length < 3) return fallback;
            float a = rgba.Length >= 4 ? rgba[3] : 1f;
            return new Color(rgba[0], rgba[1], rgba[2], a);
        }

        private static string CombineAssetPath(string root, string rel)
        {
            return Path.Combine(root, rel).Replace("\\", "/");
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            string norm = assetPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(norm)) return;
            string[] parts = norm.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string GetArg(string[] args, string name, string defaultValue)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return defaultValue;
        }
    }
}
