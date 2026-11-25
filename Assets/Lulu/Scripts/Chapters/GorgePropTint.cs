using UnityEngine;

namespace Lulu
{
    /// <summary>The export's colour for one gorge prop instance (scenery_instances[].colour, FORMAT §5.8: plants (dryness,
    /// 0, 0, 1), stones (r, g, b linear, moss share)), handed to Lulu/GorgeProp through a property block when it wakes
    /// (property blocks are not saved with a scene).</summary>
    public class GorgePropTint : MonoBehaviour
    {
        public Color colour = new Color(0f, 0f, 0f, 1f);
        public float height = 1f;

        void Start()
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetVector("_InstColour", colour);
                mpb.SetVector("_InstK", new Vector4(1f, Mathf.Max(height / Mathf.Max(transform.lossyScale.y, 1e-3f), 0.1f), 0f, 0f));
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
