using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01) The ending at the night desert's lake, played once the last sound of the night (s4) is collected.
    /// The player lets go: the camera and Lulu are taken over. She walks slowly by herself to the water's edge, the camera
    /// following her; she sits down on the sand facing the lake (the seated pose of the leaf boat, Lulu_RowIdle, played
    /// without the oars: her legs apart in front of her, her hands down at her sides on the sand; her lowest point is put on
    /// the ground, measured from her skin, so she neither floats nor sinks in); the orange lights round her rise and wheel
    /// out over the lake and up into the sky; the camera draws slowly back and up; "LULU" comes up in the middle (EndingTitle,
    /// when the chapter's beat is "end").
    /// </summary>
    [DefaultExecutionOrder(2100)]      // after LuluBody: her hands are put at her sides after it has moved them
    public class LakeFinale : MonoBehaviour
    {
        [Tooltip("How far short of the water she stops (m)")] public float shortOfWater = 0.9f;
        [Tooltip("Her walking speed to the water (m/s): slow, by herself")] public float walkSpeed = 0.85f;
        [Tooltip("Seconds she takes to sit down")] public float sitSeconds = 1.6f;
        [Tooltip("Her hands at her sides while she sits: x out from her middle, y above the sand, z forward (m, in her own frame)")]
        public Vector3 handSide = new Vector3(0.26f, 0.07f, -0.04f);
        [Tooltip("Extra orange lights that come out of her and rise (the queue's own oranges go too)")] public int lights = 240;
        [Tooltip("Seconds the lights wheel before the camera draws back")] public float wheelBefore = 4f;
        [Tooltip("Seconds the camera takes to draw back and up")] public float pullSeconds = 16f;
        [Tooltip("The camera, drawn back: metres back, up")] public Vector2 pullTo = new Vector2(26f, 11f);

        public static LakeFinale Current { get; private set; }
        public string Step { get; private set; } = "";
        bool handsAtSides;

        LuluController lulu;
        readonly List<OrangeFly> flock = new List<OrangeFly>();
        readonly List<float> baseSize = new List<float>();      // each light's size as seen from `seenAt` m (grown with distance)
        [Tooltip("The lights keep about the size they have at this distance from the camera, however far out they fly (m)")] public float seenAt = 12f;
        float wheelT0 = -1f;
        Vector3 centre, toLake;

        public static LakeFinale Play(GameObject on) { var f = on.AddComponent<LakeFinale>(); Current = f; return f; }
        void OnDestroy() { if (Current == this) Current = null; LuluInput.Blocked = false; }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        float Ground(Vector3 p, out bool found)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<LuluController>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            found = !float.IsNegativeInfinity(best);
            return found ? best : p.y;
        }

        /// <summary>The water's edge straight on from where she is along `dir`: the first point whose sand is down at the
        /// lake's water (_NDWaterY), stepped back shortOfWater.</summary>
        Vector3 Edge(Vector3 from, Vector3 dir)
        {
            float waterY = Shader.GetGlobalFloat("_NDWaterY");
            Vector3 last = from;
            for (float d = 0.5f; d < 40f; d += 0.25f)
            {
                Vector3 p = from + dir * d;
                float y = Ground(p, out bool ok);
                if (!ok || y <= waterY + 0.03f) break;
                p.y = y; last = p;
            }
            Vector3 stop = last - dir * shortOfWater;
            stop.y = Ground(stop, out _);
            return stop;
        }

        public IEnumerator Run(Chapter5NightDesert ch, Vector3 walkDir)
        {
            var g = Game.I;
            lulu = g.lulu;
            Step = "walk";
            LuluInput.Blocked = true;
            Vector3 dir = walkDir; dir.y = 0f; dir.Normalize();
            Vector3 edge = Edge(lulu.transform.position, dir);
            // (tested 2026-12-01: the shore's invisible wall stood a few metres short of the water and she walked on the spot
            // against it) she stops short of anything in her way: the shore's wall is the water's edge for her
            {
                Vector3 from = lulu.transform.position + Vector3.up * 0.6f;
                float far = Vector3.Distance(Flat(lulu.transform.position), Flat(edge)), near = far;
                foreach (var h in Physics.SphereCastAll(from, 0.2f, dir, far, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider.GetComponentInParent<LuluController>() == null && h.distance > 0.01f) near = Mathf.Min(near, h.distance);
                if (near < far)
                {
                    Debug.Log($"[Lulu] finale: something across her way {near:0.0} m on (the water {far:0.0} m): she stops short of it");
                    edge = lulu.transform.position + dir * Mathf.Max(0f, near - 0.45f);
                    edge.y = Ground(edge, out _);
                }
            }
            toLake = dir;
            Debug.Log($"[Lulu] finale: the last sound is home; she walks to the water ({Vector3.Distance(lulu.transform.position, edge):0.0} m)");

            // the camera behind her and a little to the side, low, following her slowly
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            CamPose Follow()
            {
                Vector3 l = lulu.transform.position;
                Vector3 eye = l - dir * 4.6f + side * 1.3f + Vector3.up * 1.7f;
                Vector3 look = l + dir * 2f + Vector3.up * 0.6f;
                return new CamPose(eye, Quaternion.LookRotation(look - eye, Vector3.up), 48f);
            }
            g.cam.SetOverride(Follow, 2.5f);

            // she walks to the water by herself
            lulu.Detach(MoveMode.Walk);
            lulu.WalkTo(edge, walkSpeed);
            float t0 = Time.time, limit = Vector3.Distance(lulu.transform.position, edge) / Mathf.Max(0.2f, walkSpeed) + 6f;
            // (tested 2026-12-01: once something stood in her way and she walked on the spot for the whole 40 s) she stops where
            // she is when she has not got on for a moment, and sits there
            Vector3 lastPos = lulu.transform.position; float lastMoved = Time.time;
            while (!lulu.ScriptedArrived && Time.time - t0 < limit)
            {
                if ((lulu.transform.position - lastPos).sqrMagnitude > 0.05f * 0.05f) { lastPos = lulu.transform.position; lastMoved = Time.time; }
                else if (Time.time - lastMoved > 0.6f) { Debug.Log($"[Lulu] finale: she has not got on for a moment (mode {lulu.mode}, {Vector3.Distance(lulu.transform.position, edge):0.0} m from the water): she sits where she is"); break; }
                yield return null;
            }
            lulu.FaceTowards(edge + dir * 10f, 0.8f);
            yield return new WaitForSeconds(1.2f);

            // she sits down facing the lake
            Step = "sit";
            yield return Sit();

            // the orange lights rise and wheel out over the lake
            Step = "lights";
            centre = lulu.transform.position + dir * 10f;      // (out over the lake)
            Release(g.swarm);
            yield return new WaitForSeconds(wheelBefore);

            // the camera draws back and up, slowly; the title comes up (EndingTitle, on the beat "end")
            Step = "pull";
            Vector3 eye0 = g.cam.transform.position;
            Vector3 eye1 = lulu.transform.position - dir * pullTo.x + side * 3f + Vector3.up * pullTo.y;
            float p0 = Time.time;
            g.cam.SetOverride(() =>
            {
                float u = Mathf.SmoothStep(0f, 1f, (Time.time - p0) / pullSeconds);
                Vector3 eye = Vector3.Lerp(eye0, eye1, u);
                Vector3 look = Vector3.Lerp(lulu.transform.position + Vector3.up * 0.6f, centre + Vector3.up * 6f, u);
                return new CamPose(eye, Quaternion.LookRotation(look - eye, Vector3.up), Mathf.Lerp(48f, 52f, u));
            }, 1.5f);
            // the title in the middle of the screen, fading in as the camera comes to rest
            EndingTitle.after = pullSeconds * 0.55f;
            EndingTitle.fadeIn = 6f;
            EndingTitle.centreY = 0.5f;
            ch.SetBeat("end");
            Debug.Log("[Lulu] finale: the camera draws back; LULU comes up");
            Step = "end";
        }

        IEnumerator Sit()
        {
            var body = lulu.body;
            lulu.Attach(null, MoveMode.Locked);
            var pose = body != null ? body.BoatPose : null;
            if (body == null || pose == null) { Debug.LogWarning("[Lulu] finale: no seated pose (LuluBoatPose): she stands"); yield break; }
            body.sitting = true; body.seatHeight = 0f; body.pose = HandPose.Down;
            pose.rowing = false;
            pose.Sit(sitSeconds);
            handsAtSides = true;
            var skins = lulu.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var s in skins) s.updateWhenOffscreen = true;    // its bounds follow the pose (the lowest point of her)
            // over the sit, put her lowest point on the sand: not floating, not in it
            float t0 = Time.time;
            while (Time.time - t0 < sitSeconds + 0.8f)
            {
                yield return new WaitForEndOfFrame();
                SettleOnGround(skins, 6f);
            }

            Debug.Log($"[Lulu] finale: she sits by the water (her lowest point {LowestAboveGround(skins) * 100f:0.0} cm over the sand)");
        }

        float LowestAboveGround(SkinnedMeshRenderer[] skins)
        {
            if (skins.Length == 0) return 0f;
            Bounds b = skins[0].bounds;
            foreach (var s in skins) b.Encapsulate(s.bounds);
            float gy = Ground(lulu.transform.position, out _);
            return b.min.y - gy;
        }

        void SettleOnGround(SkinnedMeshRenderer[] skins, float rate)
        {
            float off = LowestAboveGround(skins) - 0.005f;
            Vector3 p = lulu.transform.position;
            p.y -= off * Mathf.Clamp01(Time.deltaTime * rate);
            lulu.transform.position = p;
        }

        /// <summary>The oranges: the queue's own and `lights` more out of her chest, all wheeling out and up.</summary>
        void Release(FireflySwarm swarm)
        {
            if (swarm == null) return;
            Vector3 chest = lulu.transform.position + Vector3.up * 0.6f;
            foreach (var o in swarm.oranges) if (o.alive) flock.Add(o);
            for (int i = 0; i < lights; i++)
            {
                var o = swarm.AddOrange(chest + Random.insideUnitSphere * 0.3f, OrangeMode.Guide);
                // (tested 2026-12-01: at the drawn-back camera's distance the usual size was a few faint specks) big and bright
                o.brightness = Random.Range(1f, 1.6f);
                o.size = Random.Range(2.2f, 3.8f);
                flock.Add(o);
            }
            for (int i = 0; i < flock.Count; i++)
            {
                var o = flock[i];
                o.mode = OrangeMode.Guide;
                o.speed = Random.Range(3f, 6.5f);
                o.orbitAngle = Random.value * 360f;
                o.orbitRadius = Mathf.Sqrt(Random.Range(0.02f, 1f));   // 0..1: where in the wheel it settles (out over the lake; even over its area)
                o.orbitHeight = Random.value;               // 0..1: how high (evenly up the sky)
                if (o.size < 2.2f) o.size = Random.Range(2.2f, 3.4f);
                baseSize.Add(o.size);
                o.steady = true;                            // a steady glow (no late blink): the sky full of them
                o.orbitSpeed = Random.Range(10f, 26f) * (Random.value < 0.5f ? -1f : 1f);
            }
            wheelT0 = Time.time;
            Debug.Log($"[Lulu] finale: {flock.Count} orange lights rise");
        }

        void LateUpdate()
        {
            if (lulu == null) return;
            // her hands down at her sides on the sand while she sits (over LuluBody's targets; the boat pose's arms reach them)
            if (handsAtSides && lulu.body != null && lulu.body.BoatPose != null)
            {
                var b = lulu.body;
                b.BoatPose.handsFree = true;
                Transform t = lulu.transform;
                float gy = Ground(t.position, out _);
                Vector3 l = t.TransformPoint(new Vector3(-handSide.x, 0f, handSide.z)), r = t.TransformPoint(new Vector3(handSide.x, 0f, handSide.z));
                // (the boat pose lowers the targets by its seatedTargetDrop: given back here, so the hands rest on the sand)
                float up = b.BoatPose.seatedTargetDrop;
                l.y = gy + handSide.y + up; r.y = gy + handSide.y + up;
                b.handL.position = l; b.handR.position = r;
            }
            if (wheelT0 < 0f) return;
            // the lights: out from her in a widening wheel over the lake, rising, each on its own ring and height
            float u = Mathf.Clamp01((Time.time - wheelT0) / 14f);
            float grow = Mathf.SmoothStep(0f, 1f, u);
            var camT = Camera.main != null ? Camera.main.transform : null;
            for (int i = 0; i < flock.Count; i++)
            {
                var o = flock[i];
                if (!o.alive) continue;
                // the far ones grown, so the whole sky is full of them, not of specks
                if (camT != null && i < baseSize.Count) o.size = baseSize[i] * Mathf.Clamp(Vector3.Distance(camT.position, o.pos) / seenAt, 1f, 6f);
                o.orbitAngle += o.orbitSpeed * Time.deltaTime * (1f - 0.5f * grow);
                float rad = Mathf.Lerp(0.8f, 3f + o.orbitRadius * 34f, grow);
                float h = Mathf.Lerp(1f, 1.5f + o.orbitHeight * 26f, grow) + Mathf.Sin(Time.time * 0.6f + o.seed) * 0.6f;
                Vector3 c = Vector3.Lerp(lulu.transform.position, centre, grow);
                o.target = c + Quaternion.Euler(0f, o.orbitAngle, 0f) * new Vector3(0f, 0f, rad) + Vector3.up * h;
            }
        }
    }
}
