using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Stand-in "Eva" models to check the slots end to end. Batch: MakeDummies, then RemoveDummies.</summary>
    public static class ArtPipelineTest
    {
        const string Dir = "Assets/Art/Incoming/_test";

        public static void MakeDummies()
        {
            GB.Dir(Dir);
            var red = GB.M(new Color(0.9f, 0.2f, 0.2f));
            // a robot: a red box body so it is obvious in screenshots
            var robot = new GameObject("char_robot_test_v1");
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.transform.SetParent(robot.transform, false);
            b.transform.localScale = new Vector3(0.5f, 1.6f, 0.4f); b.transform.localPosition = new Vector3(0, 0.8f, 0);
            b.GetComponent<Renderer>().sharedMaterial = red;
            PrefabUtility.SaveAsPrefabAsset(robot, Dir + "/char_robot_test_v1.prefab");
            Object.DestroyImmediate(robot);
            // a dog with named ears, tail and eyes
            var dog = new GameObject("char_dog_test_v1");
            Part(dog.transform, "Body", PrimitiveType.Cube, new Vector3(0, 0.22f, 0), new Vector3(0.22f, 0.18f, 0.4f), red);
            Part(dog.transform, "Ear_L", PrimitiveType.Cube, new Vector3(-0.07f, 0.42f, 0.18f), new Vector3(0.03f, 0.1f, 0.05f), red);
            Part(dog.transform, "Ear_R", PrimitiveType.Cube, new Vector3(0.07f, 0.42f, 0.18f), new Vector3(0.03f, 0.1f, 0.05f), red);
            Part(dog.transform, "Tail", PrimitiveType.Cube, new Vector3(0, 0.3f, -0.22f), new Vector3(0.03f, 0.03f, 0.15f), red);
            Part(dog.transform, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.05f, 0.33f, 0.22f), Vector3.one * 0.04f, GB.M(Color.black, 0.5f, Color.black));
            PrefabUtility.SaveAsPrefabAsset(dog, Dir + "/char_dog_test_v1.prefab");
            Object.DestroyImmediate(dog);
            AssetDatabase.Refresh();
            ArtPipeline.RefreshSlots();
        }

        static void Part(Transform p, string name, PrimitiveType t, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name;
            g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        public static void RemoveDummies()
        {
            AssetDatabase.DeleteAsset(Dir);
            AssetDatabase.Refresh();
            ArtPipeline.RefreshSlots();
        }
    }
}
