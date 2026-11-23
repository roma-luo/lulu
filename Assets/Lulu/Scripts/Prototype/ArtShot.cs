using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Checks a model without playing to the right moment: launch a build with  -explore -artshot "dir"  and it
    /// shoots Lulu and the dog from three sides in each pose, under a plain light, then quits.
    /// </summary>
    public class ArtShot : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == "-artshot")
                {
                    var go = new GameObject("ArtShot");
                    DontDestroyOnLoad(go);
                    go.AddComponent<ArtShot>().dir = a[i + 1];
                }
        }

        string dir;
        Game G => Game.I;

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            while (G == null || G.lulu == null || G.lulu.body == null) yield return null;
            yield return new WaitForSeconds(3f);
            var lulu = G.lulu;
            var body = lulu.body;
            // (Docs/art/LOCOMOTION.md) -artshot-loco: walking at 1.6, running at 3.8, standing, a few frames in a row from the side
            // and from behind at an angle, with the feet's height over the ground in the log
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-artshot-loco") >= 0) { yield return Loco(lulu); yield break; }
            lulu.Attach(null, MoveMode.Locked);

            var dog = new GameObject("ArtShotDog").AddComponent<MechDog>();
            dog.mode = DogMode.Sit; dog.eyes = 1f;
            dog.transform.position = lulu.transform.position + lulu.transform.right * 0.8f - lulu.transform.forward * 0.8f;
            dog.transform.rotation = lulu.transform.rotation;

            var lightGo = new GameObject("ArtShotLight");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f;
            lightGo.transform.rotation = lulu.transform.rotation * Quaternion.Euler(40f, 200f, 0f);

            var rt = new RenderTexture(900, 900, 24);
            var cam = new GameObject("ArtShotCam").AddComponent<Camera>();
            cam.fieldOfView = 28f; cam.targetTexture = rt; cam.depth = 50f;
            var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);

            Vector3 centre = lulu.transform.position + lulu.transform.right * 0.3f + Vector3.up * 0.55f;
            string[] poses = { "stand", "raised", "closed", "cupped", "crouch", "sit", "sit_bench" };
            float[] yaws = { 0f, 40f, 90f };
            foreach (var pose in poses)
            {
                body.sitting = pose.StartsWith("sit");
                body.seatHeight = pose == "sit_bench" ? 0.25f : 0f;
                body.crouch = pose == "crouch" ? 1f : 0f;
                body.pose = pose == "raised" ? HandPose.Raised : pose == "closed" ? HandPose.Closed : pose == "cupped" ? HandPose.Cupped : HandPose.Down;
                yield return new WaitForSeconds(1.5f);
                foreach (float yaw in yaws)
                {
                    Vector3 from = lulu.transform.rotation * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    cam.transform.position = centre + from * 3.6f + Vector3.up * 0.3f;
                    cam.transform.LookAt(centre);
                    yield return new WaitForEndOfFrame();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{pose}_{yaw:00}.png"), tex.EncodeToPNG());
                    yield return null;
                }
            }
            Debug.Log("[ArtShot] done");
            Application.Quit();
        }

        IEnumerator Loco(LuluController lulu)
        {
            Time.timeScale = 1f;
            var animator = lulu.GetComponentInChildren<Animator>();
            var rts = new[] { new RenderTexture(900, 900, 24), new RenderTexture(900, 900, 24) };
            var cams = new Camera[2];
            for (int i = 0; i < 2; i++) { cams[i] = new GameObject("LocoCam" + i).AddComponent<Camera>(); cams[i].fieldOfView = 30f; cams[i].targetTexture = rts[i]; cams[i].depth = 50 + i; }
            var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
            // a bare flat strip high over the meadow (its grass hid the feet): 140 m along where he faces
            Vector3 fwd0 = lulu.transform.forward; fwd0.y = 0f; fwd0.Normalize();
            Vector3 start = lulu.transform.position + Vector3.up * 40f;
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "LocoStrip";
            strip.transform.SetPositionAndRotation(start + fwd0 * 60f + Vector3.down * 0.1f, Quaternion.LookRotation(fwd0));
            strip.transform.localScale = new Vector3(8f, 0.2f, 140f);
            strip.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.55f, 0.52f, 0.46f));
            lulu.Teleport(start, Quaternion.LookRotation(fwd0).eulerAngles.y);
            lulu.Detach(MoveMode.Walk);
            yield return new WaitForSeconds(1f);
            float GroundY(Vector3 p)
            {
                // the strip's top, not his own collider
                foreach (var hit in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                    if (!hit.collider.transform.IsChildOf(lulu.transform)) return hit.point.y;
                return p.y;
            }
            string Feet()
            {
                if (animator == null || !animator.isHuman) return "-";
                float g = GroundY(lulu.transform.position);
                float Y(HumanBodyBones b) { var t = animator.GetBoneTransform(b); return t != null ? (t.position.y - g) * 100f : float.NaN; }
                float low = float.MaxValue;
                var bm = new Mesh();
                foreach (var sk in lulu.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!sk.enabled || sk.sharedMesh == null || !sk.sharedMesh.isReadable) continue;
                    sk.BakeMesh(bm, true);
                    foreach (var v in bm.vertices) low = Mathf.Min(low, sk.transform.TransformPoint(v).y);
                }
                Destroy(bm);
                return $"lowest sole over ground {(low - g) * 100f:0.0} cm; L foot {Y(HumanBodyBones.LeftFoot):0.0} toes {Y(HumanBodyBones.LeftToes):0.0}, R foot {Y(HumanBodyBones.RightFoot):0.0} toes {Y(HumanBodyBones.RightToes):0.0}, speed {lulu.Velocity.magnitude:0.00}";
            }
            foreach (var (name, speed) in new[] { ("walk", 1.6f), ("run", 3.8f), ("stand", 0f) })
            {
                Vector3 fwd = lulu.transform.forward; fwd.y = 0f; fwd.Normalize();
                if (speed > 0f) { if (name == "walk") lulu.Teleport(start, Quaternion.LookRotation(fwd0).eulerAngles.y); lulu.WalkTo(lulu.transform.position + fwd0 * 130f, speed); }
                else lulu.Attach(null, MoveMode.Locked);
                yield return new WaitForSeconds(speed > 0f ? 2f : 2.5f);
                for (int f = 0; f < 4; f++)
                {
                    Vector3 c = lulu.transform.position + Vector3.up * 0.55f;
                    cams[0].transform.position = c + lulu.transform.right * 3.2f + Vector3.up * 0.1f; cams[0].transform.LookAt(c);
                    cams[1].transform.position = c - lulu.transform.forward * 2.6f + lulu.transform.right * 1.4f + Vector3.up * 0.9f; cams[1].transform.LookAt(c);
                    yield return new WaitForEndOfFrame();
                    for (int i = 0; i < 2; i++)
                    {
                        cams[i].Render();
                        RenderTexture.active = rts[i];
                        tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(dir, $"loco_{name}_{(i == 0 ? "side" : "back")}_{f}.png"), tex.EncodeToPNG());
                    }
                    Debug.Log($"[ArtShot] loco {name} frame {f} (t {Time.time:0.000}): {Feet()}");
                    yield return new WaitForSeconds(0.1f);
                }
            }
            Debug.Log("[ArtShot] loco done");
            Application.Quit();
        }
    }
}
