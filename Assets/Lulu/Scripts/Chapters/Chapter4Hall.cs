using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 四 · 音乐厅 · 黄昏 (about 6 min). The white disc, the four pillars, the sunken hall of robots and the cold
    /// music box. Every white column is pulled out of the queue, newest first; catching one changes nothing.
    /// The river column only trembles. The oranges flee up the stair; Lulu greys; his dust falls into a light
    /// track and the perfect tune slips by one beat. The first orange touches the dog's nose and flies up.
    /// </summary>
    public class Chapter4Hall : ChapterScript
    {
        public override Chapter Id => Chapter.ConcertHall;

        public Boat boat;
        public Vector3 landing = new Vector3(0, 5, 1684);
        public Transform wall;
        public Zone hallZone, firstStep;
        public Vector3 hallCenter = new Vector3(0, -10, 1830);
        public RobotRings robots;
        public HallTracks tracks;
        public Transform stairEntrance;
        public StairClimb stair;
        public float absorbSeconds = 120f;

        AudioSource room;
        bool catching;

        public override Vector3 JumpInPosition => landing;

        public override void PrepareJumpIn()
        {
            Persist.AfterLibrary(Swarm, landing);
            var river = Swarm.AddColumn("River", SoundKind.RiverPetal, Color.white, 0, null, true);
            for (int i = 0; i < 6; i++) Swarm.AddToColumn(river, landing + Vector3.up);
            Swarm.cloudSpawn = i => landing + Random.insideUnitSphere * 3f + Vector3.up;
            Swarm.SetCloudCount(1500);
            Persist.EnsureDog(landing + Vector3.right);
            G.timeOfDay.SetGoal(0.55f, true);
        }

        protected override IEnumerator Run()
        {
            // he arrives under a blue sky and white cloud (LULU-tower.jpg, STYLE §4); the dusk comes with the loss,
            // column by column, in the absorption below
            G.timeOfDay.easeSpeed = 0.04f;
            G.timeOfDay.goal = 0.5f;
            G.soundBookAllowed = true;
            Cal.allowSessions = false;                     // nothing can be held here; RMB only tries to catch
            room = LuluAudio.Loop(Synth.ReverbRoom, null, 0.5f, Bus.World, false);
            Music.Set("ch4_box", 0.3f, 1f);

            // he steps off the boat (≈2 s), then it is yours again
            Lulu.Detach(MoveMode.Scripted);
            Body.sitting = false;
            Body.seatHeight = 0f;
            Lulu.Teleport(boat != null ? boat.seat.position : landing, 0f);
            Lulu.WalkTo(landing + Vector3.forward * 2.5f, 1.4f);
            Cam.SetProfile(CamProfile.Default, 1.5f);
            // The first sight of the disc (LULU-tower.jpg, §10 "small figure, big world"): the camera falls back
            // over the pond and looks up, so the lotus is in front, he and the dog are small on the white stone,
            // and the colonnade, the dome and the cloud stand over them. It stays there while he walks his first
            // steps out, then comes back to his shoulder.
            Vector3 camAt = landing + new Vector3(2.5f, 3.3f, -15f);
            Vector3 lookFar = World.TowerAxis + Vector3.up * 30f;
            Cam.SetOverride(() => CamPose.LookAt(camAt, Vector3.Lerp(lookFar, Lulu.transform.position + Vector3.up, 0.22f), 65f), 2.5f);
            StartCoroutine(ReleaseArrival());
            if (Dog != null) { Dog.transform.position = landing + Vector3.right * 0.8f; Dog.mode = DogMode.Follow; }
            yield return WaitUntilOr(() => Lulu.ScriptedArrived, 3f);
            Lulu.mode = MoveMode.Walk;
            Lulu.canJog = false;
            Swarm.cloudTarget = (i, t) => Lulu.transform.position + Quaternion.Euler(0, t * 25f + i * 11f, 0) * new Vector3(0, 0.8f + (i % 9) * 0.2f, 1.2f + (i % 7) * 0.5f);

            // down into the hall
            // walking round the rim instead of down into the hall still starts it, once he is past the middle
            yield return new WaitUntil(() => hallZone.Inside || Lulu.transform.position.z > hallCenter.z + 25f);
            // the first sight of the disc is open: water, columns, sky (LULU-tower.jpg). Only now, with him down in
            // the hall, does the wall rise behind and shut the river valley out (DECISIONS_LOG 4).
            if (wall != null) StartCoroutine(RaiseWall());
            G.streamer.Unload(SpaceStreamer.River);
            Music.Set("ch4_box", 1f, 3f);                  // clear, for the first time, almost painful
            yield return Tween(4f, u => tracks.intensity = u);
            yield return Wait(8f);

            // ---- absorption: newest first, the oldest last (K03) ----
            if (Dog != null) Dog.mode = DogMode.Cower;
            var order = new List<FireflyColumn>();
            for (int i = Swarm.columns.Count - 1; i >= 0; i--) if (!Swarm.columns[i].river) order.Add(Swarm.columns[i]);
            var riverCol = Swarm.columns.Find(c => c.river);
            var tune = Tuning.I;
            absorbSeconds = tune.absorbSeconds;
            float gap = absorbSeconds / Mathf.Max(1, order.Count);
            var steps = Lulu.GetComponent<LuluFootsteps>();
            for (int i = 0; i < order.Count; i++)
            {
                var col = order[i];
                Swarm.Absorb(col, hallCenter + Vector3.up * 4f);
                Story.PlayError();                           // once per column
                if (riverCol != null) Swarm.Absorb(riverCol, hallCenter);   // the system pulls at it too; it only shakes
                float frac = (i + 1f) / order.Count;
                // Lulu darkens (K04): grey edges and dust, colour draining, heavier steps
                yield return Tween(gap, u =>
                {
                    float f = Mathf.Lerp((float)i / order.Count, frac, u);
                    tracks.fill = f;                         // the straight lines take over more and more of the frame
                    G.timeOfDay.goal = Mathf.Lerp(0.5f, 0.7f, f);   // noon drains to dusk as the fireflies are taken
                    // K04: the three ways he darkens, each with its own switch in the tuning asset
                    if (tune.darkenShell) Body.grey = f * tune.hallGrey;
                    if (tune.darkenSaturation) PostFX.I.desaturate = f * tune.hallDesaturate;
                    if (tune.darkenSteps) { Lulu.speedScale = Mathf.Lerp(1f, tune.hallSlowTo, f); if (steps != null) steps.heavy = f > 0.3f; }
                });
            }
            yield return new WaitUntil(() => Swarm.WhiteColumnCount == 0);

            // ---- the oranges break out and flee towards the stair ----
            yield return Wait(1.5f);
            var first = Swarm.First;
            Vector3 up = stairEntrance.position;
            foreach (var o in Swarm.oranges)
            {
                if (!o.alive || o == first) continue;
                o.mode = OrangeMode.FlyTo; o.speed = Random.Range(3f, 6f);
                o.target = stair != null ? stair.StepPos(Random.Range(10, 60)) + Vector3.up * Random.Range(1f, 4f) + Random.insideUnitSphere * 2f : up + Vector3.up * 10f;
            }
            Swarm.cloudFollow = 0.8f;
            Swarm.cloudTarget = (i, t) => stair != null ? stair.StepPos(8 + (i * 7) % 90) + Vector3.up * (1f + (i % 5)) + new Vector3(Mathf.Sin(i), 0, Mathf.Cos(i)) * 2f : up;
            if (first != null) { first.mode = OrangeMode.FlyTo; first.speed = 2.5f; first.target = up + Vector3.up * 0.4f; }
            Body.glow = 0f;
            yield return Wait(3f);

            // the dog waits until they are gone, then runs after them and looks back
            if (Dog != null)
            {
                Dog.route.Clear(); Dog.route.Add(up - (up - Lulu.transform.position).normalized * 0.5f); Dog.routeIndex = 0;
                Dog.guideAhead = 60f;
                Dog.mode = DogMode.Guide;
            }

            // ---- his light dust drifts into the nearest track; the music box slips by one beat (K05) ----
            yield return Wait(6f);
            int track = tracks.NearestTrack(Lulu.transform.position);
            float dist = Vector3.Distance(new Vector3(Lulu.transform.position.x, 0, Lulu.transform.position.z), new Vector3(hallCenter.x, 0, hallCenter.z));
            Vector3 into = tracks.PointOn(track, Mathf.Clamp(dist - 2f, 4f, tracks.length));
            var motes = new List<OrangeFly>();
            for (int i = 0; i < 5; i++)
            {
                var m = Swarm.AddOrange(Body.PalmPoint + Random.insideUnitSphere * 0.2f, OrangeMode.FlyTo);
                m.size = 0.4f; m.speed = 0.8f; m.target = into + Random.insideUnitSphere * 0.3f;
                motes.Add(m);
            }
            Body.EmitDust(40);
            yield return WaitUntilOr(() => motes.TrueForAll(m => m.Arrived), 12f);
            foreach (var m in motes) m.alive = false;
            Music.slipped = true;
            Music.Set("ch4_breath", 1f, 0.01f);
            tracks.bent = track; tracks.bend = 1f;
            if (robots != null) robots.Sway(robots.Nearest(Lulu.transform.position));
            yield return Wait(2f);
            Music.Set("ch4_march", 1f, 3f);               // from here a steady, solemn march

            // the last, smallest orange stops at the dog's nose, blinks once, flies up
            if (first != null && Dog != null)
            {
                yield return WaitUntilOr(() => Dog.AtRouteEnd, 15f);
                first.mode = OrangeMode.Perch;
                first.target = Dog.transform.position + Dog.transform.forward * 0.32f + Vector3.up * 0.36f;
                yield return Wait(2.5f);
                first.mode = OrangeMode.FlyTo; first.speed = 1.2f;
                first.target = stair != null ? stair.StepPos(3) + Vector3.up * 1.2f : up + Vector3.up * 1.5f;
            }

            yield return new WaitUntil(() => firstStep.Inside);
            Done = true;
            var next = FindAnyObjectByType<Chapter5Tower>();
            next.Begin();
        }

        IEnumerator ReleaseArrival()
        {
            // until he is eighteen metres out on the stone, or has stood and looked for long enough
            float t = 0f;
            while (Lulu.transform.position.z < landing.z + 18f && t < Tuning.I.arrivalHoldSeconds) { t += Time.deltaTime; yield return null; }
            Cam.ClearOverride(3.5f);
        }

        IEnumerator RaiseWall()
        {
            Vector3 a = wall.position;
            Vector3 b = a + Vector3.up * 46f;
            yield return Tween(10f, u => wall.position = Vector3.Lerp(a, b, u * u * (3f - 2f * u)));
        }

        void Update()
        {
            if (!Running || Done) return;
            // catching (K02): close the hands on a firefly being taken; it struggles 2–3 s and goes anyway
            if (LuluInput.Live && LuluInput.RmbHeld)
            {
                if (!catching) { catching = Swarm.Catch(Body.PalmPoint); }
                Body.pose = HandPose.Closed;
                Body.handTremble = Swarm.Caught ? 1f : 0.2f;
                // the caught one struggles in his palm: a strained, trembling string
                if (Cal.voice != null) { Cal.voice.level = Swarm.Caught ? 0.7f : 0f; Cal.voice.error = 1f; Cal.voice.tremolo = 11f; Cal.voice.hz = 523f; }
                Swarm.UpdatePalm(Body.PalmPoint);
                if (catching && !Swarm.Caught) catching = false;
            }
            else if (catching || Body.pose == HandPose.Closed)
            {
                catching = false; Body.pose = HandPose.Down; Body.handTremble = 0f;
                if (Cal.voice != null) Cal.voice.level = 0f;
            }
            if (Body.grey > 0.05f && Random.value < Time.deltaTime * 3f) Body.EmitDust(1);
        }
    }
}
