using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Arbusto que produce fruta durante el día. El tipo de fruta depende de la mejora "Tipo de fruta"
    /// (baya -> manzana -> calabaza) y cada fruta puede salir dorada según la mejora "Fruta dorada".
    /// </summary>
    public class FruitBush : MonoBehaviour
    {
        [Tooltip("Prefabs por nivel de la mejora Tipo de fruta: 0 baya, 1 manzana, 2 calabaza")]
        public Edible[] fruitPrefabs = new Edible[3];
        public float baseInterval = 7f;
        public float spawnHeight = 1.1f;
        public float spawnRadius = 0.6f;

        readonly List<Edible> spawned = new List<Edible>();
        float timer;

        void Start()
        {
            timer = Random.Range(0.5f, baseInterval);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !gm.IsProducing) return;

            // Las frutas que el jugador ya se llevó dejan de contar para el límite del arbusto.
            spawned.RemoveAll(e => e == null || e.Consumed || e.IsHeld || !e.gameObject.activeInHierarchy ||
                                   (e.transform.position - transform.position).sqrMagnitude > 9f);

            timer -= Time.deltaTime * gm.FruitRateMultiplier;
            if (timer > 0f) return;
            timer = baseInterval * Random.Range(0.8f, 1.2f);
            if (spawned.Count < gm.FruitsPerBush) Spawn(gm);
        }

        void Spawn(GameManager gm)
        {
            var prefab = fruitPrefabs[Mathf.Clamp(gm.FruitTier, 0, fruitPrefabs.Length - 1)];
            if (prefab == null) return;
            Vector2 off = Random.insideUnitCircle * spawnRadius;
            var pos = transform.position + new Vector3(off.x, spawnHeight, off.y);
            var fruit = Instantiate(prefab, pos, Random.rotation);
            if (Random.value < gm.GoldenChance) fruit.MakeGolden();
            fruit.Body.linearVelocity = new Vector3(off.x, 1.5f, off.y) * 2f;
            spawned.Add(fruit);
        }
    }
}
