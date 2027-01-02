#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.Arena
{
    public enum JingyangWindKind
    {
        Canopy,
        GrassTuft,
        BannerCloth,
        NoticePaper
    }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class JingyanggangMicroDynamics : MonoBehaviour
    {
        [Serializable]
        public struct WindNode
        {
            public Transform Target;
            public Quaternion BaseLocalRotation;
            public JingyangWindKind Kind;
            public float Phase;
            public float AmplitudeDegrees;
            public float Frequency;
        }

        [Serializable]
        public struct WarmLightNode
        {
            public Light PointLight;
            public Renderer EmissiveRenderer;
            public float BaseIntensity;
            public float FlickerAmplitude;
            public float FlickerSpeed;
            public float Phase;
            public bool IsShrineCandle;
        }

        private struct DriftingParticle
        {
            public Vector3 Offset;
            public Vector3 Velocity;
            public float Size;
            public float Phase;
            public float SpinSpeed;
            public Color BaseColor;
        }

        [SerializeField] private List<WindNode> _windNodes = new List<WindNode>();
        [SerializeField] private List<WarmLightNode> _warmLights = new List<WarmLightNode>();
        [SerializeField] private Transform _focusTarget;
        [SerializeField] private Camera _viewCamera;

        private const int LeafCount = 56;
        private const int MistCount = 40;
        private const float BoxExtentX = 11f;
        private const float BoxExtentY = 5.5f;
        private const float BoxExtentZ = 12f;

        private DriftingParticle[] _leaves;
        private DriftingParticle[] _mists;
        private Mesh _leafMesh, _mistMesh;
        private Vector3[] _leafVerts, _mistVerts;
        private Vector2[] _leafUvs, _mistUvs;
        private Color32[] _leafColors, _mistColors;
        private int[] _leafTris, _mistTris;
        private MeshRenderer _leafRenderer, _mistRenderer;
        private Material _leafMaterial, _mistMaterial;
        private MaterialPropertyBlock _emissiveBlock;

        private float _clock;
        private float _windStrength = 0.45f;
        private float _nightFactor;
        private float _tavernLightScale = 1f;
        private float _shrineLightScale = 1f;
        private bool _activeInRidge = true;

        public int WindNodeCount => _windNodes.Count;
        public int WarmLightCount => _warmLights.Count;
        public MeshRenderer LeafParticleRenderer => _leafRenderer;
        public MeshRenderer MistParticleRenderer => _mistRenderer;

        public void BindTargets(Transform focus, Camera viewCamera)
        {
            _focusTarget = focus;
            _viewCamera = viewCamera;
        }

        public void RegisterWindNode(Transform target, JingyangWindKind kind, float phase,
            float amplitudeDegrees, float frequency)
        {
            if (target == null) return;
            _windNodes.Add(new WindNode
            {
                Target = target,
                BaseLocalRotation = target.localRotation,
                Kind = kind,
                Phase = phase,
                AmplitudeDegrees = amplitudeDegrees,
                Frequency = frequency
            });
        }

        public void RegisterWarmLight(Light pointLight, Renderer emissiveRenderer, float baseIntensity,
            float flickerAmplitude, float flickerSpeed, float phase, bool isShrineCandle)
        {
            if (pointLight == null) return;
            _warmLights.Add(new WarmLightNode
            {
                PointLight = pointLight,
                EmissiveRenderer = emissiveRenderer,
                BaseIntensity = baseIntensity,
                FlickerAmplitude = flickerAmplitude,
                FlickerSpeed = flickerSpeed,
                Phase = phase,
                IsShrineCandle = isShrineCandle
            });
        }

        public void SetEnvironmentFactors(float windStrength, float nightFactor, bool activeInRidge,
            float tavernLightScale = 1f, float shrineLightScale = 1f)
        {
            _windStrength = Mathf.Clamp(windStrength, 0.05f, 1.5f);
            _nightFactor = Mathf.Clamp01(nightFactor);
            _tavernLightScale = Mathf.Clamp(tavernLightScale, 0.1f, 2f);
            _shrineLightScale = Mathf.Clamp(shrineLightScale, 0.1f, 2f);
            _activeInRidge = activeInRidge;
            if (_leafRenderer != null) _leafRenderer.enabled = activeInRidge;
            if (_mistRenderer != null) _mistRenderer.enabled = activeInRidge;
        }

        private void OnEnable()
        {
            EnsureParticleBatches();
            StepSimulation(0.016f);
        }

        private void OnDestroy()
        {
            DestroySafe(_leafMesh);
            DestroySafe(_mistMesh);
            DestroySafe(_leafMaterial);
            DestroySafe(_mistMaterial);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            StepSimulation(Mathf.Min(0.05f, Time.deltaTime));
        }

        public void StepSimulation(float dt)
        {
            _clock += Mathf.Max(0f, dt);
            EnsureParticleBatches();
            UpdateWindNodes(_clock, _windStrength);
            UpdateWarmLights(_clock, _windStrength, _activeInRidge);
            if (_activeInRidge)
                UpdateParticleMeshes(dt, _clock, _windStrength, _nightFactor);
        }

        private void UpdateWindNodes(float t, float wind)
        {
            // Slow rolling mountain gust envelope across Z.
            float gustEnvelope = 0.72f + 0.28f * Mathf.Sin(t * 0.63f);
            float effectiveWind = wind * gustEnvelope;

            for (int i = 0; i < _windNodes.Count; i++)
            {
                var node = _windNodes[i];
                if (node.Target == null) continue;

                float primary = Mathf.Sin(t * node.Frequency + node.Phase);
                float secondary = Mathf.Cos(t * (node.Frequency * 1.73f) + node.Phase * 1.37f);
                float amp = node.AmplitudeDegrees * effectiveWind;

                Quaternion offset;
                switch (node.Kind)
                {
                    case JingyangWindKind.BannerCloth:
                        offset = Quaternion.Euler(secondary * amp * 0.32f, primary * amp * 0.85f,
                            (0.35f + 0.65f * primary) * amp);
                        break;
                    case JingyangWindKind.NoticePaper:
                        float flutter = Mathf.Max(0f, primary * 0.6f + secondary * 0.4f);
                        offset = Quaternion.Euler(-flutter * amp, secondary * amp * 0.25f, primary * amp * 0.18f);
                        break;
                    case JingyangWindKind.GrassTuft:
                        offset = Quaternion.Euler((0.3f + primary * 0.7f) * amp, 0f, secondary * amp * 0.65f);
                        break;
                    default: // Canopy
                        offset = Quaternion.Euler(primary * amp * 0.55f, secondary * amp * 0.35f,
                            (0.25f + 0.75f * secondary) * amp);
                        break;
                }

                node.Target.localRotation = node.BaseLocalRotation * offset;
            }
        }

        private void UpdateWarmLights(float t, float wind, bool active)
        {
            if (_emissiveBlock == null) _emissiveBlock = new MaterialPropertyBlock();

            for (int i = 0; i < _warmLights.Count; i++)
            {
                var entry = _warmLights[i];
                if (entry.PointLight == null) continue;

                entry.PointLight.enabled = active;
                if (!active) continue;

                float breath = Mathf.Sin(t * entry.FlickerSpeed + entry.Phase) * 0.62f +
                               Mathf.Sin(t * (entry.FlickerSpeed * 2.41f) + entry.Phase * 1.9f) * 0.38f;
                if (entry.IsShrineCandle)
                {
                    float draft = Mathf.Sin(t * 9.3f + entry.Phase) * Mathf.Cos(t * 5.7f);
                    breath = breath * 0.55f + draft * 0.45f * Mathf.Clamp01(0.5f + wind);
                }

                float zoneScale = entry.IsShrineCandle ? _shrineLightScale : _tavernLightScale;
                float intensity = Mathf.Max(0.15f, (entry.BaseIntensity + breath * entry.FlickerAmplitude) * zoneScale);
                entry.PointLight.intensity = intensity;

                if (entry.EmissiveRenderer != null)
                {
                    float glowScale = intensity / Mathf.Max(0.1f, entry.BaseIntensity);
                    Color glow = (entry.IsShrineCandle
                        ? new Color(1.65f, 0.85f, 0.28f)
                        : new Color(1.95f, 1.15f, 0.38f)) * glowScale;
                    entry.EmissiveRenderer.GetPropertyBlock(_emissiveBlock);
                    _emissiveBlock.SetColor("_EmissionColor", glow);
                    entry.EmissiveRenderer.SetPropertyBlock(_emissiveBlock);
                }
            }
        }

        private void EnsureParticleBatches()
        {
            if (_leafMesh != null && _mistMesh != null && _leafRenderer != null && _mistRenderer != null)
                return;

            var shader = Resources.Load<Shader>("Jingyanggang/JingyangForestParticles")
                         ?? Shader.Find("Xingzhe/JingyangForestParticles")
                         ?? Shader.Find("Unlit/Transparent")
                         ?? Shader.Find("Sprites/Default");

            _leafMaterial = new Material(shader) { name = "Jingyang_FallingPineNeedles" };
            if (_leafMaterial.HasProperty("_LeafMode")) _leafMaterial.SetFloat("_LeafMode", 1f);
            if (_leafMaterial.HasProperty("_Tint")) _leafMaterial.SetColor("_Tint", Color.white);

            _mistMaterial = new Material(shader) { name = "Jingyang_ForestMistMotes" };
            if (_mistMaterial.HasProperty("_LeafMode")) _mistMaterial.SetFloat("_LeafMode", 0f);
            if (_mistMaterial.HasProperty("_Softness")) _mistMaterial.SetFloat("_Softness", 2.1f);
            if (_mistMaterial.HasProperty("_Tint")) _mistMaterial.SetColor("_Tint", Color.white);

            InitBatch("林间飘落松针枯叶", LeafCount, _leafMaterial,
                out _leafMesh, out _leafRenderer, out _leafVerts, out _leafUvs, out _leafColors, out _leafTris);
            InitBatch("山林薄雾微尘", MistCount, _mistMaterial,
                out _mistMesh, out _mistRenderer, out _mistVerts, out _mistUvs, out _mistColors, out _mistTris);

            var rng = new System.Random(10823);
            float Next(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

            _leaves = new DriftingParticle[LeafCount];
            for (int i = 0; i < LeafCount; i++)
            {
                bool witheredLeaf = i % 3 == 0;
                _leaves[i] = new DriftingParticle
                {
                    Offset = new Vector3(Next(-BoxExtentX, BoxExtentX), Next(0.25f, BoxExtentY), Next(-BoxExtentZ, BoxExtentZ)),
                    Velocity = new Vector3(Next(0.45f, 1.15f), Next(-0.85f, -0.38f), Next(-0.55f, 0.35f)),
                    Size = witheredLeaf ? Next(0.085f, 0.135f) : Next(0.055f, 0.095f),
                    Phase = Next(0f, Mathf.PI * 2f),
                    SpinSpeed = Next(1.8f, 4.4f),
                    BaseColor = witheredLeaf
                        ? new Color(0.58f, 0.39f, 0.19f, 0.86f)
                        : new Color(0.24f, 0.36f, 0.25f, 0.82f)
                };
            }

            _mists = new DriftingParticle[MistCount];
            for (int i = 0; i < MistCount; i++)
            {
                bool wideWisp = i % 4 == 0;
                _mists[i] = new DriftingParticle
                {
                    Offset = new Vector3(Next(-BoxExtentX, BoxExtentX), Next(0.35f, 3.8f), Next(-BoxExtentZ, BoxExtentZ)),
                    Velocity = new Vector3(Next(0.12f, 0.36f), Next(-0.04f, 0.06f), Next(-0.14f, 0.18f)),
                    Size = wideWisp ? Next(0.55f, 1.05f) : Next(0.09f, 0.22f),
                    Phase = Next(0f, Mathf.PI * 2f),
                    SpinSpeed = Next(0.4f, 1.1f),
                    BaseColor = wideWisp
                        ? new Color(0.72f, 0.80f, 0.86f, 0.09f)
                        : new Color(0.86f, 0.88f, 0.84f, 0.26f)
                };
            }

            UpdateParticleMeshes(0f, 0f, _windStrength, _nightFactor);
        }

        private void InitBatch(string batchName, int count, Material mat,
            out Mesh mesh, out MeshRenderer meshRenderer,
            out Vector3[] verts, out Vector2[] uvs, out Color32[] colors, out int[] tris)
        {
            Transform existing = transform.Find(batchName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(batchName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var col = go.GetComponent<Collider>();
            if (col != null) DestroySafe(col);

            var filter = go.GetComponent<MeshFilter>();
            if (filter == null) filter = go.AddComponent<MeshFilter>();
            meshRenderer = go.GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = go.AddComponent<MeshRenderer>();

            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            verts = new Vector3[count * 4];
            uvs = new Vector2[count * 4];
            colors = new Color32[count * 4];
            tris = new int[count * 6];

            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);

                int idx = i * 6;
                tris[idx + 0] = v + 0;
                tris[idx + 1] = v + 2;
                tris[idx + 2] = v + 1;
                tris[idx + 3] = v + 0;
                tris[idx + 4] = v + 3;
                tris[idx + 5] = v + 2;
            }

            mesh = new Mesh { name = batchName + "_Mesh" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, 2f, 26f), new Vector3(90f, 30f, 90f));
            filter.sharedMesh = mesh;
        }

        private void UpdateParticleMeshes(float dt, float t, float wind, float night)
        {
            if (_leaves == null || _mists == null) return;

            Vector3 anchor = _focusTarget != null
                ? new Vector3(Mathf.Clamp(_focusTarget.position.x, -10f, 10f), 0f, Mathf.Clamp(_focusTarget.position.z, 0f, 52f))
                : new Vector3(0f, 0f, 20f);

            Vector3 camRight = _viewCamera != null ? _viewCamera.transform.right : Vector3.right;
            Vector3 camUp = _viewCamera != null ? _viewCamera.transform.up : Vector3.up;

            Color duskLeafTint = new Color(1.00f, 0.88f, 0.72f, 1f);
            Color moonLeafTint = new Color(0.66f, 0.78f, 0.92f, 0.92f);
            Color leafLight = Color.Lerp(duskLeafTint, moonLeafTint, night);

            for (int i = 0; i < _leaves.Length; i++)
            {
                var p = _leaves[i];
                Vector3 sway = new Vector3(
                    Mathf.Sin(t * 1.9f + p.Phase) * 0.45f * (0.5f + wind),
                    0f,
                    Mathf.Cos(t * 1.4f + p.Phase * 1.3f) * 0.35f);
                p.Offset += (new Vector3(p.Velocity.x * (0.55f + wind), p.Velocity.y, p.Velocity.z) + sway) * dt;
                p.Offset.x = WrapSigned(p.Offset.x, BoxExtentX);
                p.Offset.z = WrapSigned(p.Offset.z, BoxExtentZ);
                if (p.Offset.y < 0.08f) p.Offset.y += BoxExtentY;
                _leaves[i] = p;

                Vector3 worldPos = anchor + p.Offset;
                Vector3 localCenter = transform.InverseTransformPoint(worldPos);
                float angle = t * p.SpinSpeed + p.Phase;
                Quaternion spin = Quaternion.Euler(angle * 48f, angle * 37f, angle * 62f);
                Vector3 rx = (spin * Vector3.right) * p.Size;
                Vector3 ry = (spin * Vector3.up) * (p.Size * 0.38f);

                int v = i * 4;
                _leafVerts[v + 0] = localCenter - rx - ry;
                _leafVerts[v + 1] = localCenter + rx - ry;
                _leafVerts[v + 2] = localCenter + rx + ry;
                _leafVerts[v + 3] = localCenter - rx + ry;

                float groundFade = Mathf.Clamp01((p.Offset.y - 0.08f) / 0.55f);
                Color c = p.BaseColor * leafLight;
                c.a *= groundFade;
                Color32 c32 = c;
                _leafColors[v + 0] = _leafColors[v + 1] = _leafColors[v + 2] = _leafColors[v + 3] = c32;
            }

            _leafMesh.vertices = _leafVerts;
            _leafMesh.colors32 = _leafColors;

            Color duskMistTint = new Color(0.96f, 0.80f, 0.60f, 0.85f);
            Color nightMistTint = new Color(0.54f, 0.74f, 0.88f, 1.05f);
            Color mistLight = Color.Lerp(duskMistTint, nightMistTint, night);

            for (int i = 0; i < _mists.Length; i++)
            {
                var m = _mists[i];
                m.Offset += new Vector3(
                    m.Velocity.x * (0.4f + wind * 0.6f) + Mathf.Sin(t * 0.55f + m.Phase) * 0.08f,
                    Mathf.Sin(t * 0.72f + m.Phase) * 0.04f,
                    m.Velocity.z) * dt;
                m.Offset.x = WrapSigned(m.Offset.x, BoxExtentX);
                m.Offset.z = WrapSigned(m.Offset.z, BoxExtentZ);
                m.Offset.y = Mathf.Clamp(m.Offset.y, 0.25f, 4.2f);
                _mists[i] = m;

                Vector3 localCenter = transform.InverseTransformPoint(anchor + m.Offset);
                Vector3 rx = camRight * m.Size;
                Vector3 ry = camUp * (m.Size * 0.72f);

                int v = i * 4;
                _mistVerts[v + 0] = localCenter - rx - ry;
                _mistVerts[v + 1] = localCenter + rx - ry;
                _mistVerts[v + 2] = localCenter + rx + ry;
                _mistVerts[v + 3] = localCenter - rx + ry;

                float pulse = 0.65f + 0.35f * Mathf.Sin(t * m.SpinSpeed + m.Phase);
                Color c = m.BaseColor * mistLight;
                c.a *= pulse;
                Color32 c32 = c;
                _mistColors[v + 0] = _mistColors[v + 1] = _mistColors[v + 2] = _mistColors[v + 3] = c32;
            }

            _mistMesh.vertices = _mistVerts;
            _mistMesh.colors32 = _mistColors;
        }

        private static float WrapSigned(float value, float halfExtent)
        {
            float span = halfExtent * 2f;
            while (value > halfExtent) value -= span;
            while (value < -halfExtent) value += span;
            return value;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
#endif
