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

        public float Speed { get; private set; }
        public float targetRide;
        float yawVel, lean;
        float rowPhase;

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
                    lean = Mathf.Lerp(lean, m.x, dt * 4f);
                    yawVel = Mathf.Lerp(yawVel, 0f, dt * 2f);
                    break;
                case State.Held:
                    want = heldSpeed;
                    break;
            }
            Speed = Mathf.MoveTowards(Speed, want, dt * (state == State.Riding ? 2f : 1.5f));
            if (state == State.Aground || state == State.Docked) { Speed = 0f; yawVel = 0f; }

            // heading: keep pointing down-river within ±35°
            float yaw = transform.eulerAngles.y; if (yaw > 180f) yaw -= 360f;
            yaw = Mathf.Clamp(yaw + yawVel * dt, -35f, 35f);
            if (state == State.Riding || state == State.Held) yaw = Mathf.Lerp(yaw, 0f, dt * 1.5f);
            transform.rotation = Quaternion.Euler(0, yaw, -lean * 6f);
            Vector3 p = transform.position + transform.forward * Speed * dt;
            if (state == State.Riding) p.x += lean * 4f * dt;
            // stay in the river
            p.x = Mathf.Clamp(p.x, -riverHalfWidth, riverHalfWidth);
            if (Mathf.Abs(p.x) >= riverHalfWidth - 0.01f) Speed *= 0.98f;
            rowPhase += dt * (1f + Speed);
            p.y = waterY + Mathf.Sin(rowPhase * 1.3f) * 0.04f;
            p.z = Mathf.Min(p.z, endZ);
            transform.position = p;
        }
    }
}
