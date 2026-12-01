using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>Something in the water the boat cannot pass through (2026-11-25): a circle in the XZ plane. The gorge's river rocks
    /// (Chapter4Gorge.ScanWater), the river's lotus stems (soft: Boat.RefreshStems); the list is general.</summary>
    [System.Serializable]
    public struct BoatObstacle
    {
        public Vector2 c;
        public float r;
        public string name;
        /// <summary>Thin and soft (a lotus stem): brushed past, a much lighter knock (Tuning boatStem*).</summary>
        public bool soft;
        public BoatObstacle(Vector3 centre, float radius, string name = "", bool soft = false)
        { c = new Vector2(centre.x, centre.z); r = radius; this.name = name; this.soft = soft; }
        public Vector3 At(float y) => new Vector3(c.x, y, c.y);
    }

    /// <summary>One knock: where (on the water), which way the water is (horizontal unit, pointing away from what was hit),
    /// how hard (0..1), and what it was (for the log).</summary>
    public struct BoatBumpInfo
    {
        public Vector3 point, normal;
        public float strength;
        public string what;
    }

    /// <summary>
    /// (2026-11-25, Roma after a play-through: 「船没有碰撞体的设置……撞到一些陆地，撞到一些石头，也没有任何的反应，也没有被弹开」)
    /// The boat against its banks, the rocks and the stems in the water. Pure: Boat.Tick hands it where the boat would go this
    /// frame, it moves that point out of whatever it went into, and when the boat came in hard enough it gives one soft knock:
    /// the boat loses some way (never all), stops going into what it hit for a moment and is carried off by a short fading push,
    /// its bow turns a little away, and it rocks (a damped spring on roll and pitch, two or three swings). Lulu (her seat)
    /// follows the rocking late and a little further, like a child (a second spring chasing the first). Brushing along a bank or
    /// a rock does not knock: it slides, losing a little way; round a rock it is steered along it, so it goes round instead of
    /// stopping. A stem is the same, much lighter (it brushes past). If it stays pressed against something without getting on
    /// (two rocks, a rock by the bank), after a few seconds it is eased towards the middle of the lane, through anything (the net
    /// under everything: nobody is ever stuck). Every number: Tuning, "the boat's knocks". Never punishes: no capsizing, no going
    /// back, she can row on straight away.
    /// </summary>
    public sealed class BoatContact
    {
        /// <summary>How far the boat's middle keeps off a bank line (m): half the leaf's width (0.65) and a little.</summary>
        public const float BankMargin = 0.9f;
        /// <summary>Half the leaf's width (m), for where a bank is touched.</summary>
        public const float HullHalfWidth = 0.65f;

        // the knock
        Vector3 knock;              // the fading push away, world XZ (m/s)
        Vector3 deflectN;           // for a moment after a knock it does not go on into what it hit
        float deflect;              // seconds left of that
        float kickYaw;              // the bow turning away, degrees/s, fading
        float steerYaw;             // this frame: the bow steered along a rock it is pressing on, degrees/s
        // the rocking: the boat, and Lulu chasing it
        float roll, rollVel, pitch, pitchVel;
        float lagRoll, lagRollVel, lagPitch, lagPitchVel;
        // timers (hard: banks and rocks; soft: stems)
        float sinceBump = 999f, free = 999f, sinceSoft = 999f, freeSoft = 999f, stuck, rescue;

        public bool Touching { get; private set; }
        public bool Rescuing => rescue > 0f;
        public int Bumps { get; private set; }
        /// <summary>The bow's turn this frame from knocks and rocks (degrees/s): Boat adds it to its own.</summary>
        public float YawRate => kickYaw + steerYaw;
        /// <summary>The rocking, degrees: x = roll (Euler z), y = pitch (Euler x). Added to Boat's lean and tilt.</summary>
        public Vector2 Rock => new Vector2(roll, pitch);
        /// <summary>How far Lulu leans against the boat, degrees (x = roll, y = pitch), within Tuning.luluBumpMaxLean.</summary>
        public Vector2 LuluLean
        {
            get
            {
                float m = Tuning.I.luluBumpMaxLean;
                return new Vector2(Mathf.Clamp(lagRoll - roll, -m, m), Mathf.Clamp(lagPitch - pitch, -m, m));
            }
        }
        public Vector3 Knock => knock;

        /// <summary>Forget every push and timer (the boat was put somewhere else). The rocking dies out by itself.</summary>
        public void Reset()
        {
            knock = Vector3.zero; kickYaw = steerYaw = 0f; deflect = 0f;
            sinceBump = free = sinceSoft = freeSoft = 999f; stuck = rescue = 0f;
            Touching = false;
        }

        struct Hit { public float vn; public Vector3 n, pt; public string what; }

        /// <summary>
        /// Moves p (where the boat would be at the end of this frame, coming from `from`) out of the banks of L and out of the
        /// obstacles; `speed` is its way (m/s, along `fwd`), cut when it scrapes or knocks. bumps: may it knock (it is under
        /// way, not on the sand, not at the lane's end). wantForward: it is being rowed or carried on (for the stuck net).
        /// True when it knocked this frame (bump says where and how hard).
        /// </summary>
        public bool Resolve(BoatLane L, Vector3 from, ref Vector3 p, ref float speed, Vector3 fwd, float dt,
                            IReadOnlyList<BoatObstacle> obs, bool bumps, bool wantForward, out BoatBumpInfo bump)
        {
            bump = default;
            if (dt <= 0f) return false;
            var T = Tuning.I;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            sinceBump += dt; sinceSoft += dt;
            float alongBefore = L.Along(from);

            // for a moment after a knock it does not go on into what it hit (so it does come away, while the bow turns)
            if (deflect > 0f)
            {
                deflect -= dt;
                Vector3 step = p - from; step.y = 0f;
                float into = -Vector3.Dot(step, deflectN);
                if (into > 0f) p += deflectN * into;
            }
            // the push from the last knock carries it on, fading
            p += knock * dt;
            knock *= Mathf.Exp(-T.boatBumpKnockDamp * dt);
            kickYaw *= Mathf.Exp(-T.boatBumpYawDamp * dt);
            steerYaw = 0f;

            // the stuck net: eased towards the middle a little ahead, through anything
            if (rescue > 0f)
            {
                rescue -= dt;
                Vector3 to = L.Center(L.Along(p) + 3f) - p; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) p += to.normalized * T.boatRescueSpeed * dt;
            }

            Vector3 v = p - from; v.y = 0f; v /= dt;
            bool touchHard = false, touchSoft = false;
            var hard = new Hit(); var soft = new Hit();

            // ---- the rocks and stems: the leaf is two circles, bow and stern
            if (obs != null && obs.Count > 0 && rescue <= 0f)
            {
                float hr = T.boatHullRadius, off = T.boatHullOffset;
                for (int iter = 0; iter < 2; iter++)
                    for (int i = 0; i < obs.Count; i++)
                    {
                        var o = obs[i];
                        for (int k = -1; k <= 1; k += 2)
                        {
                            Vector3 hc = p + fwd * (k * off);
                            float dx = hc.x - o.c.x, dz = hc.z - o.c.y;
                            float minD = hr + o.r, d2 = dx * dx + dz * dz;
                            if (d2 >= minD * minD) continue;
                            float dist = Mathf.Sqrt(d2);
                            Vector3 n = dist > 1e-4f ? new Vector3(dx / dist, 0f, dz / dist) : -fwd;
                            // (a stem gives a little: pressed on, it bends in a few centimetres, so a dense stand is pushed through)
                            p += n * ((minD - dist) * (o.soft ? T.boatStemFirmness : 1f));
                            if (o.soft) touchSoft = true; else touchHard = true;
                            float kin = Vector3.Dot(knock, n);
                            if (kin < 0f) knock -= n * kin;
                            if (iter > 0) continue;
                            float vn = -Vector3.Dot(v, n);
                            if (o.soft) { if (vn > soft.vn) soft = new Hit { vn = vn, n = n, pt = o.At(p.y) + n * o.r, what = "stem " + o.name }; }
                            else if (vn > hard.vn) hard = new Hit { vn = vn, n = n, pt = o.At(p.y) + n * o.r, what = "rock " + o.name };
                            if (vn > 0f)
                            {
                                // round it, not into it: the way it was going, less what goes into it
                                Vector3 t = fwd - n * Vector3.Dot(fwd, n);
                                if (t.sqrMagnitude < 0.04f)
                                {
                                    // head on: towards the middle of the lane
                                    Vector3 side = new Vector3(-n.z, 0f, n.x);
                                    Vector3 mid = L.Center(L.Along(p)) - p; mid.y = 0f;
                                    t = side * (Vector3.Dot(mid, side) >= 0f ? 1f : -1f);
                                }
                                t.y = 0f; t.Normalize();
                                float give = o.soft ? T.boatStemStrength : 1f;
                                p += t * vn * T.boatRockSlide * dt;
                                speed *= Mathf.Exp(-T.boatScrapeDrag * give * dt);
                                steerYaw += Mathf.Clamp(Vector3.SignedAngle(fwd, t, Vector3.up), -60f, 60f) * T.boatRockSteer * give;
                            }
                        }
                    }
                steerYaw = Mathf.Clamp(steerYaw, -T.boatRockSteerMax, T.boatRockSteerMax);
            }

            // ---- the banks, last (whatever a rock pushed it to, it ends in the water)
            {
                float s = L.Along(p), across = L.Across(p);
                int side = across < 0f ? -1 : 1;
                float room = L.SideWidth(s, side) - BankMargin;
                if (Mathf.Abs(across) > room)
                {
                    Vector3 nOut = L.Right(s) * side;
                    p -= nOut * (Mathf.Abs(across) - room);
                    touchHard = true;
                    float kin = Vector3.Dot(knock, nOut);
                    if (kin > 0f) knock -= nOut * kin;
                    float vn = Vector3.Dot(v, nOut);
                    if (vn > hard.vn) hard = new Hit { vn = vn, n = -nOut, pt = p + nOut * HullHalfWidth, what = side < 0 ? "left bank" : "right bank" };
                    if (vn > 0f) speed *= Mathf.Exp(-T.boatScrapeDrag * dt);
                }
            }

            // ---- a knock: only coming in (it was clear a moment), hard enough, not too soon after the last
            bool onset = free >= T.boatBumpRearm, onsetSoft = freeSoft >= T.boatBumpRearm;
            free = touchHard ? 0f : free + dt;
            freeSoft = touchSoft ? 0f : freeSoft + dt;
            Touching = touchHard || touchSoft;
            bool knocked = false;
            if (touchHard && bumps && onset && sinceBump >= T.boatBumpMinInterval && hard.vn >= T.boatBumpMinNormalSpeed)
            {
                float st = Mathf.Clamp01(hard.vn / Mathf.Max(T.boatBumpFullNormalSpeed, 0.01f));
                ApplyKnock(L, p, fwd, right, ref speed, hard, st, 1f, T);
                sinceBump = 0f; sinceSoft = 0f;
                bump = new BoatBumpInfo { point = hard.pt, normal = hard.n, strength = st, what = hard.what };
                knocked = true;
            }
            else if (touchSoft && bumps && onsetSoft && sinceSoft >= T.boatStemMinInterval && soft.vn >= T.boatBumpMinNormalSpeed)
            {
                // a stem: the same, much lighter (a brush past, not a knock)
                float st = Mathf.Clamp01(soft.vn / Mathf.Max(T.boatBumpFullNormalSpeed, 0.01f)) * T.boatStemStrength;
                ApplyKnock(L, p, fwd, right, ref speed, soft, st, T.boatStemDeflect, T);
                sinceSoft = 0f;
                bump = new BoatBumpInfo { point = soft.pt, normal = soft.n, strength = st, what = soft.what };
                knocked = true;
            }
            if (knocked) { Bumps++; bump.point.y = from.y; }

            // ---- the stuck net
            float progress = (L.Along(p) - alongBefore) / dt;
            if (Touching && wantForward && progress < T.boatPinnedProgress) stuck += dt;
            else stuck = Mathf.Max(0f, stuck - dt * 0.5f);
            if (stuck > T.boatPinnedSeconds && rescue <= 0f)
            {
                rescue = T.boatRescueSeconds;
                stuck = 0f;
                Debug.Log($"[Lulu] boat: pinned at s {L.Along(p):0.0} ({L.Name}) for {T.boatPinnedSeconds:0.0} s: eased to the middle");
            }
            return knocked;
        }

        /// <summary>One knock of strength st (0..1) off h: way lost, a moment of not going on into it (deflectShare of
        /// boatBumpDeflectSeconds), the push, the bow turning away, the rocking, her lurch.</summary>
        void ApplyKnock(BoatLane L, Vector3 p, Vector3 fwd, Vector3 right, ref float speed, Hit h, float st, float deflectShare, Tuning T)
        {
            speed *= 1f - T.boatBumpSpeedLoss * st;
            deflectN = h.n;
            deflect = T.boatBumpDeflectSeconds * deflectShare;
            knock = knock - h.n * Vector3.Dot(knock, h.n) + h.n * (T.boatBumpKnockSpeed * st);
            // the bow turns away (adds up to boatBumpYaw degrees at full strength)
            float sd = Vector3.Dot(h.n, right);
            float turn = Mathf.Abs(sd) > 0.05f ? Mathf.Sign(sd) : (Vector3.Dot(L.Center(L.Along(p)) - p, right) >= 0f ? 1f : -1f);
            kickYaw += turn * T.boatBumpYaw * st * T.boatBumpYawDamp;
            // it rocks: rolls towards the side it touched, the bow rides up when it was ahead; she lurches the other way
            float w = 2f * Mathf.PI * T.boatRockFreq, w2 = 2f * Mathf.PI * T.luluBumpFreq;
            float cSide = -Vector3.Dot(h.n, right), cFront = -Vector3.Dot(h.n, fwd);
            rollVel += -cSide * T.boatRollAmp * st * w;
            pitchVel += -cFront * T.boatPitchAmp * st * w;
            lagPitchVel += cFront * T.luluBumpLurch * st * w2;
        }

        /// <summary>The rocking springs, one frame: the boat's roll and pitch, and Lulu's lean chasing them (late, a little further).</summary>
        public void Springs(float dt)
        {
            if (dt <= 0f) return;
            var T = Tuning.I;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240f), 1, 16);
            float h = dt / n;
            float w = 2f * Mathf.PI * T.boatRockFreq, k = w * w, c = 2f * T.boatRockDamping * w;
            float w2 = 2f * Mathf.PI * T.luluBumpFreq, k2 = w2 * w2, c2 = 2f * T.luluBumpDamping * w2;
            float g = T.luluBumpGain;
            for (int i = 0; i < n; i++)
            {
                rollVel += (-k * roll - c * rollVel) * h; roll += rollVel * h;
                pitchVel += (-k * pitch - c * pitchVel) * h; pitch += pitchVel * h;
                lagRollVel += (k2 * (g * roll - lagRoll) - c2 * lagRollVel) * h; lagRoll += lagRollVel * h;
                lagPitchVel += (k2 * (g * pitch - lagPitch) - c2 * lagPitchVel) * h; lagPitch += lagPitchVel * h;
            }
        }
    }
}
