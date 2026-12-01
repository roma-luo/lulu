using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 3's small wooden boat (J01). Rowing: W paddles forward, A/D turn; speed = base paddling plus a
    /// bonus per collected sound; it slows near a sound so it can be held. Riding: it moves by itself, the
    /// player only leans left/right. It stays inside the river and never lets Lulu off.
    /// (2026-11-25) It stays inside its lane (BoatLane): the river by default, the gorge's once Chapter4Gorge has it (J11),
    /// where it drifts on the still water, runs aground (Q01: speedLimit, Aground, tilt) and she gets out (Q02).
    /// (2026-11-25) Its banks and the rocks in its water (obstacles) are solid: brushing along them it slides; coming in harder
    /// it knocks off softly, loses some way, turns a little away and rocks, and Lulu sways after it, late (BoatContact, Bumped).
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
        /// <summary>
        /// Set by the chapter while a sound is being held (Eva 2026-11-25): rowing or riding, the boat comes to a stop
        /// so the rhythm can be heard and tapped back, then goes on. Not while the wind holds it (State.Held).
        /// </summary>
        public bool hold;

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

        /// <summary>Its way, m/s along its bow (settable for tests and scripted placings).</summary>
        public float Speed { get; set; }
        public float targetRide;

        /// <summary>(2026-11-25) A knock against a bank or a rock: the contact point (world, at the water's height), the normal
        /// (pointing into the water, horizontal unit vector) and the strength 0..1. (BoatWater and the sound listen.)</summary>
        public event System.Action<Vector3, Vector3, float> Bumped;   // 接触点（世界，水面高度）、法线（指向水里，水平单位向量）、强度 0..1
        /// <summary>(2026-11-25) The rocks in its water (circles; Chapter4Gorge.ScanWater fills it in the gorge; empty on the river).</summary>
        [System.NonSerialized] public readonly System.Collections.Generic.List<BoatObstacle> obstacles = new System.Collections.Generic.List<BoatObstacle>();
        /// <summary>The banks, the rocks, the knocks, the rocking (BoatContact).</summary>
        public readonly BoatContact contact = new BoatContact();
        Vector3 lastPos; bool hasLastPos;
        static AudioClip bumpClip; static bool bumpClipLooked;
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

        /// <summary>From an oar's pivot (its stem's curl) out to the tip of its blade, m (prop_oar_v2).</summary>
        public const float OarTip = 1.28f;
        float oarDip;
        float WaterYNow => lane == null ? waterY : lane.WaterY(lane.Along(transform.position));

        void Oars(float dt, bool rowing)
        {
            if (oarLeft == null || oarRight == null) return;
            pulling = Mathf.MoveTowards(pulling, rowing ? 1f : 0f, dt * 1.2f);
            if (pulling > 0.01f) strokeFallback += dt / 2.4f * pulling;
            bool hands = grip > 0.5f && handL != null && handR != null;
            oarDip = Mathf.MoveTowards(oarDip, hands && rowingInput ? 1f : 0f, dt * 2f);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var oar = side < 0 ? oarLeft : oarRight;
                Quaternion rot;
                bool dipped = false; Vector3 dipPivot = default;
                if (hands)
                {
                    // from the fist out through the curl
                    Vector3 d = Pivot(side) - transform.InverseTransformPoint(GripWorld(side));
                    rot = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d.normalized, Vector3.up) : oar.localRotation;
                    held[i] = rot; hasHeld = true;
                    // (2026-11-25, Roma: the oars must touch the water) Lulu_Row carries the blade 4 cm over the water at its
                    // lowest: while she rows, the low part of the stroke is pressed down so the blade goes in. The shaft still
                    // runs through her fist; it sits that much lower in its curl (a few cm, at the stem).
                    if (oarDip > 0.001f && d.sqrMagnitude > 1e-4f)
                    {
                        var tune = Tuning.I;
                        Vector3 gripL = Pivot(side) - d;
                        Vector3 tipL = Pivot(side) + d.normalized * OarTip;
                        float h = transform.TransformPoint(tipL).y - WaterYNow;
                        float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tune.oarDipFrom.x, tune.oarDipFrom.y, h));
                        tipL.y -= tune.oarDipExtra * k * oarDip;
                        Vector3 d2 = tipL - gripL;
                        rot = Quaternion.LookRotation(d2.normalized, Vector3.up);
                        dipPivot = gripL + d2.normalized * d.magnitude;
                        dipped = true;
                    }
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
                oar.localPosition = (dipped ? dipPivot : Pivot(side)) + rot * Vector3.forward * (Mathf.Clamp01(slide) * SlideOut);
            }
        }

        bool rowingInput;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Tick(dt, LuluInput.Live ? LuluInput.Move : Vector2.zero);
        }

        /// <summary>One frame of the boat with the given move input (W/S = y, A/D = x): Update with Time.deltaTime and LuluInput;
        /// the tests step it by hand.</summary>
        public void Tick(float dt, Vector2 m)
        {
            if (dt <= 0f) return;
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
            bool stopping = hold && (state == State.Rowing || state == State.Riding);
            if (stopping) { want = 0f; yawVel = Mathf.Lerp(yawVel, 0f, dt * 4f); }
            if (speedLimit >= 0f) want = Mathf.Min(want, speedLimit);
            Speed = Mathf.MoveTowards(Speed, want, dt * (stopping ? 6f : state == State.Riding ? 2f : 1.5f));
            if (speedLimit >= 0f) Speed = Mathf.Min(Speed, speedLimit);
            if (state == State.Aground || state == State.Docked) { Speed = 0f; yawVel = 0f; }

            // heading: within ±35° of the way the stream runs here (it winds: RiverCourse, or the lane it is on)
            var L = Lane;
            float stream = L.Yaw(L.Along(transform.position));
            float yaw = transform.eulerAngles.y; if (yaw > 180f) yaw -= 360f;
            // (unwrapped about the stream, so a lane heading near ±180° does not clamp across the wrap)
            if (lane != null) yaw = stream + Mathf.DeltaAngle(stream, yaw);
            bool underWay = state == State.Rowing || state == State.Riding || state == State.Held;
            // (2026-11-25) the bow also turns away after a knock, and along a rock it is pressing on (BoatContact)
            float turnRate = yawVel + (underWay ? contact.YawRate : 0f);
            yaw = Mathf.Clamp(yaw + turnRate * dt, stream - 35f, stream + 35f);
            // the current turns the bow with the bends: gently while rowing, firmly when it carries the boat
            // (docked it does not turn at all: Lulu jumps in from the jetty, which does not turn with it; aground it is stuck)
            float follow = state == State.Docked || state == State.Aground ? 0f : state == State.Riding || state == State.Held ? 1.5f : (m.sqrMagnitude > 0.01f ? 0.5f : 0f);
            yaw = Mathf.Lerp(yaw, stream, dt * follow);
            // (2026-11-25) the rocking after a knock rides on the lean and the sand's tilt
            contact.Springs(dt);
            Vector2 rock = contact.Rock;
            transform.rotation = Quaternion.Euler(tilt.y + rock.y, yaw, -lean * 6f + tilt.x + rock.x);
            Vector3 from = transform.position;
            // put somewhere else since the last frame (a jump-in, the fall, a station shot): no push carries over
            if (hasLastPos && (from - lastPos).sqrMagnitude > 4f) contact.Reset();
            Vector3 p = from + transform.forward * Speed * dt;
            float s = L.Along(p);
            Vector3 tangent = L.Tangent(s), right = new Vector3(tangent.z, 0f, -tangent.x);
            if (state == State.Riding) p += right * lean * 4f * dt;
            // stay in the channel (each bank has its own line: he can row into a cove) and out of the rocks: brushing along
            // slides, losing a little way; coming in harder knocks it off softly and it rocks (BoatContact; 2026-11-25, was a
            // silent slide along the bank and nothing at all at the rocks)
            if (lane == null && underWay) RefreshStems(dt);
            float end = lane == null ? endZ : L.BoatEnd;
            bool mayBump = underWay && speedLimit < 0f && end - L.Along(from) > Tuning.I.boatBumpEndGuard;
            bool wantOn = underWay && speedLimit < 0f && want > 0.2f;
            float spd = Speed;
            bool knocked = contact.Resolve(L, from, ref p, ref spd, transform.forward, dt, underWay ? obstacles : null, mayBump, wantOn, out var bump);
            Speed = spd;
            if (seat != null)
            {
                Vector2 lean2 = contact.LuluLean;
                seat.localRotation = Quaternion.Euler(lean2.y, 0f, lean2.x);
            }
            rowingInput = state == State.Rowing && m.sqrMagnitude > 0.01f;      // any of W/A/S/D
            rowPhase += dt * (1f + Mathf.Abs(Speed));
            // no bobbing at the jetty (Lulu jumps in from it) or on the sand; it comes in gently once under way
            bob = Mathf.MoveTowards(bob, state == State.Docked || state == State.Aground ? 0f : 1f, dt * 0.7f);
            p.y = (lane == null ? waterY : L.WaterY(s)) - sink + Mathf.Sin(rowPhase * 1.3f) * bobHeight * bob;
            p = L.KeepBefore(p, end);
            transform.position = p;
            lastPos = p; hasLastPos = true;
            if (knocked) OnBump(bump, L);       // (after it has moved: listeners see where it is now)
        }

        // ---- (2026-11-25) the river's lotus stems as soft obstacles, read from RiverLife (StemsNear) now and then
        float stemClock = 999f; int stemReads; RiverLife stemsFrom;
        readonly System.Collections.Generic.List<Vector3> stemAt = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<float> stemW = new System.Collections.Generic.List<float>();

        /// <summary>The stems standing through the water within reach of the leaf (inside the banks' line plus half the leaf),
        /// from a little behind the boat to Tuning.boatStemRefresh.y ahead, as soft obstacles; read every boatStemRefresh.x s.</summary>
        void RefreshStems(float dt)
        {
            var life = RiverLife.Current;
            stemClock += dt;
            if (life == stemsFrom && stemClock < Tuning.I.boatStemRefresh.x) return;
            stemClock = 0f;
            stemsFrom = life;
            obstacles.RemoveAll(o => o.soft);
            if (life == null) return;
            var tune = Tuning.I;
            float z = transform.position.z;
            stemAt.Clear(); stemW.Clear();
            life.StemsNear(z - 6f, z + tune.boatStemRefresh.y, stemAt, stemW);
            int inReach = 0;
            for (int i = 0; i < stemAt.Count; i++)
            {
                Vector3 c = stemAt[i];
                float r = stemW[i] * 0.5f + tune.boatStemRadiusMargin;
                float across = RiverCourse.Across(c);
                float reach = RiverCourse.SideWidth(c.z, across < 0f ? -1 : 1) - BoatContact.BankMargin + tune.boatHullRadius;
                if (Mathf.Abs(across) - r > reach) continue;
                obstacles.Add(new BoatObstacle(c, r, "z " + c.z.ToString("0.0"), true));
                inReach++;
            }
            if (stemReads++ % 10 == 0)
                Debug.Log($"[Lulu] boat stems: {inReach} of {stemAt.Count} stems through the water at z {z - 6f:0}–{z + tune.boatStemRefresh.y:0} are within the leaf's reach (read {stemReads})");
        }

        void OnBump(BoatBumpInfo b, BoatLane L)
        {
            float s = L.Along(b.point);
            b.point.y = lane == null ? waterY : L.WaterY(s);
            Debug.Log($"[Lulu] boat bump: {b.what} at s {s:0.0} ({L.Name}), strength {b.strength:0.00}, speed now {Speed:0.00}");
            Bumped?.Invoke(b.point, b.normal, b.strength);
            if (!Application.isPlaying) return;
            // a dull knock, if there is one (CLAUDE.md §6: no made-up sounds; no clip = silent)
            if (!bumpClipLooked) { bumpClipLooked = true; bumpClip = Resources.Load<AudioClip>("Audio/boat_bump"); }
            if (bumpClip != null)
                LuluAudio.Play(bumpClip, b.point, Tuning.I.boatBumpVolume * Mathf.Lerp(0.35f, 1f, b.strength), Bus.World, Random.Range(0.94f, 1.04f));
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
