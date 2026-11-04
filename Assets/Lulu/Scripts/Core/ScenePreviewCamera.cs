using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Only so a space scene opened on its own shows a picture in the Game view instead of "No cameras rendering".
    /// It removes itself as soon as anything runs; the game's one camera lives in 00_Boot.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ScenePreviewCamera : MonoBehaviour
    {
        void Awake() { Destroy(gameObject); }
    }
}
