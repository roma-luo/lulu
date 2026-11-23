using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    public enum DogMode { Asleep, Waking, Guide, Follow, Cower, Sit, Ride, Stopped, Curl }

    /// <summary>
    /// The mechanical dog (0.2, A08, B08): small, old, ears that turn towards sounds, a wagging tail,
    /// short electronic barks, warm orange eyes once awake. Its job is finding sounds, so it guides
    /// (6 m ahead, stops and looks back, C09) and points its ears at optional sounds.
    /// Greybox body built from primitives.
    /// </summary>
    public class MechDog : MonoBehaviour
    {
        public DogMode mode = DogMode.Asleep;
        public Transform lulu;
        public List<Vector3> route = new List<Vector3>();  // guide waypoints (world)
        public int routeIndex;
        public float guideAhead = 6f;
        public float runSpeed = 3.5f;
        [Range(0, 1)] public float eyes;   // eye light
        [Range(0, 1)] public float dust = 1f;
        public float speedScale = 1f;
        public Vector3 listenTarget; public bool listening;

        Transform body, head, earL, earR, tail;
        Material eyeMat, bodyMat;
        float wag, earSpin, barkCool;
        CharacterController cc;
        float vy;

        void Awake() { guideAhead = Tuning.I.dogGuideAhead; Build(); }

        void Build()
        {
            if (body != null) return;
            bodyMat = Mats.LitInstance(new Color(0.55f, 0.5f, 0.45f));
            eyeMat = Mats.LitInstance(new Color(0.1f, 0.08f, 0.05f));
            body = Part(PrimitiveType.Capsule, transform, new Vector3(0, 0.22f, 0), new Vector3(0.2f, 0.18f, 0.2f), bodyMat, Quaternion.Euler(90, 0, 0));
            head = Part(PrimitiveType.Sphere, transform, new Vector3(0, 0.34f, 0.2f), new Vector3(0.17f, 0.15f, 0.17f), bodyMat, Quaternion.identity);
            Part(PrimitiveType.Sphere, head, new Vector3(-0.28f, 0.1f, 0.42f), Vector3.one * 0.22f, eyeMat, Quaternion.identity);
            Part(PrimitiveType.Sphere, head, new Vector3(0.28f, 0.1f, 0.42f), Vector3.one * 0.22f, eyeMat, Quaternion.identity);
            earL = Part(PrimitiveType.Cube, head, new Vector3(-0.35f, 0.55f, 0), new Vector3(0.12f, 0.45f, 0.25f), bodyMat, Quaternion.identity);
            earR = Part(PrimitiveType.Cube, head, new Vector3(0.35f, 0.55f, 0), new Vector3(0.12f, 0.45f, 0.25f), bodyMat, Quaternion.identity);
            tail = Part(PrimitiveType.Cylinder, transform, new Vector3(0, 0.3f, -0.2f), new Vector3(0.03f, 0.08f, 0.03f), bodyMat, Quaternion.Euler(-40, 0, 0));
            for (int i = 0; i < 4; i++)
                Part(PrimitiveType.Cylinder, transform, new Vector3(i < 2 ? -0.06f : 0.06f, 0.07f, i % 2 == 0 ? 0.1f : -0.1f), new Vector3(0.04f, 0.07f, 0.04f), bodyMat, Quaternion.identity);

            // Eva's dog, if it is in: the primitives become invisible drivers for its ears and tail
            var slots = ArtSlots.Get();
            if (slots != null && slots.dog != null)
            {
                model = CharacterModel.Attach(slots.dog, transform, null);
                foreach (var r in GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(model.transform)) r.enabled = false;
                model.Fit(0.5f);                   // small beside a 1.1 m Lulu (B08)
                // Eva's names first (Ear_L…), then the auto-rig's names in char_dog_v01
                mEarL = model.Find("Ear_L") ?? model.Find("Head_2");
                mEarR = model.Find("Ear_R") ?? model.Find("bone_22");
                mTail = model.Find("Tail");
                if (mEarL != null) restEarL = mEarL.localRotation;
                if (mEarR != null) restEarR = mEarR.localRotation;
                if (mTail != null) restTail = mTail.localRotation;
                foreach (var leg in new[] { "1_Left_Limb_1", "bone_6", "0_Left_Limb_0", "bone_23" })
                {
                    var t = model.Find(leg);
                    if (t != null) { mLegs.Add(t); restLegs.Add(t.localRotation); }
                }
                foreach (var r in model.GetComponentsInChildren<Renderer>()) if (r.name.ToLowerInvariant().Contains("eye")) modelEyes.Add(r);
                // the auto-rigged dog is one mesh: two small lights stand in for its eyes until they have their own material
                var headBone = model.Find("Head_1");
                if (modelEyes.Count == 0 && headBone != null)
                {
                    float k = 1f / Mathf.Max(0.0001f, headBone.lossyScale.y);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(eye.GetComponent<Collider>());
                        eye.transform.SetParent(headBone, false);
                        eye.transform.position = transform.TransformPoint(new Vector3(side * 0.027f, 0.43f, 0.168f));
                        eye.transform.localScale = Vector3.one * 0.024f * k;
                        eye.GetComponent<Renderer>().sharedMaterial = eyeMat;
                    }
                }
            }
        }

        CharacterModel model;
        Transform mEarL, mEarR, mTail;
        Quaternion restEarL, restEarR, restTail;
        readonly List<Transform> mLegs = new List<Transform>();
        readonly List<Quaternion> restLegs = new List<Quaternion>();
        Vector3 lastPos; float legPhase;
        readonly List<Renderer> modelEyes = new List<Renderer>();
        MaterialPropertyBlock eyeBlock;

        void LateUpdate()
        {
            if (model == null) return;
            // the rig's bone axes are unknown, so everything turns about the dog's own axes
            float earY = Mathf.DeltaAngle(0f, earL.localEulerAngles.y);
            float droop = mode == DogMode.Cower ? 35f : 0f;
            if (mEarL != null) { mEarL.localRotation = restEarL; mEarL.rotation = Quaternion.AngleAxis(earY, transform.up) * Quaternion.AngleAxis(droop, transform.forward) * mEarL.rotation; }
            if (mEarR != null) { mEarR.localRotation = restEarR; mEarR.rotation = Quaternion.AngleAxis(earY, transform.up) * Quaternion.AngleAxis(-droop, transform.forward) * mEarR.rotation; }
            if (mTail != null) { mTail.localRotation = restTail; mTail.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, tail.localEulerAngles.y), transform.up) * mTail.rotation; }
            // legs trot while it moves
            float moved = Time.deltaTime > 0f ? (transform.position - lastPos).magnitude / Time.deltaTime : 0f;
            lastPos = transform.position;
            legPhase += Mathf.Min(moved, 8f) * Time.deltaTime * 9f;
            float swing = Mathf.Clamp01(moved) * 32f;
            for (int i = 0; i < mLegs.Count; i++)
            {
                mLegs[i].localRotation = restLegs[i];
                float a = Mathf.Sin(legPhase + (i == 1 || i == 2 ? Mathf.PI : 0f)) * swing;
                mLegs[i].rotation = Quaternion.AngleAxis(a, transform.right) * mLegs[i].rotation;
            }
            if (eyeBlock == null) eyeBlock = new MaterialPropertyBlock();
            foreach (var r in modelEyes) { r.GetPropertyBlock(eyeBlock); eyeBlock.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.15f) * eyes * 3f); r.SetPropertyBlock(eyeBlock); }
            model.SetSurface(Color.Lerp(Color.white, new Color(0.8f, 0.78f, 0.75f), dust), Color.black);
        }

        Transform Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(t);
            var c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        public void Bark() { if (barkCool <= 0f) { LuluAudio.Play(Synth.Bark, transform.position + Vector3.up * 0.3f, 0.6f, Bus.World); barkCool = 0.6f; } }
        public void SpinEars(float seconds) { earSpin = seconds; }

        float pointLeft; Vector3 pointAt;
        /// <summary>Stop where it is and face a sound for a moment, ears forward (its job is finding sounds, A08).</summary>
        public void Point(Vector3 at, float seconds) { pointAt = at; pointLeft = seconds; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            barkCool -= dt;
            if (lulu == null && Game.I != null && Game.I.lulu != null) lulu = Game.I.lulu.transform;

            Vector3 goal = transform.position;
            float speed = 0f;
            switch (mode)
            {
                case DogMode.Guide:
                    if (routeIndex < route.Count)
                    {
                        Vector3 wp = route[routeIndex];
                        float dWp = Flat(wp - transform.position).magnitude;
                        float dLulu = lulu != null ? Flat(transform.position - lulu.position).magnitude : 0f;
                        if (dWp < 0.6f && routeIndex < route.Count - 1) routeIndex++;
                        // run ahead, stop about 6 m in front and look back (C09)
                        if (dLulu < guideAhead || lulu == null) { goal = wp; speed = runSpeed; }
                        else { LookAt(lulu.position, dt * 3f); }
                    }
                    break;
                case DogMode.Follow:
                    if (lulu != null)
                    {
                        Vector3 side = lulu.position - lulu.forward * 0.6f + lulu.right * 0.8f;
                        if (Flat(side - transform.position).magnitude > 0.7f) { goal = side; speed = runSpeed; }
                        else LookAt(lulu.position + lulu.forward * 3f, dt * 2f);
                    }
                    break;
                case DogMode.Cower:
                    if (lulu != null)
                    {
                        Vector3 feet = lulu.position + lulu.forward * 0.45f + lulu.right * 0.25f;
                        if (Flat(feet - transform.position).magnitude > 0.3f) { goal = feet; speed = runSpeed; }
                    }
                    break;
            }

            if (pointLeft > 0f)
            {
                pointLeft -= dt; speed = 0f;
                LookAt(pointAt, dt * 5f);
            }
            if (speed > 0f)
            {
                Vector3 d = Flat(goal - transform.position);
                if (d.magnitude > 0.05f)
                {
                    Vector3 step = d.normalized * Mathf.Min(speed * speedScale * dt, d.magnitude);
                    transform.position += step;
                    LookAt(transform.position + d, dt * 8f);
                }
            }
            if (mode == DogMode.Guide || mode == DogMode.Follow || mode == DogMode.Cower)
                Ground(dt);

            // body language
            bool happy = mode == DogMode.Guide || mode == DogMode.Follow || mode == DogMode.Ride || mode == DogMode.Waking;
            wag += dt * (happy ? 14f : (mode == DogMode.Cower ? 0f : 2f));
            if (tail != null) tail.localRotation = Quaternion.Euler(-40, Mathf.Sin(wag) * (happy ? 35f : 8f), 0);
            float shiver = mode == DogMode.Cower ? Mathf.Sin(Time.time * 60f) * 0.01f : 0f;
            if (body != null) body.localPosition = new Vector3(shiver, mode == DogMode.Cower || mode == DogMode.Curl ? 0.15f : 0.22f, 0);
            earSpin -= dt;
            float earYaw = 0f;
            if (earSpin > 0f) earYaw = Time.time * 720f;
            else if (listening && head != null)
            {
                Vector3 local = transform.InverseTransformPoint(listenTarget);
                earYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            }
            if (earL != null) { earL.localRotation = Quaternion.Euler(0, earYaw, mode == DogMode.Cower ? 40 : 0); earR.localRotation = Quaternion.Euler(0, earYaw, mode == DogMode.Cower ? -40 : 0); }
            Color e = new Color(1f, 0.55f, 0.15f) * eyes;
            Mats.SetEmission(eyeMat, e * 3f);
            Mats.SetColor(eyeMat, Color.Lerp(new Color(0.1f, 0.08f, 0.05f), new Color(1f, 0.6f, 0.2f), eyes));
            Mats.SetColor(bodyMat, Color.Lerp(new Color(0.62f, 0.56f, 0.48f), new Color(0.5f, 0.48f, 0.45f), dust));
        }

        void Ground(float dt)
        {
            if (Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (lulu != null && hit.collider.transform.IsChildOf(lulu)) return;
                var p = transform.position;
                transform.position = new Vector3(p.x, Mathf.Lerp(p.y, hit.point.y, dt * 12f), p.z);
            }
        }

        void LookAt(Vector3 p, float t)
        {
            Vector3 d = Flat(p - transform.position);
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(t));
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Is it waiting for Lulu (stopped at the guide distance)?</summary>
        public bool AtRouteEnd => routeIndex >= route.Count - 1 && route.Count > 0 && Flat(route[route.Count - 1] - transform.position).magnitude < 0.8f;
    }
}
