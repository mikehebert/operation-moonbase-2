using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OperationMoonbase.Editor
{
    public static class MoonbaseSceneBuilder
    {
        private const string ScenePath = "Assets/Moonbase/Scenes/Lvl_Moonbase_L1.unity";
        private const string BuildExePath = "Builds/OperationMoonbase.exe";

        [MenuItem("Moonbase/Build Level 1 And Verify")]
        public static void BuildAllAndVerify()
        {
            Debug.Log("[MoonbaseBuilder] === Starting Operation Moonbase Unity Level 1 Build & Verification ===");

            ConfigureAssetImporters();
            InspectImportedMeshes();
            var mats = CreateMaterials();
            var plasmaBoltPrefab = CreatePlasmaBoltPrefab(mats["Mat_EnergyCyan"]);
            var alienPrefabs = CreateAlienPrefabs(mats, plasmaBoltPrefab);

            BuildLevel1Scene(mats, alienPrefabs, plasmaBoltPrefab);
            VerifyBuiltScene();

            Debug.Log("[MoonbaseVerifyOK] ALL UNITY LEVEL 1 VERIFICATIONS PASSED!");
        }

        [MenuItem("Moonbase/Build Windows Standalone Player")]
        public static void BuildWindowsPlayer()
        {
            if (!File.Exists(ScenePath))
            {
                BuildAllAndVerify();
            }

            string dir = Path.GetDirectoryName(BuildExePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[MoonbaseBuild] Result={report.summary.result} Errors={report.summary.totalErrors} Warnings={report.summary.totalWarnings} Size={report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors > 0)
            {
                throw new Exception($"Windows Standalone build failed: {report.summary.result}, errors={report.summary.totalErrors}");
            }
            if (!File.Exists(BuildExePath))
            {
                throw new Exception($"Expected executable not found: {BuildExePath}");
            }
            Debug.Log($"[MoonbaseBuildOK] Standalone executable built: {Path.GetFullPath(BuildExePath)}");
        }

        private static void ConfigureAssetImporters()
        {
            string texDir = "Assets/Moonbase/Textures";
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                string fname = Path.GetFileNameWithoutExtension(path);
                bool changed = false;

                if (fname.EndsWith("_N"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap || ti.sRGBTexture)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        changed = true;
                    }
                }
                else if (fname.EndsWith("_R") || fname.EndsWith("_MS"))
                {
                    if (ti.textureType != TextureImporterType.Default || ti.sRGBTexture)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = false;
                        changed = true;
                    }
                }
                else if (fname == "T_TitleKeyArt")
                {
                    if (ti.textureType != TextureImporterType.Sprite)
                    {
                        ti.textureType = TextureImporterType.Sprite;
                        ti.spriteImportMode = SpriteImportMode.Single;
                        changed = true;
                    }
                }

                bool wantClamp = fname == "T_TitleKeyArt" || fname == "T_EarthPlanet_D" || fname == "T_EVA_Patch_D";
                TextureWrapMode targetWrap = wantClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.wrapMode != targetWrap)
                {
                    ti.wrapMode = targetWrap;
                    changed = true;
                }

                if (changed) ti.SaveAndReimport();
            }

            string meshDir = "Assets/Moonbase/Meshes";
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { meshDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;

                string fname = Path.GetFileNameWithoutExtension(path);
                bool changed = false;

                if (mi.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    changed = true;
                }
                if (mi.importNormals != ModelImporterNormals.Import)
                {
                    mi.importNormals = ModelImporterNormals.Import;
                    changed = true;
                }
                if (fname == "SM_EVA_AstronautSkinned" && mi.animationType != ModelImporterAnimationType.Generic)
                {
                    mi.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }
                if (fname == "SM_LunarCraterTerrain")
                {
                    if (!mi.isReadable || mi.meshCompression != ModelImporterMeshCompression.Off)
                    {
                        mi.isReadable = true;
                        mi.meshCompression = ModelImporterMeshCompression.Off;
                        changed = true;
                    }
                }
                if (changed) mi.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MoonbaseBuilder] Configured texture & FBX model importers.");
        }

        private static void InspectImportedMeshes()
        {
            string[] checkNames =
            {
                "SM_LunarCraterTerrain", "SM_SuitJetpack", "SM_PlasmaBlaster",
                "SM_EVA_AstronautSkinned", "SM_EVA_Helmet", "SM_Alien_Stalker", "SM_Alien_Spitter", "SM_Alien_Enforcer"
            };

            foreach (string mname in checkNames)
            {
                string path = $"Assets/Moonbase/Meshes/{mname}.fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) throw new Exception($"Missing FBX asset: {path}");

                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null && smr.sharedMesh != null)
                {
                    Mesh sm = smr.sharedMesh;
                    Debug.Log($"[MeshDiag] {mname} (Skinned): mesh={sm.name} min={sm.bounds.min} max={sm.bounds.max} tris={sm.triangles.Length / 3} bones={smr.bones.Length}");
                }

                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Mesh m = mf.sharedMesh;
                    Bounds b = m.bounds;
                    Debug.Log($"[MeshDiag] {mname}: mesh={m.name} min={b.min} max={b.max} tris={m.triangles.Length / 3}");

                    if (mname == "SM_LunarCraterTerrain")
                    {
                        Vector3[] norms = m.normals;
                        float sumY = 0f;
                        int negY = 0;
                        for (int i = 0; i < norms.Length; i++)
                        {
                            sumY += norms[i].y;
                            if (norms[i].y <= 0f) negY++;
                        }
                        float avgY = norms.Length > 0 ? sumY / norms.Length : 0f;
                        Debug.Log($"[MeshDiag] SM_LunarCraterTerrain Normals: count={norms.Length} avgY={avgY:F4} negY={negY}");
                        if (avgY < 0.85f || negY > 0)
                        {
                            throw new Exception($"SM_LunarCraterTerrain normals are NOT pointing +Y upward! avgY={avgY}, negY={negY}");
                        }
                    }
                }
            }
        }

        private static Dictionary<string, Material> CreateMaterials()
        {
            var dict = new Dictionary<string, Material>();

            Texture2D LoadTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Moonbase/Textures/{name}.png");

            Shader lunarShader = Shader.Find("OperationMoonbase/LunarSurfaceURP");
            Shader skyShader = Shader.Find("OperationMoonbase/LunarSpaceSkyURP");
            Shader earthShader = Shader.Find("OperationMoonbase/EarthPlanetURP");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");

            foreach (Shader sh in new[] { lunarShader, skyShader, earthShader, litShader })
            {
                if (sh == null) throw new Exception("Required shader missing!");
                if (ShaderUtil.ShaderHasError(sh)) throw new Exception($"Shader compile error in {sh.name}!");
            }

            Material SaveMat(string name, Material mat)
            {
                string path = $"Assets/Moonbase/Materials/{name}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mat, path);
                dict[name] = mat;
                return mat;
            }

            // 1. Custom Slope-Blended Dual-Scale Lunar Crater Surface
            var matLunar = new Material(lunarShader);
            matLunar.SetTexture("_BaseMap", LoadTex("T_LunarRegolith_D"));
            matLunar.SetTexture("_NormalMap", LoadTex("T_LunarRegolith_N"));
            matLunar.SetTexture("_RoughnessMap", LoadTex("T_LunarRegolith_R"));
            matLunar.SetTexture("_RockBaseMap", LoadTex("T_LunarRock_D"));
            matLunar.SetTexture("_RockNormalMap", LoadTex("T_LunarRock_N"));
            matLunar.SetColor("_BaseTint", new Color(0.78f, 0.78f, 0.80f, 1f));
            matLunar.SetColor("_RockTint", new Color(0.70f, 0.71f, 0.74f, 1f));
            matLunar.SetFloat("_UVScale", 2.4f);
            matLunar.SetFloat("_MacroUVScale", 0.18f);
            matLunar.SetFloat("_RockUVScale", 1.6f);
            matLunar.SetFloat("_SlopeThreshold", 0.78f);
            matLunar.SetFloat("_SlopeFalloff", 0.18f);
            matLunar.SetFloat("_NormalStrength", 1.25f);
            SaveMat("Mat_LunarSurface", matLunar);

            // 2. Deep Vacuum Space Skybox
            var matSky = new Material(skyShader);
            matSky.SetFloat("_StarDensity", 170f);
            matSky.SetFloat("_StarIntensity", 2.0f);
            SaveMat("Mat_LunarSpaceSky", matSky);

            // 3. Earth Globe
            var matEarth = new Material(earthShader);
            matEarth.SetTexture("_BaseMap", LoadTex("T_EarthPlanet_D"));
            SaveMat("Mat_EarthPlanet", matEarth);

            // Helper for URP Lit PBR materials (every URP Lit material always receives Base, Normal, MetallicSmoothness)
            Material MakeLit(string name, string texBase, Color tint, float metallic, float smoothness, float tile = 1f, Color? emissive = null, string emissiveMask = null)
            {
                var m = new Material(litShader);
                var d = LoadTex($"{texBase}_D");
                var n = LoadTex($"{texBase}_N");
                var ms = LoadTex($"{texBase}_MS");
                if (d != null) m.SetTexture("_BaseMap", d);
                if (n != null)
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpScale", 1.0f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (ms != null)
                {
                    m.SetTexture("_MetallicGlossMap", ms);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                m.mainTextureScale = new Vector2(tile, tile);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                if (emissive.HasValue && emissive.Value != Color.black)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", emissive.Value);
                    if (!string.IsNullOrEmpty(emissiveMask))
                    {
                        var emTex = LoadTex(emissiveMask);
                        if (emTex != null) m.SetTexture("_EmissionMap", emTex);
                    }
                }
                return SaveMat(name, m);
            }

            MakeLit("Mat_CraterRock", "T_LunarRock", new Color(0.74f, 0.74f, 0.76f), 0.0f, 0.18f, 1.5f);
            MakeLit("Mat_RareEarthCrystal", "T_MineralCrystal", new Color(0.55f, 0.88f, 1.0f), 0.35f, 0.72f, 1.5f, new Color(0.14f, 0.78f, 1.0f) * 2.2f);

            MakeLit("Mat_BaseHullMetal", "T_MoonbaseHull", new Color(0.72f, 0.75f, 0.80f), 0.70f, 0.56f, 1.0f);
            MakeLit("Mat_BaseFloorGrate", "T_IndustrialMetal", new Color(0.48f, 0.50f, 0.54f), 0.78f, 0.52f, 1.25f);
            MakeLit("Mat_BlasterMetal", "T_IndustrialMetal", new Color(0.48f, 0.50f, 0.54f), 0.80f, 0.62f, 2.0f);
            MakeLit("Mat_WeatheredCeramic", "T_WeatheredCeramic", new Color(0.90f, 0.89f, 0.86f), 0.18f, 0.48f, 1.6f);
            MakeLit("Mat_PodHullWhite", "T_WeatheredCeramic", new Color(0.92f, 0.91f, 0.90f), 0.20f, 0.54f, 2.0f);
            MakeLit("Mat_HazardYellow", "T_HazardChevron", new Color(0.92f, 0.90f, 0.88f), 0.28f, 0.45f, 1.0f);

            MakeLit("Mat_HumanSuitWhite", "T_AstronautSuit", new Color(0.94f, 0.92f, 0.89f), 0.04f, 0.22f, 2.4f);
            MakeLit("Mat_EVASuitFabric", "T_EVA_SuitWeathered", new Color(0.88f, 0.86f, 0.82f), 0.0f, 0.18f, 1.0f);
            MakeLit("Mat_EVADarkBellows", "T_EVA_SuitWeathered", new Color(0.25f, 0.24f, 0.23f), 0.06f, 0.22f, 1.5f);
            MakeLit("Mat_EVAMissionPatch", "T_EVA_Patch", Color.white, 0.02f, 0.28f, 1.0f);

            MakeLit("Mat_SuitOrangeTrim", "T_AstronautSuit", new Color(0.74f, 0.29f, 0.10f), 0.04f, 0.22f, 2.2f);
            MakeLit("Mat_DarkHoseRubber", "T_IndustrialMetal", new Color(0.16f, 0.17f, 0.18f), 0.18f, 0.32f, 2.4f);
            MakeLit("Mat_VisorChrome", "T_VisorGlass", new Color(0.96f, 0.92f, 0.86f), 0.94f, 0.90f, 1.0f);
            MakeLit("Mat_HeadlampWhite", "T_HeadlampLens", Color.white, 0.12f, 0.86f, 1.0f, new Color(1.0f, 0.96f, 0.88f) * 4.5f, "T_HeadlampLens_E");

            MakeLit("Mat_AlienStalker", "T_AlienBioArmor", new Color(0.58f, 0.48f, 0.66f), 0.45f, 0.64f, 1.6f, new Color(0.65f, 0.12f, 0.28f) * 0.35f);
            MakeLit("Mat_AlienSpitter", "T_AlienBioArmor", new Color(0.46f, 0.66f, 0.58f), 0.42f, 0.65f, 1.6f, new Color(0.12f, 0.72f, 0.38f) * 0.45f);
            MakeLit("Mat_AlienEnforcer", "T_AlienChitin", new Color(0.68f, 0.38f, 0.32f), 0.58f, 0.66f, 1.8f, new Color(0.88f, 0.28f, 0.08f) * 0.50f);

            MakeLit("Mat_EnergyCyan", "T_PlasmaCore", Color.white, 0.18f, 0.88f, 1.0f, new Color(0.24f, 0.92f, 1.0f) * 4.2f, "T_PlasmaCore_E");
            MakeLit("Mat_AlertRed", "T_AlertBeacon", Color.white, 0.18f, 0.78f, 1.0f, new Color(1.0f, 0.22f, 0.14f) * 3.8f, "T_AlertBeacon_E");
            MakeLit("Mat_BeaconGreen", "T_BeaconPad", Color.white, 0.25f, 0.80f, 1.0f, new Color(0.22f, 1.0f, 0.45f) * 4.2f, "T_BeaconPad_E");
            MakeLit("Mat_ConsoleScreen", "T_ConsoleScreen", Color.white, 0.15f, 0.85f, 1.0f, Color.white * 2.2f, "T_ConsoleScreen_E");
            MakeLit("Mat_MedGelCase", "T_MedGelCase", Color.white, 0.18f, 0.55f, 1.0f, new Color(0.22f, 1.0f, 0.45f) * 2.0f, "T_MedGelCase_E");
            MakeLit("Mat_PlasmaCellCase", "T_PlasmaCell", Color.white, 0.55f, 0.68f, 1.0f, new Color(0.24f, 0.92f, 1.0f) * 2.4f, "T_PlasmaCell_E");

            // Serialized runtime utility materials (prevents Shader.Find stripping in standalone builds)
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            var hpBgMat = new Material(unlitShader);
            hpBgMat.SetTexture("_BaseMap", LoadTex("T_IndustrialMetal_D"));
            hpBgMat.SetColor("_BaseColor", new Color(0.06f, 0.07f, 0.09f, 0.9f));
            SaveMat("Mat_AlienHPBg", hpBgMat);

            var hpFillMat = new Material(unlitShader);
            hpFillMat.SetTexture("_BaseMap", LoadTex("T_PlasmaCore_D"));
            hpFillMat.SetColor("_BaseColor", new Color(0.95f, 0.25f, 0.22f, 1f));
            SaveMat("Mat_AlienHPFill", hpFillMat);

            var dustMat = new Material(unlitShader);
            dustMat.SetTexture("_BaseMap", LoadTex("T_DustMote_D"));
            dustMat.SetColor("_BaseColor", new Color(0.75f, 0.74f, 0.72f, 0.65f));
            dustMat.SetFloat("_Surface", 1f);
            dustMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            dustMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            dustMat.SetInt("_ZWrite", 0);
            dustMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dustMat.renderQueue = 3000;
            SaveMat("Mat_DustMote", dustMat);

            AssetDatabase.SaveAssets();
            return dict;
        }

        private static MoonbaseProjectile CreatePlasmaBoltPrefab(Material matCyan)
        {
            var go = new GameObject("PlasmaBolt");
            var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(0.09f, 0.09f, 0.34f);
            UnityEngine.Object.DestroyImmediate(vis.GetComponent<Collider>());
            vis.GetComponent<Renderer>().sharedMaterial = matCyan;

            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.11f;
            tr.startWidth = 0.075f;
            tr.endWidth = 0.0f;
            tr.sharedMaterial = matCyan;

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.25f, 0.9f, 1f);
            l.intensity = 2.8f;
            l.range = 4.2f;

            var proj = go.AddComponent<MoonbaseProjectile>();
            proj.CoreRenderer = vis.GetComponent<Renderer>();
            proj.Trail = tr;
            proj.BoltLight = l;

            string path = "Assets/Moonbase/Prefabs/PlasmaBolt.prefab";
            var prefabGo = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefabGo.GetComponent<MoonbaseProjectile>();
        }

        private static Dictionary<AlienType, MoonbaseAlien> CreateAlienPrefabs(Dictionary<string, Material> mats, MoonbaseProjectile boltPrefab)
        {
            var res = new Dictionary<AlienType, MoonbaseAlien>();

            MoonbaseAlien MakeAlien(AlienType kind, string prefabName, string fbxName, Material chitinMat, Material glowMat, float scale, float colHeight, float colRad)
            {
                var root = new GameObject(prefabName);
                var modelFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Moonbase/Meshes/{fbxName}.fbx");
                var vis = UnityEngine.Object.Instantiate(modelFbx, root.transform);
                vis.name = "Visual";
                vis.transform.localScale = Vector3.one * scale;
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterials = r.sharedMaterials.Length >= 2 ? new[] { chitinMat, glowMat } : new[] { chitinMat };
                }

                var cap = root.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, colHeight * 0.5f, 0f);
                cap.height = colHeight;
                cap.radius = colRad;

                var alien = root.AddComponent<MoonbaseAlien>();
                alien.AlienKind = kind;
                alien.VisualRoot = vis.transform;
                alien.BioProjectilePrefab = boltPrefab;
                alien.HealthBarBgMaterial = mats["Mat_AlienHPBg"];
                alien.HealthBarFillMaterial = mats["Mat_AlienHPFill"];
                alien.ApplyTypeDefaults();

                string path = $"Assets/Moonbase/Prefabs/{prefabName}.prefab";
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
                res[kind] = saved.GetComponent<MoonbaseAlien>();
                return res[kind];
            }

            MakeAlien(AlienType.Stalker, "Alien_Stalker", "SM_Alien_Stalker", mats["Mat_AlienStalker"], mats["Mat_AlertRed"], 1.05f, 1.35f, 0.45f);
            MakeAlien(AlienType.Spitter, "Alien_Spitter", "SM_Alien_Spitter", mats["Mat_AlienSpitter"], mats["Mat_BeaconGreen"], 1.05f, 1.90f, 0.45f);
            MakeAlien(AlienType.Enforcer, "Alien_Enforcer", "SM_Alien_Enforcer", mats["Mat_AlienEnforcer"], mats["Mat_HazardYellow"], 1.08f, 2.55f, 0.65f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            res[AlienType.Stalker] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Moonbase/Prefabs/Alien_Stalker.prefab")?.GetComponent<MoonbaseAlien>();
            res[AlienType.Spitter] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Moonbase/Prefabs/Alien_Spitter.prefab")?.GetComponent<MoonbaseAlien>();
            res[AlienType.Enforcer] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Moonbase/Prefabs/Alien_Enforcer.prefab")?.GetComponent<MoonbaseAlien>();
            foreach (var kv in res)
            {
                if (kv.Value == null) throw new Exception($"Failed to reload alien prefab for {kv.Key}!");
            }

            return res;
        }

        private static void BuildLevel1Scene(
            Dictionary<string, Material> mats,
            Dictionary<AlienType, MoonbaseAlien> alienPrefabs,
            MoonbaseProjectile plasmaBoltPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- Lighting, Deep-Space Vacuum Sky & Post-Processing ---
            RenderSettings.skybox = mats["Mat_LunarSpaceSky"];
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.045f, 0.052f, 0.068f);
            RenderSettings.fog = false;

            var sunGo = new GameObject("SunLight_Moon");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 3.1f;
            sun.color = new Color(1.0f, 0.98f, 0.95f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(26f, -38f, 0f);

            var volGo = new GameObject("GlobalPostVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.35f;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.0f;
            string profPath = "Assets/Moonbase/Materials/MoonbasePostProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath) != null) AssetDatabase.DeleteAsset(profPath);
            AssetDatabase.CreateAsset(profile, profPath);
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath);

            // Giant Earth Globe in Lunar Sky
            var earthGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            earthGo.name = "Earth_SkyGlobe";
            UnityEngine.Object.DestroyImmediate(earthGo.GetComponent<Collider>());
            earthGo.transform.position = new Vector3(210f, 185f, 410f);
            earthGo.transform.localScale = Vector3.one * 115f;
            earthGo.GetComponent<Renderer>().sharedMaterial = mats["Mat_EarthPlanet"];

            // Helpers
            string archMeshDir = "Assets/Moonbase/Meshes/Arch";
            if (!Directory.Exists(archMeshDir)) Directory.CreateDirectory(archMeshDir);
            foreach (string staleArch in new[] { "Box_LeftPanel", "Box_RightPanel" })
            {
                string stalePath = $"{archMeshDir}/{staleArch}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(stalePath) != null)
                {
                    AssetDatabase.DeleteAsset(stalePath);
                }
            }
            var createdArchMeshes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Mesh CreateWorldScaledBoxMesh(string assetName, Vector3 size, float metersPerTile = 2.6f, bool fitFullUV = false)
            {
                if (!createdArchMeshes.Add(assetName))
                {
                    throw new Exception($"Duplicate Arch Mesh asset name '{assetName}' in BuildLevel1Scene!");
                }
                float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
                Vector3[] v =
                {
                    // Front (-Z)
                    new Vector3(-hx,-hy,-hz), new Vector3(-hx,hy,-hz), new Vector3(hx,hy,-hz), new Vector3(hx,-hy,-hz),
                    // Back (+Z)
                    new Vector3(hx,-hy,hz), new Vector3(hx,hy,hz), new Vector3(-hx,hy,hz), new Vector3(-hx,-hy,hz),
                    // Left (-X)
                    new Vector3(-hx,-hy,hz), new Vector3(-hx,hy,hz), new Vector3(-hx,hy,-hz), new Vector3(-hx,-hy,-hz),
                    // Right (+X)
                    new Vector3(hx,-hy,-hz), new Vector3(hx,hy,-hz), new Vector3(hx,hy,hz), new Vector3(hx,-hy,hz),
                    // Top (+Y)
                    new Vector3(-hx,hy,-hz), new Vector3(-hx,hy,hz), new Vector3(hx,hy,hz), new Vector3(hx,hy,-hz),
                    // Bottom (-Y)
                    new Vector3(-hx,-hy,hz), new Vector3(-hx,-hy,-hz), new Vector3(hx,-hy,-hz), new Vector3(hx,-hy,hz),
                };
                Vector3[] n =
                {
                    Vector3.back,Vector3.back,Vector3.back,Vector3.back,
                    Vector3.forward,Vector3.forward,Vector3.forward,Vector3.forward,
                    Vector3.left,Vector3.left,Vector3.left,Vector3.left,
                    Vector3.right,Vector3.right,Vector3.right,Vector3.right,
                    Vector3.up,Vector3.up,Vector3.up,Vector3.up,
                    Vector3.down,Vector3.down,Vector3.down,Vector3.down,
                };
                float sx = fitFullUV ? 1f : Mathf.Max(0.25f, size.x / metersPerTile);
                float sy = fitFullUV ? 1f : Mathf.Max(0.25f, size.y / metersPerTile);
                float sz = fitFullUV ? 1f : Mathf.Max(0.25f, size.z / metersPerTile);
                Vector2[] uv =
                {
                    new Vector2(0,0), new Vector2(0,sy), new Vector2(sx,sy), new Vector2(sx,0),
                    new Vector2(0,0), new Vector2(0,sy), new Vector2(sx,sy), new Vector2(sx,0),
                    new Vector2(0,0), new Vector2(0,sy), new Vector2(sz,sy), new Vector2(sz,0),
                    new Vector2(0,0), new Vector2(0,sy), new Vector2(sz,sy), new Vector2(sz,0),
                    new Vector2(0,0), new Vector2(0,sz), new Vector2(sx,sz), new Vector2(sx,0),
                    new Vector2(0,0), new Vector2(0,sz), new Vector2(sx,sz), new Vector2(sx,0),
                };
                int[] tris =
                {
                    0,1,2, 0,2,3,
                    4,5,6, 4,6,7,
                    8,9,10, 8,10,11,
                    12,13,14, 12,14,15,
                    16,17,18, 16,18,19,
                    20,21,22, 20,22,23
                };
                var mesh = new Mesh { name = assetName, vertices = v, normals = n, uv = uv, triangles = tris };
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                string meshAssetPath = $"{archMeshDir}/{assetName}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null) AssetDatabase.DeleteAsset(meshAssetPath);
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
                return AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            }

            GameObject SpawnBox(string name, Vector3 pos, Vector3 size, Material mat, Vector3? rotEuler = null, string meshAssetSuffix = null, bool fitFullUV = false)
            {
                var b = new GameObject(name);
                b.transform.position = pos;
                b.transform.localScale = Vector3.one;
                if (rotEuler.HasValue) b.transform.rotation = Quaternion.Euler(rotEuler.Value);
                var mf = b.AddComponent<MeshFilter>();
                string meshAssetName = string.IsNullOrEmpty(meshAssetSuffix) ? $"Box_{name}" : $"Box_{meshAssetSuffix}";
                mf.sharedMesh = CreateWorldScaledBoxMesh(meshAssetName, size, mat == mats["Mat_HazardYellow"] ? 1.8f : 2.8f, fitFullUV);
                var mr = b.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                var col = b.AddComponent<BoxCollider>();
                col.size = size;
                return b;
            }

            GameObject SpawnSM(string name, string fbxName, Vector3 pos, Vector3 scale, Vector3 rotEuler, Material[] slotMats, bool addMeshCollider = true)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Moonbase/Meshes/{fbxName}.fbx");
                if (fbx == null) throw new Exception($"Missing FBX {fbxName}");
                var go = UnityEngine.Object.Instantiate(fbx);
                go.name = name;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(rotEuler);
                go.transform.localScale = scale;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (slotMats != null && slotMats.Length > 0) r.sharedMaterials = slotMats;
                    if (addMeshCollider && r.gameObject.GetComponent<Collider>() == null)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var mc = r.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            mc.convex = false;
                        }
                    }
                }
                return go;
            }

            Light SpawnLight(string name, Vector3 pos, Color col, float intensity, float range)
            {
                var go = new GameObject(name);
                go.transform.position = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.None;
                return l;
            }

            // --- ZONE 1: MINING CORE (Z: -6..30, X: -12..12) ---
            SpawnBox("Z1_Floor", new Vector3(0f, -0.5f, 12f), new Vector3(24f, 1f, 37f), mats["Mat_BaseFloorGrate"]);
            SpawnBox("Z1_Ceiling", new Vector3(0f, 7.4f, 12f), new Vector3(24f, 0.8f, 37f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z1_BackWall", new Vector3(0f, 3.4f, -6.5f), new Vector3(24f, 7.2f, 1.2f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z1_WallWest", new Vector3(-12.5f, 3.4f, 12f), new Vector3(1.2f, 7.2f, 37f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z1_WallEast", new Vector3(12.5f, 3.4f, 12f), new Vector3(1.2f, 7.2f, 37f), mats["Mat_BaseHullMetal"]);

            SpawnBox("Z1_AirlockWall_W", new Vector3(-7.6f, 3.5f, 30f), new Vector3(9.6f, 7.2f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z1_AirlockWall_E", new Vector3(7.6f, 3.5f, 30f), new Vector3(9.6f, 7.2f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z1_AirlockWall_Top", new Vector3(0f, 5.8f, 30f), new Vector3(6.2f, 2.6f, 1.4f), mats["Mat_BaseHullMetal"]);

            foreach (float pz in new[] { 2.5f, 9.5f, 16.5f, 23.5f })
            {
                SpawnBox($"Z1_PillarBaseW_{pz}", new Vector3(-11.35f, 0.45f, pz), new Vector3(1.45f, 0.90f, 1.20f), mats["Mat_BaseHullMetal"]);
                SpawnBox($"Z1_PillarBaseE_{pz}", new Vector3(11.35f, 0.45f, pz), new Vector3(1.45f, 0.90f, 1.20f), mats["Mat_BaseHullMetal"]);
                SpawnBox($"Z1_PillarW_{pz}", new Vector3(-11.4f, 3.65f, pz), new Vector3(1.2f, 5.5f, 0.9f), mats["Mat_HazardYellow"]);
                SpawnBox($"Z1_PillarE_{pz}", new Vector3(11.4f, 3.65f, pz), new Vector3(1.2f, 5.5f, 0.9f), mats["Mat_HazardYellow"]);
                SpawnBox($"Z1_PillarCapW_{pz}", new Vector3(-11.35f, 6.65f, pz), new Vector3(1.45f, 0.50f, 1.20f), mats["Mat_BaseHullMetal"]);
                SpawnBox($"Z1_PillarCapE_{pz}", new Vector3(11.35f, 6.65f, pz), new Vector3(1.45f, 0.50f, 1.20f), mats["Mat_BaseHullMetal"]);
                SpawnBox($"Z1_AlertW_{pz}", new Vector3(-10.8f, 5.25f, pz), new Vector3(0.3f, 2.1f, 0.7f), mats["Mat_AlertRed"], null, null, true);
                SpawnBox($"Z1_AlertE_{pz}", new Vector3(10.8f, 5.25f, pz), new Vector3(0.3f, 2.1f, 0.7f), mats["Mat_AlertRed"], null, null, true);
                SpawnLight($"Z1_Light_{pz}", new Vector3(0f, 5.6f, pz), new Color(0.84f, 0.91f, 1f), 52f, 22f);
            }

            SpawnSM("Z1_HeroDrillRig", "SM_MiningDrillRig", new Vector3(0f, 0f, 11.8f), Vector3.one, new Vector3(0f, 15f, 0f),
                new[] { mats["Mat_BlasterMetal"], mats["Mat_HazardYellow"], mats["Mat_RareEarthCrystal"] });
            SpawnSM("Z1_CrystalCluster_A", "SM_RareEarthCrystal", new Vector3(-3.4f, 0f, 10.5f), Vector3.one * 1.1f, new Vector3(0f, 35f, 0f),
                new[] { mats["Mat_CraterRock"], mats["Mat_RareEarthCrystal"] });
            SpawnSM("Z1_CrystalCluster_B", "SM_RareEarthCrystal", new Vector3(3.6f, 0f, 13.2f), new Vector3(0.95f, 1.2f, 0.95f), new Vector3(0f, -45f, 0f),
                new[] { mats["Mat_CraterRock"], mats["Mat_RareEarthCrystal"] });
            SpawnLight("Z1_CrystalGlow", new Vector3(0f, 2.2f, 11.8f), new Color(0.2f, 0.85f, 1f), 28f, 14f);

            var cratePositions = new[]
            {
                (new Vector3(-2.8f, 0f, 5.2f), 0f),
                (new Vector3(3.1f, 0f, 5.8f), 12f),
                (new Vector3(-3.2f, 0f, 16.5f), 90f),
                (new Vector3(2.8f, 0f, 18.5f), 82f),
                (new Vector3(-1.8f, 0f, 23.5f), 90f),
            };
            foreach (var (cpos, cyaw) in cratePositions)
            {
                SpawnSM($"Z1_Crate_{cpos.z}", "SM_IndustrialCrate", cpos, new Vector3(1.15f, 1.05f, 1.15f), new Vector3(0f, cyaw, 0f),
                    new[] { mats["Mat_BlasterMetal"], mats["Mat_WeatheredCeramic"], mats["Mat_HazardYellow"] });
            }

            MoonbaseAirlockDoor SpawnAirlockDoor(string name, Vector3 pos, bool autoOpen, int idx)
            {
                var go = new GameObject(name);
                go.transform.position = pos;
                var l = SpawnBox("LeftPanel", pos + new Vector3(-1.55f, 2.25f, 0f), new Vector3(3.12f, 4.5f, 0.45f), mats["Mat_HazardYellow"], null, $"{name}_LeftPanel");
                l.transform.SetParent(go.transform, true);
                var r = SpawnBox("RightPanel", pos + new Vector3(1.55f, 2.25f, 0f), new Vector3(3.12f, 4.5f, 0.45f), mats["Mat_HazardYellow"], null, $"{name}_RightPanel");
                r.transform.SetParent(go.transform, true);
                var sl = SpawnLight("StatusLight", pos + new Vector3(0f, 4.7f, -0.9f), Color.red, 18f, 9f);
                sl.transform.SetParent(go.transform, true);

                var door = go.AddComponent<MoonbaseAirlockDoor>();
                door.LeftPanel = l.transform;
                door.RightPanel = r.transform;
                door.StatusLight = sl;
                door.AutoOpenOnApproach = autoOpen;
                door.DoorIndex = idx;

                if (autoOpen)
                {
                    var trig = go.AddComponent<BoxCollider>();
                    trig.isTrigger = true;
                    trig.center = new Vector3(0f, 2f, 0f);
                    trig.size = new Vector3(6.5f, 4f, 8.5f);
                }
                return door;
            }

            MoonbaseConsole SpawnConsole(string name, Vector3 pos, float yaw, string prompt, int idx, MoonbaseAirlockDoor door, MoonbaseEscapePod pod)
            {
                var go = SpawnSM(name, "SM_SciFiConsole", pos, Vector3.one, new Vector3(0f, yaw, 0f),
                    new[] { mats["Mat_BlasterMetal"], mats["Mat_ConsoleScreen"] });
                var sl = SpawnLight("ScreenLight", pos + new Vector3(0f, 1.5f, 0f), new Color(0.18f, 0.8f, 1f), 14f, 7f);
                sl.transform.SetParent(go.transform, true);
                var con = go.AddComponent<MoonbaseConsole>();
                con.PromptText = prompt;
                con.ConsoleIndex = idx;
                con.TargetDoor = door;
                con.TargetEscapePod = pod;
                con.ScreenLight = sl;
                return con;
            }

            var airlock1 = SpawnAirlockDoor("AirlockDoor_1", new Vector3(0f, 0f, 30f), false, 1);
            var airlockConsole = SpawnConsole("AirlockConsole", new Vector3(3.1f, 0f, 27.6f), 180f, "OVERRIDE EXTERIOR AIRLOCK", 1, airlock1, null);

            // --- ZONE 2: EXTERIOR LUNAR CRATER SURFACE (320m x 280m) ---
            SpawnSM("Z2_CraterTerrain", "SM_LunarCraterTerrain", new Vector3(0f, 0f, 50f), Vector3.one, new Vector3(0f, 90f, 0f),
                new[] { mats["Mat_LunarSurface"] }, true);

            void SpawnGravityZone(string name, Vector3 pos, Vector3 size, float gravScale, string label, bool boosterHop, MissionPhase phase)
            {
                var gz = new GameObject(name);
                gz.transform.position = pos;
                var box = gz.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                var comp = gz.AddComponent<MoonbaseGravityZone>();
                comp.ZoneGravityScale = gravScale;
                comp.ZoneDisplayName = label;
                comp.EnableBoosterHop = boosterHop;
                comp.PhaseOnEnter = phase;
                comp.UpdatePhaseOnEnter = true;
            }

            void SpawnCheckpoint(string name, Vector3 pos, string label, int idx)
            {
                var cp = new GameObject(name);
                cp.transform.position = pos;
                var box = cp.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(8f, 5f, 4f);
                var comp = cp.AddComponent<MoonbaseCheckpoint>();
                comp.CheckpointName = label;
                comp.CheckpointIndex = idx;
            }

            SpawnGravityZone("GravityZone_LunarSurface", new Vector3(0f, 6f, 52f), new Vector3(140f, 26f, 43f), 0.42f, "TYCHO CRATER SURFACE (0.42G)", true, MissionPhase.Zone2_LunarSurface);
            SpawnCheckpoint("Checkpoint_LunarSurface", new Vector3(0f, 1.5f, 32.6f), "AIRLOCK EXIT - LUNAR SURFACE", 1);

            foreach (var (hx, hz, hyaw) in new[] { (-25f, 43f, 18f), (-28f, 59.5f, -24f), (27.5f, 46f, -145f), (25f, 64f, 165f) })
            {
                SpawnSM($"Z2_HabModule_{hz}", "SM_LunarHabModule", new Vector3(hx, -0.15f, hz), Vector3.one * 1.05f, new Vector3(0f, hyaw, 0f),
                    new[] { mats["Mat_WeatheredCeramic"], mats["Mat_BlasterMetal"], mats["Mat_VisorChrome"], mats["Mat_SuitOrangeTrim"] });
            }

            var boulders = new[]
            {
                (-9.8f, 37.5f, 1.4f, 25f), (10.2f, 39.0f, 1.3f, -40f), (-13.5f, 46.5f, 1.8f, 70f),
                (-11.0f, 56.0f, 1.6f, 15f), (12.0f, 57.5f, 1.7f, -55f), (-9.5f, 67.5f, 1.5f, 40f),
                (9.8f, 68.5f, 1.5f, -20f), (-32f, 34f, 2.6f, 15f), (-45f, 51f, 3.2f, 85f),
                (-36f, 69f, 2.8f, -30f), (31f, 36f, 2.5f, -50f), (44f, 54f, 3.1f, 40f),
                (35f, 71f, 2.7f, 110f), (-34f, 12f, 2.9f, 20f), (32f, 14f, 2.4f, -75f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                var (bx, bz, sc, byaw) = boulders[i];
                SpawnSM($"Z2_Boulder_{i}", "SM_LunarBoulder", new Vector3(bx, -0.25f, bz), Vector3.one * sc, new Vector3(0f, byaw, 0f), new[] { mats["Mat_CraterRock"] });
            }

            foreach (var (cx, cz, cyaw) in new[] { (-7.8f, 41.5f, 15f), (8.2f, 53.5f, -40f), (-7.6f, 63f, 65f), (-34f, 44f, 30f), (36f, 58f, -55f) })
            {
                SpawnSM($"Z2_Crystal_{cx}_{cz}", "SM_RareEarthCrystal", new Vector3(cx, -0.15f, cz), Vector3.one * 1.25f, new Vector3(0f, cyaw, 0f),
                    new[] { mats["Mat_CraterRock"], mats["Mat_RareEarthCrystal"] });
                SpawnLight($"Z2_CrystalLight_{cx}_{cz}", new Vector3(cx, 1.5f, cz), new Color(0.2f, 0.85f, 1f), 20f, 12f);
            }

            SpawnSM("Z2_LunarRover", "SM_LunarRover", new Vector3(6.2f, 0f, 41.0f), Vector3.one * 1.1f, new Vector3(0f, -28f, 0f),
                new[] { mats["Mat_WeatheredCeramic"], mats["Mat_BlasterMetal"], mats["Mat_VisorChrome"] });

            SpawnBox("Z2_CatwalkRampUp", new Vector3(0f, 1.0f, 40.5f), new Vector3(3.4f, 0.4f, 6.2f), mats["Mat_HazardYellow"], new Vector3(-18.5f, 0f, 0f));
            SpawnBox("Z2_CatwalkDeck_A", new Vector3(0f, 1.95f, 45.3f), new Vector3(3.8f, 0.4f, 4.2f), mats["Mat_BaseFloorGrate"]);
            SpawnBox("Z2_CatwalkDeck_B", new Vector3(0f, 1.95f, 54.8f), new Vector3(3.8f, 0.4f, 6.4f), mats["Mat_BaseFloorGrate"]);
            SpawnBox("Z2_CatwalkRampDown", new Vector3(0f, 1.0f, 60.6f), new Vector3(3.4f, 0.4f, 6.2f), mats["Mat_HazardYellow"], new Vector3(18.5f, 0f, 0f));
            SpawnBox("Z2_CatwalkSideRecovery", new Vector3(4.6f, 0.95f, 54.8f), new Vector3(6.0f, 0.36f, 3.4f), mats["Mat_HazardYellow"], new Vector3(0f, 0f, 18.5f));
            SpawnLight("Z2_JumpGapBeacon", new Vector3(0f, 3.4f, 49.3f), new Color(1.0f, 0.68f, 0.2f), 26f, 14f);

            SpawnBox("Z2_BayWall_W", new Vector3(-10.4f, 4.5f, 74f), new Vector3(15.2f, 9.2f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z2_BayWall_E", new Vector3(10.4f, 4.5f, 74f), new Vector3(15.2f, 9.2f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z2_BayWall_Top", new Vector3(0f, 6.6f, 74f), new Vector3(6.2f, 4.4f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnAirlockDoor("BayDoor_2", new Vector3(0f, 0f, 74f), true, 2);

            // --- ZONE 3: HANGAR BAY ALPHA (Z: 74..106, X: -18..18) ---
            SpawnGravityZone("GravityZone_PodBay", new Vector3(0f, 4.5f, 90f), new Vector3(35f, 16f, 30.4f), 0.70f, "ESCAPE POD BAY ALPHA (0.70G)", true, MissionPhase.Zone3_ReachConsole);
            SpawnCheckpoint("Checkpoint_PodBay", new Vector3(0f, 1.5f, 77f), "ESCAPE POD BAY ALPHA", 2);

            SpawnBox("Z3_HangarFloor", new Vector3(0f, -0.5f, 90f), new Vector3(36f, 1f, 33f), mats["Mat_BaseFloorGrate"]);
            SpawnBox("Z3_BackWall", new Vector3(0f, 5.6f, 106.5f), new Vector3(36f, 12f, 1.4f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z3_WallWest", new Vector3(-18f, 5.6f, 90f), new Vector3(1.4f, 12f, 33f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z3_WallEast", new Vector3(18f, 5.6f, 90f), new Vector3(1.4f, 12f, 33f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z3_RoofEntry", new Vector3(0f, 11.2f, 79.5f), new Vector3(36f, 0.9f, 11f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z3_RoofWest", new Vector3(-13.5f, 11.2f, 94.5f), new Vector3(9f, 0.9f, 22f), mats["Mat_BaseHullMetal"]);
            SpawnBox("Z3_RoofEast", new Vector3(13.5f, 11.2f, 94.5f), new Vector3(9f, 0.9f, 22f), mats["Mat_BaseHullMetal"]);

            foreach (var (hx, hz) in new[] { (-7f, 81f), (7f, 81f), (-9f, 94.5f), (9f, 94.5f) })
            {
                SpawnLight($"Z3_HangarLight_{hx}_{hz}", new Vector3(hx, 8.5f, hz), new Color(0.84f, 0.91f, 1f), 65f, 24f);
            }

            foreach (var (cx, cz, cyaw) in new[] { (-4.5f, 83f, 90f), (4.5f, 83f, 90f), (-6.8f, 89f, 0f), (6.8f, 89f, 0f), (-5.2f, 98.5f, 90f), (5.2f, 98.5f, 90f) })
            {
                SpawnSM($"Z3_CoverCrate_{cx}_{cz}", "SM_IndustrialCrate", new Vector3(cx, 0f, cz), new Vector3(1.3f, 1.08f, 1.2f), new Vector3(0f, cyaw, 0f),
                    new[] { mats["Mat_BlasterMetal"], mats["Mat_WeatheredCeramic"], mats["Mat_HazardYellow"] });
            }

            SpawnSM("Z3_DamagedPod02", "SM_EscapePod_Hull", new Vector3(-11.8f, 0.45f, 94.5f), Vector3.one * 0.95f, new Vector3(22f, -25f, 18f),
                new[] { mats["Mat_PodHullWhite"], mats["Mat_BlasterMetal"], mats["Mat_AlertRed"] });
            SpawnLight("Z3_DamagedPod02_Light", new Vector3(-11.8f, 1.9f, 94.5f), new Color(1f, 0.2f, 0.15f), 22f, 12f);

            // --- HERO ESCAPE POD-01 ---
            var podGo = new GameObject("EscapePod_01");
            podGo.transform.position = new Vector3(0f, 0f, 94.5f);
            var podPad = SpawnBox("LaunchPad", new Vector3(0f, 0.18f, 94.5f), new Vector3(5.6f, 0.36f, 5.6f), mats["Mat_HazardYellow"]);
            podPad.transform.SetParent(podGo.transform, true);

            var podHull = SpawnSM("PodHull", "SM_EscapePod_Hull", new Vector3(0f, 0.35f, 94.5f), Vector3.one, Vector3.zero,
                new[] { mats["Mat_PodHullWhite"], mats["Mat_BlasterMetal"], mats["Mat_EnergyCyan"] });
            podHull.transform.SetParent(podGo.transform, true);

            var exhaust = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            exhaust.name = "ExhaustCone";
            UnityEngine.Object.DestroyImmediate(exhaust.GetComponent<Collider>());
            exhaust.transform.SetParent(podHull.transform, false);
            exhaust.transform.localPosition = new Vector3(0f, -1.2f, 0f);
            exhaust.transform.localScale = new Vector3(1.4f, 1.4f, 1.4f);
            exhaust.GetComponent<Renderer>().sharedMaterial = mats["Mat_EnergyCyan"];

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "BoardingBeacon";
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(podGo.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 0.45f, -3.2f);
            beacon.transform.localScale = new Vector3(2.2f, 0.06f, 2.2f);
            beacon.GetComponent<Renderer>().sharedMaterial = mats["Mat_BeaconGreen"];

            var podLight = SpawnLight("ThrusterLight", new Vector3(0f, 1.5f, 94.5f), new Color(1f, 0.6f, 0.2f), 8f, 18f);
            podLight.transform.SetParent(podGo.transform, true);

            var launchCamAnchor = new GameObject("LaunchCameraAnchor");
            launchCamAnchor.transform.SetParent(podGo.transform, false);
            launchCamAnchor.transform.localPosition = new Vector3(-7.5f, 2.8f, -11.5f);
            launchCamAnchor.transform.LookAt(new Vector3(0f, 16f, 96f));

            var podComp = podGo.AddComponent<MoonbaseEscapePod>();
            podComp.PodHullTransform = podHull.transform;
            podComp.ExhaustCone = exhaust;
            podComp.BoardingBeacon = beacon;
            podComp.ThrusterLight = podLight;
            podComp.LaunchCameraAnchor = launchCamAnchor.transform;
            podComp.WarmupDuration = 35f;

            // Encounter Spawners
            MoonbaseEncounterSpawner SpawnSpawner(string name, Vector3 pos, float yaw, AlienType[] roster, bool autoTrigger, Vector3 trigOffset, Vector3 trigSize)
            {
                var sp = new GameObject(name);
                sp.transform.position = pos;
                sp.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                var box = sp.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = trigOffset;
                box.size = trigSize;
                var comp = sp.AddComponent<MoonbaseEncounterSpawner>();
                comp.WaveRoster = roster;
                comp.TriggerOnPlayerEnter = autoTrigger;
                comp.StalkerPrefab = alienPrefabs[AlienType.Stalker];
                comp.SpitterPrefab = alienPrefabs[AlienType.Spitter];
                comp.EnforcerPrefab = alienPrefabs[AlienType.Enforcer];
                return comp;
            }

            SpawnSpawner("Z1_Spawner_1", new Vector3(-6.5f, 0.05f, 16.5f), 180f, new[] { AlienType.Stalker, AlienType.Stalker, AlienType.Stalker, AlienType.Spitter }, true, new Vector3(6.5f, 1.5f, -9.5f), new Vector3(22f, 5f, 6f));
            SpawnSpawner("Z1_Spawner_2", new Vector3(4.8f, 0.05f, 25.5f), 180f, new[] { AlienType.Stalker, AlienType.Stalker, AlienType.Spitter, AlienType.Spitter }, true, new Vector3(-4.8f, 1.5f, -7.5f), new Vector3(22f, 5f, 6f));
            SpawnSpawner("Z2_Spawner_CraterAmbush", new Vector3(-6.8f, 0.1f, 46.5f), 180f, new[] { AlienType.Stalker, AlienType.Stalker, AlienType.Stalker, AlienType.Spitter, AlienType.Spitter }, true, new Vector3(6.8f, 2f, -8.5f), new Vector3(28f, 7f, 6f));
            SpawnSpawner("Z2_Spawner_BayApproach", new Vector3(0f, 0.1f, 66.5f), 180f, new[] { AlienType.Enforcer, AlienType.Stalker, AlienType.Stalker, AlienType.Spitter, AlienType.Spitter }, true, new Vector3(0f, 2f, -9.5f), new Vector3(28f, 7f, 6f));

            var hs1 = SpawnSpawner("Z3_HoldoutSpawner_1", new Vector3(-12f, 0.05f, 79.5f), 0f, new[] { AlienType.Stalker, AlienType.Stalker, AlienType.Spitter }, false, Vector3.zero, Vector3.one);
            var hs2 = SpawnSpawner("Z3_HoldoutSpawner_2", new Vector3(12f, 0.05f, 79.5f), 0f, new[] { AlienType.Stalker, AlienType.Spitter }, false, Vector3.zero, Vector3.one);
            var hs3 = SpawnSpawner("Z3_HoldoutSpawner_3", new Vector3(-12.5f, 0.05f, 99.5f), 90f, new[] { AlienType.Enforcer, AlienType.Stalker, AlienType.Spitter }, false, Vector3.zero, Vector3.one);
            podComp.HoldoutSpawners = new[] { hs1, hs2, hs3 };

            SpawnConsole("LaunchConsole", new Vector3(0f, 0f, 86.8f), 180f, "INITIATE ESCAPE POD LAUNCH", 2, null, podComp);

            // Pickups (5 Rare-Earth Cores + MedGels + PlasmaCells)
            void SpawnPickup(string name, PickupType kind, Vector3 pos)
            {
                var go = new GameObject(name);
                go.transform.position = pos;
                var trig = go.AddComponent<SphereCollider>();
                trig.isTrigger = true;
                trig.radius = 1.25f;

                GameObject vis;
                if (kind == PickupType.RareEarthCore)
                {
                    vis = SpawnSM("Visual", "SM_DataCore", pos, Vector3.one * 1.15f, Vector3.zero, new[] { mats["Mat_BlasterMetal"], mats["Mat_RareEarthCrystal"] }, false);
                    vis.transform.SetParent(go.transform, true);
                    var l = SpawnLight("CoreGlow", pos + new Vector3(0f, 0.4f, 0f), new Color(0.2f, 0.9f, 1f), 10f, 6.5f);
                    l.transform.SetParent(go.transform, true);
                }
                else
                {
                    vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    vis.name = "Visual";
                    UnityEngine.Object.DestroyImmediate(vis.GetComponent<Collider>());
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                    vis.GetComponent<Renderer>().sharedMaterial = kind == PickupType.MedGel ? mats["Mat_MedGelCase"] : mats["Mat_PlasmaCellCase"];
                }
                var pk = go.AddComponent<MoonbasePickup>();
                pk.Kind = kind;
                pk.SpinVisual = vis.transform;
            }

            SpawnPickup("DataCore_1", PickupType.RareEarthCore, new Vector3(-7.6f, 0.75f, 11.8f));
            SpawnPickup("DataCore_2", PickupType.RareEarthCore, new Vector3(8.2f, 0.75f, 22.0f));
            SpawnPickup("DataCore_3_JumpGap", PickupType.RareEarthCore, new Vector3(0f, 2.90f, 49.3f));
            SpawnPickup("DataCore_4", PickupType.RareEarthCore, new Vector3(-6.8f, 0.75f, 61.2f));
            SpawnPickup("DataCore_5_Hangar", PickupType.RareEarthCore, new Vector3(11.8f, 0.75f, 94.5f));

            SpawnPickup("Z1_MedGel", PickupType.MedGel, new Vector3(7.8f, 0.65f, 14.8f));
            SpawnPickup("Z1_PlasmaCell", PickupType.PlasmaCell, new Vector3(-6.8f, 0.65f, 22.5f));
            SpawnPickup("Z2_MedGel", PickupType.MedGel, new Vector3(0.6f, 2.60f, 55.0f));
            SpawnPickup("Z2_PlasmaCell", PickupType.PlasmaCell, new Vector3(4.2f, 0.65f, 42.5f));
            SpawnPickup("Z3_MedGel_W", PickupType.MedGel, new Vector3(-6.8f, 0.65f, 83.0f));
            SpawnPickup("Z3_MedGel_E", PickupType.MedGel, new Vector3(6.8f, 0.65f, 83.0f));
            SpawnPickup("Z3_PlasmaCell_W", PickupType.PlasmaCell, new Vector3(-8.6f, 0.65f, 90.5f));
            SpawnPickup("Z3_PlasmaCell_E", PickupType.PlasmaCell, new Vector3(8.6f, 0.65f, 90.5f));

            // --- PLAYER: MARCUS VANCE (Photoreal NASA EVA Rig) ---
            var playerGo = new GameObject("MarcusVance_Player");
            playerGo.transform.position = new Vector3(0f, 0.05f, 0f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.82f;
            cc.radius = 0.36f;
            cc.center = new Vector3(0f, 0.91f, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 44f;

            var bodyFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Moonbase/Meshes/SM_EVA_AstronautSkinned.fbx");
            if (bodyFbx == null) throw new Exception("Missing SM_EVA_AstronautSkinned.fbx!");
            var bodyInst = UnityEngine.Object.Instantiate(bodyFbx, playerGo.transform);
            bodyInst.name = "AstronautBody";

            var smr = bodyInst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null) throw new Exception("SM_EVA_AstronautSkinned missing SkinnedMeshRenderer!");
            smr.updateWhenOffscreen = true;
            smr.sharedMaterials = new[]
            {
                mats["Mat_EVASuitFabric"],
                mats["Mat_SuitOrangeTrim"],
                mats["Mat_EVADarkBellows"],
                mats["Mat_BlasterMetal"],
                mats["Mat_EVAMissionPatch"],
                mats["Mat_HeadlampWhite"]
            };

            Transform FindChildRecursive(Transform rootT, string targetName)
            {
                foreach (Transform t in rootT.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == targetName) return t;
                }
                return null;
            }

            Transform hipsT = FindChildRecursive(bodyInst.transform, "Hips");
            Transform spineT = FindChildRecursive(bodyInst.transform, "Spine");
            Transform spine1T = FindChildRecursive(bodyInst.transform, "Spine1");
            Transform chestT = FindChildRecursive(bodyInst.transform, "Chest");
            Transform neckT = FindChildRecursive(bodyInst.transform, "Neck");
            Transform headT = FindChildRecursive(bodyInst.transform, "Head");
            Transform forearmLT = FindChildRecursive(bodyInst.transform, "Forearm_L");

            Transform MakeCharacterSpaceMount(Transform parentBone, string mountName, Vector3 charOffset)
            {
                var m = new GameObject(mountName).transform;
                m.SetParent(parentBone != null ? parentBone : bodyInst.transform, false);
                m.position = playerGo.transform.position + charOffset;
                m.rotation = Quaternion.identity;
                return m;
            }

            Transform headMount = MakeCharacterSpaceMount(headT, "HeadMount", new Vector3(0f, 1.66f, 0.01f));
            Transform chestMount = MakeCharacterSpaceMount(chestT, "ChestMount", new Vector3(0f, 1.25f, 0.02f));
            Transform jetpackMount = MakeCharacterSpaceMount(chestT, "JetpackMount", new Vector3(0f, 1.27f, -0.22f));
            Vector3 leftForeLocalPos = forearmLT != null ? (forearmLT.position - playerGo.transform.position) : new Vector3(-0.27f, 1.15f, 0f);
            Transform wristMount = MakeCharacterSpaceMount(forearmLT, "WristPadMount", leftForeLocalPos + new Vector3(-0.048f, -0.10f, 0.01f));

            // Helmet on HeadMount + Headlamp Spotlight
            var helmet = SpawnSM("EVA_Helmet", "SM_EVA_Helmet", Vector3.zero, Vector3.one, Vector3.zero,
                new[] { mats["Mat_WeatheredCeramic"], mats["Mat_VisorChrome"], mats["Mat_SuitOrangeTrim"], mats["Mat_HeadlampWhite"] }, false);
            helmet.transform.SetParent(headMount, false);

            var hlGo = new GameObject("HelmetHeadlamp");
            hlGo.transform.SetParent(helmet.transform, false);
            hlGo.transform.localPosition = new Vector3(0f, 0.08f, 0.16f);
            var headlamp = hlGo.AddComponent<Light>();
            headlamp.type = LightType.Spot;
            headlamp.intensity = 16f;
            headlamp.range = 28f;
            headlamp.spotAngle = 48f;
            headlamp.color = new Color(1f, 0.97f, 0.92f);

            // Chest Rig on ChestMount
            var chest = SpawnSM("EVA_ChestRig", "SM_EVA_ChestRig", Vector3.zero, Vector3.one, Vector3.zero,
                new[] { mats["Mat_BlasterMetal"], mats["Mat_DarkHoseRubber"], mats["Mat_HeadlampWhite"] }, false);
            chest.transform.SetParent(chestMount, false);

            // Wrist Pad on WristPadMount (Left Forearm)
            var wrist = SpawnSM("EVA_WristPad", "SM_EVA_WristPad", Vector3.zero, Vector3.one, Vector3.zero,
                new[] { mats["Mat_BlasterMetal"], mats["Mat_ConsoleScreen"] }, false);
            wrist.transform.SetParent(wristMount, false);
            wrist.transform.localRotation = Quaternion.Euler(0f, 90f, 90f);

            // Jetpack on JetpackMount — nozzles pointing strictly DOWN (-Y)!
            var jetpack = SpawnSM("SuitJetpack", "SM_SuitJetpack", Vector3.zero, Vector3.one, Vector3.zero,
                new[] { mats["Mat_WeatheredCeramic"], mats["Mat_BlasterMetal"], mats["Mat_SuitOrangeTrim"], mats["Mat_DarkHoseRubber"] }, false);
            jetpack.transform.SetParent(jetpackMount, false);

            GameObject MakeJetFlame(string fname, float sideX)
            {
                var fl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fl.name = fname;
                UnityEngine.Object.DestroyImmediate(fl.GetComponent<Collider>());
                fl.transform.SetParent(jetpack.transform, false);
                fl.transform.localPosition = new Vector3(sideX, -0.45f, -0.08f);
                fl.transform.localScale = new Vector3(0.085f, 0.25f, 0.085f);
                fl.GetComponent<Renderer>().sharedMaterial = mats["Mat_EnergyCyan"];
                fl.SetActive(false);
                return fl;
            }
            var flameL = MakeJetFlame("JetpackFlame_L", -0.105f);
            var flameR = MakeJetFlame("JetpackFlame_R", 0.105f);
            var jetLightGo = new GameObject("JetpackThrusterLight");
            jetLightGo.transform.SetParent(jetpack.transform, false);
            jetLightGo.transform.localPosition = new Vector3(0f, -0.45f, -0.08f);
            var jetLight = jetLightGo.AddComponent<Light>();
            jetLight.type = LightType.Point;
            jetLight.color = new Color(0.28f, 0.85f, 1f);
            jetLight.range = 6f;
            jetLight.enabled = false;

            // Two-Handed Plasma Blaster mounted on Character-Space Chest Anchor -> held with 2-Bone IK!
            var weaponAnchor = MakeCharacterSpaceMount(chestT, "WeaponAnchor", new Vector3(0f, 1.06f, 0f));
            var weaponMount = new GameObject("WeaponMount");
            weaponMount.transform.SetParent(weaponAnchor, false);
            weaponMount.transform.localPosition = new Vector3(0.16f, 0.20f, 0.31f);

            var blaster = SpawnSM("PlasmaBlaster", "SM_PlasmaBlaster", Vector3.zero, Vector3.one, Vector3.zero,
                new[] { mats["Mat_BlasterMetal"], mats["Mat_DarkHoseRubber"], mats["Mat_EnergyCyan"] }, false);
            blaster.transform.SetParent(weaponMount.transform, false);

            var gripTargetGo = new GameObject("RifleGripTarget");
            gripTargetGo.transform.SetParent(blaster.transform, false);
            gripTargetGo.transform.localPosition = new Vector3(0f, -0.08f, -0.04f);

            var foregripTargetGo = new GameObject("RifleForegripTarget");
            foregripTargetGo.transform.SetParent(blaster.transform, false);
            foregripTargetGo.transform.localPosition = new Vector3(-0.02f, -0.04f, 0.36f);

            var muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.transform.SetParent(blaster.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.035f, 0.71f);
            var muzzleLight = muzzleGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(0.3f, 0.9f, 1f);
            muzzleLight.intensity = 7f;
            muzzleLight.range = 6.5f;
            muzzleLight.enabled = false;

            // Wire 21-Bone Skeleton + IK Targets onto AstronautRigAnimator
            var rigAnim = playerGo.AddComponent<AstronautRigAnimator>();
            rigAnim.Hips = hipsT;
            rigAnim.Spine = spineT;
            rigAnim.Spine1 = spine1T;
            rigAnim.Chest = chestT;
            rigAnim.Neck = neckT;
            rigAnim.Head = headT;
            rigAnim.ShoulderL = FindChildRecursive(bodyInst.transform, "Shoulder_L");
            rigAnim.UpperArmL = FindChildRecursive(bodyInst.transform, "UpperArm_L");
            rigAnim.ForearmL = forearmLT;
            rigAnim.HandL = FindChildRecursive(bodyInst.transform, "Hand_L");
            rigAnim.ShoulderR = FindChildRecursive(bodyInst.transform, "Shoulder_R");
            rigAnim.UpperArmR = FindChildRecursive(bodyInst.transform, "UpperArm_R");
            rigAnim.ForearmR = FindChildRecursive(bodyInst.transform, "Forearm_R");
            rigAnim.HandR = FindChildRecursive(bodyInst.transform, "Hand_R");
            rigAnim.ThighL = FindChildRecursive(bodyInst.transform, "Thigh_L");
            rigAnim.ShinL = FindChildRecursive(bodyInst.transform, "Shin_L");
            rigAnim.FootL = FindChildRecursive(bodyInst.transform, "Foot_L");
            rigAnim.ToeL = FindChildRecursive(bodyInst.transform, "Toe_L");
            rigAnim.ThighR = FindChildRecursive(bodyInst.transform, "Thigh_R");
            rigAnim.ShinR = FindChildRecursive(bodyInst.transform, "Shin_R");
            rigAnim.FootR = FindChildRecursive(bodyInst.transform, "Foot_R");
            rigAnim.ToeR = FindChildRecursive(bodyInst.transform, "Toe_R");
            rigAnim.WeaponMount = weaponMount.transform;
            rigAnim.RifleGripTarget = gripTargetGo.transform;
            rigAnim.RifleForegripTarget = foregripTargetGo.transform;
            rigAnim.JetpackFlameL = flameL.transform;
            rigAnim.JetpackFlameR = flameR.transform;
            rigAnim.JetpackLight = jetLight;
            rigAnim.DustMoteMaterial = mats["Mat_DustMote"];

            // Reflection Probes for realistic chrome visors & metallic hulls
            void SpawnReflProbe(string pname, Vector3 pos, Vector3 size, bool boxProj)
            {
                var rp = new GameObject(pname);
                rp.transform.position = pos;
                var probe = rp.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.size = size;
                probe.boxProjection = boxProj;
            }
            SpawnReflProbe("Zone1_ReflectionProbe", new Vector3(0f, 3.5f, 12f), new Vector3(40f, 14f, 45f), true);
            SpawnReflProbe("Zone2_ReflectionProbe", new Vector3(0f, 5.0f, 52f), new Vector3(160f, 45f, 160f), false);
            SpawnReflProbe("Zone3_ReflectionProbe", new Vector3(0f, 5.0f, 90f), new Vector3(45f, 16f, 45f), true);

            // Player Follow Camera
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 1200f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var playerCtrl = playerGo.AddComponent<MoonbasePlayerController>();
            playerCtrl.PlayerCamera = cam;
            playerCtrl.RigAnimator = rigAnim;
            playerCtrl.MuzzlePoint = muzzleGo.transform;
            playerCtrl.MuzzleFlashLight = muzzleLight;
            playerCtrl.HeadlampLight = headlamp;
            playerCtrl.ProjectilePrefab = plasmaBoltPrefab;

            // --- MANAGERS ---
            var audioGo = new GameObject("MoonbaseAudioManager");
            var audioMgr = audioGo.AddComponent<MoonbaseAudioManager>();
            AudioClip LoadWav(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Moonbase/Audio/{name}.wav");
            audioMgr.SfxPlasmaFire = LoadWav("SFX_PlasmaFire");
            audioMgr.SfxPlasmaImpact = LoadWav("SFX_PlasmaImpact");
            audioMgr.SfxReload = LoadWav("SFX_Reload");
            audioMgr.SfxMeleeShove = LoadWav("SFX_MeleeShove");
            audioMgr.SfxThrusterDash = LoadWav("SFX_ThrusterDash");
            audioMgr.SfxLowGJump = LoadWav("SFX_LowGJump");
            audioMgr.SfxBootStep = LoadWav("SFX_BootStep");
            audioMgr.SfxPlayerHit = LoadWav("SFX_PlayerHit");
            audioMgr.SfxAlienHit = LoadWav("SFX_AlienHit");
            audioMgr.SfxAlienAttack = LoadWav("SFX_AlienAttack");
            audioMgr.SfxAlienDeath = LoadWav("SFX_AlienDeath");
            audioMgr.SfxPickup = LoadWav("SFX_Pickup");
            audioMgr.SfxAirlockDoor = LoadWav("SFX_AirlockDoor");
            audioMgr.SfxAlarmPulse = LoadWav("SFX_AlarmPulse");
            audioMgr.SfxPodLaunch = LoadWav("SFX_PodLaunch");

            var briefingCam = new GameObject("BriefingCameraAnchor");
            briefingCam.transform.position = new Vector3(-5.5f, 3.6f, 3.2f);
            briefingCam.transform.LookAt(new Vector3(0f, 1.4f, 11.8f));

            var gmGo = new GameObject("MoonbaseGameMode");
            var gm = gmGo.AddComponent<MoonbaseGameMode>();
            gm.BriefingCameraAnchor = briefingCam.transform;

            var hudGo = new GameObject("MoonbaseHUD");
            var hud = hudGo.AddComponent<MoonbaseHUD>();
            hud.TitleKeyArtSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Moonbase/Textures/T_TitleKeyArt.png");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[MoonbaseBuilder] Saved scene {ScenePath} and updated EditorBuildSettings.");
        }

        private static void VerifyBuiltScene()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>())
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missing > 0)
                {
                    throw new Exception($"GameObject {go.name} has {missing} missing MonoBehaviour script(s)!");
                }
            }

            // 1. Strict Texture, UV, Shader & Submesh Material Audit (Scene + Prefabs)
            var allRenderers = new List<Renderer>(UnityEngine.Object.FindObjectsByType<Renderer>());
            foreach (string pGuid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Moonbase/Prefabs" }))
            {
                var pref = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(pGuid));
                if (pref != null) allRenderers.AddRange(pref.GetComponentsInChildren<Renderer>(true));
            }

            int checkedMats = 0, nullBase = 0, nullBump = 0, nullMs = 0, submeshMismatches = 0, zeroUvMeshes = 0;
            var auditedMats = new HashSet<Material>();
            foreach (var r in allRenderers)
            {
                if (r.sharedMaterials == null || r.sharedMaterials.Length == 0)
                    throw new Exception($"Renderer {r.name} has empty material array!");

                Mesh sharedM = null;
                if (r is SkinnedMeshRenderer smrCheck)
                {
                    sharedM = smrCheck.sharedMesh;
                    if (sharedM == null || sharedM.vertexCount == 0)
                        throw new Exception($"SkinnedMeshRenderer {r.name} has null or empty sharedMesh!");
                }
                else if (r is MeshRenderer)
                {
                    if (!r.TryGetComponent<MeshFilter>(out var mfCheck) || mfCheck.sharedMesh == null || mfCheck.sharedMesh.vertexCount == 0)
                        throw new Exception($"MeshRenderer {r.name} (parent={r.transform.parent?.name}) has missing or empty MeshFilter.sharedMesh!");
                    sharedM = mfCheck.sharedMesh;
                }
                if (sharedM != null)
                {
                    if (r.sharedMaterials.Length != sharedM.subMeshCount)
                    {
                        submeshMismatches++;
                        throw new Exception($"Submesh mismatch on {r.name}: mats={r.sharedMaterials.Length} subMeshes={sharedM.subMeshCount}");
                    }
                    if (sharedM.uv == null || sharedM.uv.Length != sharedM.vertexCount)
                    {
                        zeroUvMeshes++;
                        throw new Exception($"Missing UV channel on mesh {sharedM.name} ({r.name})!");
                    }
                }

                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) throw new Exception($"Renderer {r.name} has NULL material!");
                    if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                        throw new Exception($"Renderer {r.name} material {m.name} uses error shader!");
                    if (!auditedMats.Add(m)) continue;
                    checkedMats++;
                    if (m.shader.name == "Universal Render Pipeline/Lit")
                    {
                        if (m.GetTexture("_BaseMap") == null) nullBase++;
                        if (m.GetTexture("_BumpMap") == null) nullBump++;
                        if (m.GetTexture("_MetallicGlossMap") == null) nullMs++;
                    }
                }
            }
            if (nullBase > 0 || nullBump > 0 || nullMs > 0)
            {
                throw new Exception($"PBR Texture Audit Failed: NullBase={nullBase}, NullBump={nullBump}, NullMS={nullMs}");
            }
            var lunarMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Moonbase/Materials/Mat_LunarSurface.mat");
            if (lunarMat == null || lunarMat.GetTexture("_BaseMap") == null || lunarMat.GetTexture("_NormalMap") == null ||
                lunarMat.GetTexture("_RoughnessMap") == null || lunarMat.GetTexture("_RockBaseMap") == null || lunarMat.GetTexture("_RockNormalMap") == null)
            {
                throw new Exception("Mat_LunarSurface missing required terrain textures!");
            }
            var earthMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Moonbase/Materials/Mat_EarthPlanet.mat");
            if (earthMat == null || earthMat.GetTexture("_BaseMap") == null)
                throw new Exception("Mat_EarthPlanet missing _BaseMap!");
            var hudCheck = UnityEngine.Object.FindAnyObjectByType<MoonbaseHUD>();
            if (hudCheck == null || hudCheck.TitleKeyArtSprite == null)
                throw new Exception("MoonbaseHUD missing TitleKeyArtSprite!");
            Debug.Log($"[TextureAuditOK] Materials={checkedMats} Renderers={allRenderers.Count} NullBase={nullBase} NullBump={nullBump} NullMS={nullMs} SubmeshMismatches={submeshMismatches} ZeroUvMeshes={zeroUvMeshes}");

            // 2. Verify Crater Terrain normals, collider & 16 downward raycast probes across exterior lunar crater
            var terrain = GameObject.Find("Z2_CraterTerrain");
            if (terrain == null) throw new Exception("Missing Z2_CraterTerrain!");
            var mc = terrain.GetComponentInChildren<MeshCollider>();
            if (mc == null || !mc.enabled || mc.convex) throw new Exception("Z2_CraterTerrain must have enabled non-convex MeshCollider!");

            float[] probeCoords = {
                0f, 45f, -30f, 50f, 30f, 50f, -25f, 15f,
                25f, 15f, 0f, 120f, -55f, 50f, 55f, 50f,
                -40f, 35f, 40f, 35f, -40f, 65f, 40f, 65f,
                0f, 35f, 0f, 65f, -15f, 50f, 15f, 50f
            };
            for (int i = 0; i < probeCoords.Length; i += 2)
            {
                float px = probeCoords[i];
                float pz = probeCoords[i + 1];
                if (!Physics.Raycast(new Vector3(px, 60f, pz), Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
                {
                    throw new Exception($"Terrain Physics.Raycast missed at ({px}, {pz})!");
                }
                if (hit.normal.y <= 0.3f)
                {
                    throw new Exception($"Terrain hit normal invalid at ({px}, {pz}): {hit.normal}");
                }
                Debug.Log($"[TerrainProbe] ({px}, {pz}) -> hit={hit.collider.gameObject.name} y={hit.point.y:F2} nY={hit.normal.y:F3}");
            }

            // 3. Verify Player rig alignment (Jetpack downward -Y, Blaster forward +Z)
            var player = UnityEngine.Object.FindAnyObjectByType<MoonbasePlayerController>();
            if (player == null) throw new Exception("Missing MoonbasePlayerController!");
            var jet = GameObject.Find("SuitJetpack");
            var blaster = GameObject.Find("PlasmaBlaster");
            if (jet == null || blaster == null) throw new Exception("Missing SuitJetpack or PlasmaBlaster on player!");

            Bounds jetBounds = jet.GetComponentInChildren<Renderer>().bounds;
            Transform flameT = jet.transform.Find("JetpackFlame_L");
            if (flameT == null) throw new Exception("Missing JetpackFlame_L child on SuitJetpack!");
            Vector3 flameWorldPos = flameT.position;
            Debug.Log($"[PlayerRigDiag] Jetpack centerY={jetBounds.center.y:F3} flameY={flameWorldPos.y:F3}");
            if (flameWorldPos.y >= jetBounds.center.y)
            {
                throw new Exception("Jetpack thrusters must point downward (-Y) below jetpack body!");
            }

            var rigAnim = player.RigAnimator;
            var smr = player.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.bones == null || smr.bones.Length < 19 || smr.sharedMaterials.Length != 6)
                throw new Exception($"Player SkinnedMeshRenderer invalid (smr={smr}, bones={smr?.bones?.Length}, mats={smr?.sharedMaterials?.Length})");
            if (rigAnim == null || rigAnim.Hips == null || rigAnim.Spine == null || rigAnim.Spine1 == null || rigAnim.Chest == null ||
                rigAnim.Neck == null || rigAnim.Head == null || rigAnim.UpperArmL == null || rigAnim.ForearmL == null ||
                rigAnim.HandL == null || rigAnim.UpperArmR == null || rigAnim.ForearmR == null || rigAnim.HandR == null ||
                rigAnim.ThighL == null || rigAnim.ShinL == null || rigAnim.FootL == null || rigAnim.ToeL == null ||
                rigAnim.ThighR == null || rigAnim.ShinR == null || rigAnim.FootR == null || rigAnim.ToeR == null ||
                rigAnim.RifleGripTarget == null || rigAnim.RifleForegripTarget == null)
            {
                throw new Exception("Player AstronautRigAnimator missing required bones or IK targets!");
            }
            if (rigAnim.UpperArmL.position.x >= 0f || rigAnim.UpperArmR.position.x <= 0f)
            {
                throw new Exception($"Player L/R shoulder symmetry inverted! UpperArmL.x={rigAnim.UpperArmL.position.x:F3}, UpperArmR.x={rigAnim.UpperArmR.position.x:F3}");
            }
            Debug.Log($"[PlayerRigDiag] SkinnedBones={smr.bones.Length} UpperArmL.x={rigAnim.UpperArmL.position.x:F3} UpperArmR.x={rigAnim.UpperArmR.position.x:F3}");

            float minSuitY = float.MaxValue, maxSuitY = float.MinValue;
            foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            {
                minSuitY = Mathf.Min(minSuitY, r.bounds.min.y);
                maxSuitY = Mathf.Max(maxSuitY, r.bounds.max.y);
            }
            Debug.Log($"[PlayerRigDiag] AstronautSuit worldY=({minSuitY:F3}..{maxSuitY:F3})");
            if (minSuitY < -0.05f || minSuitY > 0.16f || maxSuitY < 1.70f || maxSuitY > 2.02f)
            {
                throw new Exception($"AstronautSuit bounds out of expected human stance range: ({minSuitY:F3}..{maxSuitY:F3})");
            }

            Bounds blasterBounds = blaster.GetComponentInChildren<Renderer>().bounds;
            Vector3 muzzleLocal = player.transform.InverseTransformPoint(player.MuzzlePoint.position);
            Vector3 blasterCenterLocal = player.transform.InverseTransformPoint(blasterBounds.center);
            Debug.Log($"[PlayerRigDiag] Blaster centerLocal={blasterCenterLocal} muzzleLocal={muzzleLocal}");
            if (muzzleLocal.z <= blasterCenterLocal.z + 0.1f)
            {
                throw new Exception($"PlasmaBlaster muzzle must point +Z forward! centerZ={blasterCenterLocal.z}, muzzleZ={muzzleLocal.z}");
            }

            // 4. Verify gameplay entity counts & references
            var pickups = UnityEngine.Object.FindObjectsByType<MoonbasePickup>();
            int cores = 0;
            foreach (var p in pickups) if (p.Kind == PickupType.RareEarthCore) cores++;
            if (cores != 5) throw new Exception($"Expected 5 Rare-Earth Data Cores, found {cores}");

            var doors = UnityEngine.Object.FindObjectsByType<MoonbaseAirlockDoor>();
            if (doors.Length != 2) throw new Exception($"Expected 2 AirlockDoors, found {doors.Length}");
            foreach (var d in doors)
            {
                if (d.LeftPanel == null || d.RightPanel == null)
                    throw new Exception($"AirlockDoor {d.name} missing LeftPanel or RightPanel!");
                foreach (var panel in new[] { d.LeftPanel, d.RightPanel })
                {
                    var pmf = panel.GetComponent<MeshFilter>();
                    var pmr = panel.GetComponent<MeshRenderer>();
                    if (pmf == null || pmf.sharedMesh == null || pmf.sharedMesh.vertexCount == 0)
                        throw new Exception($"AirlockDoor {d.name}/{panel.name} has null or empty MeshFilter.sharedMesh!");
                    if (pmr == null || pmr.sharedMaterial == null)
                        throw new Exception($"AirlockDoor {d.name}/{panel.name} has null MeshRenderer or sharedMaterial!");
                    Vector3 bsize = pmr.bounds.size;
                    if (bsize.x < 2.5f || bsize.y < 4.0f)
                        throw new Exception($"AirlockDoor {d.name}/{panel.name} bounds too small: {bsize}");
                }
                Debug.Log($"[DoorCheck] {d.name}: Left={d.LeftPanel.GetComponent<MeshFilter>().sharedMesh.name} Right={d.RightPanel.GetComponent<MeshFilter>().sharedMesh.name} sizeL={d.LeftPanel.GetComponent<MeshRenderer>().bounds.size}");
            }

            foreach (float pz in new[] { 2.5f, 9.5f, 16.5f, 23.5f })
            {
                foreach (string pName in new[] { $"Z1_PillarW_{pz}", $"Z1_PillarE_{pz}", $"Z1_PillarBaseW_{pz}", $"Z1_PillarBaseE_{pz}" })
                {
                    var pObj = GameObject.Find(pName);
                    if (pObj == null) throw new Exception($"Missing Zone 1 pillar object: {pName}");
                    var pmf = pObj.GetComponent<MeshFilter>();
                    var pmr = pObj.GetComponent<MeshRenderer>();
                    if (pmf == null || pmf.sharedMesh == null || pmr == null || pmr.sharedMaterial == null)
                        throw new Exception($"Zone 1 pillar {pName} has invalid mesh or material!");
                }
            }

            void CheckUprightBounds(string objName, float minH, float maxH = 99f, float minBottomY = -0.5f)
            {
                var obj = GameObject.Find(objName);
                if (obj == null) throw new Exception($"Missing prop for upright bounds check: {objName}");
                var r = obj.GetComponentInChildren<Renderer>(true);
                if (r == null) throw new Exception($"Prop {objName} has no Renderer!");
                Bounds b = r.bounds;
                if (b.size.y < minH || b.size.y > maxH || b.min.y < minBottomY)
                {
                    throw new Exception($"Prop {objName} failed upright bounds check: size={b.size} min.y={b.min.y:F2} (expected height {minH}..{maxH}, minY>={minBottomY})");
                }
            }

            CheckUprightBounds("Z1_HeroDrillRig", 4.5f, 8.0f, -0.2f);
            CheckUprightBounds("AirlockConsole", 1.2f, 2.5f, -0.2f);
            CheckUprightBounds("Z1_CrystalCluster_A", 1.8f, 4.0f, -0.2f);
            CheckUprightBounds("Z1_Crate_5.2", 0.9f, 1.6f, -0.2f);
            CheckUprightBounds("PodHull", 4.0f, 7.0f, -0.2f);
            CheckUprightBounds("Z2_LunarRover", 1.5f, 3.0f, -0.2f);
            CheckUprightBounds("Z2_HabModule_43", 3.5f, 7.0f, -0.5f);

            var consoles = UnityEngine.Object.FindObjectsByType<MoonbaseConsole>();
            if (consoles.Length != 2) throw new Exception($"Expected 2 Consoles, found {consoles.Length}");
            foreach (var c in consoles)
            {
                if (c.TargetDoor == null && c.TargetEscapePod == null)
                    throw new Exception($"Console {c.name} has neither TargetDoor nor TargetEscapePod!");
            }

            var pod = UnityEngine.Object.FindAnyObjectByType<MoonbaseEscapePod>();
            if (pod == null || pod.HoldoutSpawners == null || pod.HoldoutSpawners.Length != 3)
                throw new Exception("EscapePod_01 or its 3 HoldoutSpawners missing!");

            var spawners = UnityEngine.Object.FindObjectsByType<MoonbaseEncounterSpawner>();
            if (spawners.Length != 7) throw new Exception($"Expected 7 EncounterSpawners, found {spawners.Length}");
            foreach (var s in spawners)
            {
                if (s.StalkerPrefab == null || s.SpitterPrefab == null || s.EnforcerPrefab == null)
                    throw new Exception($"Spawner {s.name} missing alien prefabs! (Stalker={s.StalkerPrefab}, Spitter={s.SpitterPrefab}, Enforcer={s.EnforcerPrefab})");
            }

            var audioMgr = UnityEngine.Object.FindAnyObjectByType<MoonbaseAudioManager>();
            if (audioMgr == null || audioMgr.SfxPlasmaFire == null || audioMgr.SfxPodLaunch == null || audioMgr.SfxBootStep == null)
                throw new Exception("MoonbaseAudioManager missing SFX clips!");

            Debug.Log($"[MoonbaseVerifyOK] Renderers={allRenderers.Count}, Cores={cores}, Spawners={spawners.Length}, Doors={doors.Length}, Consoles={consoles.Length}");
        }

        public static void CaptureZone1Before() => CaptureZone1Screenshots("before");

        public static void CaptureZone1After() => CaptureZone1Screenshots("after");

        private static void CaptureZone1Screenshots(string prefix)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var probe in UnityEngine.Object.FindObjectsByType<ReflectionProbe>())
            {
                probe.RenderProbe();
            }

            string outDir = @"C:\Users\mikeh\.gemini\antigravity\brain\9fd7ec46-7574-401e-96b3-775bedd641c3\scratch";
            Directory.CreateDirectory(outDir);

            var camGo = new GameObject("TempDiagnosticCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 1200f;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;

            var views = new (string name, Vector3 pos, Vector3 lookAt)[]
            {
                ("overview", new Vector3(0f, 2.2f, 0.5f), new Vector3(0f, 1.8f, 15.0f)),
                ("pillar_w_base", new Vector3(-6.2f, 1.3f, 6.2f), new Vector3(-11.2f, 1.1f, 9.5f)),
                ("pillar_e_base", new Vector3(6.2f, 1.3f, 13.0f), new Vector3(11.2f, 1.1f, 16.5f)),
                ("drill_base", new Vector3(-3.5f, 1.3f, 7.8f), new Vector3(0.0f, 0.9f, 11.8f)),
                ("door1", new Vector3(0f, 2.3f, 21.5f), new Vector3(0f, 2.2f, 30.0f)),
                ("player", new Vector3(0.9f, 1.35f, 2.4f), new Vector3(0f, 1.05f, 0f)),
            };

            try
            {
                // Warmup URP/D3D12 texture descriptors after ReflectionProbe render
                camGo.transform.position = views[0].pos;
                camGo.transform.LookAt(views[0].lookAt);
                cam.Render();
                cam.Render();

                foreach (var (vname, pos, lookAt) in views)
                {
                    camGo.transform.position = pos;
                    camGo.transform.LookAt(lookAt);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    byte[] png = tex.EncodeToPNG();
                    string path = Path.Combine(outDir, $"unity_{prefix}_{vname}.png");
                    File.WriteAllBytes(path, png);
                    Debug.Log($"[Screenshot] Saved {path} ({png.Length} bytes)");
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }
    }
}
