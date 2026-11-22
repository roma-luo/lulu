using System.Collections;
using System.IO;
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
    }
}
