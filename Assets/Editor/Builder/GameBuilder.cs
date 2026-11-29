using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BocaDelValle.EditorTools
{
    /// <summary>
    /// Construye el juego completo dentro del editor: configuración del proyecto, materiales, importación
    /// de modelos, Animator Controllers, datos (modos y mejoras), partículas, prefabs, terreno, escena e UI.
    /// Menú: Boca del Valle > Construir todo. Es idempotente: se puede volver a ejecutar.
    /// </summary>
    public static partial class GameBuilder
    {
        public const string Gen = "Assets/Art/Generated";
        public const string Models = "Assets/Art/Models";
        public const string PrefabDir = "Assets/Prefabs";
        public const string DataDir = "Assets/Data";
        public const string ScenePath = "Assets/Scenes/Main.unity";

        class Ctx
        {
            public Material palette, golden, stone, gateStone, holeBlack, holeEdge, rangeLine, placeLine, fxAlpha, fxAdd, fxAlphaSoft, skyDay, skyNight;
            public AnimatorController farmer, rabbit, crow;
            public ModeConfig demo, normal;
            public UpgradeCatalog catalog;
            public readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
            public GameObject fxSwallow, fxDust, fxCollect, fxGolden, fxVacuum, fxMotes;
            public Terrain terrain;
            public Font font;
        }

        [MenuItem("Boca del Valle/1. Generar texturas y audio")]
        public static void GenerateContent()
        {
            EnsureFolders();
            GenTextures.GenerateAll();
            GenAudio.GenerateAll();
            AssetDatabase.Refresh();
            GenTextures.ConfigureImporters();
            GenAudio.ConfigureImporters();
            Debug.Log("[Builder] Texturas y audio generados");
        }

        [MenuItem("Boca del Valle/2. Construir todo")]
        public static void BuildAll()
        {
            EnsureFolders();
            if (GenTextures.Load("Sky_Day") == null || GenAudio.Load("Music_Day") == null) GenerateContent();
            ApplyProjectSettings();
            ConfigureModels();
            var c = new Ctx { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") };
            CreateMaterials(c);
            CreateAnimators(c);
            CreateData(c);
            CreateFx(c);
            CreatePrefabs(c);
            BuildScene(c);
            AssetDatabase.SaveAssets();
            Debug.Log("[Builder] Juego construido: " + ScenePath);
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { Gen, Gen + "/Materials", Gen + "/Animators", Gen + "/Terrain", Gen + "/FX", PrefabDir, DataDir, DataDir + "/Mejoras", "Assets/Scenes" })
                Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ helpers de assets

        static T SaveAsset<T>(T obj, string path) where T : Object
        {
            obj.name = Path.GetFileNameWithoutExtension(path);
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                if (existing is Material em && obj is Material nm)
                {
                    em.shader = nm.shader;
                    em.CopyPropertiesFromMaterial(nm);
                    em.shaderKeywords = nm.shaderKeywords;
                    em.renderQueue = nm.renderQueue;
                    EditorUtility.SetDirty(em);
                    return existing;
                }
                if (existing is ScriptableObject && obj is ScriptableObject)
                {
                    EditorUtility.CopySerialized(obj, existing);
                    EditorUtility.SetDirty(existing);
                    return existing;
                }
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        // ------------------------------------------------------------------ proyecto

        static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "UBB";
            PlayerSettings.productName = "Boca del Valle";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "cl.ubb.bocadelvalle");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "cl.ubb.bocadelvalle");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            // Nombres de las capas (los índices están en Layers.cs)
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            void SetLayer(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
            SetLayer(Layers.Player, "Player");
            SetLayer(Layers.Ground, "Ground");
            SetLayer(Layers.Coin, "Coin");
            SetLayer(Layers.HoleBlocker, "HoleBlocker");
            SetLayer(Layers.Structure, "Structure");
            tagManager.ApplyModifiedProperties();

            for (int l = 0; l < 32; l++) Physics.IgnoreLayerCollision(Layers.HoleBlocker, l, l != Layers.Player);
            Physics.IgnoreLayerCollision(Layers.Coin, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Coin, Layers.Coin, true);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ------------------------------------------------------------------ modelos

        static void ConfigureModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                bool skinned = Path.GetFileName(path).StartsWith("SK_");
                bool changed = !imp.bakeAxisConversion || imp.materialImportMode != ModelImporterMaterialImportMode.None || !imp.isReadable;
                imp.bakeAxisConversion = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importBlendShapes = false;
                imp.isReadable = true;
                if (skinned)
                {
                    imp.animationType = ModelImporterAnimationType.Generic;
                    imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    imp.importAnimation = true;
                    var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
                    foreach (var c in clips)
                    {
                        if (c.name.Contains("|")) c.name = c.name.Substring(c.name.LastIndexOf('|') + 1);
                        if (!c.loopTime) changed = true;
                        c.loopTime = true;
                    }
                    imp.clipAnimations = clips;
                }
                else
                {
                    if (imp.animationType != ModelImporterAnimationType.None) changed = true;
                    imp.animationType = ModelImporterAnimationType.None;
                    imp.importAnimation = false;
                }
                if (changed) imp.SaveAndReimport();
            }

            foreach (var n in new[] { "Palette_BaseColor", "Palette_MaskMap", "Palette_Emission" })
            {
                string p = $"Assets/Art/Textures/{n}.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti == null) continue;
                ti.filterMode = FilterMode.Point;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.sRGBTexture = n != "Palette_MaskMap";
                ti.SaveAndReimport();
            }
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}.fbx");

        // ------------------------------------------------------------------ materiales

        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");

        static Material NewLit(Color color)
        {
            var m = new Material(LitShader);
            m.SetColor("_BaseColor", color);
            return m;
        }

        static Material NewTransparent(string shader, Texture tex, Color color, bool additive)
        {
            var m = new Material(Shader.Find(shader));
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            return m;
        }

        static void CreateMaterials(Ctx c)
        {
            string d = Gen + "/Materials/";
            var pal = NewLit(Color.white);
            pal.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Palette_BaseColor.png"));
            pal.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Palette_MaskMap.png"));
            pal.EnableKeyword("_METALLICSPECGLOSSMAP");
            pal.SetFloat("_Smoothness", 1f);
            pal.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Palette_Emission.png"));
            pal.SetColor("_EmissionColor", Color.white * 1.3f);
            pal.EnableKeyword("_EMISSION");
            pal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            pal.enableInstancing = true;
            c.palette = SaveAsset(pal, d + "M_Palette.mat");

            var gold = NewLit(new Color(1f, 0.78f, 0.2f));
            gold.SetFloat("_Metallic", 0.85f);
            gold.SetFloat("_Smoothness", 0.75f);
            gold.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.15f) * 1.6f);
            gold.EnableKeyword("_EMISSION");
            c.golden = SaveAsset(gold, d + "M_Golden.mat");

            var stone = NewLit(Color.white);
            stone.SetTexture("_BaseMap", GenTextures.Load("StoneBlocks_Albedo"));
            stone.SetTexture("_BumpMap", GenTextures.Load("StoneBlocks_Normal"));
            stone.SetFloat("_BumpScale", 1.2f);
            stone.EnableKeyword("_NORMALMAP");
            stone.SetFloat("_Smoothness", 0.15f);
            c.stone = SaveAsset(stone, d + "M_StoneBlocks.mat");

            // Piedra de las puertas: más cálida y oscura, para distinguir la parte de la muralla que se derrumba
            var gateStone = NewLit(new Color(0.78f, 0.6f, 0.45f));
            gateStone.SetTexture("_BaseMap", GenTextures.Load("StoneBlocks_Albedo"));
            gateStone.SetTexture("_BumpMap", GenTextures.Load("StoneBlocks_Normal"));
            gateStone.SetFloat("_BumpScale", 1.2f);
            gateStone.EnableKeyword("_NORMALMAP");
            gateStone.SetFloat("_Smoothness", 0.15f);
            c.gateStone = SaveAsset(gateStone, d + "M_GateStone.mat");

            var black = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            black.SetColor("_BaseColor", new Color(0.005f, 0f, 0.012f));
            black.SetFloat("_Cull", 0f);
            c.holeBlack = SaveAsset(black, d + "M_HoleBlack.mat");

            c.holeEdge = SaveAsset(NewTransparent("Universal Render Pipeline/Unlit", GenTextures.Load("Hole_EdgeGradient"), Color.white, false), d + "M_HoleEdge.mat");
            c.rangeLine = SaveAsset(NewTransparent("Universal Render Pipeline/Unlit", null, new Color(1f, 0.95f, 0.7f, 0.35f), false), d + "M_RangeLine.mat");
            c.placeLine = SaveAsset(NewTransparent("Universal Render Pipeline/Particles/Unlit", null, Color.white, false), d + "M_PlaceLine.mat");
            c.fxAlpha = SaveAsset(NewTransparent("Universal Render Pipeline/Particles/Unlit", GenTextures.Load("FX_Soft"), Color.white, false), d + "M_FX_Soft.mat");
            c.fxAdd = SaveAsset(NewTransparent("Universal Render Pipeline/Particles/Unlit", GenTextures.Load("FX_Star"), Color.white, true), d + "M_FX_Sparkle.mat");

            Material Sky(Texture t)
            {
                var m = new Material(Shader.Find("Skybox/Panoramic"));
                m.SetTexture("_MainTex", t);
                m.SetFloat("_Mapping", 1f);
                m.SetFloat("_ImageType", 0f);
                m.SetFloat("_Exposure", 1f);
                return m;
            }
            c.skyDay = SaveAsset(Sky(GenTextures.Load("Sky_Day")), d + "M_SkyDay.mat");
            c.skyNight = SaveAsset(Sky(GenTextures.Load("Sky_Night")), d + "M_SkyNight.mat");
        }

        // ------------------------------------------------------------------ animators

        static AnimationClip Clip(string fbx, string clip)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath($"{Models}/{fbx}.fbx").OfType<AnimationClip>()
                .Where(a => !a.name.StartsWith("__preview__")).ToArray();
            return clips.FirstOrDefault(a => a.name == clip) ?? clips.FirstOrDefault(a => a.name.EndsWith("|" + clip));
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion m, Vector3 pos)
        {
            var s = sm.AddState(name, pos);
            s.motion = m;
            return s;
        }

        static void Link(AnimatorState from, AnimatorState to, params (AnimatorConditionMode mode, float threshold, string param)[] conds)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.15f;
            foreach (var cd in conds) t.AddCondition(cd.mode, cd.threshold, cd.param);
        }

        static AnimatorController NewController(string name)
        {
            string path = $"{Gen}/Animators/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        static void CreateAnimators(Ctx c)
        {
            // Granjero: Idle / Walk / HoldIdle / HoldWalk
            var ac = NewController("AC_Farmer");
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Holding", AnimatorControllerParameterType.Bool);
            var sm = ac.layers[0].stateMachine;
            var idle = State(sm, "Idle", Clip("SK_Farmer", "Idle"), new Vector3(300, 0));
            var walk = State(sm, "Walk", Clip("SK_Farmer", "Walk"), new Vector3(550, 0));
            var hidle = State(sm, "HoldIdle", Clip("SK_Farmer", "HoldIdle"), new Vector3(300, 150));
            var hwalk = State(sm, "HoldWalk", Clip("SK_Farmer", "HoldWalk"), new Vector3(550, 150));
            sm.defaultState = idle;
            Link(idle, walk, (AnimatorConditionMode.Greater, 0.2f, "Speed"), (AnimatorConditionMode.IfNot, 0, "Holding"));
            Link(walk, idle, (AnimatorConditionMode.Less, 0.15f, "Speed"));
            Link(idle, hidle, (AnimatorConditionMode.If, 0, "Holding"));
            Link(hidle, idle, (AnimatorConditionMode.IfNot, 0, "Holding"));
            Link(hidle, hwalk, (AnimatorConditionMode.Greater, 0.2f, "Speed"));
            Link(hwalk, hidle, (AnimatorConditionMode.Less, 0.15f, "Speed"));
            Link(walk, hwalk, (AnimatorConditionMode.If, 0, "Holding"));
            Link(hwalk, walk, (AnimatorConditionMode.IfNot, 0, "Holding"));
            c.farmer = ac;

            // Conejo: Idle <-> Hop
            var rc = NewController("AC_Rabbit");
            rc.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            var rsm = rc.layers[0].stateMachine;
            var ri = State(rsm, "Idle", Clip("SK_Rabbit", "Idle"), new Vector3(300, 0));
            var rh = State(rsm, "Hop", Clip("SK_Rabbit", "Hop"), new Vector3(550, 0));
            rsm.defaultState = ri;
            Link(ri, rh, (AnimatorConditionMode.If, 0, "Moving"));
            Link(rh, ri, (AnimatorConditionMode.IfNot, 0, "Moving"));
            c.rabbit = rc;

            // Cuervo: Idle <-> Fly
            var cc = NewController("AC_Crow");
            cc.AddParameter("Flying", AnimatorControllerParameterType.Bool);
            var csm = cc.layers[0].stateMachine;
            var ci = State(csm, "Idle", Clip("SK_Crow", "Idle"), new Vector3(300, 0));
            var cf = State(csm, "Fly", Clip("SK_Crow", "Fly"), new Vector3(550, 0));
            csm.defaultState = ci;
            Link(ci, cf, (AnimatorConditionMode.If, 0, "Flying"));
            Link(cf, ci, (AnimatorConditionMode.IfNot, 0, "Flying"));
            c.crow = cc;
        }

        // ------------------------------------------------------------------ datos

        static UpgradeDef Upg(UpgradeId id, string title, string desc, Currency cur, int[] costs, params UpgradeId[] req)
        {
            var u = ScriptableObject.CreateInstance<UpgradeDef>();
            u.id = id; u.title = title; u.description = desc; u.currency = cur; u.costs = costs; u.requires = req;
            u.name = id.ToString();
            return SaveAsset(u, $"{DataDir}/Mejoras/{(int)id:00}_{id}.asset");
        }

        static void CreateData(Ctx c)
        {
            var demo = ScriptableObject.CreateInstance<ModeConfig>();
            demo.displayName = "Demo";
            demo.description = "3 días con cuotas suaves. Cumple las tres y ganas.";            demo.daysToWin = 3;
            demo.dayDuration = 150f;
            demo.quotas = new[] { 5, 10, 20 };
            demo.quotaGrowth = 1.4f;
            c.demo = SaveAsset(demo, $"{DataDir}/Modo_Demo.asset");

            var normal = ScriptableObject.CreateInstance<ModeConfig>();
            normal.displayName = "Normal";
            normal.description = "Infinito: días más largos y cuotas que no paran de crecer. ¿Cuánto aguantas?";
            normal.daysToWin = 0;
            normal.dayDuration = 210f;
            normal.quotas = new[] { 5, 10, 18, 30, 55, 100, 180, 320 };
            normal.quotaGrowth = 1.5f; // desde el día 9: x1.5 por día (día 9 = 480, día 10 = 720)
            c.normal = SaveAsset(normal, $"{DataDir}/Modo_Normal.asset");

            var C = Currency.Coins; var P = Currency.Points;
            var list = new List<UpgradeDef>
            {
                Upg(UpgradeId.Speed, "Botas ligeras", "Caminas más rápido.", C, new[] { 4, 10, 25, 60, 130, 280, 540, 950 }),
                Upg(UpgradeId.DayLength, "Días más largos", "El día dura más: empieza en 1:00 y sube hasta 3:30 en Normal (2:30 en la Demo), en 6 niveles.", C, new[] { 5, 15, 40, 110, 260, 600 }),
                Upg(UpgradeId.MoreFruit, "Abono", "Los arbustos dan más fruta y más seguido.", C, new[] { 5, 12, 30, 75, 170, 380, 800, 1500 }),
                Upg(UpgradeId.GoldenChance, "Fruta dorada", "+3% de probabilidad de fruta dorada (vale x5).", C, new[] { 10, 25, 55, 120, 260, 560, 1100, 2100 }),
                Upg(UpgradeId.Vacuum, "Aspiradora", "Mantén Aspirar para atraer cosas. Lanzar las dispara; si lo mantienes, dispara cada vez más rápido.", C, new[] { 35 }),
                Upg(UpgradeId.VacuumCapacity, "Depósito más grande", "La aspiradora guarda más objetos (3 > 5 > 8 > 12 > 16 > 20 > 25 > 30 > 40).", C, new[] { 8, 20, 50, 110, 240, 480, 900, 1600 }, UpgradeId.Vacuum),
                Upg(UpgradeId.HoleRange, "Correa del agujero", "El agujero puede alejarse más de su lugar de origen (8 > 12 > 16 > 21 > 27 > 34 > 42 m > sin límite).", C, new[] { 6, 15, 40, 100, 240, 520, 1100 }),
                Upg(UpgradeId.FruitType, "Mejores semillas", "Los arbustos dan manzanas (3) y luego calabazas (8) en vez de bayas.", P, new[] { 40, 300 }),
                Upg(UpgradeId.HoleSize, "Agujero más grande", "El agujero crece y puede tragar objetos más grandes (hasta árboles).", P, new[] { 10, 45, 160, 450, 1100, 2200 }),
                Upg(UpgradeId.VacuumPower, "Motor de aspiradora", "Aspira objetos más grandes (hasta árboles); después, más alcance y más fuerza.", P, new[] { 20, 80, 260, 700, 1500 }, UpgradeId.Vacuum),
                Upg(UpgradeId.BreakWall, "Romper muro", "Derrumba el siguiente muro de piedra y abre una zona nueva.", P, new[] { 30, 160, 600 }),
            };
            var cat = ScriptableObject.CreateInstance<UpgradeCatalog>();
            cat.upgrades = list;
            c.catalog = SaveAsset(cat, $"{DataDir}/CatalogoMejoras.asset");
            c.catalog.upgrades = list;
            EditorUtility.SetDirty(c.catalog);
        }
    }
}
