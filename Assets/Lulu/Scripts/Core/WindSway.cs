using UnityEngine;

namespace Lulu
{
    /// <summary>The one wind of the world. 0 = the dead stillness the game opens in; chapter 1 raises it for the first time (1-15).</summary>
    public static class Wind
    {
        /// <summary>0..1.</summary>
        public static float Strength;
        /// <summary>Everything bends the same way (STYLE §5): the wind blows across the slope, left to right, a little towards the tower.</summary>
        public static readonly Vector3 Direction = new Vector3(0.94f, 0f, 0.34f);
    }

    /// <summary>
    /// Makes the children of this object lean and tremble with the wind: the dry stalks of the wasteland, which
    /// stand perfectly still until the first wind of the game. Slow, and all one way.
    /// </summary>
    public class WindSway : MonoBehaviour
    {
        public float lean = 16f;        // degrees at full wind
        public float tremble = 7f;      // degrees of flutter on top
        Transform[] parts;
        Quaternion[] rest;
        float shown = -1f;

        void Start()
        {
            parts = new Transform[transform.childCount];
            rest = new Quaternion[parts.Length];
            for (int i = 0; i < parts.Length; i++) { parts[i] = transform.GetChild(i); rest[i] = parts[i].rotation; }
        }

        void Update()
        {
            float w = Wind.Strength;
            if (w <= 0.001f && shown <= 0.001f) return;       // still air: nothing to do, and nothing moves
            shown = w;
            Vector3 axis = Vector3.Cross(Vector3.up, Wind.Direction);
            float t = Time.time;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                float gust = 0.75f + 0.25f * Mathf.Sin(t * 0.7f + parts[i].position.x * 0.05f + parts[i].position.z * 0.03f);
                float a = w * (lean * gust + tremble * Mathf.Sin(t * (3.1f + (i % 5) * 0.4f) + i));
                parts[i].rotation = Quaternion.AngleAxis(a, axis) * rest[i];
            }
        }
    }
}
