using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The fish at the "Leaping Fish" sound (chapter 3): every few seconds it comes out of the water in a short arc,
    /// nose first, and goes back in. Between leaps it is under the surface and not drawn. Purely something to see
    /// where the sound is (§10: a new thing shows itself, it is not explained); it makes no sound of its own, the
    /// sound source beside it does.
    /// </summary>
    public class FishLeap : MonoBehaviour
    {
        [Tooltip("Height of the water's surface.")] public float waterY = RiverCourse.WaterY;
        [Tooltip("Seconds between leaps: least and most.")] public Vector2 every = new Vector2(2.5f, 5f);
        [Tooltip("How long a leap lasts.")] public float airTime = 0.9f;
        [Tooltip("How high it rises above the water.")] public float height = 0.55f;
        [Tooltip("How far it travels in a leap.")] public float reach = 0.9f;

        Renderer[] parts;
        Vector3 home;
        float yaw, wait, t = -1f;

        void Start()
        {
            parts = GetComponentsInChildren<Renderer>();
            home = transform.position;
            home.y = waterY;
            yaw = transform.eulerAngles.y;
            wait = Random.Range(0.5f, every.y);
            Show(false);
        }

        void Show(bool on) { if (parts == null) return; foreach (var r in parts) if (r != null) r.enabled = on; }

        /// <summary>(2026-11-30, Sound Garden) Leaps only when told (LeapNow, on the music's bar: GrooveFluid), not on its own timer.</summary>
        public bool driven;
        bool leapAsked;
        /// <summary>Leap at the next frame (if it is not already in the air).</summary>
        public void LeapNow() => leapAsked = true;
        public bool InAir => t >= 0f;

        void Update()
        {
            if (t < 0f)
            {
                if (driven) { if (!leapAsked) return; leapAsked = false; wait = 0f; }
                wait -= Time.deltaTime;
                if (wait > 0f) return;
                t = 0f;
                yaw += Random.Range(120f, 240f);            // it comes back the other way, more or less
                Show(true);
                WaterRipples.Fish(home, false);             // (2026-12-01) the water it leaves rings out
            }
            t += Time.deltaTime / airTime;
            if (t >= 1f)
            {
                WaterRipples.Fish(home + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * reach, true);    // and where it falls back in
                // back under, a little further along: the next leap starts from where this one ended
                home += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * reach;
                home = Vector3.Lerp(home, startPoint, 0.6f);        // but it never wanders off from its sound
                t = -1f;
                wait = Random.Range(every.x, every.y);
                Show(false);
                return;
            }
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float up = Mathf.Sin(t * Mathf.PI);                                   // the arc
            transform.position = home + forward * (reach * t) + Vector3.up * (height * up - 0.05f);
            float pitch = Mathf.Lerp(-55f, 55f, t);                               // nose up leaving, nose down going in
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        Vector3 startPoint;
        void Awake() { startPoint = new Vector3(transform.position.x, waterY, transform.position.z); }
    }
}
