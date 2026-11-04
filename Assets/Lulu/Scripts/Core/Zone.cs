using System;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// A box in the world that knows when Lulu is inside. Checked by position every frame instead of
    /// physics triggers, so it works in every movement mode (walking, boat, climbing, scripted).
    /// Optionally streams a scene in or out when entered.
    /// </summary>
    public class Zone : MonoBehaviour
    {
        public Vector3 size = new Vector3(4, 4, 4);
        public string id;
        public bool once = true;
        public string loadOnEnter;
        public string unloadOnEnter;
        public string flagOnEnter;

        public bool Inside { get; private set; }
        public bool Entered { get; private set; }
        public event Action OnEnter, OnExit;

        void Update()
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return;
            Vector3 local = transform.InverseTransformPoint(g.lulu.transform.position + Vector3.up * 0.5f);
            bool inside = Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f && Mathf.Abs(local.z) <= size.z * 0.5f;
            if (inside && !Inside)
            {
                Inside = true;
                if (!(once && Entered))
                {
                    Entered = true;
                    if (!string.IsNullOrEmpty(loadOnEnter)) g.streamer.Load(loadOnEnter);
                    if (!string.IsNullOrEmpty(unloadOnEnter)) g.streamer.Unload(unloadOnEnter);
                    if (!string.IsNullOrEmpty(flagOnEnter)) Game.Flag(flagOnEnter);
                    OnEnter?.Invoke();
                }
            }
            else if (!inside && Inside)
            {
                Inside = false;
                OnExit?.Invoke();
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, size);
        }
    }
}
