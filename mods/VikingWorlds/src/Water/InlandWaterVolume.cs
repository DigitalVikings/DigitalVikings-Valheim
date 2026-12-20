using System;
using System.Collections.Generic;
using UnityEngine;

namespace VikingWorlds.Water
{
    /// <summary>
    /// Per-zone dynamic 32x32 water surface mesh and WaterVolume trigger collider
    /// integrating inland water with Valheim's <see cref="IWaterInteractable"/> system.
    /// </summary>
    public sealed class InlandWaterVolume : MonoBehaviour
    {
        private const int VertGrid = ZoneWaterSim.GridSize + 1;
        private const int VertCount = VertGrid * VertGrid;

        private static Material? s_sharedMaterial;
        private static bool s_usingNativeWater;
        private static readonly int s_shaderWaterTime = Shader.PropertyToID("_WaterTime");
        private static readonly List<int> s_removeIndices = new List<int>(8);

        private ZoneWaterSim? _sim;
        private MeshFilter? _meshFilter;
        private MeshRenderer? _meshRenderer;
        private BoxCollider? _collider;
        private Mesh? _mesh;

        private readonly Vector3[] _vertices = new Vector3[VertCount];
        private readonly Vector3[] _normals = new Vector3[VertCount];
        private readonly Vector2[] _uvs = new Vector2[VertCount];
        private readonly Color32[] _colors = new Color32[VertCount];
        private readonly bool[] _vertWet = new bool[VertCount];
        private readonly int[] _triangles = new int[ZoneWaterSim.CellCount * 6];
        private readonly List<IWaterInteractable> _inWater = new List<IWaterInteractable>(8);

        public void Initialize(ZoneWaterSim sim)
        {
            _sim = sim;
            int waterLayer = LayerMask.NameToLayer("WaterVolume");
            if (waterLayer >= 0)
            {
                gameObject.layer = waterLayer;
            }

            transform.position = new Vector3(sim.OriginX, 0f, sim.OriginZ);

            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = GetOrCreateSharedMaterial();
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = true;

            _collider = gameObject.AddComponent<BoxCollider>();
            _collider.isTrigger = true;

            _mesh = new Mesh
            {
                name = $"InlandWater_{sim.ZoneX}_{sim.ZoneZ}",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
            };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;

            for (int vz = 0; vz < VertGrid; vz++)
            {
                for (int vx = 0; vx < VertGrid; vx++)
                {
                    _uvs[vz * VertGrid + vx] = new Vector2(vx / (float)ZoneWaterSim.GridSize, vz / (float)ZoneWaterSim.GridSize);
                }
            }

            RebuildMesh(sim);
        }

        public void RebuildMesh(ZoneWaterSim sim)
        {
            if (_mesh == null || _meshRenderer == null || _collider == null) return;

            _sim = sim;
            if (!sim.HasWater)
            {
                _meshRenderer.enabled = false;
                _collider.enabled = false;
                return;
            }

            int baseGx = sim.ZoneX * ZoneWaterSim.GridSize;
            int baseGz = sim.ZoneZ * ZoneWaterSim.GridSize;

            // Compute vertex heights from 4 surrounding global cells (seamless across zone seams + 1-cell underground skirt)
            for (int vz = 0; vz < VertGrid; vz++)
            {
                int vRow = vz * VertGrid;
                int gvz = baseGz + vz;
                for (int vx = 0; vx < VertGrid; vx++)
                {
                    int gvx = baseGx + vx;
                    float sumWetY = 0f;
                    float sumWetD = 0f;
                    int wetCount = 0;
                    float sumTerrY = 0f;
                    int terrCount = 0;

                    for (int dz = -1; dz <= 0; dz++)
                    {
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            if (ZoneWaterManager.TryGetGlobalCell(gvx + dx, gvz + dz, out float ty, out float d, out bool isWet))
                            {
                                sumTerrY += ty;
                                terrCount++;
                                if (isWet)
                                {
                                    sumWetY += ty + d;
                                    sumWetD += d;
                                    wetCount++;
                                }
                            }
                        }
                    }

                    int vIdx = vRow + vx;
                    if (wetCount > 0)
                    {
                        _vertWet[vIdx] = true;
                        float avgD = sumWetD / wetCount;
                        float shallowLift = 0.06f * (1f - Mathf.Clamp01(avgD / 0.40f));
                        float y = (sumWetY / wetCount) + shallowLift;
                        _vertices[vIdx] = new Vector3(vx * ZoneWaterSim.CellSize, y, vz * ZoneWaterSim.CellSize);

                        float depthT = Mathf.Clamp01(avgD / 4.0f);
                        _colors[vIdx] = new Color32(
                            (byte)Mathf.Lerp(64f, 22f, depthT),
                            (byte)Mathf.Lerp(180f, 108f, depthT),
                            (byte)Mathf.Lerp(205f, 152f, depthT),
                            (byte)Mathf.Lerp(175f, 230f, depthT));
                    }
                    else
                    {
                        _vertWet[vIdx] = false;
                        float maxNearWetY = float.MinValue;
                        for (int nz = -2; nz <= 1; nz++)
                        {
                            for (int nx = -2; nx <= 1; nx++)
                            {
                                if (ZoneWaterManager.TryGetGlobalCell(gvx + nx, gvz + nz, out float nty, out float nd, out bool nWet) && nWet)
                                {
                                    float sy = nty + nd;
                                    if (sy > maxNearWetY) maxNearWetY = sy;
                                }
                            }
                        }

                        float avgTerrY = terrCount > 0 ? sumTerrY / terrCount : ZoneWaterSim.OceanLevel;
                        float y = maxNearWetY > float.MinValue
                            ? Math.Min(avgTerrY - 0.35f, maxNearWetY - 0.15f)
                            : avgTerrY - 0.45f;
                        _vertices[vIdx] = new Vector3(vx * ZoneWaterSim.CellSize, y, vz * ZoneWaterSim.CellSize);
                        _colors[vIdx] = new Color32(64, 180, 205, 0);
                    }
                }
            }

