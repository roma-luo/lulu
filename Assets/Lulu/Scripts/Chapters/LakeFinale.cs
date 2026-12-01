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
    /// the ground, measured from her skin, so she neither floats nor sinks in, and she goes down with her sitting); the lights
    /// that followed her drift apart from where they are and slowly fill the sky over the lake, more glowing up among them; the camera, which followed her from behind, stays as near as it was and goes
    /// slowly round her to the left to a view of her and the lake under the lights, and stops there (Eva 2026-12-01: 「不要拉远
    /// 镜头，保持前面的镜头视角，坐下后镜头围绕Lulu的身体缓慢往左边旋转到漂亮的位置停下」); "LULU" comes up in the middle
    /// (EndingTitle, when the chapter's beat is "end").
    /// </summary>
    [DefaultExecutionOrder(2100)]      // after LuluBody: her hands are put at her sides after it has moved them
    public class LakeFinale : MonoBehaviour
    {
        [Tooltip("How far short of the water she stops (m)")] public float shortOfWater = 0.9f;
        [Tooltip("Her walking speed to the water (m/s): slow, by herself")] public float walkSpeed = 0.85f;
        [Tooltip("Seconds she takes to sit down")] public float sitSeconds = 1.6f;
        [Tooltip("Her hands at her sides while she sits: x out from her middle, y above the sand, z forward (m, in her own frame)")]
        public Vector3 handSide = new Vector3(0.26f, 0.07f, -0.04f);
        [Tooltip("More orange lights that glow up softly among those that followed her and out over the lake (never out of her)")] public int lights = 280;
        [Tooltip("Seconds the lights rise before the camera begins to go round her")] public float wheelBefore = 2.5f;
        [Tooltip("Seconds the camera takes to go round her to the left")] public float orbitSeconds = 16f;
        [Tooltip("How far round her to the left the camera goes (degrees, from behind her)")] public float orbitDegrees = 88f;
        [Tooltip("The camera at the end of its turn: metres from her (flat), metres up; where it looks: metres out towards the lake, metres up")]
        public Vector4 orbitEnd = new Vector4(5.4f, 1.3f, 2.4f, 1.1f);

        public static LakeFinale Current { get; private set; }
        public string Step { get; private set; } = "";
        bool handsAtSides;

        LuluController lulu;
        readonly List<OrangeFly> flock = new List<OrangeFly>();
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

        /// <summary>(Eva 2026-12-01: 「他坐下之后突然就升到空中了」) The sand right under her: looked for from just above her
        /// feet downwards, so nothing over her (the shore's invisible wall, a dune's collider reaching over her) is taken
        /// for the ground. Her own height if nothing is found.</summary>
        float GroundUnder(Vector3 p)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.4f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<LuluController>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? p.y : best;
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
            // (Eva 2026-12-01: 「走到湖边后镜头和Lulu都突然抽风了」) she stops walking at once (no stepping on the spot against
            // the shore's wall) and turns to the lake smoothly, not with a jump
            lulu.Detach(MoveMode.Locked);
            {
                Vector3 face = edge + dir * 10f - lulu.transform.position; face.y = 0f;
                if (face.sqrMagnitude > 1e-4f)
                {
                    Quaternion q0 = lulu.transform.rotation, q1 = Quaternion.LookRotation(face.normalized, Vector3.up);
                    float turn = Quaternion.Angle(q0, q1), tt0 = Time.time, tSecs = Mathf.Clamp(turn / 60f, 0.3f, 1.5f);
                    while (Time.time - tt0 < tSecs)
                    {
                        lulu.transform.rotation = Quaternion.Slerp(q0, q1, Mathf.SmoothStep(0f, 1f, (Time.time - tt0) / tSecs));
                        yield return null;
                    }
                    lulu.transform.rotation = q1;
                }
            }
            yield return new WaitForSeconds(0.8f);

            // she sits down facing the lake
            Step = "sit";
            yield return Sit();

            // the orange lights rise and wheel out over the lake
            Step = "lights";
            centre = lulu.transform.position + dir * 16f;      // (out over the lake)
            Release(g.swarm);
            yield return new WaitForSeconds(wheelBefore);

            // the camera goes slowly round her to the left, as near as it followed her, and stops at a view of her and the
            // lake under the lights; the title comes up (EndingTitle, on the beat "end")
            Step = "orbit";
            Vector3 seat = lulu.transform.position;
            Vector3 off0 = -dir * 4.6f + side * 1.3f;                    // (the follow camera's place, flat, from her)
            float r0 = off0.magnitude, a0 = Mathf.Atan2(off0.x, off0.z) * Mathf.Rad2Deg;
            float p0 = Time.time;
            g.cam.SetOverride(() =>
            {
                float u = Mathf.SmoothStep(0f, 1f, (Time.time - p0) / Mathf.Max(0.1f, orbitSeconds));
                // (round about the up axis: + is to the left as the camera looks at her)
                float ang = a0 + orbitDegrees * u;
                float rad = Mathf.Lerp(r0, orbitEnd.x, u);
                Vector3 flat = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad), 0f, Mathf.Cos(ang * Mathf.Deg2Rad)) * rad;
                Vector3 eye = seat + flat + Vector3.up * Mathf.Lerp(1.7f, orbitEnd.y, u);
                Vector3 look0 = seat + dir * 2f + Vector3.up * 0.6f;
                Vector3 look1 = seat + dir * orbitEnd.z + Vector3.up * orbitEnd.w;
                Vector3 look = Vector3.Lerp(look0, look1, u);
                return new CamPose(eye, Quaternion.LookRotation(look - eye, Vector3.up), Mathf.Lerp(48f, 50f, u));
            }, 1.2f);
            // the title in the middle of the screen, fading in as the camera comes to rest
            EndingTitle.after = orbitSeconds * 0.6f;
            EndingTitle.fadeIn = 6f;
            EndingTitle.centreY = 0.5f;
            ch.SetBeat("end");
            Debug.Log("[Lulu] finale: the camera goes round her to the left; LULU comes up");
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
            // (Eva 2026-12-01: 「他坐下的时候有一个位移，有点不自然」: she sat, then a moment later slid down a few centimetres
            // into place) she goes down WITH her sitting: all through it her lowest point is kept on the sand, so whatever of
            // her touches the ground (her feet, then her seat) stays on it. Measured from her own origin (not from the sand,
            // so moving her does not change what is measured) and smoothed (her skin's bounds lag a frame and jitter by a
            // few millimetres; followed raw they made her twitch, tested 2026-12-01); once she is down it is held still.
            Transform t = lulu.transform;
            float gy = GroundUnder(t.position);
            float y0 = t.position.y, s0 = Time.time;
            float rel = LowestBelowOrigin(skins), relF = rel;
            float y = y0;
            while (Time.time - s0 < sitSeconds + 0.9f)
            {
                yield return null;
                rel = LowestBelowOrigin(skins);
                relF = Mathf.Lerp(relF, rel, 1f - Mathf.Exp(-Time.deltaTime / 0.15f));
                // (from where the walk left her into the measured place over the first half second: no step at the start)
                float ease = Mathf.SmoothStep(0f, 1f, (Time.time - s0) / 0.5f);
                // (never more than a little up, or further down than sitting takes: whatever is measured, she stays on the sand)
                y = Mathf.Lerp(y0, Mathf.Clamp(gy + 0.005f - relF, y0 - 0.6f, y0 + 0.08f), ease);
                Vector3 p = t.position; p.y = y; t.position = p;
            }
            Debug.Log($"[Lulu] finale: she sits by the water ({(y0 - y) * 100f:0.0} cm down with her sitting; her lowest point {LowestAboveGround(skins) * 100f:0.0} cm over the sand)");
        }

        /// <summary>Her lowest point (skin bounds) relative to her origin (m; negative = below it).</summary>
        float LowestBelowOrigin(SkinnedMeshRenderer[] skins)
        {
            if (skins.Length == 0) return 0f;
            Bounds b = skins[0].bounds;
            foreach (var s in skins) b.Encapsulate(s.bounds);
            return b.min.y - lulu.transform.position.y;
        }

        float LowestAboveGround(SkinnedMeshRenderer[] skins)
        {
            if (skins.Length == 0) return 0f;
            Bounds b = skins[0].bounds;
            foreach (var s in skins) b.Encapsulate(s.bounds);
            float gy = GroundUnder(lulu.transform.position);
            return b.min.y - gy;
        }

        /// <summary>One light's way from where it was to its place in the sky.</summary>
        class Way
        {
            public Vector3 from;            // where it was (or where it first glows)
            public float t0, spread;        // when it sets off; seconds to reach its place in the sky
            public float fadeIn;            // > 0: a new one, glowing up from nothing over this many seconds
            public float bright0, bright1, size0, size1;
            public Color col0;
        }
        readonly List<Way> ways = new List<Way>();
        static readonly Color Orange = new Color(1f, 0.55f, 0.15f);

        /// <summary>(Eva 2026-12-01: 「不喜欢漫天的橘光从头部炸开…那些橘光应该只是自然的向散开，开始慢慢的漫天飞舞，不应该是从Lulu
        /// 头部炸开重新出现」) The lights that followed her here (the queue's fireflies and its orange ones) drift apart from
        /// where they are, slowly, each at its own moment, and rise out over the lake; on the way more glow up softly among
        /// them and far out in the sky (never out of her), until the sky is full of them.</summary>
        void Release(FireflySwarm swarm)
        {
            if (swarm == null) return;
            float now = Time.time;
            var trail = new List<Vector3>();
            Way Plan(OrangeFly o, float delay)
            {
                var w = new Way
                {
                    from = o.pos, t0 = now + delay, spread = Random.Range(14f, 24f),
                    bright0 = o.brightness, bright1 = Random.Range(1f, 1.5f),
                    size0 = o.size, size1 = Random.Range(1.8f, 3f), col0 = o.color
                };
                Setup(o);
                o.speed = 1.2f;
                return w;
            }
            // the orange ones that followed her
            foreach (var o in swarm.oranges)
            {
                if (!o.alive || flock.Contains(o)) continue;
                flock.Add(o); ways.Add(Plan(o, Random.Range(0f, 2.5f))); trail.Add(o.pos);
            }
            // the queue's fireflies: each taken over where it is (same place, colour, size and brightness), the queue hidden
            float w2o = swarm.orangeSize > 1e-4f ? swarm.whiteSize / swarm.orangeSize : 0.77f;
            foreach (var c in swarm.columns)
            {
                if (c.absorbed || c.fade < 0.05f) continue;
                for (int k = 0; k < c.Count; k++)
                {
                    var o = swarm.AddOrange(c.pos[k], OrangeMode.Guide);
                    o.vel = k < c.vel.Count ? c.vel[k] : Vector3.zero;
                    o.color = c.river ? new Color(1f, 0.8f, 0.55f) : c.color;
                    o.size = w2o * (c.river ? 1.4f : 1f);
                    o.brightness = c.fade * 0.85f;
                    // (the queue's tail lets go first, the nearest last)
                    flock.Add(o); ways.Add(Plan(o, Random.Range(0f, 1.5f) + (c.Count - k) * 0.12f)); trail.Add(o.pos);
                }
                c.fade = 0f;
            }
            int followed = flock.Count;
            if (trail.Count == 0) trail.Add(lulu.transform.position - toLake * 1.2f + Vector3.up * 1.6f);
            // more, glowing up from nothing: some among those that followed her, the rest far out over the lake
            for (int i = 0; i < lights; i++)
            {
                bool near = i < lights * 0.4f;
                var o = swarm.AddOrange(Vector3.zero, OrangeMode.Guide);
                Setup(o);
                var w = new Way
                {
                    bright0 = 0f, bright1 = Random.Range(0.9f, 1.5f), col0 = Color.Lerp(Orange, new Color(1f, 0.75f, 0.35f), Random.value * 0.5f),
                    fadeIn = Random.Range(2.5f, 5f)
                };
                if (near)
                {
                    Vector3 p = trail[Random.Range(0, trail.Count)] + Random.insideUnitSphere * Random.Range(0.8f, 3f);
                    p.y = Mathf.Max(p.y, lulu.transform.position.y + 0.5f);
                    w.from = p; w.t0 = now + Random.Range(0.8f, 9f); w.spread = Random.Range(14f, 22f);
                    w.size0 = Random.Range(0.9f, 1.4f); w.size1 = Random.Range(1.8f, 3f);
                }
                else
                {
                    // where it will be in the sky, give or take: it glows up there and drifts on round the wheel
                    w.from = Wheel(o, 1f) + Random.insideUnitSphere * 3f;
                    w.t0 = now + Random.Range(3f, 15f); w.spread = Random.Range(6f, 12f);
                    w.size0 = w.size1 = Random.Range(1.8f, 3f);
                }
                o.pos = o.target = w.from;
                o.brightness = 0f; o.size = w.size0; o.color = w.col0;
                o.steady = true;
                flock.Add(o); ways.Add(w);
            }
            wheelT0 = now;
            Debug.Log($"[Lulu] finale: the {followed} lights that followed her drift apart; {lights} more glow up among them and over the lake");
        }

        /// <summary>A light's own ring and height in the sky.</summary>
        static void Setup(OrangeFly o)
        {
            o.mode = OrangeMode.Guide;
            o.orbitAngle = Random.value * 360f;
            o.orbitRadius = Mathf.Sqrt(Random.Range(0.02f, 1f));   // 0..1: where in the wheel it settles (even over its area)
            o.orbitHeight = Random.value;                           // 0..1: how high (evenly up the sky)
            o.orbitSpeed = Random.Range(5f, 14f) * (Random.value < 0.5f ? -1f : 1f);
        }

        /// <summary>Its place in the wheel over the lake, `grow` of the way out (0 = round her, 1 = all the way).</summary>
        Vector3 Wheel(OrangeFly o, float grow)
        {
            float rad = Mathf.Lerp(1.5f, 2.5f + o.orbitRadius * 28f, grow);
            float h = Mathf.Lerp(1.5f, 1.5f + o.orbitHeight * 26f, grow) + Mathf.Sin(Time.time * 0.5f + o.seed) * 0.6f;
            Vector3 c = Vector3.Lerp(lulu.transform.position, centre, grow);
            return c + Quaternion.Euler(0f, o.orbitAngle, 0f) * new Vector3(0f, 0f, rad) + Vector3.up * h;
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
                float gy = GroundUnder(t.position);
                Vector3 l = t.TransformPoint(new Vector3(-handSide.x, 0f, handSide.z)), r = t.TransformPoint(new Vector3(handSide.x, 0f, handSide.z));
                // (the boat pose lowers the targets by its seatedTargetDrop: given back here, so the hands rest on the sand)
                float up = b.BoatPose.seatedTargetDrop;
                l.y = gy + handSide.y + up; r.y = gy + handSide.y + up;
                b.handL.position = l; b.handR.position = r;
            }
            if (wheelT0 < 0f) return;
            // each light from where it was, slowly, out to its place in the wheel over the lake and up the sky
            float now = Time.time, dt = Time.deltaTime;
            var camT = Camera.main != null ? Camera.main.transform : null;
            for (int i = 0; i < flock.Count && i < ways.Count; i++)
            {
                var o = flock[i]; var w = ways[i];
                if (!o.alive) continue;
                float age = now - w.t0;
                if (age < 0f) { o.target = w.from; continue; }       // (not yet: it stays where it is, or unlit)
                float g = Mathf.SmoothStep(0f, 1f, age / w.spread);
                o.orbitAngle += o.orbitSpeed * dt * g;
                Vector3 to = Vector3.Lerp(w.from, Wheel(o, 1f), g);
                // (it starts off gently and speeds up a little as it goes out)
                o.speed = 1.2f + 3f * g;
                if (w.fadeIn > 0f) o.brightness = Mathf.Lerp(0f, w.bright1, Mathf.SmoothStep(0f, 1f, age / w.fadeIn));
                else
                {
                    o.brightness = Mathf.Lerp(w.bright0, w.bright1, g);
                    o.color = Color.Lerp(w.col0, Orange, g);
                    if (g > 0.5f) o.steady = true;          // (no blinking once they are up: the sky full of them)
                }
                // the far ones grown, so the whole sky is full of them, not of specks
                // (the ones that followed her grow into it as they go; the new ones glow up at their full size)
                float size = Mathf.Lerp(w.size0, w.size1, g);
                float grown = w.fadeIn > 0f ? 1f : g;
                if (camT != null) size *= Mathf.Lerp(1f, Mathf.Clamp(Vector3.Distance(camT.position, o.pos) / seenAt, 1f, 6f), grown);
                o.size = size;
                // (the camera stays near her) none comes right up to the lens: kept 4 m from it, more so as they go
                if (camT != null)
                {
                    Vector3 away = to - camT.position;
                    float d = away.magnitude;
                    if (d < 4f) to = Vector3.Lerp(to, camT.position + (d > 1e-3f ? away / d : Vector3.up) * 4f, Mathf.Clamp01(g * 4f));
                }
                o.target = to;
            }
        }
    }
}
