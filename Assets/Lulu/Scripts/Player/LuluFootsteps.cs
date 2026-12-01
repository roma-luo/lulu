using UnityEngine;

namespace Lulu
{
    /// <summary>Lulu's footsteps. Heavier and slower in chapter 4 (K04), gone at step 85 of the climb (L03).</summary>
    public class LuluFootsteps : MonoBehaviour
    {
        public LuluController lulu;
        public bool heavy;
        public float volume = 0.35f;
        public bool muted;
        /// <summary>(Eva 2026-11-30) The synthesised steps (Synth.Footstep) sounded wrong walking and running in the gorge: off
        /// everywhere until real recordings replace them. True brings them back.</summary>
        public static bool SynthSteps = false;
        /// <summary>Joint creak (chapter 5 until step 70).</summary>
        public bool creak;

        void OnEnable() { if (lulu == null) lulu = GetComponent<LuluController>(); if (lulu != null) lulu.Footstep += Step; }
        void OnDisable() { if (lulu != null) lulu.Footstep -= Step; }

        void Step(int n)
        {
            if (muted || !SynthSteps) return;
            LuluAudio.Play(Synth.Footstep(heavy), transform.position, volume * (heavy ? 1.3f : 1f), Bus.World, Random.Range(0.92f, 1.08f));
            if (creak && n % 2 == 0) LuluAudio.Play(Synth.StringBreak, transform.position + Vector3.up * 0.5f, 0.06f, Bus.World, 2.5f);
        }
    }
}
