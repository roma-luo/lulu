using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The concert hall's several hundred white, smooth, faceless robots (K06, B09): concentric rings, each
    /// ring turning slowly, inner and outer in opposite directions, like the drum of a music box.
    /// Drawn with GPU instancing (one mesh, one material). One robot can be made to sway (the missed beat, K05),
    /// and in the epilogue they all sway in the late breath.
    /// </summary>
    public class RobotRings : MonoBehaviour
    {
        public Vector3 center;
        public float floorY = -10f;
        public int rings = 7;
        public float innerRadius = 8f, ringStep = 4.2f, stepRise = 2.1f;
        public float spacing = 1.6f;
        public float turnSpeed = 4f; // degrees per second
        public Mesh mesh;
        public Material material;
        public bool running = true;
        Transform lulu;
        Vector3 bodyScale = new Vector3(0.55f, 0.8f, 0.55f);   // the greybox capsule; a real model is used at 1:1
        float yOffset = 0.8f;                                  // capsule pivot is its centre; a model stands on its feet
        [Range(0, 1)] public float breathSway;   // epilogue: everyone sways
        Matrix4x4 modelRoot = Matrix4x4.identity;
        bool fromAsset;

        struct Bot { public int ring; public float angle, sway; }
        readonly List<Bot> bots = new List<Bot>();
        Matrix4x4[] mats;
        float[] ringAngle;
        public int Count => bots.Count;

        void Awake()
        {
            // Eva's robot body, if it is in: its first mesh and material, drawn instanced
            var slots = ArtSlots.Get();
            if (mesh == null && slots != null && slots.robot != null)
            {
                var mf = slots.robot.GetComponentInChildren<MeshFilter>();
                var sk = slots.robot.GetComponentInChildren<SkinnedMeshRenderer>();
                mesh = mf != null ? mf.sharedMesh : sk != null ? sk.sharedMesh : null;
                var rr = slots.robot.GetComponentInChildren<Renderer>();
                if (rr != null && material == null) material = new Material(rr.sharedMaterial);
                if (mesh != null) { bodyScale = Vector3.one; yOffset = 0f; }
            }
            // the asset char_robot (Docs/art/ASSETS.md): one white faceless body, drawn instanced
            if (mesh == null && AssetLibrary.Mesh("char_robot", out var am, out var amat, out var aroot))
            {
                mesh = am; material = new Material(amat); modelRoot = aroot;
                bodyScale = Vector3.one; yOffset = 0f;
                // white figures on a white floor: they read by their shadow side and the sky on their edges (STYLE §6)
                if (material.HasProperty("_Rim")) material.SetFloat("_Rim", 0.55f);
                fromAsset = true;
            }
            if (mesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            if (material == null) material = new Material(Mats.LitBase);
            material.enableInstancing = true;
            if (!fromAsset && (slots == null || slots.robot == null)) Mats.SetColor(material, new Color(0.95f, 0.95f, 0.95f));
            ringAngle = new float[rings];
            for (int r = 0; r < rings; r++)
            {
                float rad = innerRadius + r * ringStep;
                int n = Mathf.FloorToInt(2f * Mathf.PI * rad / spacing);
                for (int i = 0; i < n; i++) bots.Add(new Bot { ring = r, angle = i * 360f / n });
            }
            mats = new Matrix4x4[bots.Count];
        }

        public Vector3 Position(int i)
        {
            var b = bots[i];
            float rad = innerRadius + b.ring * ringStep;
            float a = (b.angle + ringAngle[b.ring]) * Mathf.Deg2Rad;
            return new Vector3(center.x + Mathf.Cos(a) * rad, floorY + b.ring * stepRise + yOffset, center.z + Mathf.Sin(a) * rad);
        }

        public int Nearest(Vector3 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < bots.Count; i++) { float d = (Position(i) - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        public void Sway(int i) { if (i >= 0 && i < bots.Count) { var b = bots[i]; b.sway = 1f; bots[i] = b; } }

        void Update()
        {
            float dt = Time.deltaTime;
            if (lulu == null && Game.I != null && Game.I.lulu != null) lulu = Game.I.lulu.transform;
            // down in the hall the daylight is cut (TimeOfDay.indoors) and the white figures keep a pale light of
            // their own: rings of them stand out of the dusk instead of dissolving into it (run m3i)
            if (fromAsset && Game.I != null && Game.I.timeOfDay != null && material.HasProperty("_EmissionColor"))
            {
                float glow = Game.I.timeOfDay.indoors;
                if (glow > 0.001f) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.20f, 0.22f, 0.30f) * glow);
            }
            Transform camT = Game.I != null && Game.I.cam != null ? Game.I.cam.transform : null;
            if (running)
                for (int r = 0; r < rings; r++) ringAngle[r] += turnSpeed * dt * (r % 2 == 0 ? 1f : -1f) * (1f - r * 0.06f);
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i];
                b.sway = Mathf.MoveTowards(b.sway, 0f, dt * 0.6f);
                bots[i] = b;
                Vector3 p = Position(i);
                // they make way for Lulu (no colliders; the hall is walked straight through)
                if (lulu != null)
                {
                    Vector3 off = new Vector3(p.x - lulu.position.x, 0, p.z - lulu.position.z);
                    float d = off.magnitude;
                    if (d < 1.3f && d > 0.001f) p += off / d * (1.3f - d);
                }
                // and none of them stands in the lens: one that would fill the frame sinks out of sight for a moment
                float hide = 1f;
                if (camT != null)
                {
                    Vector3 offC = new Vector3(p.x - camT.position.x, 0, p.z - camT.position.z);
                    hide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 2.2f, offC.magnitude));
                }
                Vector3 toC = new Vector3(center.x - p.x, 0, center.z - p.z);
                Quaternion face = toC.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toC) : Quaternion.identity;
                float tilt = Mathf.Sin(Time.time * 3f + i) * 8f * b.sway + Mathf.Sin(Time.time * 0.8f + i * 0.3f) * 5f * breathSway;
                mats[i] = Matrix4x4.TRS(p, face * Quaternion.Euler(tilt, 0, 0), bodyScale * hide) * modelRoot;
            }
            var rp = new RenderParams(material) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(center, Vector3.one * 200f) };
            for (int start = 0; start < mats.Length; start += 1023)
                Graphics.RenderMeshInstanced(rp, mesh, 0, mats, Mathf.Min(1023, mats.Length - start), start);
        }
    }
}
