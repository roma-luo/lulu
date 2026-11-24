using UnityEngine;

namespace Lulu
{
    public enum HandPose { Down, Raised, Closed, Reach, Cupped }

    /// <summary>
    /// Greybox Lulu: a 1.1 m child silhouette of old metal and cloth (B01/B02), built from primitives
    /// until Eva's rigged model arrives. Owns the hands (where shapes appear), the crouch, and the
    /// surface states of chapters 4–5: grey edges and light dust, then peeling to sand (B03, K04).
    /// </summary>
    public class LuluBody : MonoBehaviour
    {
        public const float Height = 1.1f;

        public Transform root, torso, head, handL, handR, palm;
        public HandPose pose = HandPose.Down;
        public Vector3 reachTarget;      // world point for HandPose.Reach
        [Range(0, 1)] public float crouch;
        [Range(0, 1)] public float grey;  // 0 clean, 1 fully grey
        [Range(0, 1)] public float peel;  // sheds sand
        [Range(0, 1)] public float glow = 0.2f;
        public float handTremble;        // hands shake (catching in ch4)
        public bool sitting;
        public float seatHeight;         // how far above his origin the surface he sits on is (the boat's bench)
        [Tooltip("In the boat: rowing (Lulu_Row) rather than sitting with the oars (Lulu_RowIdle).")]
        public bool rowing;
        /// <summary>Eva's model, when it is in (null for the greybox).</summary>
        public CharacterModel Model => model;
        /// <summary>Lulu in the leaf boat (Lulu_Boat.fbx on her bones); null for the greybox or without the clips.</summary>
        public LuluBoatPose BoatPose { get; private set; }
        public LuluLocoPose LocoPose { get; private set; }

        Material bodyMat, clothMat, headMat;
        CharacterModel model;
        LuluController controller;
        ParticleSystem dust;
        float crouchNow;
        bool rigid;                      // the robot model can't crouch or sit: it stands on the floor instead (ArtSlots.luluRigid)
        static readonly Color metal = new Color(0.62f, 0.55f, 0.47f);
        static readonly Color cloth = new Color(0.55f, 0.36f, 0.25f);
        static readonly Color greyC = new Color(0.55f, 0.55f, 0.55f);

        /// <summary>Point between the palms where a sound's shape appears.</summary>
        public Vector3 PalmPoint => palm != null ? palm.position : transform.position + Vector3.up * 0.65f + transform.forward * 0.3f;
        public Vector3 Fingertip => handR != null ? handR.position + transform.forward * 0.06f : PalmPoint;

        void Awake() { if (root == null) Build(); }

        public void Build()
        {
            root = new GameObject("BodyRoot").transform;
            root.SetParent(transform, false);
            bodyMat = Mats.LitInstance(metal);
            clothMat = Mats.LitInstance(cloth);
            headMat = Mats.LitInstance(metal * 1.05f);

            torso = Part(PrimitiveType.Capsule, root, new Vector3(0, 0.42f, 0), new Vector3(0.36f, 0.3f, 0.3f), clothMat, "Torso");
            var legs = Part(PrimitiveType.Cube, root, new Vector3(0, 0.15f, 0), new Vector3(0.26f, 0.3f, 0.18f), bodyMat, "Legs");
            legs.SetParent(root, true);
            head = Part(PrimitiveType.Sphere, root, new Vector3(0, 0.86f, 0), new Vector3(0.42f, 0.4f, 0.4f), headMat, "Head");
            // eyes, so the front reads from far away
            var eyeMat = Mats.Lit(new Color(0.12f, 0.1f, 0.08f), 0.8f, new Color(0.25f, 0.2f, 0.1f));
            Part(PrimitiveType.Sphere, head, new Vector3(-0.17f, 0.05f, 0.42f), Vector3.one * 0.16f, eyeMat, "EyeL");
            Part(PrimitiveType.Sphere, head, new Vector3(0.17f, 0.05f, 0.42f), Vector3.one * 0.16f, eyeMat, "EyeR");
            // antenna stub (old machine)
            Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.55f, 0), new Vector3(0.05f, 0.15f, 0.05f), bodyMat, "Antenna");
            handL = Part(PrimitiveType.Sphere, root, new Vector3(-0.24f, 0.38f, 0.02f), Vector3.one * 0.11f, bodyMat, "HandL");
            handR = Part(PrimitiveType.Sphere, root, new Vector3(0.24f, 0.38f, 0.02f), Vector3.one * 0.11f, bodyMat, "HandR");
            palm = new GameObject("Palm").transform;
            palm.SetParent(root, false);
            palm.localPosition = new Vector3(0, 0.55f, 0.28f);

            // Eva's model, if it is in: the primitives stay as invisible targets, the model follows them
            var slots = ArtSlots.Get();
            if (slots != null && slots.lulu != null)
            {
                model = CharacterModel.Attach(slots.lulu, root, slots.luluAnimator);
                model.Fit(Height);                 // 1.1 m, feet on the ground (B01)
                model.PinFeet(transform);
                model.ikLeft = handL; model.ikRight = handR;
                model.walkClipSpeed = slots.luluWalkSpeed;
                model.runClipSpeed = slots.luluRunSpeed;
                model.walkDrop = slots.luluWalkDrop; model.runDrop = slots.luluRunDrop;     // (Docs/art/LOCOMOTION.md)
                rigid = slots.luluRigid;
                BoatPose = LuluBoatPose.Attach(model.gameObject, slots.luluBoard, slots.luluRowIdle, slots.luluRow);
                if (BoatPose != null) { BoatPose.ikLeft = handL; BoatPose.ikRight = handR; }
                // (Eva 2026-11-23) standing and walking straight onto her bones; the Generic walk stands on the ground, no drop
                LocoPose = LuluLocoPose.Attach(model, slots.luluIdleGeneric, slots.luluWalkGeneric);
                if (LocoPose != null) model.walkDrop = 0f;
                foreach (var rend in root.GetComponentsInChildren<Renderer>())
                    if (!rend.transform.IsChildOf(model.transform)) rend.enabled = false;
            }