            int triCount = 0;
            for (int cz = 0; cz < ZoneWaterSim.GridSize; cz++)
            {
                int cRow = cz * ZoneWaterSim.GridSize;
                int vRow0 = cz * VertGrid;
                int vRow1 = (cz + 1) * VertGrid;

                for (int cx = 0; cx < ZoneWaterSim.GridSize; cx++)
                {
                    int cIdx = cRow + cx;
                    float d = sim.Depth[cIdx];
                    float sy = sim.TerrainY[cIdx] + d;
                    bool cellWet = d >= ZoneWaterSim.MinVisibleDepth && sy > ZoneWaterSim.OceanLevel + 0.02f;

                    int i00 = vRow0 + cx;
                    int i10 = vRow0 + cx + 1;
                    int i01 = vRow1 + cx;
                    int i11 = vRow1 + cx + 1;

                    if (!cellWet && !_vertWet[i00] && !_vertWet[i10] && !_vertWet[i01] && !_vertWet[i11])
                    {
                        continue;
                    }

                    _triangles[triCount++] = i00;
                    _triangles[triCount++] = i01;
                    _triangles[triCount++] = i11;

                    _triangles[triCount++] = i00;
                    _triangles[triCount++] = i11;
                    _triangles[triCount++] = i10;
                }
            }

            _mesh.Clear();
            _mesh.vertices = _vertices;
            _mesh.uv = _uvs;
            _mesh.colors32 = _colors;
            _mesh.SetTriangles(_triangles, 0, triCount, 0);

            for (int vz = 0; vz < VertGrid; vz++)
            {
                int vRow = vz * VertGrid;
                int gvz = baseGz + vz;
                for (int vx = 0; vx < VertGrid; vx++)
                {
                    int gvx = baseGx + vx;
                    int vIdx = vRow + vx;
                    float cY = _vertices[vIdx].y;

                    float hL = ZoneWaterManager.TryGetGlobalCell(gvx - 1, gvz, out float tyL, out float dL, out bool wL) && wL ? tyL + dL : cY;
                    float hR = ZoneWaterManager.TryGetGlobalCell(gvx + 1, gvz, out float tyR, out float dR, out bool wR) && wR ? tyR + dR : cY;
                    float hD = ZoneWaterManager.TryGetGlobalCell(gvx, gvz - 1, out float tyD, out float dD, out bool wD) && wD ? tyD + dD : cY;
                    float hU = ZoneWaterManager.TryGetGlobalCell(gvx, gvz + 1, out float tyU, out float dU, out bool wU) && wU ? tyU + dU : cY;

                    _normals[vIdx] = new Vector3(hL - hR, 4.0f, hD - hU).normalized;
                }
            }

            _mesh.normals = _normals;
            _mesh.RecalculateBounds();

