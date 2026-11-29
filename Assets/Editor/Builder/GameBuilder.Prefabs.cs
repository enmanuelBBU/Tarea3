using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BocaDelValle.EditorTools
{
    public static partial class GameBuilder
    {
        // ------------------------------------------------------------------ partículas

        static GameObject SaveFx(GameObject go)
        {
            string path = $"{Gen}/FX/{go.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject NewFx(string name, Material mat, bool loop, Action<ParticleSystem> setup)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.loop = loop;
            main.playOnAwake = loop;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            setup(ps);
            return SaveFx(go);
        }

        static ParticleSystem.MinMaxGradient Fade(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static void CreateFx(Ctx c)
        {
            // 1) El agujero traga algo: remolino oscuro hacia arriba
            c.fxSwallow = NewFx("FX_Swallow", c.fxAlpha, false, ps =>
            {
                var m = ps.main;
                m.duration = 1f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.15f, 0.7f), new Color(0.15f, 0.02f, 0.25f));
                m.gravityModifier = 0.4f;
                var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.6f; sh.rotation = new Vector3(-90, 0, 0);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, new Color(0.3f, 0.3f, 0.3f));
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            });
            // 2) Derrumbe del muro: polvo
            c.fxDust = NewFx("FX_WallDust", c.fxAlpha, false, ps =>
            {
                var m = ps.main;
                m.duration = 2f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.55f, 0.48f, 0.7f), new Color(0.45f, 0.4f, 0.35f, 0.6f));
                m.gravityModifier = -0.03f;
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(11f, 3.5f, 1.5f); sh.position = new Vector3(0, 1.8f, 0);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
            });
            // 3) Recoger una moneda: chispas doradas
            c.fxCollect = NewFx("FX_CoinCollect", c.fxAdd, false, ps =>
            {
                var m = ps.main;
                m.duration = 0.5f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 1f, 0.7f));
                m.playOnAwake = true;
                var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            });
            // 4) Brillo continuo de la fruta / moneda dorada
            c.fxGolden = NewFx("FX_GoldenGlow", c.fxAdd, true, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.2f), new Color(1f, 1f, 0.6f));
                m.maxParticles = 20;
                var em = ps.emission; em.rateOverTime = 9;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            });
            // 5) Succión de la aspiradora: partículas que convergen hacia la boquilla
            c.fxVacuum = NewFx("FX_VacuumSuction", c.fxAdd, true, ps =>
            {
                var m = ps.main;
                m.playOnAwake = false;
                m.startLifetime = 0.38f;
                m.startSpeed = 12f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 1f, 0.95f, 0.7f), new Color(1f, 1f, 1f, 0.5f));
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = ps.emission; em.rateOverTime = 70;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 0f; sh.radius = 1.6f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.radial = new ParticleSystem.MinMaxCurve(-4f);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            });
            // 6) Motas que salen del agujero (ambiente)
            c.fxMotes = NewFx("FX_HoleMotes", c.fxAdd, true, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.25f, 0.9f, 0.8f), new Color(0.3f, 0.1f, 0.6f, 0.6f));
                var em = ps.emission; em.rateOverTime = 7;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.8f; sh.rotation = new Vector3(-90, 0, 0);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            });
        }

        // ------------------------------------------------------------------ prefabs

        static GameObject AddModel(Ctx c, Transform parent, string fbx, bool colliders, bool convex)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Model(fbx));
            model.name = "Model";
            model.transform.SetParent(parent, false);
            // Los FBX de Blender quedan mirando a -Z: se giran para que el frente sea +Z (forward de Unity).
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterials = new[] { c.palette };
            if (colliders)
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = convex;
                }
            return model;
        }

        static GameObject SavePrefab(Ctx c, GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            c.prefabs[prefab.name] = prefab;
            return prefab;
        }

        static void MakeEdible(Ctx c, string name, string fbx, string display, EdibleKind kind, int size, int value, float mass, bool kinematic, float modelScale = 1f)
        {
            var root = new GameObject(name);
            var model = AddModel(c, root.transform, fbx, true, true);
            if (!Mathf.Approximately(modelScale, 1f)) model.transform.localScale *= modelScale;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.angularDamping = 0.3f;
            rb.collisionDetectionMode = kind == EdibleKind.Fruit ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.Discrete;
            var e = root.AddComponent<Edible>();
            e.displayName = display;
            e.kind = kind;
            e.size = size;
            e.value = value;
            e.startKinematic = kinematic;
            e.goldenMaterial = c.golden;
            if (kind == EdibleKind.Fruit)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(c.fxGolden, root.transform);
                g.transform.localPosition = new Vector3(0, 0.15f, 0);
                g.SetActive(false);
                e.goldenFx = g;
            }
            SavePrefab(c, root);
        }

        static void MakeStatic(Ctx c, string name, string fbx, int layer)
        {
            // Sin "static": la casa, la cama, la mesa y los faroles se mudan juntos (y el batching estático no se puede mover)
            var root = new GameObject(name);
            var model = AddModel(c, root.transform, fbx, true, false);
            root.layer = layer;
            foreach (var t in model.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
            SavePrefab(c, root);
        }

        static void CreatePrefabs(Ctx c)
        {
            // Fruta (monedas)
            MakeEdible(c, "Fruit_Berry", "SM_Berry", "Baya", EdibleKind.Fruit, 1, 1, 0.3f, false);
            MakeEdible(c, "Fruit_Apple", "SM_Apple", "Manzana", EdibleKind.Fruit, 1, 3, 0.4f, false);
            MakeEdible(c, "Fruit_Pumpkin", "SM_Pumpkin", "Calabaza", EdibleKind.Fruit, 2, 8, 3f, false, 1.85f);
            // Objetos (puntos ~ tamaño²); los de tamaño 2..5 se escalan para que claramente no quepan en niveles anteriores
            MakeEdible(c, "Obj_RockSmall", "SM_RockSmall", "Piedra", EdibleKind.Object, 1, 1, 2f, false);
            MakeEdible(c, "Obj_Mushroom", "SM_Mushroom", "Hongo", EdibleKind.Object, 1, 1, 0.3f, false);
            MakeEdible(c, "Obj_Chair", "SM_Chair", "Silla", EdibleKind.Object, 2, 4, 4f, false, 1.85f);
            MakeEdible(c, "Obj_Fence", "SM_Fence", "Cerca", EdibleKind.Object, 2, 4, 6f, true, 1.35f);
            MakeEdible(c, "Obj_Crate", "SM_Crate", "Caja", EdibleKind.Object, 2, 4, 6f, false, 1.90f);
            MakeEdible(c, "Obj_Barrel", "SM_Barrel", "Barril", EdibleKind.Object, 2, 4, 8f, false, 2.00f);
            MakeEdible(c, "Obj_Stump", "SM_Stump", "Tocón", EdibleKind.Object, 3, 9, 25f, true, 1.85f);
            MakeEdible(c, "Obj_Log", "SM_Log", "Tronco", EdibleKind.Object, 3, 9, 30f, false, 1.45f);
            MakeEdible(c, "Obj_Table", "SM_Table", "Mesa", EdibleKind.Object, 3, 9, 15f, false, 1.60f);
            MakeEdible(c, "Obj_Crystal", "SM_Crystal", "Cristal", EdibleKind.Object, 3, 12, 20f, true, 2.20f);
            MakeEdible(c, "Obj_RockBig", "SM_RockBig", "Roca grande", EdibleKind.Object, 4, 16, 80f, true, 1.45f);
            MakeEdible(c, "Obj_Cart", "SM_Cart", "Carreta", EdibleKind.Object, 4, 16, 50f, false, 1.45f);
            MakeEdible(c, "Obj_TreeRound", "SM_TreeRound", "Árbol", EdibleKind.Object, 5, 25, 150f, true, 1.55f);
            MakeEdible(c, "Obj_TreePine", "SM_TreePine", "Pino", EdibleKind.Object, 5, 25, 150f, true, 1.65f);

            // Estáticos
            MakeStatic(c, "Static_House", "SM_House", Layers.Structure);
            MakeStatic(c, "Static_Bed", "SM_Bed", Layers.Structure);
            MakeStatic(c, "Static_Workbench", "SM_Workbench", Layers.Structure);
            MakeStatic(c, "Static_LampPost", "SM_LampPost", Layers.Structure);

            // Arbusto de fruta (estático con spawner)
            {
                var root = new GameObject("BerryBush");
                AddModel(c, root.transform, "SM_BerryBush", true, true);
                var bush = root.AddComponent<FruitBush>();
                bush.fruitPrefabs = new[]
                {
                    c.prefabs["Fruit_Berry"].GetComponent<Edible>(),
                    c.prefabs["Fruit_Apple"].GetComponent<Edible>(),
                    c.prefabs["Fruit_Pumpkin"].GetComponent<Edible>()
                };
                SavePrefab(c, root);
            }

            // Bloque de muro (cubo con textura de piedra + normal map)
            {
                var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
                root.name = "WallBlock";
                root.transform.localScale = new Vector3(1.3f, 0.8f, 0.9f);
                root.GetComponent<Renderer>().sharedMaterial = c.stone;
                var rb = root.AddComponent<Rigidbody>();
                rb.mass = 5f;
                var e = root.AddComponent<Edible>();
                e.displayName = "Bloque de piedra";
                e.kind = EdibleKind.Object;
                e.size = 1;
                e.value = 1;
                e.startKinematic = true;
                SavePrefab(c, root);
            }

            // Moneda
            {
                var root = new GameObject("Coin");
                root.layer = Layers.Coin;
                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                var model = AddModel(c, visual.transform, "SM_Coin", false, false);
                model.transform.localPosition = new Vector3(0, -0.22f, 0);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = c.golden;
                foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Coin;
                var col = root.AddComponent<SphereCollider>();
                col.radius = 0.2f;
                var rb = root.AddComponent<Rigidbody>();
                rb.mass = 0.3f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var coin = root.AddComponent<Coin>();
                coin.visual = visual.transform;
                coin.collectFxPrefab = c.fxCollect.GetComponent<ParticleSystem>();
                // Tipos según valor: bronce (1-2), plata (3-7), oro (8-24), gema (25+). Todas brillan un poco de noche.
                Material CoinMat(string n, Color col, Color emission, float metallic, float smooth)
                {
                    var m = NewLit(col);
                    m.SetFloat("_Metallic", metallic);
                    m.SetFloat("_Smoothness", smooth);
                    m.SetColor("_EmissionColor", emission);
                    m.EnableKeyword("_EMISSION");
                    m.enableInstancing = true;
                    return SaveAsset(m, $"{Gen}/Materials/{n}.mat");
                }
                coin.tierMaterials = new[]
                {
                    CoinMat("M_Coin_Bronce", new Color(0.78f, 0.42f, 0.2f), new Color(0.6f, 0.25f, 0.08f) * 2.4f, 0.8f, 0.6f),
                    CoinMat("M_Coin_Plata", new Color(0.82f, 0.86f, 0.92f), new Color(0.5f, 0.6f, 0.75f) * 2.2f, 0.9f, 0.8f),
                    c.golden,
                    CoinMat("M_Coin_Gema", new Color(0.62f, 0.25f, 0.95f), new Color(0.55f, 0.15f, 1f) * 2.8f, 0.3f, 0.9f),
                };
                coin.tierMinValue = new[] { 1, 3, 8, 25 };
                var g = (GameObject)PrefabUtility.InstantiatePrefab(c.fxGolden, root.transform);
                g.SetActive(false);
                coin.goldenFx = g;
                SavePrefab(c, root);
            }

            // Fauna
            MakeCritter(c, "Critter_Rabbit", "SK_Rabbit", c.rabbit, Critter.Kind.Rabbit);
            MakeCritter(c, "Critter_Crow", "SK_Crow", c.crow, Critter.Kind.Crow);
        }

        static void MakeCritter(Ctx c, string name, string fbx, RuntimeAnimatorController ac, Critter.Kind kind)
        {
            var root = new GameObject(name);
            var model = AddModel(c, root.transform, fbx, false, false);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var cr = root.AddComponent<Critter>();
            cr.kind = kind;
            cr.animator = anim;
            cr.speed = kind == Critter.Kind.Rabbit ? 2.2f : 3f;
            SavePrefab(c, root);
        }
    }
}
