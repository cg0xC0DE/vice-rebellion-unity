using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceRebellion.Editor
{
    public static class ViceSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/ViceMiamiUltra.unity";
        private const string VolumePath = "Assets/ViceRebellion/ViceUltraVolume.asset";
        private const string PeacefulVolumePath = "Assets/ViceRebellion/VicePeacefulVolume.asset";
        private const string PortraitVolumePath = "Assets/ViceRebellion/VicePortraitDofVolume.asset";
        private static readonly Vector3 HOME = new Vector3(14.5f, 0.14f, 16.56f);
        private static Light _sSunLight;
        private static Material _sWetAsphaltMat;
        private static Renderer _sWetRoadRenderer;
        private static Material _sPeacefulWetRoadMat;

        [MenuItem("ViceRebellion/Build Ultra Scene & Configure Pipeline")]
        public static string BuildAll()
        {
            EditorUtility.audioMasterMute = true;
            ConfigurePlayerAndGraphics();
            ConfigureUrpUltra();
            BuildResourcesMaterialVault();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLightingAndSky();
            var templatesRoot = new GameObject("_Templates");
            templatesRoot.SetActive(false);

            var audioMgr = BuildAudioAndDirector(templatesRoot);
            var destructiblesGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/city_destructibles.glb");
            var beach = BuildWorldAndProps(destructiblesGlb, templatesRoot);
            var motelSuite = BuildMotelSuite();
            BuildPlayerAndCharacters(motelSuite, templatesRoot);
            BuildPeacefulParadiseElements(beach, _sSunLight, _sWetAsphaltMat);
            BakeNavigationMesh();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return "BUILT_OK scene=" + ScenePath + " audio=" + (audioMgr != null);
        }

        private static void ConfigurePlayerAndGraphics()
        {
            PlayerSettings.companyName = "ViceRebellionStudio";
            PlayerSettings.productName = "ViceRebellionUnity";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 2560;
            PlayerSettings.defaultScreenHeight = 1440;
            try { PlayerSettings.SplashScreen.show = false; } catch { }
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            // Ensure activeInputHandler = 2 (Both) in ProjectSettings if needed
            string psPath = Path.Combine(Directory.GetCurrentDirectory(), "ProjectSettings", "ProjectSettings.asset");
            if (File.Exists(psPath))
            {
                string txt = File.ReadAllText(psPath);
                if (txt.Contains("activeInputHandler: 1"))
                {
                    File.WriteAllText(psPath, txt.Replace("activeInputHandler: 1", "activeInputHandler: 2"));
                }
            }
        }

        private static void ConfigureUrpUltra()
        {
            var rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rpAsset != null)
            {
                var so = new SerializedObject(rpAsset);
                SetInt(so, "m_MainLightShadowmapResolution", 4096);
                SetInt(so, "m_AdditionalLightsShadowmapResolution", 1024);
                SetFloat(so, "m_ShadowDistance", 120f);
                SetInt(so, "m_ShadowCascadeCount", 4);
                SetInt(so, "m_SoftShadowQuality", 2);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetBool(so, "m_SupportsHDR", true);
                SetInt(so, "m_HDRColorBufferPrecision", 0);
                SetInt(so, "m_MSAA", 1);
                SetBool(so, "m_UseSRPBatcher", true);
                SetInt(so, "m_GPUResidentDrawerMode", 0);
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
                SetInt(so, "m_LocalShadowsSupported", 0);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rpAsset);
            }

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rendererData != null)
            {
                EnsureRendererFeature<ScreenSpaceReflectionRendererFeature>(rendererData);
                EnsureRendererFeature<ScreenSpaceAmbientOcclusion>(rendererData);
                EnsureRendererFeature<DecalRendererFeature>(rendererData);
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f == null) continue;
                    // Enable SSR & SSAO renderer features; per-mode Volume overrides keep Combat ultra-fast & Peaceful RTX-maxed!
                    f.SetActive(true);
                }
                EditorUtility.SetDirty(rendererData);
            }
        }

        private static void BuildResourcesMaterialVault()
        {
            const string dir = "Assets/ViceRebellion/Resources/ViceMaterials";
            Directory.CreateDirectory(dir);
            SaveVaultMat(dir + "/Mat_ParticlesAdd.mat", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.8f, 0.35f, 1f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            });
            SaveVaultMat(dir + "/Mat_ParticlesSmoke.mat", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.24f, 0.24f, 0.26f, 0.72f));
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            });
            SaveVaultMat(dir + "/Mat_URPUnlit.mat", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f, 0.92f));
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            });
            SaveVaultMat(dir + "/Mat_URPLit.mat", "Universal Render Pipeline/Lit", null);
            SaveVaultMat(dir + "/Mat_VolumetricBeam.mat", "ViceRebellion/VolumetricBeam", m =>
            {
                m.SetColor("_BeamColor", new Color(0.75f, 0.90f, 1f, 0.30f));
            });
        }

        private static void SaveVaultMat(string assetPath, string shaderName, Action<Material> setup)
        {
            Shader sh = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                existing.shader = sh;
                setup?.Invoke(existing);
                EditorUtility.SetDirty(existing);
                return;
            }
            var mat = new Material(sh);
            setup?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        private static void EnsureRendererFeature<T>(UniversalRendererData data) where T : ScriptableRendererFeature
        {
            foreach (var f in data.rendererFeatures)
                if (f is T) return;
            var feat = ScriptableObject.CreateInstance<T>();
            feat.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(feat, data);
            data.rendererFeatures.Add(feat);
            var so = new SerializedObject(data);
            so.Update();
            EditorUtility.SetDirty(feat);
        }

        private static VolumeProfile CreateUltraVolumeProfile()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            if (File.Exists(VolumePath)) AssetDatabase.DeleteAsset(VolumePath);
            AssetDatabase.CreateAsset(prof, VolumePath);

            var tm = prof.Add<Tonemapping>(true);
            foreach (TonemappingMode m in Enum.GetValues(typeof(TonemappingMode)))
            {
                if (m.ToString().Equals("AgX", StringComparison.OrdinalIgnoreCase))
                {
                    tm.mode.Override(m);
                    break;
                }
            }
            if (tm.mode.value == TonemappingMode.None) tm.mode.Override(TonemappingMode.ACES);

            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.28f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);
            bloom.highQualityFiltering.Override(false);

            var flare = prof.Add<ScreenSpaceLensFlare>(true);
            flare.intensity.Override(0.0f);
            flare.streaksIntensity.Override(0.0f);

            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.08f);
            ca.contrast.Override(14f);
            ca.saturation.Override(18f);

            var st = prof.Add<SplitToning>(true);
            st.highlights.Override(new Color(1.0f, 0.72f, 0.48f));
            st.shadows.Override(new Color(0.32f, 0.44f, 0.62f));
            st.balance.Override(-12f);

            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.10f);
            vig.smoothness.Override(0.42f);

            var ssr = prof.Add<ScreenSpaceReflectionVolumeSettings>(true);
            ssr.active = true;
            ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);

            var ao = prof.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ao.active = true;
            ao.intensity = 0f;

            SaveVolumeProfileAssets(prof);
            return prof;
        }

        private static VolumeProfile CreatePeacefulParadiseVolumeProfile()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            if (File.Exists(PeacefulVolumePath)) AssetDatabase.DeleteAsset(PeacefulVolumePath);
            AssetDatabase.CreateAsset(prof, PeacefulVolumePath);

            var tm = prof.Add<Tonemapping>(true);
            foreach (TonemappingMode m in Enum.GetValues(typeof(TonemappingMode)))
            {
                if (m.ToString().Equals("AgX", StringComparison.OrdinalIgnoreCase))
                {
                    tm.mode.Override(m);
                    break;
                }
            }
            if (tm.mode.value == TonemappingMode.None) tm.mode.Override(TonemappingMode.ACES);

            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.24f);
            bloom.threshold.Override(1.30f);
            bloom.scatter.Override(0.70f);
            bloom.highQualityFiltering.Override(true);

            var flare = prof.Add<ScreenSpaceLensFlare>(true);
            flare.intensity.Override(0.08f);
            flare.streaksIntensity.Override(0.05f);

            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.14f);
            ca.contrast.Override(16f);
            ca.saturation.Override(22f);

            var st = prof.Add<SplitToning>(true);
            st.highlights.Override(new Color(1.0f, 0.72f, 0.42f));
            st.shadows.Override(new Color(0.24f, 0.38f, 0.58f));
            st.balance.Override(-14f);

            var ssr = prof.Add<ScreenSpaceReflectionVolumeSettings>(true);
            ssr.active = true;
            ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesAndTransparents);
            ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Full);
            ssr.marchingMethod.Override(ScreenSpaceReflectionVolumeSettings.MarchingMethod.Hierarchical);
            ssr.roughnessFilter.Override(ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.GaussianBlur);
            ssr.reflectionStrength.Override(1.0f);
            ssr.maxRaySteps.Override(64);
            ssr.reflectSky.Override(true);
            ssr.temporalFiltering.Override(true);

            var ao = prof.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ao.active = true;
            ao.mode = ScreenSpaceAmbientOcclusionMode.GTAO;
            ao.quality = ScreenSpaceAmbientOcclusionQuality.High;
            ao.intensity = 0.82f;
            ao.radius = 0.32f;

            SaveVolumeProfileAssets(prof);
            return prof;
        }

        private static VolumeProfile CreatePortraitDofVolumeProfile()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            if (File.Exists(PortraitVolumePath)) AssetDatabase.DeleteAsset(PortraitVolumePath);
            AssetDatabase.CreateAsset(prof, PortraitVolumePath);

            var dof = prof.Add<DepthOfField>(true);
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(2.1f);
            dof.gaussianEnd.Override(6.2f);
            dof.gaussianMaxRadius.Override(1.5f);
            dof.highQualitySampling.Override(true);

            SaveVolumeProfileAssets(prof);
            return prof;
        }

        private static void SaveVolumeProfileAssets(VolumeProfile prof)
        {
            if (prof == null) return;
            foreach (var c in prof.components)
            {
                if (c == null) continue;
                c.hideFlags = HideFlags.HideInHierarchy;
                if (!AssetDatabase.Contains(c))
                    AssetDatabase.AddObjectToAsset(c, prof);
            }
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
        }

        private static void BuildLightingAndSky()
        {
            // Sunset HDRI Skybox Material
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ViceRebellion/Textures/belfast_sunset_puresky_4k.hdr");
            if (hdr != null)
            {
                var sh = Shader.Find("Skybox/Panoramic");
                if (sh != null)
                {
                    var skyMat = new Material(sh);
                    skyMat.SetTexture("_MainTex", hdr);
                    skyMat.SetFloat("_Exposure", 0.95f);
                    skyMat.SetFloat("_Rotation", 135f);
                    AssetDatabase.CreateAsset(skyMat, "Assets/ViceRebellion/ViceSunsetSkybox.mat");
                    RenderSettings.skybox = skyMat;
                }
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.95f, 0.56f, 0.34f);
            RenderSettings.fogDensity = 0.0042f;

            // Golden Sunset Sun
            var sunGo = new GameObject("SunsetSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.74f, 0.48f);
            sun.intensity = 2.85f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sunGo.transform.rotation = Quaternion.Euler(19f, -68f, 0f);
            _sSunLight = sun;

            // Global Volume
            var volGo = new GameObject("ViceUltraVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = CreateUltraVolumeProfile();

            // Coast ReflectionProbe
            var rpGo = new GameObject("CoastReflectionProbe");
            rpGo.transform.position = new Vector3(-2f, 8f, 0f);
            var rp = rpGo.AddComponent<ReflectionProbe>();
            rp.size = new Vector3(72f, 26f, 360f);
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.boxProjection = true;
            rp.intensity = 1.1f;
        }

        private static ViceAudioManager BuildAudioAndDirector(GameObject templatesRoot)
        {
            var sysGo = new GameObject("_ViceSystems");
            var audio = sysGo.AddComponent<ViceAudioManager>();

            AudioClip LoadClip(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ViceRebellion/Audio/" + rel);

            audio.doorKick = LoadClip("Legacy/Stage1/door_kick.wav");
            audio.laundryCrash = LoadClip("Legacy/Stage1/laundry_crash.wav");
            audio.glassShatter = LoadClip("Legacy/Stage1/glass_shatter.wav");
            audio.explosionBoom = LoadClip("Legacy/Stage1/explosion_boom.wav");
            audio.handcuffClick = LoadClip("Legacy/V2/handcuff_click.wav");
            audio.minigunFire = LoadClip("Legacy/V2/minigun_fire.wav");
            audio.minigunSpin = LoadClip("Legacy/V2/minigun_spin.wav");
            audio.carbineShot = LoadClip("Legacy/Stage1/carbine_shot.wav");
            audio.droneHoverLoop = LoadClip("Legacy/Stage1/drone_hover_loop.wav");
            audio.droneCrash = LoadClip("Legacy/Stage1/drone_crash.wav");
            audio.swatSirenLoop = LoadClip("Legacy/V2/swat_siren_loop.wav");
            audio.oceanWavesLoop = LoadClip("Legacy/Stage1/ocean_waves_loop.wav");
            audio.v8EngineLoop = LoadClip("Legacy/Stage1/v8_engine_loop.wav");
            audio.footstepsWood = new[]
            {
                LoadClip("Legacy/Stage1/footstep_wood_01.wav"),
                LoadClip("Legacy/Stage1/footstep_wood_02.wav"),
                LoadClip("Legacy/Stage1/footstep_wood_03.wav"),
                LoadClip("Legacy/Stage1/footstep_wood_04.wav")
            };
            audio.footstepsStreet = new[]
            {
                LoadClip("Legacy/Stage1/footstep_street_01.wav"),
                LoadClip("Legacy/Stage1/footstep_street_02.wav"),
                LoadClip("Legacy/Stage1/footstep_street_03.wav"),
                LoadClip("Legacy/Stage1/footstep_street_04.wav")
            };

            audio.voTrevorIntro = LoadClip("Legacy/V2/vo_trevor_intro.wav");
            audio.voTrevorFlip = LoadClip("Legacy/V2/vo_trevor_flip.wav");
            audio.voTrevorRage = LoadClip("Legacy/V2/vo_trevor_rage.wav");
            audio.voTrevorMinigun = LoadClip("Legacy/V2/vo_trevor_minigun.wav");
            audio.voTrevorSwat = LoadClip("Legacy/V2/vo_trevor_swat.wav");
            audio.voTrevorStunt = LoadClip("Legacy/V2/vo_trevor_stunt.wav");
            audio.voWifeNag01 = LoadClip("V3/vo_sol_buy_clothes.wav");
            audio.voWife911 = LoadClip("Legacy/V2/vo_wife_911.wav");
            audio.voSolPeacefulOk = LoadClip("V3/vo_sol_peaceful_ok.wav");
            audio.voTrevorSunsetWow = LoadClip("V3/vo_trevor_sunset_wow.wav");
            audio.voCopFreeze = LoadClip("Legacy/V2/vo_cop_freeze.wav");
            audio.voCopCuff = LoadClip("Legacy/V2/vo_cop_cuff.wav");
            audio.voSwatDeploy = LoadClip("Legacy/V2/vo_swat_deploy.wav");
            audio.voSwatDown = LoadClip("Legacy/V2/vo_swat_down.wav");

            audio.screamFemale01 = LoadClip("V3/scream_female_01.wav");
            audio.screamFemale02 = LoadClip("V3/scream_female_02.wav");
            audio.screamMale01 = LoadClip("V3/scream_male_01.wav");
            audio.crowdPanicLoop = LoadClip("V3/crowd_panic_loop.wav");
            audio.voCrowdCrazy = LoadClip("V3/vo_crowd_crazy.wav");
            audio.voCrowdPolice = LoadClip("V3/vo_crowd_police.wav");
            audio.voCrowdMinigun = LoadClip("V3/vo_crowd_minigun.wav");
            audio.voCrowdCarBoom = LoadClip("V3/vo_crowd_car_boom.wav");
            audio.voCrowdChopper = LoadClip("V3/vo_crowd_chopper.wav");
            audio.glassShatterV3 = LoadClip("V3/glass_shatter_01.wav");
            audio.carExplosionHeavy = LoadClip("V3/car_explosion_heavy.wav");
            audio.neonSparkZap = LoadClip("V3/neon_spark_zap.wav");
            audio.hydrantWaterGeyser = LoadClip("V3/hydrant_water_geyser.wav");
            audio.heliRotorLoop = LoadClip("V3/heli_rotor_loop.wav");
            audio.heliAutocannonBurst = LoadClip("V3/heli_autocannon_burst.wav");
            audio.heliCrashAlarm = LoadClip("V3/heli_crash_alarm.wav");
            audio.heartbeatNearDeathLoop = LoadClip("V3/heartbeat_neardeath_loop.wav");
            audio.wastedImpactDrop = LoadClip("V3/wasted_impact_drop.wav");
            audio.pickupMedkitArmor = LoadClip("V3/pickup_medkit_armor.wav");
            audio.voTrevorWipeout = LoadClip("V3/vo_trevor_wipeout.wav");
            audio.voPoliceChopperRadio = LoadClip("V3/vo_police_chopper_radio.wav");

            sysGo.AddComponent<CrowdPanicManager>();
            sysGo.AddComponent<ViceHUD>();
            sysGo.AddComponent<ViceAutomatedQA>();

            var wd = sysGo.AddComponent<WantedDirector>();
            wd.copPrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_cop.glb", "Tmpl_Cop", templatesRoot);
            wd.swatPrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_swat.glb", "Tmpl_Swat", templatesRoot);
            wd.dronePrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_compliance_drone.glb", "Tmpl_Drone", templatesRoot);
            wd.cruiserPrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_police_cruiser.glb", "Tmpl_Cruiser", templatesRoot);
            wd.swatVanPrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_swat_van.glb", "Tmpl_SwatVan", templatesRoot);
            wd.heliPrefab = InstantiateTemplate("Assets/ViceRebellion/Models/hero_police_heli.glb", "Tmpl_Heli", templatesRoot);

            AddBoxColliderToTemplate(wd.cruiserPrefab, new Vector3(0, 0.78f, 0), new Vector3(2.05f, 1.50f, 5.05f));
            AddBoxColliderToTemplate(wd.swatVanPrefab, new Vector3(0, 1.45f, 0), new Vector3(2.40f, 2.85f, 5.20f));
            if (wd.cruiserPrefab != null)
            {
                var obs = wd.cruiserPrefab.AddComponent<NavMeshObstacle>();
                obs.center = new Vector3(0, 0.78f, 0); obs.size = new Vector3(2.25f, 1.6f, 5.25f);
            }
            if (wd.swatVanPrefab != null)
            {
                var obs = wd.swatVanPrefab.AddComponent<NavMeshObstacle>();
                obs.center = new Vector3(0, 1.45f, 0); obs.size = new Vector3(2.60f, 2.9f, 5.40f);
            }
            return audio;
        }

        private static GameObject InstantiateTemplate(string assetPath, string name, GameObject parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (src == null) return null;
            var inst = UnityEngine.Object.Instantiate(src);
            inst.name = name;
            inst.transform.SetParent(parent.transform, false);
            return inst;
        }

        private static void AddBoxColliderToTemplate(GameObject go, Vector3 center, Vector3 size)
        {
            if (go == null) return;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        private static GameObject BuildWorldAndProps(GameObject destructiblesGlb, GameObject templatesRoot)
        {
            var odAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/vice_ocean_drive.glb");
            var beach = UnityEngine.Object.Instantiate(odAsset);
            beach.name = "ViceOceanDrive";

            // Apply custom RTX HLSL shaders & fix foliage transparency
            var oceanMat = new Material(Shader.Find("ViceRebellion/MiamiOcean"));
            var wetAsphaltMat = new Material(Shader.Find("ViceRebellion/WetAsphalt"));
            _sWetAsphaltMat = wetAsphaltMat;
            AssetDatabase.CreateAsset(oceanMat, "Assets/ViceRebellion/ViceOceanMat.mat");
            AssetDatabase.CreateAsset(wetAsphaltMat, "Assets/ViceRebellion/ViceWetAsphaltMat.mat");

            foreach (var r in beach.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Atlantic" || n == "Swash")
                    r.sharedMaterial = oceanMat;
                else if (n.Contains("Foam lace"))
                    r.gameObject.SetActive(false);
                else if (n.Contains("Road") || n.Contains("Asphalt") || n.Contains("Ocean Drive"))
                    r.sharedMaterial = wetAsphaltMat;
                else
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m != null && m.HasProperty("_BaseColor"))
                        {
                            Color bc = m.GetColor("_BaseColor");
                            if (bc.a > 1.05f || n.Contains("Cocos"))
                            {
                                m.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.78f, 1f));
                                if (m.HasProperty("_AlphaClip")) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.24f); m.EnableKeyword("_ALPHATEST_ON"); }
                                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
                            }
                        }
                    }
                }
            }

            // Seamless far-west Atlantic horizon extension (non-overlapping beyond x=-365 so shoreline at -28 stays 100% intact!)
            var oceanExt = GameObject.CreatePrimitive(PrimitiveType.Quad);
            oceanExt.name = "AtlanticHorizon";
            oceanExt.transform.position = new Vector3(-565f, -0.09f, 0f);
            oceanExt.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            oceanExt.transform.localScale = new Vector3(400f, 1200f, 1f);
            oceanExt.GetComponent<Renderer>().sharedMaterial = oceanMat;

            var roadOverlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            roadOverlay.name = "OceanDriveWetRoad";
            roadOverlay.transform.position = new Vector3(-0.5f, 0.025f, 0f);
            roadOverlay.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            roadOverlay.transform.localScale = new Vector3(13.2f, 360f, 1f);
            _sWetRoadRenderer = roadOverlay.GetComponent<Renderer>();
            _sWetRoadRenderer.sharedMaterial = wetAsphaltMat;

            _sPeacefulWetRoadMat = CreatePeacefulWetAsphaltMaterial();

            // Ground & Ramp colliders so NavMesh, projectiles, cars, and ragdolls collide accurately!
            void AddSolidBox(string nm, Vector3 pos, Vector3 size, Vector3 rot = default)
            {
                var g = new GameObject(nm);
                g.transform.position = pos;
                g.transform.rotation = Quaternion.Euler(rot);
                var bc = g.AddComponent<BoxCollider>();
                bc.size = size;
                g.transform.SetParent(beach.transform, true);
            }
            AddSolidBox("GroundWalkRoad", new Vector3(-4f, -0.1f, 0f), new Vector3(44f, 0.25f, 372f));
            // Solid warm coastal concrete apron beneath Ocean Drive buildings & motel so zero grey void shows!
            var baseApron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseApron.name = "CoastalGroundApron";
            baseApron.transform.position = new Vector3(14f, -0.04f, 0f);
            baseApron.transform.localScale = new Vector3(58f, 0.08f, 380f);
            baseApron.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.68f, 0.58f, 0.48f) };
            baseApron.transform.SetParent(beach.transform, true);
            AddSolidBox("WestBuildingWalls", new Vector3(11.0f, 5f, -70f), new Vector3(0.8f, 10f, 195f));
            AddSolidBox("SouthBuildingWall", new Vector3(11.0f, 5f, 98f), new Vector3(0.8f, 10f, 145f));
            // Beach Stunt Ramp (mirrored to -X in Unity!)
            for (int i = 0; i < 16; i++)
            {
                float x = (i + 0.5f) / 16f;
                float h = 0.16f + 2.62f * x * x;
                float angDeg = Mathf.Rad2Deg * Mathf.Atan(0.655f * x);
                AddSolidBox("RampSeg_" + i, new Vector3(-9.96f - 8f * x, h - 0.08f, 3f), new Vector3(0.60f, 0.18f, 5.2f), new Vector3(0f, 0f, -angDeg));
            }

            // Wire 16 Street & Beach Visitors with AI Panic & NavMesh!
            var peds = new List<PedestrianPanicAI>();
            for (int i = 0; i < 16; i++)
            {
                var t = FindDescendantContains(beach.transform, $"Visitor_{i:D2}");
                if (t == null) continue;
                var ai = t.gameObject.GetComponent<PedestrianPanicAI>() ?? t.gameObject.AddComponent<PedestrianPanicAI>();
                ai.npcId = i;
                ai.initiallySeatedOrSunbathing = (i >= 12);
                peds.Add(ai);
            }
            UnityEngine.Object.FindFirstObjectByType<CrowdPanicManager>().RegisterPedestrians(peds);
            Debug.Log("[ViceSceneBuilder] Wired pedestrians count = " + peds.Count);

            // Wire parked vehicles as destructible explosion chains!
            foreach (string carName in new[] { "Coupe", "Wagon", "Mini", "Sedan" })
            {
                var ct = beach.transform.Find(carName);
                if (ct == null) continue;
                var bc = ct.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.65f, 0f);
                bc.size = new Vector3(1.92f, 1.32f, 4.4f);
                var dv = ct.gameObject.AddComponent<DestructibleVehicle>();
                dv.role = DestructibleVehicle.VehicleRole.ParkedCar;
                dv.maxHp = 240f;
            }

            // Wire street cafe carts, wet-floor signs, parasols, trash cans as physics DestructibleProps!
            foreach (var tf in beach.GetComponentsInChildren<Transform>(true))
            {
                string n = tf.gameObject.name;
                if (n.StartsWith("CoffeeCart_01") && !n.Contains("_") || n.StartsWith("WetFloorSign_01") || n.StartsWith("Parasol") || n.Contains("trash_can"))
                {
                    if (tf.GetComponent<Collider>() == null)
                    {
                        var bc = tf.gameObject.AddComponent<BoxCollider>();
                        bc.size = new Vector3(0.65f, 1.0f, 0.65f);
                        bc.center = new Vector3(0f, 0.5f, 0f);
                    }
                    if (tf.GetComponent<Rigidbody>() == null)
                    {
                        var rb = tf.gameObject.AddComponent<Rigidbody>();
                        rb.mass = 18f;
                        rb.isKinematic = true;
                    }
                    var dp = tf.gameObject.AddComponent<DestructibleProp>();
                    dp.kind = n.Contains("trash") ? DestructibleProp.PropKind.Metal : DestructibleProp.PropKind.General;
                }
            }

            // Extract & instantiate all 9 city_destructibles along Ocean Drive Sidewalk!
            if (destructiblesGlb != null)
            {
                var wd = UnityEngine.Object.FindFirstObjectByType<WantedDirector>();
                wd.medkitPrefab = ExtractCenteredProp(destructiblesGlb, "MedkitPickup", templatesRoot, false);
                wd.armorPrefab = ExtractCenteredProp(destructiblesGlb, "ArmorPickup", templatesRoot, false);

                // Hydrants along curb (+6.6x, including 4.2z next to NeonSign_Vice for clean framing!)
                foreach (float hz in new[] { 9.5f, 4.2f, -3.5f, -19f, -35f })
                {
                    var hyd = ExtractCenteredProp(destructiblesGlb, "FireHydrant", beach, true, new Vector3(6.6f, 0.14f, hz));
                    if (hyd != null)
                    {
                        var bc = hyd.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 0.45f, 0f); bc.size = new Vector3(0.45f, 0.90f, 0.45f);
                        hyd.AddComponent<FireHydrantProp>();
                    }
                }

                // Breakable Neon Signs (Vice & Motel) mounted along storefront line (+9.2x)
                var signV = ExtractCenteredProp(destructiblesGlb, "NeonSign_Vice", beach, true, new Vector3(9.4f, 0.14f, 2.5f));
                if (signV != null)
                {
                    signV.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    var bc = signV.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 1.8f, 0); bc.size = new Vector3(2.8f, 1.4f, 0.4f);
                    signV.AddComponent<DestructibleSign>();
                }
                var signM = ExtractCenteredProp(destructiblesGlb, "NeonSign_Motel", beach, true, new Vector3(9.4f, 0.14f, -11.5f));
                if (signM != null)
                {
                    signM.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    var bc = signM.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 2.2f, 0); bc.size = new Vector3(2.8f, 1.5f, 0.4f);
                    signM.AddComponent<DestructibleSign>();
                }

                // Coastal Art-Deco Breakable StreetLamps
                foreach (float lz in new[] { 14f, -1f, -17f, -32f })
                {
                    var lamp = ExtractCenteredProp(destructiblesGlb, "MiamiStreetLamp", beach, true, new Vector3(6.8f, 0.14f, lz));
                    if (lamp != null)
                    {
                        var upper = FindDescendantContains(lamp.transform, "LampUpper") ?? lamp.transform;
                        if (upper != null)
                        {
                            var bc = upper.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 2.1f, 0); bc.size = new Vector3(0.45f, 3.2f, 0.45f);
                            var ds = upper.gameObject.AddComponent<DestructibleSign>();
                            ds.isStreetLamp = true;
                        }
                    }
                }

                // Vending Machines, Mailboxes, Traffic Barriers along sidewalks
                foreach (float vz in new[] { 5.2f, -15.2f })
                {
                    var vm = ExtractCenteredProp(destructiblesGlb, "VendingMachine_Soda", beach, true, new Vector3(9.2f, 0.14f, vz));
                    if (vm != null)
                    {
                        vm.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                        var bc = vm.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.95f, 0); bc.size = new Vector3(1.05f, 1.9f, 0.85f);
                        var rb = vm.AddComponent<Rigidbody>(); rb.mass = 140f; rb.isKinematic = true;
                        var dp = vm.AddComponent<DestructibleProp>(); dp.kind = DestructibleProp.PropKind.VendingMachine;
                    }
                }
                foreach (float bz in new[] { -6.5f, -24f })
                {
                    var bar = ExtractCenteredProp(destructiblesGlb, "TrafficBarrier", beach, true, new Vector3(5.6f, 0.14f, bz));
                    if (bar != null)
                    {
                        var bc = bar.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.55f, 0); bc.size = new Vector3(1.6f, 1.1f, 0.6f);
                        var rb = bar.AddComponent<Rigidbody>(); rb.mass = 22f; rb.isKinematic = true;
                        bar.AddComponent<DestructibleProp>();
                    }
                }
                // Sturdy waist-high concrete tactical jersey barriers right outside motel & along Ocean Drive curb
                var coverMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                coverMat.color = new Color(0.46f, 0.47f, 0.49f);
                coverMat.SetFloat("_Smoothness", 0.22f);
                var stripeMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                stripeMat.color = new Color(0.95f, 0.72f, 0.12f);
                foreach (float cz in new[] { 14.5f, 9.0f, 1.5f, -6.5f, -15.5f })
                {
                    float cx = cz > 12f ? 6.2f : 5.6f;
                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = $"StreetCoverBarrier_{cz:F0}";
                    wall.transform.SetParent(beach.transform, true);
                    wall.transform.position = new Vector3(cx, 0.68f, cz);
                    wall.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
                    wall.transform.localScale = new Vector3(0.68f, 1.18f, 2.35f);
                    wall.GetComponent<Renderer>().sharedMaterial = coverMat;
                    var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    trim.name = "CoverHazardStripe";
                    trim.transform.SetParent(wall.transform, false);
                    trim.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                    trim.transform.localScale = new Vector3(1.03f, 0.14f, 1.01f);
                    trim.GetComponent<Renderer>().sharedMaterial = stripeMat;
                    UnityEngine.Object.DestroyImmediate(trim.GetComponent<Collider>());
                }
                var mb = ExtractCenteredProp(destructiblesGlb, "MiamiMailbox", beach, true, new Vector3(7.4f, 0.14f, 7.6f));
                if (mb != null)
                {
                    var bc = mb.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.55f, 0); bc.size = new Vector3(0.65f, 1.15f, 0.65f);
                    var rb = mb.AddComponent<Rigidbody>(); rb.mass = 38f; rb.isKinematic = true;
                    mb.AddComponent<DestructibleProp>().kind = DestructibleProp.PropKind.Metal;
                }
            }

            BuildExtendedHighwayBlocks(beach, destructiblesGlb);
            return beach;
        }

        private static void BuildExtendedHighwayBlocks(GameObject beach, GameObject destructiblesGlb)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var curbMat = new Material(urpLit) { color = new Color(0.74f, 0.70f, 0.65f) };
            curbMat.SetFloat("_Smoothness", 0.16f);
            Color[] facadeCols = {
                new Color(0.95f, 0.76f, 0.68f),
                new Color(0.72f, 0.90f, 0.86f),
                new Color(0.95f, 0.89f, 0.70f),
                new Color(0.85f, 0.76f, 0.94f)
            };
            Color[] neonCols = {
                new Color(1f, 0.22f, 0.68f),
                new Color(0.18f, 0.92f, 1f),
                new Color(1f, 0.68f, 0.16f)
            };

            // Continuous North & South extended sidewalks along 360m Ocean Drive
            foreach (float dir in new[] { 1f, -1f })
            {
                var eastSw = GameObject.CreatePrimitive(PrimitiveType.Cube);
                eastSw.name = $"ExtSidewalkE_{(dir > 0 ? "N" : "S")}";
                eastSw.transform.SetParent(beach.transform, true);
                eastSw.transform.position = new Vector3(8.8f, 0.08f, dir * 120f);
                eastSw.transform.localScale = new Vector3(5.6f, 0.16f, 104f);
                eastSw.GetComponent<Renderer>().sharedMaterial = curbMat;

                var westSw = GameObject.CreatePrimitive(PrimitiveType.Cube);
                westSw.name = $"ExtSidewalkW_{(dir > 0 ? "N" : "S")}";
                westSw.transform.SetParent(beach.transform, true);
                westSw.transform.position = new Vector3(-8.4f, 0.08f, dir * 120f);
                westSw.transform.localScale = new Vector3(3.4f, 0.16f, 104f);
                westSw.GetComponent<Renderer>().sharedMaterial = curbMat;

                // Coastal turnaround plaza barrier at map ends (z = +-172)
                var endCap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                endCap.name = $"BoulevardEnd_{(dir > 0 ? "N" : "S")}";
                endCap.transform.SetParent(beach.transform, true);
                endCap.transform.position = new Vector3(-0.5f, 0.65f, dir * 172f);
                endCap.transform.localScale = new Vector3(24f, 1.3f, 1.4f);
                endCap.GetComponent<Renderer>().sharedMaterial = curbMat;
            }

            // North (+78..+156) & South (-78..-156) Art-Deco hotels, glowing neon trims, lamps, hydrants & drivable parked cars!
            var palmTmpl = FindDescendantContains(beach.transform, "Cocos");
            var coupeTmpl = beach.transform.Find("Coupe");
            var sedanTmpl = beach.transform.Find("Sedan");
            float[] blockZs = { 82f, 112f, 142f, -82f, -112f, -142f };
            for (int i = 0; i < blockZs.Length; i++)
            {
                float bz = blockZs[i];
                float bh = 11f + (i % 3) * 3.5f;
                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bldg.name = $"ArtDecoHotel_{i}";
                bldg.transform.SetParent(beach.transform, true);
                bldg.transform.position = new Vector3(17.8f, bh * 0.5f, bz);
                bldg.transform.localScale = new Vector3(13f, bh, 22f);
                var bMat = new Material(urpLit) { color = facadeCols[i % facadeCols.Length] };
                bMat.SetFloat("_Smoothness", 0.20f);
                bldg.GetComponent<Renderer>().sharedMaterial = bMat;

                var neonTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                neonTrim.name = $"NeonTrim_{i}";
                neonTrim.transform.SetParent(beach.transform, true);
                neonTrim.transform.position = new Vector3(11.15f, bh * 0.72f, bz);
                neonTrim.transform.localScale = new Vector3(0.25f, 0.45f, 20f);
                var nMat = new Material(urpLit);
                Color nc = neonCols[i % neonCols.Length];
                nMat.color = nc;
                nMat.EnableKeyword("_EMISSION");
                nMat.SetColor("_EmissionColor", nc * 5.5f);
                neonTrim.GetComponent<Renderer>().sharedMaterial = nMat;
                UnityEngine.Object.DestroyImmediate(neonTrim.GetComponent<Collider>());

                if (palmTmpl != null)
                {
                    var palm = UnityEngine.Object.Instantiate(palmTmpl.gameObject, beach.transform, true);
                    palm.name = $"ExtPalm_{i}";
                    palm.transform.position = new Vector3(-9.6f, 0.12f, bz);
                    palm.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                }

                if (destructiblesGlb != null)
                {
                    var lamp = ExtractCenteredProp(destructiblesGlb, "MiamiStreetLamp", beach, true, new Vector3(6.8f, 0.14f, bz));
                    if (lamp != null)
                    {
                        var upper = FindDescendantContains(lamp.transform, "LampUpper") ?? lamp.transform;
                        if (upper != null)
                        {
                            var bc = upper.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 2.1f, 0); bc.size = new Vector3(0.45f, 3.2f, 0.45f);
                            upper.gameObject.AddComponent<DestructibleSign>().isStreetLamp = true;
                        }
                    }
                    var hyd = ExtractCenteredProp(destructiblesGlb, "FireHydrant", beach, true, new Vector3(6.6f, 0.14f, bz + 9f));
                    if (hyd != null)
                    {
                        var bc = hyd.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.45f, 0); bc.size = new Vector3(0.45f, 0.90f, 0.45f);
                        hyd.AddComponent<FireHydrantProp>();
                    }
                }

                Transform srcCar = (i % 2 == 0) ? coupeTmpl : sedanTmpl;
                if (srcCar != null && i < 4)
                {
                    var exCar = UnityEngine.Object.Instantiate(srcCar.gameObject, beach.transform, true);
                    exCar.name = $"ExtParkedCar_{i}";
                    exCar.transform.position = new Vector3(4.2f, 0.05f, bz - 6f);
                    exCar.transform.rotation = Quaternion.Euler(0f, bz > 0 ? 180f : 0f, 0f);
                }
            }
        }

        private static GameObject ExtractCenteredProp(GameObject srcGlb, string childName, GameObject parent, bool active, Vector3 worldPos = default)
        {
            var inst = UnityEngine.Object.Instantiate(srcGlb);
            var target = inst.transform.Find(childName);
            if (target == null)
            {
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name == childName) { target = t; break; }
            }
            if (target == null) { UnityEngine.Object.DestroyImmediate(inst); return null; }

            var wrap = new GameObject(childName);
            target.SetParent(wrap.transform, true);
            UnityEngine.Object.DestroyImmediate(inst);

            // Recenter so bottom center rests flush at local (0,0,0)!
            var rs = wrap.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                target.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            }

            wrap.transform.SetParent(parent.transform, false);
            wrap.transform.position = worldPos;
            wrap.SetActive(active);
            return wrap;
        }

        private static GameObject BuildMotelSuite()
        {
            var suiteAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/vice_motel_interior.glb");
            var suite = UnityEngine.Object.Instantiate(suiteAsset);
            suite.name = "ViceMotelSuite";
            suite.transform.position = HOME;

            // Floor, Ceiling & Solid Double-Sided Peach Plaster Backing Walls (seals backface leaks in u3_01!)
            var peachWallMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            peachWallMat.color = new Color(0.92f, 0.80f, 0.68f);
            peachWallMat.SetFloat("_Smoothness", 0.14f);
            var ceilMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ceilMat.color = new Color(0.95f, 0.91f, 0.85f);
            ceilMat.SetFloat("_Smoothness", 0.10f);

            void MotelWall(Vector3 lp, Vector3 sz, Material wallMat = null)
            {
                GameObject g;
                if (wallMat != null)
                {
                    g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = "MotelSolidWall";
                    g.transform.SetParent(suite.transform, false);
                    g.transform.localPosition = lp;
                    g.transform.localScale = sz;
                    g.GetComponent<Renderer>().sharedMaterial = wallMat;
                }
                else
                {
                    g = new GameObject("MotelCol");
                    g.transform.SetParent(suite.transform, false);
                    g.transform.localPosition = lp;
                    g.AddComponent<BoxCollider>().size = sz;
                }
            }
            MotelWall(new Vector3(0f, -0.08f, 0f), new Vector3(8.2f, 0.16f, 7.2f));
            MotelWall(new Vector3(0f, 3.28f, 0f), new Vector3(8.2f, 0.12f, 7.2f), ceilMat);
            MotelWall(new Vector3(0f, 1.62f, -3.42f), new Vector3(8.2f, 3.3f, 0.12f), peachWallMat);
            MotelWall(new Vector3(0f, 1.62f, 3.52f), new Vector3(8.2f, 3.3f, 0.12f), peachWallMat);
            MotelWall(new Vector3(4.08f, 1.62f, 0f), new Vector3(0.12f, 3.3f, 7.1f), peachWallMat);
            MotelWall(new Vector3(-4.04f, 1.62f, 2.25f), new Vector3(0.12f, 3.3f, 3.5f), peachWallMat);
            MotelWall(new Vector3(-4.04f, 1.62f, -2.78f), new Vector3(0.12f, 3.3f, 2.2f), peachWallMat);
            MotelWall(new Vector3(-4.04f, 2.75f, -0.615f), new Vector3(0.12f, 1.0f, 2.5f), peachWallMat);

            // Widen GLB doorway opening to 2.09m resort vista & hide thin GLB threshold rail
            var hwNorth = suite.transform.Find("Hall wall");
            if (hwNorth != null) hwNorth.localPosition += new Vector3(0f, 0f, 0.50f);
            var hwSouth = suite.transform.Find("Hall wall.001");
            if (hwSouth != null) hwSouth.localPosition += new Vector3(0f, 0f, -0.50f);
            var lintelGlb = suite.transform.Find("Lintel.002");
            if (lintelGlb != null) lintelGlb.localScale = new Vector3(1f, 1f, 1.95f);
            var doorHinge = suite.transform.Find("DoorHinge");
            if (doorHinge != null) doorHinge.localPosition = new Vector3(-3.98f, 0f, 0.40f);
            var sideRail = suite.transform.Find("Side rail.001");
            if (sideRail != null) sideRail.gameObject.SetActive(false);

            // Proud profiled walnut-grain doorway casing, matching door leaf, visible top lintel & full-width 2-step slate/brass sill
            var walnutMat = CreateWalnutWoodMaterial();
            if (doorHinge != null)
            {
                foreach (var r in doorHinge.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "Walnut" || r.name.StartsWith("Panel"))
                        r.sharedMaterial = walnutMat;
                }
            }
            MotelWall(new Vector3(-3.96f, 1.13f, -1.66f), new Vector3(0.30f, 2.26f, 0.11f), walnutMat);
            MotelWall(new Vector3(-3.82f, 1.16f, -1.72f), new Vector3(0.06f, 2.34f, 0.16f), walnutMat);
            MotelWall(new Vector3(-3.96f, 1.13f, 0.43f), new Vector3(0.30f, 2.26f, 0.11f), walnutMat);
            MotelWall(new Vector3(-3.82f, 1.16f, 0.49f), new Vector3(0.06f, 2.34f, 0.16f), walnutMat);
            MotelWall(new Vector3(-3.96f, 1.98f, -0.615f), new Vector3(0.34f, 0.16f, 2.26f), walnutMat);
            MotelWall(new Vector3(-3.82f, 2.06f, -0.615f), new Vector3(0.08f, 0.12f, 2.46f), walnutMat);
            MotelWall(new Vector3(-3.90f, 0.08f, -2.76f), new Vector3(0.14f, 0.16f, 2.10f), walnutMat);
            MotelWall(new Vector3(-3.90f, 0.08f, 2.02f), new Vector3(0.14f, 0.16f, 3.10f), walnutMat);

            var slateSillMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            slateSillMat.color = new Color(0.20f, 0.22f, 0.24f);
            slateSillMat.SetFloat("_Smoothness", 0.34f);
            MotelWall(new Vector3(-5.10f, 0.020f, -0.615f), new Vector3(1.60f, 0.04f, 5.60f), slateSillMat);

            var slateStepMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            slateStepMat.color = new Color(0.32f, 0.34f, 0.37f);
            slateStepMat.SetFloat("_Smoothness", 0.44f);
            MotelWall(new Vector3(-4.65f, 0.048f, -0.615f), new Vector3(1.30f, 0.045f, 5.60f), slateStepMat);

            var thresholdMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            thresholdMat.color = new Color(0.94f, 0.78f, 0.42f);
            thresholdMat.SetFloat("_Metallic", 0.82f);
            thresholdMat.SetFloat("_Smoothness", 0.78f);
            MotelWall(new Vector3(-5.84f, 0.042f, -0.615f), new Vector3(0.12f, 0.025f, 5.60f), thresholdMat);
            MotelWall(new Vector3(-5.24f, 0.068f, -0.615f), new Vector3(0.14f, 0.032f, 5.60f), thresholdMat);

            // Warm Neon Motel Lights + Radiant Overhead Fill (non-shadowing for crisp 60+ FPS)
            void AddLight(Vector3 lp, Color c, float power, float r)
            {
                var g = new GameObject("MotelLamp");
                g.transform.SetParent(suite.transform, false);
                g.transform.localPosition = lp;
                var l = g.AddComponent<Light>();
                l.type = LightType.Point; l.color = c; l.intensity = power; l.range = r; l.shadows = LightShadows.None;
            }
            AddLight(new Vector3(2.8f, 2.2f, 0.2f), new Color(1f, 0.80f, 0.56f), 11f, 8.5f);
            AddLight(new Vector3(-0.4f, 2.7f, 0.5f), new Color(1f, 0.93f, 0.84f), 22f, 12.0f);
            AddLight(new Vector3(-2.6f, 1.6f, -1.1f), new Color(1f, 0.58f, 0.28f), 9f, 6.5f);

            // Physical Laundry Basket & Folded Cloth Pile ready to flip!
            var basket = new GameObject("LaundryBasketGroup");
            basket.transform.SetParent(suite.transform, false);
            basket.transform.localPosition = new Vector3(-1.35f, 0.35f, -1.95f);
            var tub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tub.transform.SetParent(basket.transform, false);
            tub.transform.localScale = new Vector3(0.65f, 0.26f, 0.55f);
            var tbRb = tub.AddComponent<Rigidbody>(); tbRb.mass = 2.5f; tbRb.isKinematic = true;
            var colors = new[] {
                new Color(0.82f, 0.28f, 0.32f), new Color(0.25f, 0.48f, 0.72f),
                new Color(0.88f, 0.76f, 0.42f), new Color(0.85f, 0.52f, 0.62f),
                new Color(0.88f, 0.86f, 0.82f)
            };
            for (int i = 0; i < 10; i++)
            {
                var cl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cl.transform.SetParent(basket.transform, false);
                cl.transform.localPosition = new Vector3((i % 3 - 1) * 0.14f, 0.15f + (i / 3) * 0.06f, ((i + 1) % 3 - 1) * 0.12f);
                cl.transform.localScale = new Vector3(0.30f, 0.035f, 0.24f);
                cl.transform.localRotation = Quaternion.Euler(0f, i * 28f, 0f);
                cl.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colors[i % colors.Length] };
                var rb = cl.AddComponent<Rigidbody>(); rb.mass = 0.6f; rb.isKinematic = true;
            }

            // Wire TV & bottles in motel as DestructibleProp
            foreach (var tf in suite.GetComponentsInChildren<Transform>(true))
            {
                string n = tf.gameObject.name;
                if (n.Contains("TV") || n.Contains("bottle") || n.Contains("Broadcast"))
                {
                    if (tf.GetComponent<Collider>() == null) tf.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.5f, 0.5f);
                    var rb = tf.GetComponent<Rigidbody>();
                    if (rb == null) rb = tf.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    var dp = tf.gameObject.AddComponent<DestructibleProp>();
                    dp.kind = n.Contains("TV") || n.Contains("Broadcast") ? DestructibleProp.PropKind.TV : DestructibleProp.PropKind.Glass;
                }
            }
            return suite;
        }

        private static void BuildPlayerAndCharacters(GameObject suite, GameObject templatesRoot)
        {
            var playerGo = new GameObject("TrevorPlayer");
            playerGo.transform.position = HOME + new Vector3(1.1f, 0.10f, 1.1f);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.radius = 0.34f;
            cc.height = 1.76f;

            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.TemporalAntiAliasing;

            var vitals = playerGo.AddComponent<PlayerVitals>();
            vitals.postVolume = UnityEngine.Object.FindFirstObjectByType<Volume>();

            var pc = playerGo.AddComponent<PlayerController>();
            pc.playerCam = cam;
            pc.laundryBasket = suite.transform.Find("LaundryBasketGroup")?.gameObject;
            pc.motelDoor = suite.transform.Find("DoorHinge");

            // Southern redneck hero model (upright rigged hero_trevor.glb with embedded tank/shorts/skin/boot textures)
            var trevorSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/hero_trevor.glb");
            var trevor = UnityEngine.Object.Instantiate(trevorSrc);
            trevor.name = "TrevorBody";
            trevor.transform.position = new Vector3(playerGo.transform.position.x, 0.14f, playerGo.transform.position.z);
            trevor.transform.rotation = Quaternion.Euler(0f, -142f, 0f);
            pc.trevorBody = trevor;

            // Wife Sol (rotated +36° to face Trevor cleanly inside the motel room, empty-handed without legacy chore clipboard!)
            var solSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/hero_partner_npc.glb");
            var sol = UnityEngine.Object.Instantiate(solSrc);
            sol.name = "Wife_Sol";
            sol.transform.position = HOME + new Vector3(-0.73f, 0f, -1.37f);
            sol.transform.rotation = Quaternion.Euler(0f, 36f, 0f);
            StripChoreSignboard(sol);
            pc.wifeSol = sol;

            // Door ambush Cop actor (inactive until Door CG triggers)
            var wd = UnityEngine.Object.FindFirstObjectByType<WantedDirector>();
            if (wd != null && wd.copPrefab != null)
            {
                var doorCop = UnityEngine.Object.Instantiate(wd.copPrefab);
                doorCop.name = "DoorAmbushCop";
                doorCop.SetActive(false);
                pc.doorCopActor = doorCop;
            }

            // First-person 6-barrel Minigun rig attached cleanly to camera
            var mgSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/fp_minigun_rig.glb");
            var mg = UnityEngine.Object.Instantiate(mgSrc);
            mg.name = "FP_MinigunRig";
            mg.transform.SetParent(playerGo.transform, false);
            foreach (var col in mg.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
            pc.fpMinigunRig = mg;
            pc.minigunBarrels = FindDescendantContains(mg.transform, "BarrelCluster") ?? FindDescendantContains(mg.transform, "Barrel") ?? mg.transform;
            var mz = new GameObject("MuzzlePoint");
            var mgRoot = FindDescendantContains(mg.transform, "MinigunRoot") ?? mg.transform;
            mz.transform.SetParent(mgRoot, false);
            mz.transform.localPosition = new Vector3(0f, 0f, -0.82f);
            pc.minigunMuzzle = mz.transform;

            // Drivable Convertible V8 Muscle Car parked visibly outside Motel exit + Hinged Passenger Door!
            var carSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceRebellion/Models/hero_vice_muscle.glb");
            var mCar = UnityEngine.Object.Instantiate(carSrc);
            mCar.name = "Hero_Vice_Muscle";
            mCar.transform.position = new Vector3(2.4f, 0.05f, 11.2f);
            mCar.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var cCol = mCar.AddComponent<BoxCollider>();
            cCol.center = new Vector3(0f, 0.72f, 0f);
            cCol.size = new Vector3(2.1f, 1.35f, 4.9f);
            pc.muscleCar = mCar;

            // Articulated Passenger Door Hinge for Roadside Lady recruitment animation
            var doorHinge = new GameObject("PassengerDoorHinge");
            doorHinge.transform.SetParent(mCar.transform, false);
            doorHinge.transform.localPosition = new Vector3(-0.91f, 0.56f, 0.36f);
            var doorPanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorPanel.name = "PassengerDoorPanel";
            UnityEngine.Object.DestroyImmediate(doorPanel.GetComponent<Collider>());
            doorPanel.transform.SetParent(doorHinge.transform, false);
            doorPanel.transform.localPosition = new Vector3(0f, 0f, -0.46f);
            doorPanel.transform.localScale = new Vector3(0.07f, 0.50f, 0.94f);
            var doorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.76f, 0.10f, 0.12f) };
            doorMat.SetFloat("_Metallic", 0.65f);
            doorMat.SetFloat("_Smoothness", 0.78f);
            doorPanel.GetComponent<Renderer>().sharedMaterial = doorMat;
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "PassengerDoorHandle";
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.transform.SetParent(doorHinge.transform, false);
            handle.transform.localPosition = new Vector3(-0.045f, 0.15f, -0.78f);
            handle.transform.localScale = new Vector3(0.03f, 0.04f, 0.14f);
            var chromeMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.86f, 0.88f, 0.92f) };
            chromeMat.SetFloat("_Metallic", 0.92f);
            chromeMat.SetFloat("_Smoothness", 0.85f);
            handle.GetComponent<Renderer>().sharedMaterial = chromeMat;

            // Spawn 3 Classic GTA Roadside Pickup Ladies along Ocean Drive Neon Curb
            Vector3[] ladySpots = {
                new Vector3(6.6f, 0.14f, -4.5f),
                new Vector3(6.6f, 0.14f, 48.0f),
                new Vector3(6.6f, 0.14f, -56.0f)
            };
            string[] ladyNames = { "迈阿密辣妹", "夜店女郎", "海滨辣妹" };
            for (int i = 0; i < ladySpots.Length; i++)
            {
                var lady = UnityEngine.Object.Instantiate(solSrc);
                lady.name = $"RoadsideLady_{i}";
                lady.transform.position = ladySpots[i];
                lady.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                StripChoreSignboard(lady);
                foreach (var r in lady.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] != null && (mats[m].name.Contains("suit") || mats[m].name.Contains("cotton") || mats[m].name.Contains("Cotton") || mats[m].name.Contains("Hibiscus")))
                        {
                            var pm = new Material(mats[m]);
                            Color hotPink = i == 1 ? new Color(0.68f, 0.16f, 0.95f) : new Color(0.95f, 0.18f, 0.58f);
                            if (pm.HasProperty("_BaseColor")) pm.SetColor("_BaseColor", hotPink);
                            if (pm.HasProperty("baseColorFactor")) pm.SetColor("baseColorFactor", hotPink);
                            pm.color = hotPink;
                            mats[m] = pm;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
                var clubGlow = new GameObject("ClubSpotLight");
                clubGlow.transform.SetParent(lady.transform, false);
                clubGlow.transform.localPosition = new Vector3(-0.35f, 2.35f, 0f);
                var cl = clubGlow.AddComponent<Light>();
                cl.type = LightType.Point;
                cl.color = new Color(1f, 0.25f, 0.72f);
                cl.range = 6.5f;
                cl.intensity = 6.0f;

                var npc = lady.AddComponent<RoadsidePickupNPC>();
                npc.ladyName = ladyNames[i];
            }
        }

        private static void BuildPeacefulParadiseElements(GameObject beach, Light sunsetSun, Material wetAsphaltMat)
        {
            // 1. High-priority Peaceful Sunset Ultra Volume (RTX SSR Full, GTAO High, Golden Bloom, LensFlare) + Dedicated Portrait Bokeh DoF Volume
            var pVolGo = new GameObject("PeacefulParadiseVolume");
            var pVol = pVolGo.AddComponent<Volume>();
            pVol.isGlobal = true;
            pVol.priority = 25f;
            pVol.weight = 0f;
            pVol.sharedProfile = CreatePeacefulParadiseVolumeProfile();

            var dofVolGo = new GameObject("PortraitDofVolume");
            var dofVol = dofVolGo.AddComponent<Volume>();
            dofVol.isGlobal = true;
            dofVol.priority = 40f;
            dofVol.weight = 0f;
            dofVol.sharedProfile = CreatePortraitDofVolumeProfile();

            var sysGo = UnityEngine.Object.FindFirstObjectByType<ViceHUD>()?.gameObject ?? new GameObject("_ParadiseManagers");
            var director = sysGo.AddComponent<ParadiseGraphicsDirector>();
            director.peacefulVolume = pVol;
            director.portraitDofVolume = dofVol;
            director.sunsetSun = sunsetSun;
            director.wetAsphaltMat = wetAsphaltMat;
            director.wetRoadRenderer = _sWetRoadRenderer;
            director.combatWetRoadMat = wetAsphaltMat;
            director.peacefulWetRoadMat = _sPeacefulWetRoadMat;

            var bounceGo = new GameObject("PortraitBounceLight");
            bounceGo.transform.SetParent(sysGo.transform, true);
            var bounceLight = bounceGo.AddComponent<Light>();
            bounceLight.type = LightType.Point;
            bounceLight.color = new Color(1.0f, 0.88f, 0.74f);
            bounceLight.range = 3.2f;
            bounceLight.intensity = 1.15f;
            bounceLight.shadows = LightShadows.None;
            bounceLight.enabled = false;
            director.portraitBounceLight = bounceLight;
            sysGo.AddComponent<ParadiseChatSystem>();

            // 2. Peaceful Scenic Showcase Props (Western Sun Orb + Seagulls + Solana Boutique)
            var scenicRoot = new GameObject("PeacefulScenicRoot");
            director.peacefulPropsRoot = scenicRoot;

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");

            // Proportional Western Sunset Sun Orb over the Atlantic horizon
            var sunOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sunOrb.name = "SunsetSunOrb";
            UnityEngine.Object.DestroyImmediate(sunOrb.GetComponent<Collider>());
            sunOrb.transform.SetParent(scenicRoot.transform, true);
            sunOrb.transform.position = new Vector3(-360f, 52f, 12f);
            sunOrb.transform.localScale = Vector3.one * 18f;
            var orbMat = new Material(urpLit);
            orbMat.color = new Color(1.0f, 0.76f, 0.36f);
            orbMat.EnableKeyword("_EMISSION");
            orbMat.SetColor("_EmissionColor", new Color(14f, 6.2f, 1.8f));
            sunOrb.GetComponent<Renderer>().sharedMaterial = orbMat;

            // Keep western sunset sky clean without low-poly geometric bird ticks
            director.seagullsRoot = null;

            // Solana Boutique Sunset Fashion Terrace (destination to buy Sol's dress!)
            var boutique = new GameObject("SolanaBoutiqueTerrace");
            boutique.transform.SetParent(scenicRoot.transform, true);
            boutique.transform.position = new Vector3(8.4f, 0.14f, 10.6f);
            director.boutiqueFocus = boutique.transform;

            var rackBar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(rackBar.GetComponent<Collider>());
            rackBar.transform.SetParent(boutique.transform, false);
            rackBar.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            rackBar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rackBar.transform.localScale = new Vector3(0.05f, 1.25f, 0.05f);
            var brassMat = new Material(urpLit) { color = new Color(0.90f, 0.72f, 0.34f) };
            brassMat.SetFloat("_Metallic", 0.88f); brassMat.SetFloat("_Smoothness", 0.82f);
            rackBar.GetComponent<Renderer>().sharedMaterial = brassMat;

            Color[] dressCols = {
                new Color(0.98f, 0.56f, 0.64f),
                new Color(0.45f, 0.88f, 0.94f),
                new Color(0.98f, 0.84f, 0.48f),
                new Color(0.96f, 0.94f, 0.90f)
            };
            for (int d = 0; d < dressCols.Length; d++)
            {
                var dr = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(dr.GetComponent<Collider>());
                dr.transform.SetParent(boutique.transform, false);
                dr.transform.localPosition = new Vector3(0f, 0.96f, -0.75f + d * 0.50f);
                dr.transform.localScale = new Vector3(0.18f, 0.92f, 0.34f);
                var dMat = new Material(urpLit) { color = dressCols[d] };
                dMat.SetFloat("_Smoothness", 0.28f);
                dr.GetComponent<Renderer>().sharedMaterial = dMat;
            }
            var bLightGo = new GameObject("BoutiqueWarmLight");
            bLightGo.transform.SetParent(boutique.transform, false);
            bLightGo.transform.localPosition = new Vector3(-0.6f, 2.4f, 0f);
            var bLight = bLightGo.AddComponent<Light>();
            bLight.type = LightType.Point;
            bLight.color = new Color(1.0f, 0.78f, 0.46f);
            bLight.range = 8.5f;
            bLight.intensity = 10f;

            scenicRoot.SetActive(false);

            // 3. Instantiate 12 Photorealistic Expressive Citizens (2 of each archetype 01..06 with BlendShapes)
            var citizensRoot = new GameObject("ParadiseCitizensRoot");
            director.paradiseCitizensRoot = citizensRoot;

            var prefabs = new GameObject[6];
            for (int k = 0; k < 6; k++)
                prefabs[k] = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ViceRebellion/Models/paradise_ped_0{k + 1}.glb");

            string[] cNames = { "索菲亚", "林悦", "马库斯", "克洛伊", "丹尼尔", "艾琳娜" };
            string[] cRoles = {
                "海滨冲浪教练 · 日落摄影师",
                "海湾度假酒店策展人",
                "迈阿密爵士音乐人",
                "海岸瑜伽与健身达人",
                "自由建筑师 · 棕榈爱好者",
                "Solana 精品服饰设计师"
            };
            string[] cPersonas = {
                "热情开朗的迈阿密海滨冲浪教练兼夕阳摄影师，最喜欢海洋大道傍晚的金橘色晚霞，乐于跟路人推荐拍照点与服装店。",
                "优雅细心的度假艺术策展人，谈吐温柔有品味，熟悉迈阿密 Art-Deco 建筑史和当地最美的夕阳角度。",
                "风趣潇洒的黑人爵士萨克斯乐手，戴着灰色呢帽，说话带有音乐人的松弛与浪漫气息。",
                "活力满满的海滨瑜伽与跑步爱好者，热爱阳光海滩与健康饮食，对色彩穿搭很有见解。",
                "温和幽默的年轻建筑设计师，刚来海洋大道散步欣赏夕阳余晖，总能注意光影反射和街道细节。",
                "时尚热情的海滨设计师，对 Solana 精品店当季新款度假裙子如数家珍，很乐意帮别人给妻子选礼服。"
            };
            string[] cGreetings = {
                "嗨！你看今天大西洋上的橘红色晚霞，整片海都在发光呢！想让我推荐逛街或买衣服的好去处吗？",
                "晚上好呀，傍晚的海风正好吹散一天的燥热，刚出门散步吗？",
                "嘿朋友！这阵夕阳伴着海浪声简直像一首爵士乐，今天心情不错吧？",
                "嗨！刚沿着海滨跑完步，落日下的这片色调真是怎么看都看不够！",
                "你好！你看斜阳打在棕榈叶和湿润路面上的反光，迈阿密黄昏真是绝美。",
                "欢迎来到海洋大道！想给你太太挑件漂亮的海滨裙子吗？前面 Solana 精品店刚上了新款！"
            };
            Vector3[] spawnSpots = {
                new Vector3(5.6f, 0.14f, 15.2f),   // 0: Sofia right outside sunlit motel promenade!
                new Vector3(4.5f, 0.14f, 12.6f),   // 1: Luna strolling beside promenade
                new Vector3(-1.4f, 0.14f, 17.8f),  // 2: Marcus near west palm curb
                new Vector3(7.4f, 0.14f, 10.6f),   // 3: Chloe by Solana Boutique
                new Vector3(-4.8f, 0.14f, 13.4f),  // 4: Daniel admiring ocean sunset
                new Vector3(1.9f, 0.14f, 20.6f),   // 5: Elena strolling north
                new Vector3(-3.2f, 0.14f, 4.2f),   // 6: Pair A1
                new Vector3(-2.1f, 0.14f, 4.5f),   // 7: Pair A2
                new Vector3(4.8f, 0.14f, -3.5f),   // 8: Pair B1
                new Vector3(5.8f, 0.14f, -3.2f),   // 9: Pair B2
                new Vector3(-6.2f, 0.14f, 25.0f),  // 10: North boardwalk
                new Vector3(3.6f, 0.14f, -11.5f)   // 11: South cafe curb
            };
            float[] spawnYaws = { 105f, -72f, -110f, 180f, -95f, 155f, 12f, -20f, 175f, 195f, -80f, 30f };

            var created = new ParadisePedestrianAI[spawnSpots.Length];
            for (int i = 0; i < spawnSpots.Length; i++)
            {
                int arch = i % 6;
                if (prefabs[arch] == null) continue;
                var cGo = UnityEngine.Object.Instantiate(prefabs[arch]);
                cGo.name = $"ParadiseCitizen_{i:D2}_{cNames[arch]}";
                cGo.transform.SetParent(citizensRoot.transform, true);
                cGo.transform.position = spawnSpots[i];
                cGo.transform.rotation = Quaternion.Euler(0f, spawnYaws[i], 0f);

                var ai = cGo.AddComponent<ParadisePedestrianAI>();
                ai.citizenId = i;
                ai.displayName = cNames[arch];
                ai.roleTag = cRoles[arch];
                ai.personaPrompt = cPersonas[arch];
                ai.defaultGreeting = cGreetings[arch];
                ai.strollAnchor = spawnSpots[i];
                ai.strollRadius = (i == 0) ? 2.6f : 8.5f;
                created[i] = ai;
            }
            // Pair 6&7 and 8&9 for strolling conversation buddies
            if (created[6] != null && created[7] != null) { created[6].partnerNpc = created[7]; created[7].partnerNpc = created[6]; }
            if (created[8] != null && created[9] != null) { created[8].partnerNpc = created[9]; created[9].partnerNpc = created[8]; }

            citizensRoot.SetActive(false);
        }

        private static Material CreateWalnutWoodMaterial()
        {
            const int N = 128;
            string texDir = "Assets/ViceRebellion/Textures";
            Directory.CreateDirectory(texDir);
            string pTex = texDir + "/walnut_grain.png";
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, false);
            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N * Mathf.PI * 2f;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N * Mathf.PI * 2f;
                    float fiber = Mathf.Sin(u * 14f + Mathf.Sin(v) * 0.25f) * 0.55f + Mathf.Sin(u * 37f) * 0.25f;
                    float ring = Mathf.Clamp01(fiber * 0.5f + 0.5f);
                    Color deep = new Color(0.30f, 0.18f, 0.11f, 1f);
                    Color warm = new Color(0.39f, 0.24f, 0.15f, 1f);
                    tex.SetPixel(x, y, Color.Lerp(deep, warm, ring));
                }
            }
            tex.Apply();
            File.WriteAllBytes(pTex, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pTex, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(pTex) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.SaveAndReimport();
            }
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pTex));
            mat.SetTextureScale("_BaseMap", new Vector2(1.5f, 2f));
            mat.SetFloat("_Smoothness", 0.36f);
            AssetDatabase.CreateAsset(mat, "Assets/ViceRebellion/ViceWalnutWoodMat.mat");
            return mat;
        }

        private static Material CreatePeacefulWetAsphaltMaterial()
        {
            const int N = 256;
            string texDir = "Assets/ViceRebellion/Textures";
            Directory.CreateDirectory(texDir);
            string pAlb = texDir + "/peaceful_asphalt_albedo.png";
            string pNrm = texDir + "/peaceful_asphalt_normal.png";
            string pMet = texDir + "/peaceful_asphalt_metgloss.png";

            var height = new float[N * N];
            var puddleMask = new float[N * N];
            var grain = new float[N * N];

            for (int y = 0; y < N; y++)
            {
                float v = y / (float)N * Mathf.PI * 2f;
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N * Mathf.PI * 2f;
                    // Seamless periodic low-frequency puddle heightfield + worn wheel tracks along road U
                    float f1 = Mathf.Sin(u * 2f + 0.6f) * Mathf.Cos(v * 2f - 0.3f);
                    float f2 = Mathf.Sin(u * 4f - v * 3f + 1.1f) * 0.55f;
                    float f3 = Mathf.Cos(u * 7f + v * 5f - 0.8f) * 0.28f;
                    float pVal = (f1 + f2 + f3) * 0.32f + 0.48f;
                    float puddle = Mathf.SmoothStep(0.46f, 0.72f, pVal);

                    // Fine tileable stone aggregate grain
                    uint h = (uint)(x * 73856093 ^ y * 19349663 ^ 0x9e3779b9);
                    h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                    float g = (h & 0xFFFFu) / 65535f;

                    int idx = y * N + x;
                    grain[idx] = g;
                    puddleMask[idx] = puddle;
                    height[idx] = g * (1f - puddle * 0.90f);
                }
            }

            var texAlb = new Texture2D(N, N, TextureFormat.RGBA32, true, false);
            var texMet = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            var texNrm = new Texture2D(N, N, TextureFormat.RGBA32, true, true);

            for (int y = 0; y < N; y++)
            {
                int ym = (y - 1 + N) % N;
                int yp = (y + 1) % N;
                for (int x = 0; x < N; x++)
                {
                    int xm = (x - 1 + N) % N;
                    int xp = (x + 1) % N;
                    int idx = y * N + x;

                    float g = grain[idx];
                    float p = puddleMask[idx];
                    float dryLum = 0.135f + g * 0.065f;
                    float wetLum = 0.055f + g * 0.018f;
                    float lum = Mathf.Lerp(dryLum, wetLum, p);
                    texAlb.SetPixel(x, y, new Color(lum * 0.96f, lum * 0.98f, lum * 1.05f, 1f));

                    float smooth = Mathf.Lerp(0.32f + g * 0.14f, 0.91f, p);
                    texMet.SetPixel(x, y, new Color(0.08f, 0.08f, 0.08f, smooth));

                    float dx = (height[y * N + xp] - height[y * N + xm]) * 2.1f;
                    float dy = (height[yp * N + x] - height[ym * N + x]) * 2.1f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    texNrm.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            texAlb.Apply(); texMet.Apply(); texNrm.Apply();
            File.WriteAllBytes(pAlb, texAlb.EncodeToPNG());
            File.WriteAllBytes(pMet, texMet.EncodeToPNG());
            File.WriteAllBytes(pNrm, texNrm.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texAlb);
            UnityEngine.Object.DestroyImmediate(texMet);
            UnityEngine.Object.DestroyImmediate(texNrm);

            AssetDatabase.ImportAsset(pAlb, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(pMet, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(pNrm, ImportAssetOptions.ForceUpdate);

            void ConfigTex(string path, bool isNormal, bool srgb)
            {
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) return;
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = srgb;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.SaveAndReimport();
            }
            ConfigTex(pAlb, false, true);
            ConfigTex(pMet, false, false);
            ConfigTex(pNrm, true, false);

            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pAlb));
            mat.SetTextureScale("_BaseMap", new Vector2(8f, 220f));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pNrm));
            mat.SetTextureScale("_BumpMap", new Vector2(8f, 220f));
            mat.SetFloat("_BumpScale", 0.36f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pMet));
            mat.SetTextureScale("_MetallicGlossMap", new Vector2(8f, 220f));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 0.12f);
            mat.SetFloat("_Smoothness", 0.94f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            AssetDatabase.CreateAsset(mat, "Assets/ViceRebellion/VicePeacefulWetRoadMat.mat");
            return mat;
        }

        private static void StripChoreSignboard(GameObject root)
        {
            if (root == null) return;
            string[] trashNames = { "ChoreScore", "0 / 10", "CHORE REPORT", "Clip", "Clipboard", "FOLD AGAIN", "Ledger", "MODEL PARTNER" };
            foreach (var tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf == null) continue;
                foreach (var tn in trashNames)
                {
                    if (tf.name == tn) { UnityEngine.Object.DestroyImmediate(tf.gameObject); break; }
                }
            }
        }

        private static Transform FindDescendantContains(Transform root, string sub)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
            return null;
        }

        private static void BakeNavigationMesh()
        {
            var navGo = new GameObject("OceanDriveNavMesh");
            navGo.transform.position = new Vector3(-3f, 0.05f, 0f);
            var nms = navGo.AddComponent<NavMeshSurface>();
            nms.collectObjects = CollectObjects.All;
            nms.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nms.BuildNavMesh();
        }

        private static void SetInt(SerializedObject so, string prop, int val)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.intValue = val;
        }
        private static void SetFloat(SerializedObject so, string prop, float val)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.floatValue = val;
        }
        private static void SetBool(SerializedObject so, string prop, bool val)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = val;
        }
    }
}
