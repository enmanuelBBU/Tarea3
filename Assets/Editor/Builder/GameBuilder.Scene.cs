using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BocaDelValle.EditorTools
{
    public static partial class GameBuilder
    {
        const float MapSize = 90f;           // valle compacto de 90 x 90 m
        const float Half = MapSize / 2f;     // cerros divisorios en x = Half y z = Half
        const float Quarter = MapSize / 4f;
        const float MaxHeight = 40f;
        const int HeightRes = 513;
        const float EdgeMargin = 11f;        // donde empiezan a subir los cerros del borde
        const float RidgeClear = 7f;         // media anchura de los cerros entre zonas
        static readonly Vector2 HousePos = new Vector2(19f, 19f);
        static readonly Vector2 HoleStart = new Vector2(30f, 31f);
        // Pasos entre zonas (donde van los muros): sobre el cerro x=Half en z=Quarter y z=Half+Quarter, y sobre el cerro z=Half en x=Half+Quarter
        static readonly Vector2[] Passes = { new Vector2(Half, Quarter), new Vector2(Half + Quarter, Half), new Vector2(Half, Half + Quarter) };

        // ------------------------------------------------------------------ heightmap propio

        static float N(float x, float z, int seed) => GenTextures.Value(x, z, 4096, seed);

        static float Fbm2(float x, float z, int seed, int oct = 4)
        {
            float s = 0, a = 0.5f, f = 1, norm = 0;
            for (int i = 0; i < oct; i++) { s += a * N(x * f, z * f, seed + i * 17); norm += a; a *= 0.5f; f *= 2; }
            return s / norm;
        }

        static float SmoothBand(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>Altura del valle en metros para una posición del mundo (0..MapSize).</summary>
        public static float ValleyHeight(float x, float z)
        {
            float h = 3f + 1.4f * Fbm2(x / 50f + 100, z / 50f + 100, 1);
            bool east = x >= Half, north = z >= Half;
            if (east && north) h += 1.8f * Fbm2(x / 22f, z / 22f, 7);                       // Bosque: lomas suaves
            if (east && !north) h += 3.2f * Mathf.Pow(1f - Mathf.Abs(Fbm2(x / 30f, z / 30f, 9) * 2 - 1), 2f); // Cantera: irregular
            if (!east && north) h += 0.5f * Fbm2(x / 15f, z / 15f, 11);                       // Granja: plana

            float flat = Mathf.Max(1f - SmoothBand(7f, 13f, Vector2.Distance(new Vector2(x, z), HousePos)),
                                   1f - SmoothBand(5f, 11f, Vector2.Distance(new Vector2(x, z), HoleStart)));
            h = Mathf.Lerp(h, 3.3f, flat);

            float RidgeProfile(float d) => 1f - SmoothBand(2f, RidgeClear - 0.5f, d);
            float PassMask(float t, float a, float b, bool hasA, bool hasB)
            {
                float m = 1f;
                if (hasA) m = Mathf.Min(m, SmoothBand(4.5f, 8f, Mathf.Abs(t - a)));
                if (hasB) m = Mathf.Min(m, SmoothBand(4.5f, 8f, Mathf.Abs(t - b)));
                return m;
            }
            float rx = RidgeProfile(Mathf.Abs(x - Half)) * PassMask(z, Quarter, Half + Quarter, true, true);
            float rz = RidgeProfile(Mathf.Abs(z - Half)) * PassMask(x, Half + Quarter, 0f, true, false);
            h += Mathf.Max(rx, rz) * (9f + 3f * Fbm2(x / 12f, z / 12f, 21));

            float edge = Mathf.Min(Mathf.Min(x, z), Mathf.Min(MapSize - x, MapSize - z));
            h += (1f - SmoothBand(4f, EdgeMargin, edge)) * (13f + 6f * Fbm2(x / 18f, z / 18f, 31));
            return h;
        }

        static float[,] WriteHeightmap()
        {
            var heights = new float[HeightRes, HeightRes];
            var raw = new byte[HeightRes * HeightRes * 2];
            var png = new Texture2D(HeightRes, HeightRes, TextureFormat.RGB24, false);
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    float x = xi / (float)(HeightRes - 1) * MapSize, z = zi / (float)(HeightRes - 1) * MapSize;
                    float v = Mathf.Clamp01(ValleyHeight(x, z) / MaxHeight);
                    ushort u = (ushort)Mathf.RoundToInt(v * 65535f);
                    int i = (zi * HeightRes + xi) * 2;
                    raw[i] = (byte)(u & 0xFF);
                    raw[i + 1] = (byte)(u >> 8);
                    png.SetPixel(xi, zi, new Color(v, v, v));
                }
            Directory.CreateDirectory(Gen + "/Terrain");
            File.WriteAllBytes(Gen + "/Terrain/Valley_Heightmap.raw", raw);
            File.WriteAllBytes(Gen + "/Terrain/Valley_Heightmap.png", png.EncodeToPNG());
            Object.DestroyImmediate(png);
            // Se vuelve a leer el .raw (16 bits, little endian) igual que hace el importador de heightmaps de Unity
            var bytes = File.ReadAllBytes(Gen + "/Terrain/Valley_Heightmap.raw");
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    int i = (zi * HeightRes + xi) * 2;
                    heights[zi, xi] = (bytes[i] | (bytes[i + 1] << 8)) / 65535f;
                }
            return heights;
        }

        static TerrainLayer MakeLayer(string name, float tile)
        {
            var l = new TerrainLayer
            {
                diffuseTexture = GenTextures.Load(name + "_Albedo"),
                normalMapTexture = GenTextures.Load(name + "_Normal"),
                tileSize = new Vector2(tile, tile),
                normalScale = 1f,
                smoothness = 0.05f
            };
            return SaveAsset(l, $"{Gen}/Terrain/TL_{name}.terrainlayer");
        }

        static Terrain BuildTerrain()
        {
            string tdPath = Gen + "/Terrain/ValleyTerrain.asset";
            AssetDatabase.DeleteAsset(tdPath);
            var td = new TerrainData { heightmapResolution = HeightRes, alphamapResolution = 256, baseMapResolution = 512 };
            td.size = new Vector3(MapSize, MaxHeight, MapSize);
            td.SetHeights(0, 0, WriteHeightmap());
            td.terrainLayers = new[] { MakeLayer("Grass", 6f), MakeLayer("Dirt", 5f), MakeLayer("Rock", 9f), MakeLayer("DryGrass", 6f) };

            int ar = td.alphamapResolution;
            var alpha = new float[ar, ar, 4];
            for (int zi = 0; zi < ar; zi++)
                for (int xi = 0; xi < ar; xi++)
                {
                    float nx = xi / (float)(ar - 1), nz = zi / (float)(ar - 1);
                    float x = nx * MapSize, z = nz * MapSize;
                    float slope = td.GetSteepness(nx, nz);
                    float h = td.GetInterpolatedHeight(nx, nz);
                    bool east = x >= Half, north = z >= Half;
                    float n1 = Fbm2(x / 14f, z / 14f, 50), n2 = Fbm2(x / 6f, z / 6f, 51);
                    float g = 0, d = 0, r = 0, y = 0;
                    if (!east && !north) { g = 1f; d = SmoothBand(0.58f, 0.68f, n1) * 0.8f; }
                    else if (east && !north) { r = 0.4f + 0.6f * n1; d = 0.8f * n2; g = 0.2f * (1 - n1); } // Cantera (zona 1)
                    else if (east) { g = 1f; d = SmoothBand(0.5f, 0.7f, n2) * 0.45f; }                       // Bosque (zona 2)
                    else { y = 1f; d = SmoothBand(0.55f, 0.62f, Fbm2(x / 30f, z / 9f, 52)) * 0.9f; }
                    // Camino de tierra de la casa al agujero
                    Vector2 p = new Vector2(x, z), a = HousePos + new Vector2(0, 4), b = HoleStart;
                    float tt = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                    float dPath = Vector2.Distance(p, a + (b - a) * tt);
                    d += (1f - SmoothBand(1.2f, 2.6f, dPath + (n2 - 0.5f) * 1.5f)) * 3f;
                    r += SmoothBand(24f, 36f, slope) * 4f + SmoothBand(9f, 13f, h) * 2f;
                    float sum = g + d + r + y + 1e-4f;
                    alpha[zi, xi, 0] = g / sum; alpha[zi, xi, 1] = d / sum; alpha[zi, xi, 2] = r / sum; alpha[zi, xi, 3] = y / sum;
                }
            AssetDatabase.CreateAsset(td, tdPath);
            td.SetAlphamaps(0, 0, alpha);
            // La textura de mezcla (splatmap) debe guardarse como sub-asset o se pierde al guardar.
            foreach (var tex in td.alphamapTextures)
                if (!EditorUtility.IsPersistent(tex)) AssetDatabase.AddObjectToAsset(tex, td);
            EditorUtility.SetDirty(td);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terreno_Valle";
            go.layer = Layers.Ground;
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 5f;
            t.basemapDistance = 250f;
            t.drawInstanced = true;
            return t;
        }

        // ------------------------------------------------------------------ ubicación de objetos

        static System.Random rnd;
        static readonly List<(Vector2 p, float r)> occupied = new List<(Vector2, float)>();
        const float ZoneW = Half - RidgeClear - EdgeMargin;
        static readonly Rect[] ZoneRects =
        {
            new Rect(EdgeMargin, EdgeMargin, ZoneW, ZoneW), new Rect(Half + RidgeClear, EdgeMargin, ZoneW, ZoneW),
            new Rect(Half + RidgeClear, Half + RidgeClear, ZoneW, ZoneW), new Rect(EdgeMargin, Half + RidgeClear, ZoneW, ZoneW)
        };
        static readonly Rect HouseRect = new Rect(HousePos.x - 7f, HousePos.y - 6f, 14f, 14f);

        static float Ground(Terrain t, float x, float z) => t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y;

        static bool Free(Vector2 p, float r)
        {
            foreach (var o in occupied) if (Vector2.Distance(o.p, p) < o.r + r) return false;
            if (HouseRect.Contains(p)) return false;
            foreach (var pass in Passes) if (Vector2.Distance(pass, p) < 8.5f) return false;
            if (Vector2.Distance(HoleStart, p) < 5f + r) return false;
            return true;
        }

        static bool TryPos(Terrain t, Rect area, float radius, out Vector3 pos)
        {
            var td = t.terrainData;
            for (int i = 0; i < 60; i++)
            {
                var p = new Vector2(area.x + (float)rnd.NextDouble() * area.width, area.y + (float)rnd.NextDouble() * area.height);
                if (!Free(p, radius)) continue;
                if (td.GetSteepness(p.x / MapSize, p.y / MapSize) > 22f) continue;
                occupied.Add((p, radius));
                pos = new Vector3(p.x, Ground(t, p.x, p.y), p.y);
                return true;
            }
            pos = default;
            return false;
        }

        static GameObject Place(Ctx c, string prefab, Vector3 pos, float yaw, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(c.prefabs[prefab], parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return go;
        }

        const int BushesPerZone = 6; // misma cantidad de arbustos de fruta en cada zona

        /// <summary>Como Scatter, pero insiste hasta poner exactamente count (o se rinde tras muchos intentos).</summary>
        static int ScatterExact(Ctx c, int zone, string prefab, int count, float radius, Transform parent)
        {
            int placed = 0;
            for (int tries = 0; placed < count && tries < count * 10; tries++)
                if (TryPos(c.terrain, ZoneRects[zone], radius, out var p))
                {
                    Place(c, prefab, p - Vector3.up * 0.05f, (float)rnd.NextDouble() * 360f, parent);
                    placed++;
                }
            if (placed < count) Debug.LogWarning($"Zona {zone}: solo se pusieron {placed}/{count} {prefab}");
            return placed;
        }

        static void Scatter(Ctx c, int zone, string prefab, int count, float radius, Transform parent, float sink = 0.05f)
        {
            for (int i = 0; i < count; i++)
                if (TryPos(c.terrain, ZoneRects[zone], radius, out var p))
                    Place(c, prefab, p - Vector3.up * sink, (float)rnd.NextDouble() * 360f, parent);
        }

        /// <summary>
        /// Decorado en las laderas (borde del valle y cerros entre zonas): solo objetos que nacen
        /// kinematic (árboles, rocas grandes...), así no ruedan; el agujero no llega por la pendiente.
        /// </summary>
        static void ScatterDecor(Ctx c, string[] prefabs, int count, Transform parent)
        {
            var td = c.terrain.terrainData;
            int placed = 0;
            for (int i = 0; i < count * 120 && placed < count; i++)
            {
                var p = new Vector2(4f + (float)rnd.NextDouble() * (MapSize - 8f), 4f + (float)rnd.NextDouble() * (MapSize - 8f));
                float edge = Mathf.Min(Mathf.Min(p.x, p.y), Mathf.Min(MapSize - p.x, MapSize - p.y));
                float ridge = Mathf.Min(Mathf.Abs(p.x - Half), Mathf.Abs(p.y - Half));
                bool onEdge = edge > 6.5f && edge < EdgeMargin + 1f;
                bool onRidge = ridge > 2.5f && ridge < RidgeClear + 0.5f && edge > EdgeMargin;
                if (!onEdge && !onRidge) continue;
                if (!Free(p, 1.3f)) continue;
                if (td.GetSteepness(p.x / MapSize, p.y / MapSize) > 52f) continue;
                occupied.Add((p, 1.3f));
                var go = Place(c, prefabs[rnd.Next(prefabs.Length)], new Vector3(p.x, Ground(c.terrain, p.x, p.y) - 0.55f, p.y), (float)rnd.NextDouble() * 360f, parent);
                float s = 0.85f + (float)rnd.NextDouble() * 0.4f;
                go.transform.localScale = Vector3.one * s;
                placed++;
            }
        }

        static GameObject PlaceFixed(Ctx c, string prefab, float x, float z, float yaw, Transform parent, float radius = 1f)
        {
            occupied.Add((new Vector2(x, z), radius));
            return Place(c, prefab, new Vector3(x, Ground(c.terrain, x, z), z), yaw, parent);
        }

        // ------------------------------------------------------------------ escena

        static void BuildScene(Ctx c)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            rnd = new System.Random(2026);
            occupied.Clear();

            // Luz, cielo y posproceso
            var sunGo = new GameObject("Sol");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sunGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = c.skyDay;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.9f);
            CreateVolume();

            c.terrain = BuildTerrain();
            var world = new GameObject("Mundo").transform;

            // Casa con cama, mesa de mejoras y luz interior
            float hy = 0f;
            for (int i = -4; i <= 4; i++) for (int j = -3; j <= 3; j++) hy = Mathf.Max(hy, Ground(c.terrain, HousePos.x + i, HousePos.y + j));
            var house = Place(c, "Static_House", new Vector3(HousePos.x, hy - 0.05f, HousePos.y), 0f, world);
            house.name = "Casa";
            var bed = (GameObject)PrefabUtility.InstantiatePrefab(c.prefabs["Static_Bed"], house.transform);
            bed.transform.localPosition = new Vector3(-2.6f, 0.15f, -1.65f);
            bed.AddComponent<Bed>();
            var bench = (GameObject)PrefabUtility.InstantiatePrefab(c.prefabs["Static_Workbench"], house.transform);
            bench.transform.localPosition = new Vector3(2.4f, 0.15f, -2.3f);
            bench.AddComponent<ShopStation>().range = 2.6f;
            var houseLightGo = new GameObject("LuzCasa");
            houseLightGo.transform.SetParent(house.transform, false);
            houseLightGo.transform.localPosition = new Vector3(0f, 2.6f, -0.3f);
            var houseLight = houseLightGo.AddComponent<Light>();
            houseLight.type = LightType.Point;
            houseLight.range = 11f;
            houseLight.color = new Color(1f, 0.72f, 0.42f);
            houseLight.intensity = 0.6f;
            var wake = new GameObject("PuntoDespertar").transform;
            wake.SetParent(house.transform, false);
            wake.localPosition = new Vector3(-1.2f, 0.25f, -0.4f);
            // Los faroles son hijos de la casa: se mudan con ella
            PlaceFixed(c, "Static_LampPost", HousePos.x - 2.8f, HousePos.y + 5.2f, 180f, world, 0.5f).transform.SetParent(house.transform, true);
            PlaceFixed(c, "Static_LampPost", HousePos.x + 2.8f, HousePos.y + 5.2f, 0f, world, 0.5f).transform.SetParent(house.transform, true);

            // Agujero
            var hole = BuildHole(c, world);

            // Muros entre zonas + mapa de zonas
            var zones = new GameObject("Zonas").AddComponent<ZoneMap>();
            zones.mapSize = MapSize;
            zones.border = EdgeMargin - 1f;
            zones.zoneNames = new[] { "la Pradera", "la Cantera", "el Bosque", "la Granja" };
            zones.noHoleAreas = new[] { HouseRect };
            zones.walls = new[]
            {
                BuildWall(c, Passes[0], 90f, world),
                BuildWall(c, Passes[1], 0f, world),
                BuildWall(c, Passes[2], -90f, world),
            };
            hole.zones = zones;
            BuildBorders(world);

            // Objetos por zona
            var z0 = new GameObject("Zona0_Pradera").transform; z0.SetParent(world);
            var z1 = new GameObject("Zona1_Cantera").transform; z1.SetParent(world);
            var z2 = new GameObject("Zona2_Bosque").transform; z2.SetParent(world);
            var z3 = new GameObject("Zona3_Granja").transform; z3.SetParent(world);
            foreach (var (x, z) in new[] { (36.5f, 25f), (24f, 36.5f), (36f, 36f), (29.5f, 38f) }) PlaceFixed(c, "BerryBush", x, z, (float)rnd.NextDouble() * 360f, z0, 2f);
            PlaceFixed(c, "Obj_Table", 34f, 15f, 10f, z0, 1.5f);
            PlaceFixed(c, "Obj_Chair", 34f, 13.6f, 0f, z0, 0.5f);
            PlaceFixed(c, "Obj_Chair", 34f, 16.4f, 180f, z0, 0.5f);
            // Arbustos de fruta antes que todo lo demas, para que siempre quepan: 4 fijos + 2 en la Pradera, 6 en cada otra zona
            ScatterExact(c, 0, "BerryBush", BushesPerZone - 4, 2.5f, z0);
            ScatterExact(c, 1, "BerryBush", BushesPerZone, 2.5f, z1);
            ScatterExact(c, 2, "BerryBush", BushesPerZone, 2.5f, z2);
            ScatterExact(c, 3, "BerryBush", BushesPerZone, 2.5f, z3);
            // Primero lo grande (si no, ya no cabe), después lo chico rellena los huecos
            Scatter(c, 0, "Obj_TreeRound", 5, 2f, z0);
            Scatter(c, 0, "Obj_Log", 2, 1.3f, z0);
            Scatter(c, 0, "Obj_Stump", 2, 1f, z0);
            Scatter(c, 0, "Obj_Fence", 5, 1.2f, z0);
            Scatter(c, 0, "Obj_Crate", 4, 0.8f, z0);
            Scatter(c, 0, "Obj_Barrel", 2, 0.7f, z0);
            Scatter(c, 0, "Obj_Chair", 3, 0.7f, z0);
            Scatter(c, 0, "Obj_RockSmall", 18, 0.6f, z0);
            Scatter(c, 0, "Obj_Mushroom", 12, 0.5f, z0);

            // Zona 1 (sureste, 2da en abrirse): Cantera. Zona 2 (noreste, 3ra): Bosque, con muchos árboles
            Scatter(c, 1, "Obj_RockBig", 10, 2f, z1);
            Scatter(c, 1, "Obj_TreePine", 3, 1.8f, z1);
            Scatter(c, 1, "Obj_Cart", 2, 1.8f, z1);
            Scatter(c, 1, "Obj_Crystal", 10, 1f, z1);
            Scatter(c, 1, "Obj_Barrel", 4, 0.7f, z1);
            Scatter(c, 1, "Obj_Crate", 3, 0.8f, z1);
            Scatter(c, 1, "Obj_RockSmall", 18, 0.6f, z1);

            Scatter(c, 2, "Obj_TreeRound", 12, 2f, z2);
            Scatter(c, 2, "Obj_TreePine", 12, 1.8f, z2);
            Scatter(c, 2, "Obj_RockBig", 2, 2f, z2);
            Scatter(c, 2, "Obj_Log", 4, 1.3f, z2);
            Scatter(c, 2, "Obj_Stump", 6, 1f, z2);
            Scatter(c, 2, "Obj_RockSmall", 8, 0.6f, z2);
            Scatter(c, 2, "Obj_Mushroom", 14, 0.5f, z2);

            Scatter(c, 3, "Obj_TreeRound", 4, 2f, z3);
            Scatter(c, 3, "Obj_Cart", 2, 1.8f, z3);
            Scatter(c, 3, "Obj_Table", 4, 1.5f, z3);
            Scatter(c, 3, "Obj_Fence", 10, 1.2f, z3);
            Scatter(c, 3, "Obj_Log", 2, 1.3f, z3);
            Scatter(c, 3, "Obj_Crate", 8, 0.8f, z3);
            Scatter(c, 3, "Obj_Barrel", 6, 0.7f, z3);
            Scatter(c, 3, "Obj_Chair", 10, 0.7f, z3);
            Scatter(c, 3, "Obj_Mushroom", 5, 0.5f, z3);

            // Laderas: arboledas y rocas en el borde y en los cerros, para que el valle se vea lleno
            var decor = new GameObject("Decorado_Laderas").transform; decor.SetParent(world);
            ScatterDecor(c, new[] { "Obj_TreePine", "Obj_TreePine", "Obj_TreeRound", "Obj_RockBig", "Obj_Stump" }, 110, decor);

            // Fauna
            var fauna = new GameObject("Fauna").transform; fauna.SetParent(world);
            void Critters(int zone, string prefab, int n)
            {
                for (int i = 0; i < n; i++)
                    if (TryPos(c.terrain, ZoneRects[zone], 1f, out var p))
                        Place(c, prefab, p, (float)rnd.NextDouble() * 360f, fauna).GetComponent<Critter>().terrain = c.terrain;
            }
            Critters(0, "Critter_Rabbit", 1); Critters(0, "Critter_Crow", 2);
            Critters(2, "Critter_Rabbit", 2); Critters(1, "Critter_Crow", 2);
            Critters(3, "Critter_Rabbit", 2); Critters(3, "Critter_Crow", 1);

            // Jugador, cámara, sistemas e interfaz
            var player = BuildPlayer(c, out var cam, out var lantern);
            var managers = new GameObject("Sistemas");
            var input = managers.AddComponent<GameInput>();
            input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/GameControls.inputactions");
            var gm = managers.AddComponent<GameManager>();
            gm.demoMode = c.demo; gm.normalMode = c.normal; gm.catalog = c.catalog;
            gm.player = player; gm.wakePoint = wake;
            var audio = managers.AddComponent<AudioManager>();
            audio.dayMusic = GenAudio.Load("Music_Day");
            audio.nightMusic = GenAudio.Load("Music_Night");
            audio.sfxClips = new AudioClip[GenAudio.SfxOrder.Length];
            for (int i = 0; i < GenAudio.SfxOrder.Length; i++) audio.sfxClips[i] = GenAudio.Load("Sfx_" + GenAudio.SfxOrder[i]);
            var dn = managers.AddComponent<DayNightCycle>();
            dn.sun = sun; dn.daySkybox = c.skyDay; dn.nightSkybox = c.skyNight; dn.lantern = lantern; dn.houseLight = houseLight;
            managers.AddComponent<ObjectRespawner>();
            var mover = managers.AddComponent<HouseMover>();
            mover.house = house.transform; mover.hole = hole; mover.zones = zones; mover.terrain = c.terrain;
            mover.cam = cam; mover.player = player;
            LineRenderer Marker(string n, float width)
            {
                var lr = new GameObject(n).AddComponent<LineRenderer>();
                lr.transform.SetParent(world);
                lr.sharedMaterial = c.placeLine;
                lr.widthMultiplier = width;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                return lr;
            }
            mover.outline = Marker("ContornoMudanza", 0.3f);
            mover.holeMarker = Marker("MarcaAgujeroMudanza", 0.25f);
            BuildUI(c, player);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void CreateVolume()
        {
            string path = Gen + "/PostFX_Profile.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.6f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.saturation.Override(12f);
            ca.contrast.Override(8f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);
            var go = new GameObject("Volumen Global");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static Hole BuildHole(Ctx c, Transform parent)
        {
            var go = new GameObject("Agujero");
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(HoleStart.x, Ground(c.terrain, HoleStart.x, HoleStart.y), HoleStart.y);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var hole = go.AddComponent<Hole>();
            hole.terrain = c.terrain;

            GameObject Child(string n, int layer)
            {
                var ch = new GameObject(n) { layer = layer };
                ch.transform.SetParent(go.transform, false);
                return ch;
            }
            var disk = Child("Boca", Layers.IgnoreRaycast);
            hole.diskFilter = disk.AddComponent<MeshFilter>();
            var dr = disk.AddComponent<MeshRenderer>();
            dr.sharedMaterial = c.holeBlack;
            dr.shadowCastingMode = ShadowCastingMode.Off;
            var edge = Child("Borde", Layers.IgnoreRaycast);
            hole.edgeFilter = edge.AddComponent<MeshFilter>();
            var er = edge.AddComponent<MeshRenderer>();
            er.sharedMaterial = c.holeEdge;
            er.shadowCastingMode = ShadowCastingMode.Off;
            hole.rimCollider = Child("AnilloColision", Layers.Ground).AddComponent<MeshCollider>();
            hole.tubeCollider = Child("PozoColision", Layers.Ground).AddComponent<MeshCollider>();
            hole.blocker = Child("TapaJugador", Layers.HoleBlocker).AddComponent<CapsuleCollider>();
            var sensor = Child("Sensor", Layers.IgnoreRaycast).AddComponent<CapsuleCollider>();
            sensor.isTrigger = true;
            hole.sensor = sensor;

            var sw = (GameObject)PrefabUtility.InstantiatePrefab(c.fxSwallow, go.transform);
            hole.swallowFx = sw.GetComponent<ParticleSystem>();
            var motes = (GameObject)PrefabUtility.InstantiatePrefab(c.fxMotes, go.transform);
            motes.transform.localPosition = new Vector3(0, 0.1f, 0);
            hole.motesFx = motes.GetComponent<ParticleSystem>();
            hole.coinPrefab = c.prefabs["Coin"].GetComponent<Coin>();

            var lineGo = new GameObject("AlcanceAgujero");
            lineGo.transform.SetParent(parent);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = c.rangeLine;
            lr.widthMultiplier = 0.18f;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            hole.rangeLine = lr;
            return hole;
        }

        static BreakableWall BuildWall(Ctx c, Vector2 at, float yaw, Transform parent)
        {
            var go = new GameObject($"Muro_{at.x:0}_{at.y:0}");
            go.transform.SetParent(parent);
            float baseY = Ground(c.terrain, at.x, at.y) - 0.25f;
            go.transform.SetPositionAndRotation(new Vector3(at.x, baseY, at.y), Quaternion.Euler(0, yaw, 0));
            var wall = go.AddComponent<BreakableWall>();
            var pieces = new List<Edible>();
            const int cols = 13, rows = 5;
            for (int r = 0; r < rows; r++)
                for (int col = 0; col < cols; col++)
                {
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(c.prefabs["WallBlock"], go.transform);
                    float x = -cols * 0.65f + (col + 0.5f) * 1.3f + (r % 2 == 1 ? 0.65f : 0f) - 0.3f;
                    b.transform.localPosition = new Vector3(x, 0.4f + r * 0.8f, 0f);
                    b.transform.localRotation = Quaternion.identity;
                    pieces.Add(b.GetComponent<Edible>());
                }
            wall.pieces = pieces.ToArray();
            var dust = (GameObject)PrefabUtility.InstantiatePrefab(c.fxDust, go.transform);
            dust.transform.localPosition = Vector3.zero;
            dust.transform.localRotation = Quaternion.identity;
            wall.dustFx = dust.GetComponent<ParticleSystem>();
            return wall;
        }

        static void BuildBorders(Transform parent)
        {
            var root = new GameObject("LimitesInvisibles").transform;
            root.SetParent(parent);
            void Box(Vector3 center, Vector3 size)
            {
                var b = new GameObject("Limite") { layer = Layers.Structure };
                b.transform.SetParent(root);
                b.transform.position = center;
                b.AddComponent<BoxCollider>().size = size;
            }
            float m = 7f;
            Box(new Vector3(MapSize / 2, 30, m), new Vector3(MapSize, 80, 1));
            Box(new Vector3(MapSize / 2, 30, MapSize - m), new Vector3(MapSize, 80, 1));
            Box(new Vector3(m, 30, MapSize / 2), new Vector3(1, 80, MapSize));
            Box(new Vector3(MapSize - m, 30, MapSize / 2), new Vector3(1, 80, MapSize));
        }

        static PlayerController BuildPlayer(Ctx c, out ThirdPersonCamera cam, out Light lantern)
        {
            var go = new GameObject("Jugador") { layer = Layers.Player };
            float sx = HousePos.x, sz = HousePos.y + 7f;
            go.transform.SetPositionAndRotation(new Vector3(sx, Ground(c.terrain, sx, sz) + 0.1f, sz), Quaternion.Euler(0, 20, 0));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.92f, 0);
            cc.slopeLimit = 45f; cc.stepOffset = 0.35f;
            var pc = go.AddComponent<PlayerController>();
            var hands = go.AddComponent<PlayerHands>();
            var vac = go.AddComponent<Vacuum>();
            var interactor = go.AddComponent<Interactor>();

            var model = AddModel(c, go.transform, "SK_Farmer", false, false);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = c.farmer;
            anim.applyRootMotion = false;
            pc.animator = anim;

            var hold = new GameObject("PuntoAgarre").transform;
            hold.SetParent(go.transform, false);
            hold.localPosition = new Vector3(0f, 1.1f, 1.05f);

            var vacRoot = new GameObject("Aspiradora").transform;
            vacRoot.SetParent(go.transform, false);
            vacRoot.localPosition = new Vector3(0.34f, 0.75f, 0.15f);
            AddModel(c, vacRoot, "SM_Vacuum", false, false);
            var nozzle = new GameObject("Boquilla").transform;
            nozzle.SetParent(vacRoot, false);
            nozzle.localPosition = new Vector3(0f, 0.2f, 0.78f);
            var suction = (GameObject)PrefabUtility.InstantiatePrefab(c.fxVacuum, nozzle);
            suction.transform.localPosition = new Vector3(0, 0, 4.6f);
            suction.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var loop = vacRoot.gameObject.AddComponent<AudioSource>();
            loop.clip = GenAudio.Load("Sfx_VacuumLoop");
            loop.loop = true; loop.playOnAwake = false; loop.volume = 0.35f;

            var lanternGo = new GameObject("Farol");
            lanternGo.transform.SetParent(go.transform, false);
            lanternGo.transform.localPosition = new Vector3(0.4f, 1.6f, 0.4f);
            lantern = lanternGo.AddComponent<Light>();
            lantern.type = LightType.Point;
            lantern.range = 13f;
            lantern.color = new Color(1f, 0.8f, 0.55f);
            lantern.intensity = 0f;
            lantern.shadows = LightShadows.None;

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.GetComponent<ParticleSystem>() == null) t.gameObject.layer = Layers.Player;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = camGo.AddComponent<Camera>();
            camera.farClipPlane = 450f;
            camera.nearClipPlane = 0.2f;
            camera.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            cam = camGo.AddComponent<ThirdPersonCamera>();
            cam.target = go.transform;
            camGo.transform.position = go.transform.position + new Vector3(0, 3, -7);

            pc.cam = cam; pc.hands = hands; pc.vacuum = vac;
            hands.player = pc; hands.interactor = interactor; hands.holdPoint = hold;
            vac.player = pc; vac.hands = hands; vac.nozzle = nozzle; vac.model = vacRoot.Find("Model").gameObject;
            vac.suctionFx = suction.GetComponent<ParticleSystem>(); vac.loopSource = loop;
            return pc;
        }
    }
}
