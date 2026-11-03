using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Moves something along waypoints: the tumbleweed (≈3 m/s, rolls), the librarian robot (≈1 m/s,
    /// stops 2 s at each shelf; its footsteps and the calibration clock stop with it).
    /// </summary>
    public class PathMover : MonoBehaviour
    {
        public List<Vector3> points = new List<Vector3>();   // world space
        public float speed = 1f;
        public bool loop = true;
        public float pauseAtPoints;        // seconds to stop at each point
        public bool roll;                  // spin like a ball
        public float rollRadius = 0.35f;
        public bool faceMotion = true;
        public bool running = true;
        public bool followGround = true;
        public SoundSource source;         // paused while stopped
        public int index;

        float pauseLeft;
        public bool Stopped => pauseLeft > 0f || !running;
        public bool Finished { get; private set; }
        public Transform visual;           // the part that rolls / bobs

        void Update()
        {
            if (!running || points.Count < 2) { if (source != null) source.paused = !running; return; }
            float dt = Time.deltaTime;
            if (pauseLeft > 0f)
            {
                pauseLeft -= dt;
                if (source != null) source.paused = true;
                return;
            }
            if (source != null) source.paused = false;
            Vector3 target = points[index];
            Vector3 p = transform.position;
            Vector3 flat = target - p; if (followGround) flat.y = 0;
            float step = speed * dt;
            if (flat.magnitude <= step)
            {
                transform.position = followGround ? new Vector3(target.x, p.y, target.z) : target;
                index++;
                if (index >= points.Count)
                {
                    if (loop) index = 0; else { index = points.Count - 1; running = false; Finished = true; }
                }
                if (pauseAtPoints > 0f) pauseLeft = pauseAtPoints;
            }
            else
            {
                Vector3 dir = flat.normalized;
                transform.position = p + dir * step;
                if (faceMotion) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6f);
                if (roll && visual != null) visual.Rotate(Vector3.right, step / rollRadius * Mathf.Rad2Deg, Space.Self);
            }
            if (followGround && Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                var pos = transform.position;
                transform.position = new Vector3(pos.x, Mathf.Lerp(pos.y, hit.point.y + (roll ? rollRadius : 0f), dt * 10f), pos.z);
            }
        }

        public void Restart(Vector3 at)
        {
            transform.position = at; index = 0; running = true; Finished = false; pauseLeft = 0f;
        }
    }
}
