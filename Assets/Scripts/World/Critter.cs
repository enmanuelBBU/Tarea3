using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Fauna del valle controlada por Animator:
    ///  - Conejo: estados Idle / Hop (parámetro bool "Moving"). Deambula y huye del jugador.
    ///  - Cuervo: estados Idle / Fly (parámetro bool "Flying"). Picotea en el suelo y vuela si te acercas.
    /// </summary>
    public class Critter : MonoBehaviour
    {
        public enum Kind { Rabbit, Crow }

        public Kind kind = Kind.Rabbit;
        public Animator animator;
        public Terrain terrain;
        public float wanderRadius = 10f;
        public float speed = 2.2f;
        public float fearDistance = 5f;

        static readonly int MovingHash = Animator.StringToHash("Moving");
        static readonly int FlyingHash = Animator.StringToHash("Flying");

        Vector3 home;
        Vector3 target;
        float wait;
        bool moving;
        float altitude;

        void Start()
        {
            home = transform.position;
            target = home;
            wait = Random.Range(1f, 4f);
        }

        float Ground(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

        void Update()
        {
            var player = PlayerController.Instance;
            float playerDist = player != null ? Vector3.Distance(player.transform.position, transform.position) : 999f;
            if (kind == Kind.Rabbit) UpdateRabbit(player, playerDist);
            else UpdateCrow(playerDist);
        }

        void UpdateRabbit(PlayerController player, float playerDist)
        {
            float spd = speed;
            if (player != null && playerDist < fearDistance)
            {
                Vector3 away = transform.position - player.transform.position;
                away.y = 0f;
                target = ClampHome(transform.position + away.normalized * 6f);
                moving = true;
                spd *= 1.8f;
            }
            else if (!moving)
            {
                wait -= Time.deltaTime;
                if (wait <= 0f)
                {
                    Vector2 r = Random.insideUnitCircle * wanderRadius;
                    target = ClampHome(home + new Vector3(r.x, 0f, r.y));
                    moving = true;
                }
            }
            if (moving) StepTowards(target, spd, 0f);
            animator.SetBool(MovingHash, moving);
        }

        void UpdateCrow(float playerDist)
        {
            if (!moving && playerDist < 6f)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(10f, 22f);
                target = ClampHome(home + new Vector3(r.x, 0f, r.y));
                moving = true;
            }
            if (moving)
            {
                Vector3 flat = target - transform.position;
                flat.y = 0f;
                float d = flat.magnitude;
                float desiredAlt = d > 3f ? 5f : 0f;
                altitude = Mathf.MoveTowards(altitude, desiredAlt, Time.deltaTime * 3f);
                StepTowards(target, speed * 2.5f, altitude);
            }
            else
            {
                altitude = Mathf.MoveTowards(altitude, 0f, Time.deltaTime * 3f);
            }
            animator.SetBool(FlyingHash, moving || altitude > 0.05f);
        }

        Vector3 ClampHome(Vector3 p)
        {
            Vector3 off = p - home;
            off.y = 0f;
            if (off.magnitude > wanderRadius * 1.5f) off = off.normalized * wanderRadius * 1.5f;
            return home + off;
        }

        void StepTowards(Vector3 dest, float spd, float alt)
        {
            Vector3 pos = transform.position;
            Vector3 flat = dest - pos;
            flat.y = 0f;
            if (flat.magnitude < 0.3f && alt < 0.05f)
            {
                moving = false;
                wait = Random.Range(2f, 6f);
                return;
            }
            Vector3 step = flat.normalized * Mathf.Min(spd * Time.deltaTime, flat.magnitude);
            pos += step;
            pos.y = Ground(pos) + alt;
            transform.position = pos;
            if (step.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(step), Time.deltaTime * 8f);
        }
    }
}
