using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 3's small wooden boat (J01). Rowing: W paddles forward, A/D turn; speed = base paddling plus a
    /// bonus per collected sound; it slows near a sound so it can be held. Riding: it moves by itself, the
    /// player only leans left/right. It stays inside the river and never lets Lulu off.
    /// </summary>
    public class Boat : MonoBehaviour
    {
        public enum State { Docked, Rowing, Riding, Held, Aground }
        public State state = State.Docked;
        public Transform seat, bow;
        public float riverHalfWidth = 11f;
        public float waterY = 5f;
        public float rowSpeed = 2.4f;
        public float bonusPerSound = 0.3f;
        public int collected;
        public float rideSpeed = 5.5f;
        public float heldSpeed = 1.2f;   // the wind: slowed, cannot leave the stretch
        public float endZ = 1672f;
        public float slowNear;           // 0..1, set by the chapter when a sound is within reach
        public bool steerable = true;    // false in the last rush at the tower: only the camera is the player's (3-17)

        public float Speed { get; private set; }
        public float targetRide;
        float yawVel, lean;
        float rowPhase;

        [Tooltip("The two oars (prop_oar), pivoted where they rest on the gunwale; local +Z runs out to the blade.")]
        public Transform oarLeft, oarRight;
        float stroke, pulling;

        /// <summary>
        /// The oars pull while he rows and trail in the water when he does not (LULU-river.jpg). A slow stroke,
        /// a little late and never quite even: he is small and the oars are long (§9: not clever).
        /// </summary>
        void Oars(float dt, bool rowing)
        {
            if (oarLeft == null || oarRight == null) return;
            pulling = Mathf.MoveTowards(pulling, rowing ? 1f : 0f, dt * 1.2f);
            if (pulling > 0.01f) stroke += dt * 2.1f * pulling;
            for (int side = -1; side <= 1; side += 2)
            {
                float ph = stroke + (side > 0 ? 0.25f : 0f);                 // the right oar a beat behind the left
                // the blade goes in forward, pulls back through the water, lifts and swings forward again
                float sweep = Mathf.Lerp(-24f, 30f * Mathf.Cos(ph), pulling) * Mathf.Deg2Rad;
                float dip = Mathf.Lerp(9f, Mathf.Lerp(3f, 15f, Mathf.SmoothStep(0f, 1f, Mathf.Sin(ph) * 2f + 0.5f)), pulling) * Mathf.Deg2Rad;
                var dir = new Vector3(side * Mathf.Cos(sweep) * Mathf.Cos(dip), -Mathf.Sin(dip), Mathf.Sin(sweep) * Mathf.Cos(dip));
                (side < 0 ? oarLeft : oarRight).localRotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector2 m = LuluInput.Live ? LuluInput.Move : Vector2.zero;
            float want = 0f;
            switch (state)
            {
                case State.Rowing:
                    if (m.y > 0.1f) want = (rowSpeed + collected * bonusPerSound) * m.y;
                    want *= 1f - slowNear * 0.6f;
                    yawVel = Mathf.Lerp(yawVel, m.x * 28f, dt * 3f);
                    break;
                case State.Riding:
                    want = targetRide > 0 ? targetRide : rideSpeed;
                    lean = Mathf.Lerp(lean, steerable ? m.x : 0f, dt * 4f);
                    yawVel = Mathf.Lerp(yawVel, 0f, dt * 2f);
                    break;
                case State.Held:
                    want = heldSpeed;
                    break;
            }
            Speed = Mathf.MoveTowards(Speed, want, dt * (state == State.Riding ? 2f : 1.5f));
            if (state == State.Aground || state == State.Docked) { Speed = 0f; yawVel = 0f; }

            // heading: within ±35° of the way the stream runs here (it winds: RiverCourse)
            float z = transform.position.z;
            float stream = RiverCourse.Yaw(z);
            float yaw = transform.eulerAngles.y; if (yaw > 180f) yaw -= 360f;
            yaw = Mathf.Clamp(yaw + yawVel * dt, stream - 35f, stream + 35f);
            // the current turns the bow with the bends: gently while rowing, firmly when it carries the boat
            float follow = state == State.Riding || state == State.Held ? 1.5f : (m.sqrMagnitude > 0.01f ? 0.5f : 0f);
            yaw = Mathf.Lerp(yaw, stream, dt * follow);
            transform.rotation = Quaternion.Euler(0, yaw, -lean * 6f);
            Vector3 p = transform.position + transform.forward * Speed * dt;
            Vector3 tangent = RiverCourse.Tangent(p.z), right = new Vector3(tangent.z, 0f, -tangent.x);
            if (state == State.Riding) p += right * lean * 4f * dt;
            // stay in the channel: slide along the bank, losing a little way
            float across = RiverCourse.Across(p);
            float room = RiverCourse.SideWidth(p.z, across < 0f ? -1 : 1) - 0.9f;      // each bank has its own line: he can row into a cove
            if (Mathf.Abs(across) > room)
            {
                p -= right * (across - Mathf.Sign(across) * room);
                Speed *= 0.98f;
            }
            Oars(dt, state == State.Rowing && m.y > 0.1f);
            rowPhase += dt * (1f + Speed);
            p.y = waterY + Mathf.Sin(rowPhase * 1.3f) * 0.04f;
            p.z = Mathf.Min(p.z, endZ);
            transform.position = p;
        }
    }
}
