using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 五 · 塔 · 夜 (about 8 min). One step per beat up about 100 steps while the silencing field strips the
    /// sound layer by layer; the dog stops; the shell turns to sand; W stops working; he falls without a sound.
    /// Absolute black and silence until the player taps: left hand, a late "da"; right hand, another.
    /// She appears and reaches; the star river breaks the silence and lifts him to the summit. He holds every
    /// sound he ever collected until he hears "Lulu.", and lets go.
    /// </summary>
    public class Chapter5Tower : ChapterScript
    {
        public override Chapter Id => Chapter.OldTower;     // (2026-11-25: out of the flow; Chapter.NightDesert is the new chapter 5)

        public StairClimb stair;
        public SilenceRipples ripples;
        public HallTracks tracks;
        public RobotRings robots;
        public Vector3 hallCenter = new Vector3(0, -10, 1830);
        public SoundSource summitSource;
        public Transform antennaTip;
        public EpilogueScript epilogue;
        public float summitRadius = 7f;

        LuluFootsteps steps;
        int dogStopStep = 40;
        bool voiceHeard;
        Coroutine sequence;
        float voiceAt = -1f;

        public override Vector3 JumpInPosition => stair != null ? stair.StepPos(0) : transform.position;

        public override void PrepareJumpIn()
        {
            Persist.AfterLibrary(Swarm, JumpInPosition);
            var river = Swarm.AddColumn("River", SoundKind.RiverPetal, Color.white, 0, null, true);
            for (int i = 0; i < 6; i++) Swarm.AddToColumn(river, JumpInPosition + Vector3.up);
            // the white columns are already in the music box
            foreach (var c in Swarm.columns) if (!c.river) { c.absorbed = true; c.pos.Clear(); c.vel.Clear(); if (Swarm.harmony != null) Swarm.harmony.SetVoice(c.voice, false); }
            foreach (var o in Swarm.oranges) if (o != Swarm.First) o.alive = false;
            var d = Persist.EnsureDog(stair.StepPos(4));
            d.eyes = 1f;
            Body.grey = 0.6f;
            PostFX.I.desaturate = -0.55f;
            Music.slipped = true;
            Music.Set("ch4_box", 1f, 0.1f); Music.Set("ch4_march", 1f, 0.1f); Music.Set("ch4_breath", 1f, 0.1f);
            G.timeOfDay.SetGoal(0.72f, true);
        }

        protected override IEnumerator Run()
        {
            if (antennaTip == null) { var t = GameObject.Find("AntennaTip"); if (t != null) antennaTip = t.transform; }
            if (epilogue.antennaTip == null) epilogue.antennaTip = antennaTip;
            G.soundBookAllowed = false;                        // from chapter 5 the book cannot be opened
            Cal.allowSessions = false;
            Lulu.canJog = false;
            steps = Lulu.GetComponent<LuluFootsteps>();
            steps.heavy = true; steps.creak = true;
            var tune = Tuning.I;
            Music.bpm = tune.stairBpm;                         // 50 bpm = about 1.2 s a step
            dogStopStep = tune.dogStopsAtStep;
            stair.failFrom = tune.stairFailFrom;
            Music.Set("ch5_strings", 0.8f, 3f);
            Music.Set("heart", 0.35f, 3f);
            G.timeOfDay.easeSpeed = 0.03f;
            G.timeOfDay.goal = 0.9f;

            // ---- the climb ----
            stair.Begin(Lulu, Music);
            stair.Stepped += OnStep;
            Cam.SetProfile(new CamProfile { distance = 2.6f, shoulder = 0.35f, pivotHeight = 0.75f, pitch = -14f, fov = 58f, minPitch = -40f, maxPitch = 50f }, 2f);
            ripples.axis = World.TowerAxis;
            ripples.luluY = () => Lulu.transform.position.y;
            ripples.running = true;
            if (Dog != null)
            {
                Dog.route.Clear();
                for (int i = 4; i <= dogStopStep; i += 2) Dog.route.Add(stair.StepPos(i));
                Dog.routeIndex = 0; Dog.guideAhead = 2.5f; Dog.mode = DogMode.Guide;
            }
            var first = Swarm.First;
            if (first != null) { first.mode = OrangeMode.FlyTo; first.speed = 1.5f; first.target = stair.StepPos(3) + Vector3.up * 1f; }

            while (!stair.stalled)
            {
                ripples.interval = Mathf.Lerp(tune.rippleInterval.x, tune.rippleInterval.y, stair.step / (float)Mathf.Max(1, tune.stairFailFrom));
                // the camera turns with the spiral, unless the player looks around
                if (LuluInput.Look.sqrMagnitude < 0.01f) Cam.yaw = Mathf.LerpAngle(Cam.yaw, Quaternion.LookRotation(stair.Tangent(stair.step)).eulerAngles.y, Time.deltaTime * 1.2f);
                yield return null;
            }

            // ---- the fall (L04): five more seconds, then the pulse ----
            yield return Wait(5f);
            PostFX.I.Pulse(1.6f);
            Cam.shake = 0.8f;
            yield return Wait(0.15f);
            Cam.shake = 0f;
            // from this moment every sound is zero, including the UI
            LuluAudio.AbsoluteSilence(true);
            Music.SilenceAll(0f);
            ripples.running = false;
            Body.EmitDust(90); SlideSand(60);                  // his knee gives: a burst of the shell, then he is down (L04)
            Body.crouch = 1f;
            Body.sitting = true;
            Lulu.transform.rotation *= Quaternion.Euler(25f, 0, 0);
            Body.pose = HandPose.Reach;
            Vector3 nextStep = stair.StepPos(stair.step + 1) + Vector3.up * 0.15f;
            Body.reachTarget = nextStep;
            var l = Lulu.transform;
            // at the height of the steps, off to his side and a little behind: the whole of him lying there, his hand
            // out in the middle of the frame, and the steps above him (where she will stand) beyond it
            Cam.SetOverride(() => CamPose.LookAt(l.position + l.right * 1.7f + Vector3.up * 0.4f - l.forward * 1.0f, Body.Fingertip + l.forward * 0.7f + Vector3.up * 0.25f, 46f), 1.2f);
            yield return Wait(2f);
            // the last orange settles on his fingertip and blinks, late, one last time
            if (first != null)
            {
                first.mode = OrangeMode.FlyTo; first.speed = 0.6f; first.target = Body.Fingertip + Vector3.up * 0.03f;
                yield return WaitUntilOr(() => first.Arrived, 6f);
                first.mode = OrangeMode.Perch;
                yield return Wait(1.6f);
                yield return Tween(0.5f, u => first.brightness = 1f - u);
            }
            yield return Wait(0.6f);

            // ---- absolute black (L05) ----
            PostFX.I.FadeToBlack(0f);
            LuluInput.Blocked = true;
            // the far spaces come back quietly now, for the epilogue; the black hides it
            G.streamer.Load(SpaceStreamer.Wasteland); G.streamer.Load(SpaceStreamer.Library); G.streamer.Load(SpaceStreamer.River);
            yield return Wait(tune.darkIgnoreSeconds);         // the first 6 s ignore every input
            LuluInput.Blocked = false;
            float dark = 0f;
            Vector3 fingertip = Body.Fingertip;
            (Vector3, float, Color) tipLight = (fingertip, 14f, new Color(1f, 0.6f, 0.3f, 0.25f));
            while (!(LuluInput.LmbDown && LuluInput.Live))
            {
                dark += Time.deltaTime;
                // 40 s and nothing: a faint, trembling point at his fingertip
                PostFX.I.overBlack.Remove(tipLight);
                if (dark > tune.darkHintSeconds - tune.darkIgnoreSeconds) { tipLight.Item3.a = 0.15f + 0.1f * Mathf.PerlinNoise(Time.time * 6f, 0); PostFX.I.overBlack.Add(tipLight); }
                yield return null;
            }
            PostFX.I.overBlack.Remove(tipLight);

            // ---- the first tap (L06): left hand… half a beat late, "da" ----
            yield return Wait(Random.Range(0.3f, 0.6f));
            LuluAudio.AbsoluteSilence(false);
            LuluAudio.Play(Synth.Da, null, 1f, Bus.Sfx);
            var glow = (first != null ? first.pos : fingertip, 22f, new Color(1f, 0.6f, 0.25f, 0.6f));
            PostFX.I.overBlack.Add(glow);
            float between = 0f;                                 // however long the player leaves between the two
            while (!(LuluInput.RmbDown && LuluInput.Live)) { between += Time.deltaTime; yield return null; }
            yield return Wait(Random.Range(0.3f, 0.7f));
            LuluAudio.Play(Synth.Da, null, 1f, Bus.Sfx);       // right hand: the rhythm she taught him

            // ---- she appears (L07) ----
            PostFX.I.overBlack.Remove(glow);
            if (first != null) first.brightness = 0.6f;
            PostFX.I.memory = 1f;
            // the meeting takes about a minute in the narrative: the light spreads slowly, and every beat is given time (§10)
            PostFX.I.black = 0.55f; PostFX.I.FadeFromBlack(tune.herAppearSeconds * 0.7f);
            var her = BuildHer(stair.StepPos(stair.step + 3), out var herHand, out var herEyes, out var herDog);
            // the camera eases back and up so that both of them are in the frame, head to foot: before, it stayed
            // on his hand and she stood there cut off at the shoulders (run m3n)
            Cam.SetOverride(() => CamPose.LookAt(l.position + l.right * 2.6f + Vector3.up * 0.9f - l.forward * 2.0f,
                Vector3.Lerp(Body.Fingertip, her.position + Vector3.up * 0.9f, 0.55f), 50f), tune.herAppearSeconds * 0.6f);
            yield return Wait(tune.herAppearSeconds);
            // she taps the air: once, a long pause, once again — his rhythm, given back
            yield return TapAir(herHand, Mathf.Clamp(between, 1.2f, 5f));    // the pause the player just left (L07)
            yield return Wait(tune.herBeatSeconds);
            yield return Tween(3f, u => { foreach (var e in herEyes) Mats.SetColor(e, new Color(1f, 0.8f, 0.5f, 0.3f + 0.7f * u)); }); // her eyes smile
            yield return Wait(tune.herBeatSeconds);

            // she holds out her hand; push the mouse forward (or W) to lift his broken hand to hers (E02)
            Vector3 herStart = herHand.position;
            float reach = 0f, idle = 0f;
            while (true)
            {
                // his broken hand rises little by little: about eight seconds of pushing
                float push = Mathf.Max(0f, LuluInput.RawMouseDelta.y) * 0.006f + (LuluInput.ForwardHeld ? Time.deltaTime * 0.125f : 0f);
                if (push > 0f) idle = 0f; else idle += Time.deltaTime;
                reach = Mathf.Clamp01(reach + push);
                Body.reachTarget = Vector3.Lerp(fingertip, herStart, 0.5f * reach + 0.1f);
                // she comes to meet him if he does not move
                float meet = Mathf.Clamp01(idle > 3f ? (idle - 3f) * 0.08f : 0f);
                herHand.position = Vector3.Lerp(herStart, Body.Fingertip, Mathf.Max(meet, reach));
                if (Vector3.Distance(herHand.position, Body.Fingertip) < 0.12f) break;
                yield return null;
            }

            // ---- the rise ----
            yield return Rise(her, herHand);

            // ---- the summit ----
            yield return Summit();
            Done = true;
            epilogue.Begin();
        }

        void OnStep(int n)
        {
            // the silencing field strips the sound by step count (L03)
            var tune = Tuning.I;
            if (n == tune.stringsGoAtStep) Music.Set("ch5_strings", 0f, 2f);
            if (n == tune.boxHighsGoAtStep) Music.boxLow = true;
            if (n == tune.creakGoesAtStep) steps.creak = false;
            if (n == tune.stepsGoAtStep)
            {
                steps.muted = true;
                Music.Set("ch4_box", 0f, 2f); Music.Set("ch4_march", 0f, 2f); Music.Set("ch4_breath", 0f, 2f); Music.Set("ch5_strings", 0f, 1f);
                Music.Set("heart", 1f, 2f);
            }
            Body.grey = Mathf.Lerp(0.6f, 1f, n / 95f);
            Body.peel = Mathf.Clamp01(n / 90f);
            SlideSand(Mathf.RoundToInt(Mathf.Lerp(2f, 14f, Body.peel)));      // what peels off him runs down the steps behind (5-05)
            // fireflies pushed further and fainter
            Swarm.cloudBrightness = Mathf.Clamp01(1f - n / 70f);
            foreach (var c in Swarm.columns) if (c.river) c.fade = Mathf.Clamp01(1f - n / (float)tune.stepsGoAtStep);
            var first = Swarm.First;
            if (first != null && !stair.stalled) first.target = stair.StepPos(Mathf.Min(stair.steps, n + 3)) + Vector3.up * 1f;
            // the dog slows, its eyes dim, it stops (≈ step 40)
            if (Dog != null)
            {
                Dog.speedScale = Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(n / (float)dogStopStep));
                Dog.eyes = Mathf.Clamp01(1f - n / (float)dogStopStep);
                if (n >= dogStopStep) { Dog.mode = DogMode.Stopped; Dog.eyes = 0f; }
            }
            if (ripples != null) ripples.speed = Mathf.Lerp(14f, 26f, n / 90f);
        }

        Transform BuildHer(Vector3 at, out Transform hand, out List<Material> eyes, out Transform dog)
        {
            // about 10 years old, old clothes, made of the fireflies' light; dim, blurred (B07)
            var warm = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = new Color(1f, 0.55f, 0.22f, 0.7f) };
            var root = new GameObject("Her").transform;
            root.position = at;
            root.rotation = Quaternion.LookRotation(Flat(Lulu.transform.position - at));
            // her shape is the asset char_xiaohe (a girl in a dress, a bob, 1.25 m), drawn in the same warm additive
            // light; the capsule and ball it replaces remain as the stand-in if the asset is missing
            Transform head;
            var figure = AssetLibrary.Spawn("char_xiaohe", root, at, root.rotation);
            if (figure != null)
            {
                // dim: added light over a whole body saturates to a white cut-out at once (run m3n)
                var soft = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture };
                Mats.SetColor(soft, new Color(0.42f, 0.22f, 0.08f, 0.5f));
                foreach (var r in figure.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = soft;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                head = new GameObject("Head").transform;
                head.SetParent(root, false);
                head.localPosition = new Vector3(0f, 1.12f, 0f);
                head.localScale = Vector3.one * 0.27f;                // the eyes below are placed in the old head's units
            }
            else
            {
                Part(PrimitiveType.Capsule, root, new Vector3(0, 0.6f, 0), new Vector3(0.38f, 0.5f, 0.3f), warm);
                head = Part(PrimitiveType.Sphere, root, new Vector3(0, 1.22f, 0), Vector3.one * 0.3f, warm);
            }
            eyes = new List<Material>();
            for (int i = 0; i < 2; i++)
            {
                var em = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = new Color(1f, 0.8f, 0.5f, 0.3f) };
                Part(PrimitiveType.Sphere, head, new Vector3(i == 0 ? -0.18f : 0.18f, 0.05f, 0.45f), new Vector3(0.18f, 0.08f, 0.1f), em);
                eyes.Add(em);
            }
            hand = Part(PrimitiveType.Sphere, root, new Vector3(0.2f, 0.75f, 0.25f), Vector3.one * 0.08f, warm);
            hand.SetParent(null, true);
            dog = Part(PrimitiveType.Capsule, root, new Vector3(-0.4f, 0.15f, 0.1f), new Vector3(0.14f, 0.12f, 0.14f), warm);
            dog.localRotation = Quaternion.Euler(90, 0, 0);
            root.gameObject.AddComponent<TailWag>().tail = dog;
            // she is the only light there is: it falls on him, so he is not a black cut-out against the steps (run m3f)
            var lamp = new GameObject("HerLight").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, 0.9f, 0.5f);
            lamp.type = LightType.Point; lamp.color = new Color(1f, 0.62f, 0.3f); lamp.range = 7f; lamp.intensity = 1.8f;
            lamp.shadows = LightShadows.None;
            return root;
        }

        Transform Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        ParticleSystem sand;

        /// <summary>Grains of his shell sliding down the stair behind him, along its slope, without a sound.</summary>
        void SlideSand(int grains)
        {
            if (sand == null)
            {
                var go = new GameObject("StairSand");
                go.transform.SetParent(transform, false);
                sand = go.AddComponent<ParticleSystem>();
                sand.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sand.main;
                main.startLifetime = 5f; main.startSpeed = 0f; main.maxParticles = 1500; main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0f;
                var em = sand.emission; em.enabled = false;
                var sh = sand.shape; sh.enabled = false;
                var fade = sand.colorOverLifetime; fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.ParticleBase;
                sand.Play();
            }
            int k = Mathf.Max(0, stair.step - 1);
            Vector3 down = (stair.StepPos(k) - stair.StepPos(k + 1)).normalized;      // back down the stair, along its slope
            Vector3 side = Vector3.Cross(Vector3.up, down).normalized;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < grains; i++)
            {
                ep.position = Lulu.transform.position + side * Random.Range(-0.5f, 0.5f) + Vector3.up * Random.Range(0.03f, 0.5f);
                ep.velocity = down * Random.Range(0.5f, 1.3f) + Vector3.down * Random.Range(0f, 0.25f);
                ep.startSize = Random.Range(0.012f, 0.03f);
                // unlit particles: give them the night's colour by hand, or they shine like sparks (keyframe 5 notes)
                ep.startColor = Color.Lerp(new Color(0.72f, 0.68f, 0.6f), new Color(0.55f, 0.53f, 0.5f), Random.value) * new Color(0.3f, 0.36f, 0.5f, 1f);
                ep.startLifetime = Random.Range(3f, 5f);
                sand.Emit(ep, 1);
            }
        }

        IEnumerator TapAir(Transform hand, float pause)
        {
            Vector3 p = hand.position;
            for (int i = 0; i < 2; i++)
            {
                yield return Tween(0.18f, u => hand.position = p - Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.06f);
                LuluAudio.Play(Synth.Da, hand.position, 0.35f, Bus.Sfx);
                yield return Wait(i == 0 ? pause : 0.5f);      // tap, a long pause, tap: his own rhythm, given back
            }
        }

        IEnumerator Rise(Transform her, Transform herHand)
        {
            // an echo from the foot of the tower breaks the silence; every sound comes back, low to high
            LuluAudio.Play(Synth.Thump, null, 1f, Bus.Sfx);
            Cam.ClearOverride(2f);
            PostFX.I.memory = 0f;
            Music.boxLow = false;
            // low to high: everything comes back muffled, as if from under the ground, and opens up over a few seconds
            Music.engine.muffle = 1f;
            StartCoroutine(Tween(5f, u => Music.engine.muffle = 1f - u));
            Music.Set("heart", 0f, 3f);
            Music.Set("ch5_climax", 1f, 4f);
            Music.Set("ch4_breath", 0.6f, 2f);
            steps.muted = false; steps.creak = false; steps.heavy = false;
            ripples.BreakAll();
            for (int i = 0; i < 4; i++) StartCoroutine(PulseLater(1f + i * 1.3f));

            // a light from the hall, then ten, a hundred, thousands, from every direction of the world
            Swarm.cloudBrightness = 1.4f;
            Swarm.cloudFollow = 1.6f;
            var rnd = new System.Random(9);
            Swarm.cloudSpawn = i =>
            {
                float pick = (float)rnd.NextDouble();
                if (pick < 0.35f) return hallCenter + Random.insideUnitSphere * 30f;                       // the hall
                float z = Mathf.Lerp(0f, 1700f, (float)rnd.NextDouble());                                  // river, library, wasteland
                return new Vector3(Random.Range(-60f, 60f), Random.Range(2f, 40f), z);
            };
            // one point of light from the foot of the tower, then ten, a hundred, thousands (the narrative's count),
            // over the time the narrative gives the rise before he is lifted
            Swarm.SetCloudCount(0);
            StartCoroutine(GatherLights());
            Swarm.cloudTarget = (i, t) =>
            {
                // the star river runs up the spiral stair to him
                int k = (int)Mathf.Repeat(i * 0.37f + t * 18f, stair.step + 1);
                return stair.StepPos(k) + Vector3.up * (0.6f + (i % 7) * 0.3f) + new Vector3(Mathf.Sin(i), 0, Mathf.Cos(i)) * (0.8f + (i % 5) * 0.4f);
            };
            // the columns the hall took come back: the slipped track lets go (appendix B 7)
            if (tracks != null) StartCoroutine(Tween(4f, u => { tracks.bend = 0f; tracks.intensity = 1f - u * 0.7f; }));
            float build = Tuning.I.riseBuildSeconds;
            yield return Wait(build * 0.4f);                     // the first lights are still far below
            StartCoroutine(RestoreColumns());
            if (Dog != null) StartCoroutine(RelightDog());       // the river passes the dog and lights it again (appendix B 4)
            yield return Wait(build * 0.45f);                    // the river climbs the stair and reaches him
            Body.glow = 1f;
            yield return Tween(build * 0.15f, u => { PostFX.I.desaturate = Mathf.Lerp(-0.55f, 0f, u); Body.grey = Mathf.Lerp(1f, 0f, u); Body.peel = 1f - u; });
            Destroy(her.gameObject);
            Destroy(herHand.gameObject);

            // ---- lifted: around the tower and out through the clouds, ~20 s, no cut (L08) ----
            stair.End();
            var lift = new GameObject("Lift").transform;
            lift.SetPositionAndRotation(Lulu.transform.position, Lulu.transform.rotation);
            Lulu.Attach(lift, MoveMode.Locked);
            Body.crouch = 0f; Body.sitting = false; Body.pose = HandPose.Down;
            Swarm.cloudTarget = (i, t) => Lulu.transform.position + Quaternion.Euler(i * 7f, t * 90f + i * 13f, 0) * Vector3.forward * (0.6f + (i % 9) * 0.25f);
            // he rises at some 30 m/s: at the stair's follow rate the lights were left twenty metres below and he
            // went up alone, a black shape in a black sky (run m3g). They keep up now, a short tail behind him,
            // and their light is on him.
            Swarm.cloudFollow = 8f;
            var carried = new GameObject("CarriedLight").AddComponent<Light>();
            carried.transform.SetParent(lift, false);
            carried.transform.localPosition = new Vector3(0f, 1.2f, -0.8f);
            // pale and weak: at 2, and still at 1.1 in the lights' own orange, he was one flat orange shape (runs m3h, m3j)
            carried.type = LightType.Point; carried.color = new Color(1f, 0.84f, 0.66f); carried.range = 6f; carried.intensity = 0.5f;
            carried.shadows = LightShadows.None;
            if (Dog != null) { Dog.mode = DogMode.Ride; }
            Vector3 start = lift.position;
            Vector3 axis = World.TowerAxis;
            float a0 = Mathf.Atan2(start.z - axis.z, start.x - axis.x) * Mathf.Rad2Deg;
            float r0 = Flat(start - axis).magnitude;
            var summit = G.towerSummit != null ? G.towerSummit.position : World.Summit;
            // The camera trails him along his path. While he is still inside the colonnade it keeps to the inner side
            // of him, so a column never stands between them (seen in run m3f); once he is clear of the columns it
            // swings to the outside and falls back, and he is small against the tower.
            Cam.SetOverride(() =>
            {
                Vector3 lp = Lulu.transform.position;
                Vector3 radial = Flat(lp - axis);
                float r = radial.magnitude;
                radial = r > 0.01f ? radial / r : Vector3.forward;
                float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(World.ColumnRing + World.ColumnRadius + 1f, World.ColumnRing + 5f, r));
                float sideways = Mathf.Lerp(-1.2f, 2.5f, outside);
                float back = Mathf.Lerp(3.2f, 6.5f, outside);
                Vector3 from = lp - Lulu.transform.forward * back + radial * sideways + Vector3.up * Mathf.Lerp(1.3f, 2.2f, outside);
                return CamPose.LookAt(from, lp + Vector3.up * 0.6f, 60f);
            }, 2f);
            yield return Tween(Tuning.I.liftSeconds, u =>
            {
                float e = u * u * (3f - 2f * u);
                float ang = (a0 + e * 540f) * Mathf.Deg2Rad;
                // out between the columns and round the outside of the dome, then in close to the shaft, then onto the summit
                float y = Mathf.Lerp(start.y, summit.y, e);
                float clearDome = World.DomeRadius + 8f, nearShaft = World.TowerRadius + 8f;
                float rad = y < World.ColumnTop - 20f ? Mathf.Lerp(r0, clearDome, Mathf.InverseLerp(start.y, World.ColumnTop - 20f, y))
                          : y < World.ColumnTop + 30f ? clearDome
                          : Mathf.Lerp(clearDome, nearShaft, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(World.ColumnTop + 30f, World.ColumnTop + 90f, y)));
                rad = Mathf.Lerp(rad, 6f, Mathf.Clamp01((e - 0.85f) / 0.15f));
                Vector3 p = new Vector3(axis.x + Mathf.Cos(ang) * rad, y, axis.z + Mathf.Sin(ang) * rad);
                if (e > 0.93f) p = Vector3.Lerp(p, summit, (e - 0.93f) / 0.07f);
                lift.position = p;
                Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
                lift.rotation = Quaternion.LookRotation(tangent);
                if (Dog != null) Dog.transform.SetPositionAndRotation(p + tangent * -0.8f + Vector3.right * 0.3f, lift.rotation);
            });
            Lulu.Detach(MoveMode.Walk);
            Lulu.Teleport(summit, Quaternion.LookRotation(Flat(axis - summit)).eulerAngles.y);
            Destroy(lift.gameObject);
            Cam.ClearOverride(2f);
            Cam.SetProfile(CamProfile.Default, 2f);
            Cam.SnapBehind();
        }

        IEnumerator GatherLights()
        {
            float build = Tuning.I.riseBuildSeconds;
            int[] counts = { 1, 10, 100, 1000, 5000 };
            float[] at = { 0f, 0.12f, 0.28f, 0.5f, 0.72f };
            float t0 = Time.time; int have = 0;
            for (int k = 0; k < counts.Length; k++)
            {
                while (Time.time - t0 < at[k] * build) yield return null;
                Swarm.SetCloudCount(counts[k]);
                Swarm.RespawnCloud(have, counts[k]);
                have = counts[k];
            }
        }

        IEnumerator PulseLater(float t) { yield return Wait(t); PostFX.I.Pulse(0.5f); LuluAudio.Play(Synth.Thump, null, 0.4f, Bus.Sfx, 0.8f + t * 0.25f); }

        /// <summary>
        /// The star river climbs the stair from the hall. When it reaches the step where the dog stopped, its eyes
        /// come back on, it barks, and it runs up after the light to where Lulu lies (5-18).
        /// </summary>
        IEnumerator RelightDog()
        {
            var dog = Dog;
            // the river's head covers about 18 steps a second (see cloudTarget in Rise); it starts at the bottom
            yield return Wait(Mathf.Clamp(dogStopStep / 18f, 0.5f, 4f));
            if (dog == null || dog.mode == DogMode.Ride) { if (dog != null) dog.eyes = 1f; yield break; }
            yield return Tween(0.7f, u => dog.eyes = u);
            dog.Bark();
            dog.route.Clear();
            for (int i = dogStopStep; i <= stair.step; i += 2) dog.route.Add(stair.StepPos(i));
            dog.routeIndex = 0; dog.guideAhead = 999f; dog.speedScale = 1.6f;
            if (dog.mode != DogMode.Ride) dog.mode = DogMode.Guide;
        }

        IEnumerator RestoreColumns()
        {
            foreach (var c in Swarm.columns)
            {
                if (!c.absorbed || c.river) continue;
                Swarm.Restore(c, hallCenter + Vector3.up * 5f);
                c.fade = 1f;
                yield return Wait(0.35f);
            }
            foreach (var c in Swarm.columns) if (c.river) c.fade = 1f;
        }

        IEnumerator Summit()
        {
            // above everything: stars, the old antenna, a breathing sea of orange (L08)
            if (Dog != null) { Dog.transform.position = Lulu.transform.position + Vector3.right * 0.8f; Dog.mode = DogMode.Follow; }
            Music.Set("ch5_climax", 0f, 5f);
            Music.Set("ch4_breath", 0f, 3f);
            Music.Set("summit", 1f, 4f);
            Music.bpm = 60f;
            Vector3 ant = antennaTip != null ? new Vector3(antennaTip.position.x, Lulu.transform.position.y, antennaTip.position.z) : new Vector3(World.TowerAxis.x, World.Summit.y, World.TowerAxis.z);
            // The first sight of the summit (L08, §10 "small figure, big world"): for a few seconds the camera stands
            // well off and above, so he and the dog are small on the top of the tower, the lights turn round the
            // antenna over them and the clouds lie far below. Then it comes back to his shoulder and he can walk.
            // The same camera, blended in and out; before this the summit opened on a close view of his back
            // (flow notes, chapter 5).
            {
                Vector3 top = Lulu.transform.position;
                Vector3 away = Flat(top - World.TowerAxis);
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
                Vector3 stand = top + away * 19f + Vector3.up * 8.5f;
                Cam.SetOverride(() => CamPose.LookAt(stand, Vector3.Lerp(ant, Lulu.transform.position, 0.5f) + Vector3.up * 1.5f, 55f), 2.5f);
                StartCoroutine(ReleaseSummitShot());
            }
            Swarm.cloudBrightness = 1f;
            Swarm.cloudFollow = 1.6f;                          // slow again: on the summit they drift, they do not chase
            // five thousand lights turn round the antenna: their light is on him, the dog and the old metal.
            // Without it the two of them were black cut-outs in the middle of all that orange (run m3t).
            var sea = new GameObject("SeaOfLight").AddComponent<Light>();
            sea.transform.SetParent(transform, false);
            sea.transform.position = ant + Vector3.up * 2.2f;
            sea.type = LightType.Point; sea.color = new Color(1f, 0.74f, 0.48f); sea.range = 14f; sea.intensity = 1.1f;
            sea.shadows = LightShadows.None;
            Swarm.cloudTarget = (i, t) => ant + Quaternion.Euler(0, t * (8f + (i % 5)) + i * 3.7f, 0) * Vector3.forward * (3f + (i % 13) * 0.6f) + Vector3.up * (0.5f + (i % 17) * 1.4f + Mathf.Sin(t * 0.5f + i) * 0.4f);
            Lulu.speedScale = 0.5f;                            // only a few steps
            summitSource.transform.position = ant + Vector3.up * 0.6f;
            summitSource.available = true; summitSource.special = CalSpecial.Summit; summitSource.radius = 2.8f;
            Cal.allowSessions = true;
            Cal.SessionStarted += OnSummitStart;

            // he holds every sound until "Lulu.", then lets go (L09, L10)
            while (true)
            {
                if (Cal.Active == summitSource && !LuluInput.RmbHeld)
                {
                    if (voiceHeard) { Cal.ForceEnd(CalResult.Done); break; }
                    // let go too early: the light fades, the sounds stay; holding again starts over
                    if (sequence != null) StopCoroutine(sequence);
                    voiceHeard = false;
                    Cal.ForceEnd(CalResult.Cancel);
                }
                // keep him on the summit
                Vector3 p = Lulu.transform.position, c = new Vector3(World.TowerAxis.x, p.y, World.TowerAxis.z);
                if (Vector3.Distance(p, c) > summitRadius) Lulu.Teleport(c + (p - c).normalized * summitRadius, Lulu.transform.eulerAngles.y);
                yield return null;
            }
            Cal.SessionStarted -= OnSummitStart;
            summitWide = false;                                // the wide shot's timer no longer owns the camera
            Cal.allowSessions = false;
            summitSource.available = false;
            LuluInput.Blocked = true;                          // from this moment the camera is no longer the player's
            Cam.orbitEnabled = false;
        }

        bool summitWide;

        IEnumerator ReleaseSummitShot()
        {
            summitWide = true;
            yield return Wait(Tuning.I.summitWideSeconds);
            // if the summit's sound was finished before this fired, the epilogue has the camera now: leave it alone
            if (summitWide) Cam.ClearOverride(3f);
            summitWide = false;
        }

        void OnSummitStart(SoundSource s)
        {
            if (s != summitSource) return;
            voiceHeard = false;
            if (sequence != null) StopCoroutine(sequence);
            sequence = StartCoroutine(SummitSequence());
        }

        IEnumerator SummitSequence()
        {
            // every sound he collected, in the order he collected them, about a second each (C11)
            var list = new List<FireflyColumn>(Swarm.columns);
            foreach (var c in list)
            {
                var clip = c.river ? Synth.JoinPhrase(3) : Synth.Tuned(c.kind);
                LuluAudio.Play(clip, null, 0.6f, Bus.Sfx);
                yield return Wait(1f);
            }
            // then all of them as one, about 3 s
            foreach (var c in list) LuluAudio.Play(c.river ? Synth.JoinPhrase(5) : Synth.Tuned(c.kind), null, 0.25f, Bus.Sfx);
            LuluAudio.Play(Synth.DingDong, null, 0.3f, Bus.Sfx);
            yield return Wait(3f);
            // the only voice in the game; no subtitle
            LuluAudio.Play(Synth.LuluVoice, null, 1f, Bus.Voice);
            voiceHeard = true; voiceAt = Time.time;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }

    /// <summary>Wags a part (the memory dogs).</summary>
    public class TailWag : MonoBehaviour
    {
        public Transform tail;
        void Update() { if (tail != null) tail.localRotation = Quaternion.Euler(90, Mathf.Sin(Time.time * 8f) * 15f, 0); }
    }
}
