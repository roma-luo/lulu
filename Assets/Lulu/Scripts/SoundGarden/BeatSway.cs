using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    public enum SwayMode { Sway, Bob, Pulse, SwayBob, SwayPulse }

    /// <summary>How an object dances with the Groove (shared by BeatSway and BeatSwayGroup).</summary>
    [Serializable]
    public class SwaySettings
    {
        public SwayMode mode = SwayMode.Sway;
        [Tooltip("Local axis to sway about (z = side to side, x = nodding)")] public Vector3 axis = new Vector3(0, 0, 1);
        [Tooltip("Degrees, all three collected")] public float degrees = 6f;
        [Tooltip("Metres up and down, all three collected")] public float bob = 0.06f;
        [Tooltip("Swell on each beat (0.05 = 5%), all three collected")] public float pulse = 0.05f;
        [Tooltip("Beats for one sway back and forth")] public float beatsPerCycle = 2f;
        [Tooltip("Movement before anything is collected (0 = holding its breath)")] [Range(0, 1)] public float breathHold = 0f;
        [Tooltip("Optional: answers one element above all (a lotus leaf → \"s2_waves\")")] public string respondTo = "";
        [Tooltip("With respondTo: how much it follows the scene's growth before that element is collected")] [Range(0, 1)] public float globalShare = 0.4f;
        [Tooltip("Phase spread between neighbours (0..1 of a cycle): a wave going through the field")] [Range(0, 1)] public float spread = 0.35f;
    }

    public struct RestPose
    {
        public Vector3 pos; public Quaternion rot; public Vector3 scale;
        public static RestPose Of(Transform t) => new RestPose { pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
        public void Restore(Transform t) { t.localPosition = pos; t.localRotation = rot; t.localScale = scale; }
    }

    public static class EcoMotion
    {
        /// <summary>(2026-11-30) The fluid groove's amount for an object at p: respondTo's wake field there (not only its level),
        /// the scene's growth for the rest; x the groove's gain (0 while silenced) and the music's loudness.</summary>
        public static float Amount(SwaySettings s, Vector3 p)
        {
            if (!GrooveFluid.Fluid) return Amount(s);
            float g = Groove.Energy;
            float a = string.IsNullOrEmpty(s.respondTo) ? g : Mathf.Max(GrooveFluid.AwakeAt(s.respondTo, p), g * s.globalShare);
            return Mathf.Lerp(s.breathHold, 1f, a) * GrooveFluid.Gain * GrooveFluid.EnvMul;
        }

        /// <summary>
        /// (2026-11-30) The fluid version of Apply (GrooveFx.general.fluid 1): one breath waveform for everything (rounded, in
        /// faster than out, its top a little after the beat); a pulse is a volume-keeping squash (s up, 1/sqrt(s) across), not
        /// a swell; a sway has a smaller, later turn about the other axis (follow-through).
        /// </summary>
        public static void ApplyFluid(Transform t, in RestPose rest, SwaySettings s, float amount, float phaseCycles)
        {
            if (amount <= 0.0001f) { rest.Restore(t); return; }
            var c = Groove.Fx.creature;
            float cycle = Mathf.Max(0.25f, s.beatsPerCycle);
            double ph = Groove.Beats / cycle + phaseCycles;
            float b = GrooveMath.Breath(ph);
            float b2 = GrooveMath.Breath(ph - c.secondaryLag);
            bool sway = s.mode == SwayMode.Sway || s.mode == SwayMode.SwayBob || s.mode == SwayMode.SwayPulse;
            bool bob = s.mode == SwayMode.Bob || s.mode == SwayMode.SwayBob;
            bool pulse = s.mode == SwayMode.Pulse || s.mode == SwayMode.SwayPulse;
            Quaternion rot = rest.rot;
            if (sway && s.axis.sqrMagnitude > 1e-6f)
            {
                Vector3 ax = s.axis.normalized;
                Vector3 other = Vector3.Cross(ax, Vector3.up);
                if (other.sqrMagnitude < 1e-4f) other = Vector3.Cross(ax, Vector3.right);
                rot = rest.rot * Quaternion.AngleAxis(b * s.degrees * amount, ax) * Quaternion.AngleAxis(b2 * s.degrees * c.secondary * amount, other.normalized);
            }
            Vector3 pos = rest.pos;
            if (bob) pos += Vector3.up * (b2 * s.bob * amount);
            Vector3 scale = rest.scale;
            if (pulse) scale = Vector3.Scale(rest.scale, GrooveMath.Squash(1f + s.pulse * amount * b));
            t.localPosition = pos; t.localRotation = rot; t.localScale = scale;
        }

        public static float Amount(SwaySettings s)
        {
            float g = Groove.Energy;
            float a = string.IsNullOrEmpty(s.respondTo) ? g : Mathf.Max(Groove.Level(s.respondTo), g * s.globalShare);
            return Mathf.Lerp(s.breathHold, 1f, a);
        }

        public static float Phase(Vector3 p, float spread)
        {
            float h = Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f;
            h -= Mathf.Floor(h);
            return (p.x * 0.11f + p.z * 0.07f + h * 0.3f) * spread;
        }

        public static void Apply(Transform t, in RestPose rest, SwaySettings s, float amount, float phaseCycles)
        {
            if (amount <= 0.0001f) { rest.Restore(t); return; }
            double beats = Groove.Beats;
            float cycle = Mathf.Max(0.25f, s.beatsPerCycle);
            float wave = Mathf.Sin(((float)(beats / cycle % 1000.0) + phaseCycles) * Mathf.PI * 2f);
            bool sway = s.mode == SwayMode.Sway || s.mode == SwayMode.SwayBob || s.mode == SwayMode.SwayPulse;
            bool bob = s.mode == SwayMode.Bob || s.mode == SwayMode.SwayBob;
            bool pulse = s.mode == SwayMode.Pulse || s.mode == SwayMode.SwayPulse;
            Quaternion rot = rest.rot;
            if (sway && s.axis.sqrMagnitude > 1e-6f) rot = rest.rot * Quaternion.AngleAxis(wave * s.degrees * amount, s.axis.normalized);
            Vector3 pos = rest.pos;
            if (bob) pos += Vector3.up * (wave * s.bob * amount);
            Vector3 scale = rest.scale;
            if (pulse)
            {
                double b = beats + phaseCycles * cycle;
                scale *= 1f + s.pulse * amount * Mathf.Exp(-(float)(b - Math.Floor(b)) * 6f);
            }
            t.localPosition = pos; t.localRotation = rot; t.localScale = scale;
        }
    }

    /// <summary>
    /// One object (a cattail, a tumbleweed, a cloud) dancing with the Groove: still before anything is collected, more
    /// with each element. Its pivot should be at its foot. Not for static-batched objects. The meadow's grass and the
    /// river's leaves are drawn instanced and dance in their shaders instead (_LuluGroove).
    /// </summary>
    public class BeatSway : MonoBehaviour
    {
        public SwaySettings settings = new SwaySettings();
        RestPose rest; float amount, phase;

        void OnEnable() { rest = RestPose.Of(transform); phase = EcoMotion.Phase(transform.position, settings.spread); }
        void OnDisable() => rest.Restore(transform);

        void LateUpdate()
        {
            if (GrooveFluid.Fluid)
            {
                // (silenced: at once, not eased)
                float want = EcoMotion.Amount(settings, transform.position);
                amount = GrooveFluid.Gain <= 0f ? 0f : Mathf.Lerp(amount, want, 1f - Mathf.Exp(-Time.deltaTime / 0.8f));
                EcoMotion.ApplyFluid(transform, rest, settings, amount, phase + GrooveFluid.FieldPhase(transform.position));
                return;
            }
            amount = Mathf.Lerp(amount, EcoMotion.Amount(settings), 1f - Mathf.Exp(-Time.deltaTime / 0.8f));
            EcoMotion.Apply(transform, rest, settings, amount, phase);
        }
    }
}
