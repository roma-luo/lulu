using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 3's small wooden boat (J01). Rowing: W paddles forward, A/D turn; speed = base paddling plus a
    /// bonus per collected sound; it slows near a sound so it can be held. Riding: it moves by itself, the
    /// player only leans left/right. It stays inside the river and never lets Lulu off.
    /// (2026-11-25) It stays inside its lane (BoatLane): the river by default, the gorge's once Chapter4Gorge has it (J11),
    /// where it drifts on the still water, runs aground (Q01: speedLimit, Aground, tilt) and she gets out (Q02).
    ///
    /// The leaf boat (2026-11-23, prop_boat_v2: Tripo's lotus leaf; one thin lotus stem a side grows from the rim and
    /// curls round the oar, so it cannot fall in the water; prop_oar_v2: plain wood). While Lulu holds the oars, each is aimed from its stem's curl through
    /// the grip point in her fist, so the shaft always runs through her hand whatever the animation does
    /// (Lulu_Boat.fbx, played by LuluBoatPose). When the story needs her hands (cupping a sound, reaching to the
    /// water), her fists open, the oars slide out through them in their curls and stay there (slide), and her arms go.
    /// Everything here was checked against her in Unity, frame by frame: nothing passes through anything.
    /// </summary>
    public class Boat : MonoBehaviour
    {
        public enum State { Docked, Rowing, Riding, Held, Aground }
        public State state = State.Docked;
        public Transform seat, bow;
        public float riverHalfWidth = 11f;
        public float waterY = 5f;
        [Tooltip("(Eva 2026-11-23) How far the leaf sits down into the water (m). At 0 its underside only touches the surface " +
                 "(the hull is 0.16 under the boat's origin) and it looks to float over the water. The lowest point inside the leaf is " +
                 "0.073 over the origin: sink + bob must stay under that, or the water shows inside the leaf.")]
        public float sink = 0.035f;
        [Tooltip("Up and down while under way (m); was 0.04")] public float bobHeight = 0.025f;
        public float rowSpeed = 2.4f;
        public float bonusPerSound = 0.3f;
        public int collected;
        public float rideSpeed = 5.5f;
        public float heldSpeed = 1.2f;   // the wind: slowed, cannot leave the stretch
        [Tooltip("On the river (lane null): the boat goes no further than this z (RiverCourse.EndZ; SceneBuilder sets it).")]
        public float endZ = RiverCourse.EndZ;
        public float slowNear;           // 0..1, set by the chapter when a sound is within reach
        public bool steerable = true;    // false in the last rush at the tower: only the camera is the player's (3-17)

        /// <summary>(2026-11-25) The water it stays in. Null = the river (RiverLane: RiverCourse, as before); Chapter4Gorge sets
        /// the gorge's lane when it takes the boat over (J11).</summary>
        [System.NonSerialized] public BoatLane lane;
        public BoatLane Lane => lane ?? RiverLane.I;
        /// <summary>(Q01, the gorge) Rowing: with no one pulling backwards it still moves this fast (m/s; the still water carries it). 0 = only W.</summary>
        [System.NonSerialized] public float drift;
        /// <summary>(Q01) Its speed may not go over this (m/s): the sand dragging on its bottom. Below 0 = no limit.</summary>
        [System.NonSerialized] public float speedLimit = -1f;
        /// <summary>(Q01) The lean it is left with when aground, degrees: x = roll, y = pitch.</summary>
        [System.NonSerialized] public Vector2 tilt;

        public float Speed { get; private set; }
        public float targetRide;
        float yawVel, lean;
        float rowPhase, bob;

        [Tooltip("The two oars (prop_oar), pivoted in the curl of their stem; local +Z runs out to the blade.")]
        public Transform oarLeft, oarRight;
        [Tooltip("Centre of the right stem's curl round the oar, boat-local (the left is mirrored). Lulu_Boat's clips are made against it.")]
        public Vector3 oarlock = new Vector3(0.7565f, 0.3761f, -0.1715f);
        [Tooltip("Where Lulu stands on the jetty to jump in (boat-local; Lulu_Board starts here, facing the boat).")]
        public Vector3 boardSpotLocal = new Vector3(1.24f, 0.75f, -0.45f);
        [Tooltip("Lulu's seat point (boat-local): on the leaf's floor, where she sits (the leaf itself, no seat). Lulu_Boat's clips are made against it.")]
        public Vector3 seatLocal = new Vector3(0f, 0.07f, -0.35f);
        [Tooltip("Where the dog rides: on the leaf's floor near its tip (boat-local).")]
        public Vector3 bowLocal = new Vector3(0f, 0.193f, 0.84f);
        public float boardSpotYaw = -90f;
        public Transform boardSpot;

        // the oars at rest (degrees): swept back, blade tip just off the water (Lulu_Boat: REST_OAR)
        public const float RestSweep = -20f, RestDip = 11.5f;
        /// <summary>How far an oar slides out through its curl when she lets go: its handle leaves her fist and only 13 cm stay inboard.</summary>
        public const float SlideOut = 0.45f;

        // ---- grip: the points in Lulu's fists the oar shafts pass through (set by AttachGrips)
        [HideInInspector] public float grip;             // 1 = the oars follow her fists; 0 = they stay where she left them (or rest)
        [HideInInspector] public float slide;            // 0..1: the oars slid out through their curls (her hands are off them)
        LuluController gripLulu;
        // the centre of each fist (where the oar handle runs), in the hand bone's own space (Unity units; checked in Unity:
        // the oar axis runs through it to < 0.2 mm, the fingers wrap the handle at 0.5 mm)
        static readonly Vector3 GripLocalL = new Vector3(0.0222f, 0.0450f, -0.0675f);
        static readonly Vector3 GripLocalR = new Vector3(0.0440f, 0.0506f, 0.0648f);
        Transform handL, handR;
        readonly Quaternion[] held = new Quaternion[2];
        bool hasHeld;
        float strokeFallback, pulling;

        void Awake()
        {
            if (boardSpot == null)
            {
                boardSpot = new GameObject("BoardSpot").transform;
                boardSpot.SetParent(transform, false);
            }
            boardSpot.localPosition = boardSpotLocal + Vector3.up * sink;     // (on the jetty top: the boat sits sink lower; Chapter3River.Board lowers it during the jump)
            if (seat != null) seat.localPosition = seatLocal;
            if (bow != null) bow.localPosition = bowLocal;
            boardSpot.localRotation = Quaternion.Euler(0f, boardSpotYaw, 0f);
            if (oarLeft != null) oarLeft.localPosition = Pivot(-1);
            if (oarRight != null) oarRight.localPosition = Pivot(1);
            SetOar(-1, RestSweep, RestDip);
            SetOar(1, RestSweep, RestDip);
        }

        Vector3 Pivot(int side) => new Vector3(side * oarlock.x, oarlock.y, oarlock.z);

        /// <summary>Hands the oars to Lulu's model (its Animator must be humanoid, for the hand bones). Call when she boards.</summary>
        public void AttachGrips(Animator animator, LuluController lulu)
        {
            gripLulu = lulu; hasHeld = false; slide = 0f;
            handL = handR = null;
            if (animator == null || !animator.isHuman) return;
            handL = animator.GetBoneTransform(HumanBodyBones.LeftHand); handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        Vector3 GripWorld(int side)
        {
            // (only the hand bone: on this avatar the left little finger maps to another bone than the clip's, 5 cm off)
            Vector3 p = side < 0 ? handL.TransformPoint(GripLocalL) : handR.TransformPoint(GripLocalR);
            // the body may not have been moved onto its seat yet this frame: carry the point with the seat
            if (gripLulu != null && gripLulu.attachedTo != null)
                p = gripLulu.attachedTo.TransformPoint(gripLulu.transform.InverseTransformPoint(p));
            return p;
        }

        static Vector3 OarDir(int side, float sweep, float dip)
        {
            float s = sweep * Mathf.Deg2Rad, d = dip * Mathf.Deg2Rad;
            return new Vector3(side * Mathf.Cos(s) * Mathf.Cos(d), -Mathf.Sin(d), Mathf.Sin(s) * Mathf.Cos(d));
        }

        void SetOar(int side, float sweep, float dip)
        {
            var oar = side < 0 ? oarLeft : oarRight;
            if (oar != null) oar.localRotation = Quaternion.LookRotation(OarDir(side, sweep, dip), Vector3.up);
        }

        // ---- the stroke of Lulu_Row (the oars' own motion when no hands drive them: greybox Lulu, tests)
        const float DR = 0.52f, SCatch = -12f, SRel = -28f, DUp = 7f, DIn = 15f;
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        public static float StrokeSweep(float ph)
        {
            ph = Mathf.Repeat(ph, 1f);
            if (ph < DR) return SCatch + (SRel - SCatch) * (0.5f - 0.5f * Mathf.Cos(Mathf.PI * ph / DR));
            return SRel + (SCatch - SRel) * (0.5f - 0.5f * Mathf.Cos(Mathf.PI * (ph - DR) / (1f - DR)));
        }
        public static float StrokeDip(float ph)
        {
            ph = Mathf.Repeat(ph, 1f);
            float q = ph < 0.8f ? ph : ph - 1f;
            float a = Ease((q + 0.04f) / 0.09f);
            float b = ph < 0.8f ? 1f - Ease((ph - (DR - 0.04f)) / 0.09f) : 1f;
            return DUp + (DIn - DUp) * Mathf.Min(a, b);
        }

        void Oars(float dt, bool rowing)
        {
            if (oarLeft == null || oarRight == null) return;
            pulling = Mathf.MoveTowards(pulling, rowing ? 1f : 0f, dt * 1.2f);
            if (pulling > 0.01f) strokeFallback += dt / 2.4f * pulling;
            bool hands = grip > 0.5f && handL != null && handR != null;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var oar = side < 0 ? oarLeft : oarRight;
                Quaternion rot;
                if (hands)
                {
                    // from the fist out through the curl
                    Vector3 d = Pivot(side) - transform.InverseTransformPoint(GripWorld(side));
                    rot = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d.normalized, Vector3.up) : oar.localRotation;
                    held[i] = rot; hasHeld = true;
                }
                else if (hasHeld)
                {
                    // let go (slid out through its curl: nothing of it is inboard near her): it swings back to rest, where
                    // her fists will find it again
                    var rest = Quaternion.LookRotation(OarDir(side, RestSweep, RestDip), Vector3.up);
                    held[i] = Quaternion.RotateTowards(held[i], rest, 90f * dt);
                    rot = held[i];
                }
                else
                {
                    // nobody holding them (docked, the greybox): resting, or rowing by themselves
                    float ph = strokeFallback - (side > 0 ? 0.03f : 0f);
                    float sw = Mathf.Lerp(RestSweep, StrokeSweep(ph), pulling), dp = Mathf.Lerp(RestDip, StrokeDip(ph), pulling);
                    rot = Quaternion.LookRotation(OarDir(side, sw, dp), Vector3.up);
                }
                oar.localRotation = rot;
                oar.localPosition = Pivot(side) + rot * Vector3.forward * (Mathf.Clamp01(slide) * SlideOut);
            }
        }

        bool rowingInput;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector2 m = LuluInput.Live ? LuluInput.Move : Vector2.zero;
            float want = 0f;
            switch (state)
            {
                case State.Rowing:
                    // W forward, S back (slower); A/D turn. Any of them and she pulls on the oars (Lulu_Row)
                    if (m.y > 0.1f) want = (rowSpeed + collected * bonusPerSound) * m.y;
                    else if (m.y < -0.1f) want = rowSpeed * 0.5f * m.y;
                    want *= 1f - slowNear * 0.6f;
                    if (drift > 0f && m.y >= -0.1f && want < drift) want = drift;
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
            if (speedLimit >= 0f) want = Mathf.Min(want, speedLimit);
            Speed = Mathf.MoveTowards(Speed, want, dt * (state == State.Riding ? 2f : 1.5f));
            if (speedLimit >= 0f) Speed = Mathf.Min(Speed, speedLimit);
            if (state == State.Aground || state == State.Docked) { Speed = 0f; yawVel = 0f; }

            // heading: within ±35° of the way the stream runs here (it winds: RiverCourse, or the lane it is on)
            var L = Lane;
            float stream = L.Yaw(L.Along(transform.position));
            float yaw = transform.eulerAngles.y; if (yaw > 180f) yaw -= 360f;
            // (unwrapped about the stream, so a lane heading near ±180° does not clamp across the wrap)
            if (lane != null) yaw = stream + Mathf.DeltaAngle(stream, yaw);
            yaw = Mathf.Clamp(yaw + yawVel * dt, stream - 35f, stream + 35f);
            // the current turns the bow with the bends: gently while rowing, firmly when it carries the boat
            // (docked it does not turn at all: Lulu jumps in from the jetty, which does not turn with it; aground it is stuck)
            float follow = state == State.Docked || state == State.Aground ? 0f : state == State.Riding || state == State.Held ? 1.5f : (m.sqrMagnitude > 0.01f ? 0.5f : 0f);
            yaw = Mathf.Lerp(yaw, stream, dt * follow);
            transform.rotation = Quaternion.Euler(tilt.y, yaw, -lean * 6f + tilt.x);
            Vector3 p = transform.position + transform.forward * Speed * dt;
            float s = L.Along(p);
            Vector3 tangent = L.Tangent(s), right = new Vector3(tangent.z, 0f, -tangent.x);
            if (state == State.Riding) p += right * lean * 4f * dt;
            // stay in the channel: slide along the bank, losing a little way
            float across = L.Across(p);
            float room = L.SideWidth(s, across < 0f ? -1 : 1) - 0.9f;      // each bank has its own line: he can row into a cove
            if (Mathf.Abs(across) > room)
            {
                p -= right * (across - Mathf.Sign(across) * room);
                Speed *= 0.98f;
            }
            rowingInput = state == State.Rowing && m.sqrMagnitude > 0.01f;      // any of W/A/S/D
            rowPhase += dt * (1f + Mathf.Abs(Speed));
            // no bobbing at the jetty (Lulu jumps in from it) or on the sand; it comes in gently once under way
            bob = Mathf.MoveTowards(bob, state == State.Docked || state == State.Aground ? 0f : 1f, dt * 0.7f);
            p.y = (lane == null ? waterY : L.WaterY(s)) - sink + Mathf.Sin(rowPhase * 1.3f) * bobHeight * bob;
            p = L.KeepBefore(p, lane == null ? endZ : L.BoatEnd);
            transform.position = p;
        }

        /// <summary>How far along its lane the boat is (z on the river, metres on a polyline lane).</summary>
        public float Along => Lane.Along(transform.position);

        // ---- Lulu in the boat (shared by the chapters that carry her: Chapter3River, Chapter4Gorge)

        /// <summary>On the seat at once, the oars in her hands, Lulu_RowIdle from its first frame (no fade).</summary>
        public void SeatAboard(LuluController lulu)
        {
            var body = lulu.body;
            var model = body.Model;
            var pose = body.BoatPose;
            bool animated = model != null && model.animator != null && pose != null;
            lulu.Place(seat.position, seat.rotation);
            lulu.Attach(seat, MoveMode.Boat);
            body.sitting = true;
            body.seatHeight = 0.25f;                  // (greybox only; the robot's height is in the animation)
            if (animated) { pose.Sit(0f); AttachGrips(model.animator, lulu); }
            grip = animated ? 1f : 0f;
        }

        /// <summary>Every frame while she is aboard: any of W/A/S/D rows (Lulu_Row, over and over while held), otherwise she
        /// sits holding the oars (Lulu_RowIdle); her hands leave the oars whenever the story needs them (LuluBoatPose opens her
        /// fists, the oars slide out to their pegs and stay there, then her arms go; and back).</summary>
        public void SyncRower(LuluController lulu)
        {
            var body = lulu.body;
            if (!body.sitting || lulu.attachedTo != seat) return;
            body.rowing = RowingInput && body.pose == HandPose.Down;
            var pose = body.BoatPose;
            if (pose != null && pose.IsSeated) { grip = pose.OarGrip; slide = pose.OarSlide; }
        }

        /// <summary>She has let go of the oars and is getting out (Q02): they swing back to rest and stay there.</summary>
        public void LetGo()
        {
            grip = 0f;
            handL = handR = null;
            gripLulu = null;
        }

        // after the Animator has posed Lulu's hands
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Oars(dt, rowingInput && grip < 0.5f && !hasHeld);
        }

        /// <summary>True while the player holds any of W/A/S/D in the Rowing state: she rows (Lulu_Row) until it is let go.</summary>
        public bool RowingInput => rowingInput;
    }
}
