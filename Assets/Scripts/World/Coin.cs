using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Moneda que escupe el agujero. Vuela con física, al tocar el suelo queda flotando y girando,
    /// brilla de noche y se recoge al acercarse (con un pequeño imán).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Coin : MonoBehaviour
    {
        public int value = 1;
        public Transform visual;
        public GameObject goldenFx;
        public ParticleSystem collectFxPrefab;
        public float magnetRadius = 3.2f;
        public float collectRadius = 1.1f;

        Rigidbody body;
        float spawnTime;
        bool settled;
        Vector3 restPos;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            spawnTime = Time.time;
        }

        [Header("Tipos de moneda según su valor")]
        [Tooltip("Bronce, plata, oro, gema")]
        public Material[] tierMaterials = new Material[0];
        [Tooltip("Valor mínimo de cada tipo")]
        public int[] tierMinValue = { 1, 3, 8, 25 };
        public float[] tierScale = { 0.9f, 1.05f, 1.2f, 1.4f };
        public static readonly string[] TierNames = { "bronce", "plata", "oro", "gema" };
        static readonly Color[] TierToastColors =
        {
            new Color(0.95f, 0.62f, 0.38f), new Color(0.85f, 0.9f, 1f), new Color(1f, 0.85f, 0.3f), new Color(0.85f, 0.55f, 1f)
        };

        public int Tier { get; private set; }

        public static int TierFor(int amount, int[] mins)
        {
            int t = 0;
            for (int i = 0; i < mins.Length; i++) if (amount >= mins[i]) t = i;
            return t;
        }

        public void Init(int amount, bool golden)
        {
            value = amount;
            Tier = TierFor(amount, tierMinValue);
            if (Tier < tierMaterials.Length && tierMaterials[Tier] != null && visual != null)
                foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterial = tierMaterials[Tier];
            float s = Tier < tierScale.Length ? tierScale[Tier] : 1f;
            // La fruta dorada además deja la moneda con destellos
            if (golden)
            {
                s *= 1.2f;
                if (goldenFx != null) goldenFx.SetActive(true);
            }
            transform.localScale = Vector3.one * s;
        }

        void Update()
        {
            var player = PlayerController.Instance;
            float age = Time.time - spawnTime;

            if (!settled && age > 0.5f && body.linearVelocity.sqrMagnitude < 0.6f) Settle();
            if (settled)
            {
                transform.position = restPos + Vector3.up * (Mathf.Sin(Time.time * 2.5f + spawnTime) * 0.12f);
                if (visual != null) visual.Rotate(0f, 160f * Time.deltaTime, 0f, Space.World);
            }

            if (player == null || age < 0.6f || GameManager.I == null || !GameManager.I.IsPlaying) return;
            Vector3 target = player.transform.position + Vector3.up * 0.9f;
            float d = Vector3.Distance(transform.position, target);
            if (d < magnetRadius)
            {
                settled = true;
                body.isKinematic = true;
                restPos = Vector3.MoveTowards(transform.position, target, Time.deltaTime * Mathf.Lerp(14f, 5f, d / magnetRadius));
                transform.position = restPos;
            }
            if (d < collectRadius) Collect();
        }

        /// <summary>Al tocar el suelo se queda quieta flotando (no rueda lejos).</summary>
        void OnCollisionEnter(Collision c)
        {
            if (!settled && Time.time - spawnTime > 0.15f) Settle();
        }

        void Settle()
        {
            settled = true;
            body.isKinematic = true;
            restPos = transform.position + Vector3.up * 0.45f;
            transform.rotation = Quaternion.identity;
        }

        /// <summary>La aspiradora también puede atraer monedas.</summary>
        /// <summary>La deja quieta sobre el punto indicado del suelo (al mover la casa encima de ella).</summary>
        public void PlaceAt(Vector3 groundPoint)
        {
            settled = true;
            if (body == null) body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            restPos = groundPoint + Vector3.up * 0.45f;
            transform.position = restPos;
        }

        public void PullTowards(Vector3 point, float speed)
        {
            settled = true;
            body.isKinematic = true;
            restPos = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);
            transform.position = restPos;
        }

        void Collect()
        {
            GameManager.I.AddCoins(value);
            GameManager.I.ShowToast($"+{value} moneda{(value == 1 ? "" : "s")} ({TierNames[Mathf.Clamp(Tier, 0, 3)]})", TierToastColors[Mathf.Clamp(Tier, 0, 3)]);
            // Mientras más valiosa, más aguda suena
            AudioManager.Play(Sfx.Coin, 0.9f + 0.12f * Tier + Random.Range(0f, 0.08f));
            if (collectFxPrefab != null)
            {
                var fx = Instantiate(collectFxPrefab, transform.position, Quaternion.identity);
                Destroy(fx.gameObject, 2f);
            }
            Destroy(gameObject);
        }
    }
}
