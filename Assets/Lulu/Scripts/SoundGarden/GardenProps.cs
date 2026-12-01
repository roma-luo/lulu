using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The Sound Garden's runtime props that come from the asset library (Resources/SoundGarden/garden_props.asset, written by
    /// Lulu/Sound Garden/Write garden props, GrooveFxTool.WriteGardenProps): the scene files stay untouched, the props are
    /// placed when their space loads (GardenPlacements). Only the prefab is referenced (CLAUDE.md §5: replacing the asset's
    /// FBX replaces these too).
    /// </summary>
    [CreateAssetMenu(menuName = "Lulu/Garden props")]
    public class GardenProps : ScriptableObject
    {
        [Tooltip("岩壁日落 (s3_tumbleweed): the tumbleweeds rolling down the gorge once woken (GrooveTumble)")]
        public GameObject tumbleweed;

        static GardenProps cached;
        public static GardenProps Load()
        {
            if (cached == null) cached = Resources.Load<GardenProps>("SoundGarden/garden_props");
            return cached;
        }
    }
}
