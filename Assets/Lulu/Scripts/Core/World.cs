using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The fixed points of the one world frame (Docs/TECH_PLAN.md §3), so no script carries its own copy.
    /// The tower stands over the concert hall: its base is a dome carried by a ring of 16 tall columns, and the
    /// hall is the sunken circle under that dome (DECISIONS 2026-11-11, LULU-tower.jpg; DECISIONS_LOG 3 and 13).
    /// </summary>
    public static class World
    {
        /// <summary>The tower's axis on the ground. Also the centre of the concert hall's bowl.</summary>
        public static readonly Vector3 TowerAxis = new Vector3(0f, 0f, 1830f);
        public const float DiscY = 5f;                 // the white disc of shallow water
        public const float HallFloorY = -10f;          // the bottom of the sunken hall, 15 m down
        public const float HallRadius = 40f;           // the hall is 80 m across
        public static Vector3 HallCenter => new Vector3(TowerAxis.x, HallFloorY, TowerAxis.z);

        public const int ColumnCount = 16;
        public const float ColumnRing = 52f;           // radius of the colonnade
        public const float ColumnRadius = 1.5f;        // slender against their height
        public const float ColumnTop = 78f;            // where the dome sits
        public const float DomeRadius = 57f;
        public const float DomeThickness = 4f;

        public const float TowerHeight = 320f;         // the summit platform
        public const float TowerRadius = 14f;          // the shaft at the dome, tapering upwards
        public const float AntennaHeight = 40f;

        /// <summary>The stair runs up the inside of the colonnade, starting on the far side from the river.</summary>
        public const float StairRadius = 48.5f;
        public const float StairStartAngle = 90f;      // degrees; +90 = the side away from the river (+z)

        /// <summary>Angle of column k, degrees. Offset so the river side (−90°) and the stair's foot (+90°) are gaps.</summary>
        public static float ColumnAngle(int k) => (k + 0.5f) * 360f / ColumnCount;

        public static Vector3 OnRing(float radius, float angleDeg, float y)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(TowerAxis.x + Mathf.Cos(a) * radius, y, TowerAxis.z + Mathf.Sin(a) * radius);
        }

        public static Vector3 Summit => new Vector3(TowerAxis.x, TowerHeight + 0.5f, TowerAxis.z - 4f);
        public static Vector3 AntennaTip => new Vector3(TowerAxis.x, TowerHeight + AntennaHeight + 0.5f, TowerAxis.z);
        public static Vector3 TowerTop => new Vector3(TowerAxis.x, TowerHeight, TowerAxis.z);

        /// <summary>The horizontal direction from a point towards the tower: where everything in the game leads.</summary>
        public static Vector3 TowardsTower(Vector3 from)
        {
            Vector3 d = TowerAxis - from; d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }
    }
}
