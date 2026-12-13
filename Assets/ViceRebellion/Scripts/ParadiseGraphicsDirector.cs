using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceRebellion
{
    public class ParadiseGraphicsDirector : MonoBehaviour
    {
        public static ParadiseGraphicsDirector Instance { get; private set; }

        [Header("Wired by ViceSceneBuilder")]
        public Volume peacefulVolume;
        public Volume portraitDofVolume;
        public Light sunsetSun;
        public GameObject peacefulPropsRoot;
        public GameObject paradiseCitizensRoot;
        public Transform seagullsRoot;
        public Material wetAsphaltMat;
        public Renderer wetRoadRenderer;
        public Material combatWetRoadMat;
        public Material peacefulWetRoadMat;
        public Light portraitBounceLight;
        public Transform boutiqueFocus;

        public bool IsPeacefulUltra { get; private set; }

        private readonly List<GameObject> _hiddenCombatProps = new List<GameObject>();

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (peacefulVolume != null) peacefulVolume.weight = 0f;
            if (portraitDofVolume != null) portraitDofVolume.weight = 0f;
            if (peacefulPropsRoot != null) peacefulPropsRoot.SetActive(false);
            if (paradiseCitizensRoot != null) paradiseCitizensRoot.SetActive(false);
            if (portraitBounceLight != null) portraitBounceLight.enabled = false;
        }

        public void SetPeacefulUltra(bool enabled)
        {
            IsPeacefulUltra = enabled;

            if (peacefulVolume != null)
                peacefulVolume.weight = enabled ? 1f : 0f;

            if (peacefulPropsRoot != null)
                peacefulPropsRoot.SetActive(enabled);

            if (paradiseCitizensRoot != null)
                paradiseCitizensRoot.SetActive(enabled);

            // Toggle legacy combat pedestrians cleanly between modes; keep roadside pickup ladies active in both Peaceful cruising and Combat Sandbox
            foreach (var ped in FindObjectsByType<PedestrianPanicAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ped != null) ped.gameObject.SetActive(!enabled);
            }
            foreach (var lady in FindObjectsByType<RoadsidePickupNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (lady != null) lady.gameObject.SetActive(true);
            }

            // Restore previously hidden combat obstacles before re-evaluating peaceful framing
            for (int i = 0; i < _hiddenCombatProps.Count; i++)
            {
                if (_hiddenCombatProps[i] != null)
                    _hiddenCombatProps[i].SetActive(true);
            }
            _hiddenCombatProps.Clear();

            if (enabled)
            {
                WantedDirector.Instance?.ResetForPlayerRespawn();
                foreach (var pk in FindObjectsByType<PickupItem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (pk != null && pk.gameObject.activeSelf)
                    {
                        pk.gameObject.SetActive(false);
                        _hiddenCombatProps.Add(pk.gameObject);
                    }
                }
                foreach (var dv in FindObjectsByType<DestructibleVehicle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (dv != null && dv.IsExploded && dv.gameObject.activeSelf)
                    {
                        dv.gameObject.SetActive(false);
                        _hiddenCombatProps.Add(dv.gameObject);
                    }
                }
                foreach (var ds in FindObjectsByType<DestructibleSign>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (ds == null || !ds.gameObject.activeSelf) continue;
                    Vector3 pos = ds.transform.position;
                    if (pos.x < 9.0f && pos.x > -12.0f && pos.z > 8.0f && pos.z < 26.0f)
                    {
                        ds.gameObject.SetActive(false);
                        _hiddenCombatProps.Add(ds.gameObject);
                    }
                }
                foreach (var dp in FindObjectsByType<DestructibleProp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (dp == null || !dp.gameObject.activeSelf) continue;
                    Vector3 pos = dp.transform.position;
                    if (pos.x < 9.0f && pos.x > -12.0f && pos.z > 8.0f && pos.z < 26.0f)
                    {
                        dp.gameObject.SetActive(false);
                        _hiddenCombatProps.Add(dp.gameObject);
                    }
                }
                foreach (var tf in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (tf == null || !tf.gameObject.activeSelf) continue;
                    string n = tf.gameObject.name;
                    if (n.StartsWith("BloodPoolDecal") || n.StartsWith("BloodMist") || n.StartsWith("ExploScorch") ||
                        n.StartsWith("BrassCasing") || n.StartsWith("Bullet") || n.StartsWith("SodaCan") ||
                        n.StartsWith("FireSmoke") || n.StartsWith("Explosion") || n.StartsWith("Wreck"))
                    {
                        Destroy(tf.gameObject);
                        continue;
                    }
                    bool hideBarrier = n.StartsWith("StreetCoverBarrier_");
                    bool hideRamp = n.StartsWith("RampSeg_") || n.Contains("Timber") || n.Contains("Trestle") || n.StartsWith("Stripe") || n.Contains("Deck paint") || n.Contains("Racing stripe") || n.Contains("RampArrow");
                    bool hideDoorLamp = n.Contains("MiamiStreetLamp") && tf.position.x > 5.5f && tf.position.z > 12.5f && tf.position.z < 19.0f;
                    bool hideMedian = n.StartsWith("Median");
                    if (hideBarrier || hideRamp || hideDoorLamp || hideMedian)
                    {
                        tf.gameObject.SetActive(false);
                        _hiddenCombatProps.Add(tf.gameObject);
                    }
                }
            }

            if (sunsetSun != null)
            {
                if (enabled)
                {
                    // Warm golden-hour sun positioned over western Atlantic (-360, 52, 12) shining East (+X) through motel doorway
                    sunsetSun.transform.rotation = Quaternion.Euler(10.5f, 92f, 0f);
                    sunsetSun.color = new Color(1.0f, 0.72f, 0.44f);
                    sunsetSun.intensity = 4.10f;
                    sunsetSun.shadowStrength = 0.88f;
                }
                else
                {
                    sunsetSun.transform.rotation = Quaternion.Euler(19f, -68f, 0f);
                    sunsetSun.color = new Color(1.0f, 0.74f, 0.48f);
                    sunsetSun.intensity = 2.85f;
                    sunsetSun.shadowStrength = 0.92f;
                }
            }

            if (enabled)
            {
                RenderSettings.fogColor = new Color(0.98f, 0.68f, 0.46f);
                RenderSettings.fogDensity = 0.0022f;
                RenderSettings.ambientIntensity = 1.22f;
            }
            else
            {
                RenderSettings.fogColor = new Color(0.95f, 0.56f, 0.34f);
                RenderSettings.fogDensity = 0.0042f;
                RenderSettings.ambientIntensity = 1.05f;
            }

            if (wetRoadRenderer != null)
            {
                if (enabled && peacefulWetRoadMat != null)
                    wetRoadRenderer.sharedMaterial = peacefulWetRoadMat;
                else if (combatWetRoadMat != null)
                    wetRoadRenderer.sharedMaterial = combatWetRoadMat;
            }

            if (wetAsphaltMat != null)
            {
                if (enabled)
                {
                    wetAsphaltMat.SetFloat("_Wetness", 0.42f);
                    wetAsphaltMat.SetFloat("_RainSpeed", 0.25f);
                    wetAsphaltMat.SetFloat("_SkyReflectBoost", 1.48f);
                }
                else
                {
                    wetAsphaltMat.SetFloat("_Wetness", 0.88f);
                    wetAsphaltMat.SetFloat("_RainSpeed", 2.6f);
                    wetAsphaltMat.SetFloat("_SkyReflectBoost", 1.0f);
                }
            }

            foreach (var rp in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (rp != null && rp.mode == ReflectionProbeMode.Realtime)
                    rp.RenderProbe();
            }

            if (!enabled)
                SetPortraitDepthOfField(false);
            else
                ParadiseChatSystem.Instance?.WarmupOllama();
        }

        public void SetPortraitDepthOfField(bool enabled, float focusDistance = 1.15f)
        {
            if (portraitBounceLight != null)
                portraitBounceLight.enabled = enabled;

            if (portraitDofVolume != null)
            {
                portraitDofVolume.weight = enabled ? 1f : 0f;
                if (enabled && portraitDofVolume.profile != null && portraitDofVolume.profile.TryGet<DepthOfField>(out var pDof))
                {
                    pDof.active = true;
                    pDof.mode.Override(DepthOfFieldMode.Gaussian);
                    pDof.gaussianStart.Override(Mathf.Max(1.8f, focusDistance + 0.85f));
                    pDof.gaussianEnd.Override(Mathf.Max(5.8f, focusDistance + 4.8f));
                    pDof.gaussianMaxRadius.Override(1.5f);
                    pDof.highQualitySampling.Override(true);
                }
            }
        }

        private void Update()
        {
            if (!IsPeacefulUltra || seagullsRoot == null) return;

            float t = Time.time;
            for (int i = 0; i < seagullsRoot.childCount; i++)
            {
                var g = seagullsRoot.GetChild(i);
                float spd = 0.24f + (i % 3) * 0.07f;
                float ang = t * spd + i * 0.92f;
                float cx = -15f - (i % 4) * 4.5f;
                float cz = 6f + (i / 2) * 7.5f;
                float rx = 7.5f + (i % 3) * 2.5f;
                float rz = 12f + (i % 2) * 4f;
                Vector3 pos = new Vector3(cx + Mathf.Cos(ang) * rx, 8.2f + (i % 3) * 1.4f + Mathf.Sin(t * 1.3f + i) * 0.45f, cz + Mathf.Sin(ang) * rz);
                Vector3 nextPos = new Vector3(cx + Mathf.Cos(ang + 0.05f) * rx, pos.y, cz + Mathf.Sin(ang + 0.05f) * rz);
                g.position = pos;
                Vector3 fwd = nextPos - pos;
                if (fwd.sqrMagnitude > 0.0001f)
                    g.rotation = Quaternion.LookRotation(fwd.normalized) * Quaternion.Euler(0f, 0f, Mathf.Sin(ang) * 14f);

                // Gentle wingbeat on child wings 0 & 1
                if (g.childCount >= 2)
                {
                    float flap = Mathf.Sin(t * 7.5f + i * 1.7f) * 22f;
                    g.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, flap);
                    g.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, -flap);
                }
            }
        }
    }
}
