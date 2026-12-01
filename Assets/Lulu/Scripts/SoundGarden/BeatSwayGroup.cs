using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>A whole bed of objects dancing with the Groove: put it on their parent (direct children, optional name filter).</summary>
    public class BeatSwayGroup : MonoBehaviour
    {
        public SwaySettings settings = new SwaySettings();
        [Tooltip("Comma separated words; a child dances if its name has one of them (empty = all)")] public string nameFilter = "";
        [Range(0, 0.8f)] public float amplitudeVariation = 0.3f;

        Transform[] targets = new Transform[0];
        RestPose[] rests = new RestPose[0];
        float[] phases = new float[0], gains = new float[0];
        float amount;

        void OnEnable() => Collect();

        void OnDisable() { for (int i = 0; i < targets.Length; i++) if (targets[i] != null) rests[i].Restore(targets[i]); }

        public void Collect()
        {
            var words = string.IsNullOrWhiteSpace(nameFilter) ? null : nameFilter.ToLowerInvariant().Split(',');
            var list = new List<Transform>();
            foreach (Transform c in transform)
            {
                if (c.gameObject.isStatic) continue;
                if (words != null)
                {
                    string n = c.name.ToLowerInvariant(); bool hit = false;
                    foreach (var w in words) { var ww = w.Trim(); if (ww.Length > 0 && n.Contains(ww)) { hit = true; break; } }
                    if (!hit) continue;
                }
                list.Add(c);
            }
            targets = list.ToArray();
            rests = new RestPose[targets.Length]; phases = new float[targets.Length]; gains = new float[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                rests[i] = RestPose.Of(targets[i]);
                phases[i] = EcoMotion.Phase(targets[i].position, settings.spread);
                float h = Mathf.Sin(i * 91.7f + targets[i].position.x * 3.1f) * 0.5f + 0.5f;
                gains[i] = 1f + (h * 2f - 1f) * amplitudeVariation;
            }
        }

        void LateUpdate()
        {
            if (GrooveFluid.Fluid)
            {
                // (2026-11-30, fluid) each child by its own place in the wake (no shared, eased amount)
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] == null) continue;
                    Vector3 p = targets[i].position;
                    EcoMotion.ApplyFluid(targets[i], rests[i], settings, EcoMotion.Amount(settings, p) * gains[i], phases[i] + GrooveFluid.FieldPhase(p));
                }
                return;
            }
            amount = Mathf.Lerp(amount, EcoMotion.Amount(settings), 1f - Mathf.Exp(-Time.deltaTime / 0.8f));
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) EcoMotion.Apply(targets[i], rests[i], settings, amount * gains[i], phases[i]);
        }
    }
}
