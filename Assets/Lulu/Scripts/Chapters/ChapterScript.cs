using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// One per space scene. Runs that chapter's beats as a coroutine once the previous one hands over.
    /// Every beat waits on what the player does; timings marked "to test" come from the narrative.
    /// </summary>
    public abstract class ChapterScript : MonoBehaviour
    {
        public abstract Chapter Id { get; }
        public bool Running { get; private set; }
        public bool Done { get; protected set; }

        protected Game G => Game.I;
        protected LuluController Lulu => G.lulu;
        protected LuluBody Body => G.lulu.body;
        protected LuluCamera Cam => G.cam;
        protected FireflySwarm Swarm => G.swarm;
        protected CalibrationManager Cal => G.calibration;
        protected MusicDirector Music => G.music;

        public void Begin()
        {
            if (Running) return;
            Running = true;
            G.SetChapter(Id);
            // chapter 1 turns the far music box on itself, once the opening has handed over
            if (Id == Chapter.Library || Id == Chapter.River) Music.farBox = true;
            StartCoroutine(Run());
        }

        protected abstract IEnumerator Run();

        /// <summary>Put the world into the state this chapter starts from (greybox jump-in for testing).</summary>
        public abstract void PrepareJumpIn();

        public virtual Vector3 JumpInPosition => transform.position;
        public virtual float JumpInYaw => 0f;

        // ---------- helpers ----------
        protected static IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

        protected IEnumerator WaitUntilOr(System.Func<bool> cond, float timeout)
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.deltaTime; yield return null; }
        }

        protected Vector3 TowerDir(Vector3 from)
        {
            return World.TowardsTower(from);
        }

        protected Vector3 Ground(Vector3 p, float up = 0f)
        {
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(Lulu.transform))
                return hit.point + Vector3.up * up;
            return p + Vector3.up * up;
        }

        protected IEnumerator Tween(float seconds, System.Action<float> f)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) { f(t / seconds); yield return null; }
            f(1f);
        }

        /// <summary>
        /// Lulu gets out of the boat by herself (〔Q02〕; it was the start of the old chapter 4, Chapter4Hall): off the seat,
        /// her hands off the oars, and she walks from the seat to `to` at `speed`, facing `yaw`. Starts the walk and returns;
        /// the chapter waits on Lulu.ScriptedArrived (with a timeout) and then gives the walk back (MoveMode.Walk).
        /// No boat: she starts from `fallbackFrom`.
        /// </summary>
        protected void StepOffBoat(Boat boat, Vector3 fallbackFrom, float yaw, Vector3 to, float speed)
        {
            Lulu.Detach(MoveMode.Scripted);
            Body.sitting = false;             // LuluBody stops the seated pose (LuluBoatPose)
            Body.seatHeight = 0f;
            Body.rowing = false;
            if (boat != null) boat.LetGo();
            Lulu.Teleport(boat != null ? boat.seat.position : fallbackFrom, yaw);
            Lulu.WalkTo(to, speed);
        }

        /// <summary>The next sound the dog should point its ears at, if any.</summary>
        protected SoundSource NearestUncollected(Vector3 p, float within)
        {
            SoundSource best = null; float bd = within;
            foreach (var s in FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
            {
                if (s.collected || !s.available) continue;
                float d = Vector3.Distance(s.transform.position, p);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        protected MechDog Dog => Persist.Dog;
    }

    /// <summary>Objects that move into the persistent Boot scene when they wake (the dog, the first orange's props).</summary>
    public static class Persist
    {
        public static MechDog Dog;

        /// <summary>For jumping straight into a later chapter: an awake dog in the persistent scene.</summary>
        public static MechDog EnsureDog(Vector3 at)
        {
            if (Dog != null) return Dog;
            var go = new GameObject("MechDog");
            go.transform.position = at;
            Dog = go.AddComponent<MechDog>();
            Dog.eyes = 1f; Dog.dust = 0f; Dog.mode = DogMode.Follow;
            Keep(go);
            return Dog;
        }

        /// <summary>The state after chapters 1–2: the old columns, the five new ones, the orange cloud of 14.</summary>
        public static void AfterLibrary(FireflySwarm s, Vector3 near)
        {
            if (s.columns.Count == 0) Story.StartingQueue(s);
            if (s.Find(SoundKind.Hum) == null) s.AddColumn("Underground Hum", SoundKind.Hum, FireflySwarm.White, 1);
            if (s.Find(SoundKind.Tumbleweed) == null) s.AddColumn("Tumbleweed", SoundKind.Tumbleweed, FireflySwarm.White, 1);
            if (s.Find(SoundKind.Pages) == null) s.AddColumn("Pages", SoundKind.Pages, Story.PagesColor, 1);
            if (s.Find(SoundKind.Footsteps) == null) s.AddColumn("Footsteps", SoundKind.Footsteps, FireflySwarm.White, 1);
            if (s.Find(SoundKind.Conversation) == null) s.AddColumn("Conversation", SoundKind.Conversation, Story.TalkColor, 1);
            if (s.First == null) s.AddOrange(near + Vector3.up, OrangeMode.Orbit, true);
            int have = 0; foreach (var o in s.oranges) if (o.alive) have++;
            for (int i = have; i < 14; i++) s.AddOrange(near + Vector3.up + Random.insideUnitSphere, OrangeMode.Orbit);
        }

        public static void Keep(GameObject go)
        {
            if (Game.I == null) return;
            go.transform.SetParent(null, true);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, Game.I.gameObject.scene);
        }
    }
}