            var go = new GameObject("Dust");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, 0.5f, 0);
            dust = go.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.startLifetime = 1.6f; main.startSpeed = 0.15f; main.startSize = 0.025f;
            main.gravityModifier = 0.08f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1f, 0.85f, 0.6f, 0.8f);
            main.maxParticles = 600;
            var em = dust.emission; em.rateOverTime = 0f;
            var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.AdditiveBase;
        }

        Transform Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, string name)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        void LateUpdate()
        {
            if (root == null) return;
            float dt = Time.deltaTime;
            crouchNow = Mathf.MoveTowards(crouchNow, sitting ? 1f : crouch, dt * 3f);
            // the rigid robot dips about a centimetre at most (its maker's measure) and never sinks to a seat
            float sink = rigid ? (sitting ? 0f : crouchNow * 0.012f)
                               : crouchNow * (sitting ? Mathf.Max(0f, 0.35f - seatHeight) : 0.25f);
            root.localPosition = new Vector3(0, -sink, 0);
            torso.localRotation = Quaternion.Euler(crouchNow * 18f, 0, 0);

            // hands
            Vector3 l, r;
            float tr = handTremble;
            Vector3 shake = tr > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 20f, 0) - 0.5f, Mathf.PerlinNoise(0, Time.time * 20f) - 0.5f, 0) * tr * 0.05f : Vector3.zero;
            switch (pose)
            {
                case HandPose.Raised: l = new Vector3(-0.2f, 0.5f, 0.16f); r = new Vector3(0.2f, 0.5f, 0.16f); break;
                case HandPose.Closed: l = new Vector3(-0.055f, 0.55f, 0.28f); r = new Vector3(0.055f, 0.55f, 0.28f); break;
                case HandPose.Cupped: l = new Vector3(-0.12f, 0.53f, 0.26f); r = new Vector3(0.12f, 0.53f, 0.26f); break;
                case HandPose.Reach:
                    {
                        Vector3 local = root.InverseTransformPoint(reachTarget);
                        local = Vector3.ClampMagnitude(local - new Vector3(0, 0.55f, 0), 0.55f) + new Vector3(0, 0.55f, 0);
                        r = local; l = new Vector3(-0.22f, 0.4f, 0.05f); break;
                    }
                default: l = new Vector3(-0.24f, 0.38f, 0.02f); r = new Vector3(0.24f, 0.38f, 0.02f); break;
            }
            float k = 1f - Mathf.Exp(-dt * 10f);
            handL.localPosition = Vector3.Lerp(handL.localPosition, l + shake, k);
            handR.localPosition = Vector3.Lerp(handR.localPosition, r - shake, k);

            // surface states
            Color mc = Color.Lerp(metal, greyC, grey);
            Color cc = Color.Lerp(cloth, greyC * 0.9f, grey);
            Mats.SetColor(bodyMat, mc);
            Mats.SetColor(clothMat, cc);
            Mats.SetColor(headMat, mc * 1.05f);
            Color e = new Color(1f, 0.6f, 0.25f) * glow * 0.25f * (1f - grey);
            Mats.SetEmission(bodyMat, e);
            Mats.SetEmission(headMat, e);
            if (model != null)
            {
                if (controller == null) controller = GetComponent<LuluController>();
                model.SetSurface(Color.Lerp(Color.white, new Color(0.7f, 0.7f, 0.7f), grey), e);
                // the hand targets sink with the root; the model's own pose does its crouching
                model.SetLift(sink + (sitting && !rigid ? seatHeight * crouchNow : 0f));
                model.footWeight = sitting ? 0f : crouchNow;
                model.handWeight = Mathf.MoveTowards(model.handWeight, pose == HandPose.Down ? 0f : 1f, dt * 4f);
                model.SetAnim(controller != null ? controller.Velocity.magnitude : 0f, crouchNow, sitting);
                if (BoatPose != null)
                {
                    BoatPose.rowing = sitting && rowing;
                    BoatPose.handsFree = pose != HandPose.Down;
                    if (!sitting && BoatPose.IsSeated) BoatPose.Stop(0.3f);      // off the boat (chapter 4)
                }
            }
            var em = dust.emission;
            em.rateOverTime = grey * 6f + peel * 40f;
            var main = dust.main;
            // the peeled grains are unlit sand, not light: they take the colour of the hour, or at night they shine
            // like sparks and are the brightest thing in the frame (keyframe 5 notes, run m3f)
            Color amb = RenderSettings.ambientLight;
            Color sandC = new Color(Mathf.Min(0.7f, amb.r * 1.5f), Mathf.Min(0.65f, amb.g * 1.5f), Mathf.Min(0.55f, amb.b * 1.5f), 0.9f);
            main.startColor = Color.Lerp(new Color(1f, 0.8f, 0.5f, 0.8f), sandC, peel);
            main.gravityModifier = Mathf.Lerp(0.05f, 0.9f, peel);
        }

        /// <summary>Sheds a burst of light dust (ch4 light powder falling into the light track).</summary>
        public void EmitDust(int n) { if (dust != null) dust.Emit(n); }
    }
}
