using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The climb (L01, L02, L04): about 100 steps spiralling round the tower, 0.3 m each. Every W press is one
    /// step, taken on the next beat of the hall's march below; pressing early just waits for the beat, so it can
    /// never go wrong, only never faster than ~1.2 s a step. From step ~90, W stops working by degrees:
    /// two presses per step, then three, then holding only lifts a foot, then nothing at all.
    /// </summary>
    public class StairClimb : MonoBehaviour
    {
        public Vector3 axis;              // tower axis (x, z)
        public float baseY = 5f;
        public float radius = 17f;
        public float rise = 0.3f;
        public float degPerStep = 2.2f;
        public float startAngle = -90f;   // degrees; -90 = the side facing the hall (−z)
        public int steps = 100;
        public bool active;
        public int step;                  // the step he stands on
        public int failFrom = 90;
        public bool stalled;              // nothing works any more

        public event System.Action<int> Stepped;

        LuluController lulu;
        MusicDirector music;
        bool queued;
        int pressesNeeded = 1, presses;
        float tweenT = 1f;
        Vector3 from, to; Quaternion fromR, toR;
        public float liftFoot;            // 0..1 the useless foot lift
        float holdPhase;

        public Vector3 StepPos(int i)
        {
            float a = (startAngle + i * degPerStep) * Mathf.Deg2Rad;
            return new Vector3(axis.x + Mathf.Cos(a) * radius, baseY + i * rise, axis.z + Mathf.Sin(a) * radius);
        }

        public Quaternion StepRot(int i)
        {
            Vector3 d = StepPos(i + 1) - StepPos(i); d.y = 0;
            return Quaternion.LookRotation(d.normalized);
        }

        public Vector3 Tangent(int i) { var d = StepPos(i + 1) - StepPos(i); d.y = 0; return d.normalized; }

        public void Begin(LuluController l, MusicDirector m)
        {
            lulu = l; music = m; active = true; step = 0;
            lulu.Attach(null, MoveMode.Climb);
            lulu.Place(StepPos(0), StepRot(0));
            music.Beat += OnBeat;
        }

        public void End() { active = false; if (music != null) music.Beat -= OnBeat; }

        void Update()
        {
            if (!active || lulu == null) return;
            if (tweenT < 1f)
            {
                tweenT = Mathf.Min(1f, tweenT + Time.deltaTime / 0.45f);
                float u = tweenT * tweenT * (3f - 2f * tweenT);
                Vector3 p = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.12f;
                lulu.Place(p, Quaternion.Slerp(fromR, toR, u));
            }
            if (stalled) { liftFoot = 0f; return; }
            if (!LuluInput.Live) return;

            // the failing steps (L04)
            if (step >= failFrom)
            {
                int over = step - failFrom;
                if (over < 2) pressesNeeded = 2;
                else if (over < 4) pressesNeeded = 3;
                else
                {
                    // holding only lifts a foot; then nothing
                    holdPhase += Time.deltaTime;
                    bool canLift = holdPhase < 5f;
                    liftFoot = Mathf.MoveTowards(liftFoot, LuluInput.ForwardHeld && canLift ? 1f : 0f, Time.deltaTime * 2f);
                    if (holdPhase >= 7f) stalled = true; // the last presses do nothing at all
                    lulu.body.crouch = liftFoot * 0.3f;
                    return;
                }
            }
            if (LuluInput.ForwardDown)
            {
                presses++;
                if (presses >= pressesNeeded) { queued = true; presses = 0; }
            }
        }

        void OnBeat(long beat)
        {
            if (!active || !queued || tweenT < 1f || step >= steps) return;
            queued = false;
            from = lulu.transform.position; fromR = lulu.transform.rotation;
            step++;
            to = StepPos(step); toR = StepRot(step);
            tweenT = 0f;
            lulu.ExternalStep();
            Stepped?.Invoke(step);
            // at the failing steps, a forced extra step so "over" can advance into the hold-only phase
            if (step >= failFrom + 4 && !stalled) { }
        }

        /// <summary>For the stall phase: count the attempts so "over" advances even though no step is taken.</summary>
        public void ForceAdvanceFailure() { step = Mathf.Max(step, failFrom + 6); stalled = true; }
    }
}