            float midY = (sim.MinSurfaceY + sim.MaxSurfaceY) * 0.5f;
            float height = Math.Max(4f, sim.MaxSurfaceY - sim.MinSurfaceY + 6f);
            _collider.center = new Vector3(32f, midY, 32f);
            _collider.size = new Vector3(64f, height, 64f);
            _collider.enabled = triCount > 0;
            _meshRenderer.enabled = triCount > 0;
        }

        private void FixedUpdate()
        {
            if (_sim == null || _inWater.Count == 0) return;

            s_removeIndices.Clear();
            for (int i = 0; i < _inWater.Count; i++)
            {
                IWaterInteractable interactable = _inWater[i];
                if (interactable == null)
                {
                    s_removeIndices.Add(i);
                    continue;
                }

                Transform t = interactable.GetTransform();
                if (!t)
                {
                    s_removeIndices.Add(i);
                    continue;
                }

                Vector3 pos = t.position;
                if (_sim.TrySampleSurface(pos.x, pos.z, out float surfY, out _))
                {
                    interactable.SetLiquidLevel(surfY, LiquidType.Water, this);
                }
                else
                {
                    interactable.SetLiquidLevel(-10000f, LiquidType.Water, this);
                }
            }

            for (int i = s_removeIndices.Count - 1; i >= 0; i--)
            {
                _inWater.RemoveAt(s_removeIndices[i]);
            }
        }

        private void OnTriggerEnter(Collider collider)
        {
            if (collider == null || collider.attachedRigidbody == null) return;
            IWaterInteractable? interactable = collider.attachedRigidbody.GetComponent<IWaterInteractable>();
            if (interactable != null)
            {
                interactable.Increment(LiquidType.Water);
                if (!_inWater.Contains(interactable))
                {
                    _inWater.Add(interactable);
                }
            }
        }

        private void OnTriggerExit(Collider collider)
        {
            if (collider == null || collider.attachedRigidbody == null) return;
            IWaterInteractable? interactable = collider.attachedRigidbody.GetComponent<IWaterInteractable>();
            if (interactable != null)
            {
                if (interactable.Decrement(LiquidType.Water) == 0)
                {
                    interactable.SetLiquidLevel(-10000f, LiquidType.Water, this);
                }
                _inWater.Remove(interactable);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _inWater.Count; i++)
            {
                IWaterInteractable item = _inWater[i];
                if (item != null && item.Decrement(LiquidType.Water) == 0)
                {
                    item.SetLiquidLevel(-10000f, LiquidType.Water, this);
                }
            }
            _inWater.Clear();

            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        private static Material GetOrCreateSharedMaterial()
        {
            if (s_sharedMaterial != null) return s_sharedMaterial;

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader)
            {
                name = "VikingWorlds_InlandWaterMat",
                color = new Color(0.14f, 0.48f, 0.64f, 0.78f),
                renderQueue = 3000
            };

            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.85f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);

            s_sharedMaterial = mat;
            return s_sharedMaterial;
        }

        public void ApplyMaterial(Material mat)
        {
            if (_meshRenderer != null && mat != null)
            {
                _meshRenderer.sharedMaterial = mat;
            }
        }

        public static void TryCaptureNativeWaterMaterial(Material? source)
        {
            if (s_usingNativeWater || source == null) return;

            var mat = new Material(source)
            {
                name = "VikingWorlds_NativeInlandWater"
            };

            if (mat.HasProperty("_UseGlobalWind")) mat.SetFloat("_UseGlobalWind", 0f);
            if (mat.HasProperty("_depth")) mat.SetFloatArray("_depth", new float[] { 0f, 0f, 0f, 0f });
            if (mat.HasProperty("_WaveVel")) mat.SetFloat("_WaveVel", 0.35f);

            if (s_sharedMaterial != null)
            {
                Destroy(s_sharedMaterial);
            }

            s_sharedMaterial = mat;
            s_usingNativeWater = true;
            ZoneWaterManager.RefreshAllMaterials(mat);
        }

        public static void UpdateMaterialTime(float time)
        {
            if (s_sharedMaterial != null && s_usingNativeWater)
            {
                s_sharedMaterial.SetFloat(s_shaderWaterTime, time);
            }
        }

        public static void DestroySharedMaterial()
        {
            if (s_sharedMaterial != null)
            {
                Destroy(s_sharedMaterial);
                s_sharedMaterial = null;
            }
            s_usingNativeWater = false;
        }
    }
}
