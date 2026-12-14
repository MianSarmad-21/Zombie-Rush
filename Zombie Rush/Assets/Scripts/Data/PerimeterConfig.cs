using UnityEngine;

namespace ZombieRush.Data
{
    /// The walled play area (Assets/Data/PerimeterConfig.asset), laid by Editor/PerimeterTools.cs
    /// (Zombie Rush > Level > Build Perimeter): a square concrete wall with barbed wire along the second ring of streets
    /// round the base, guard towers with sweeping searchlights, checkpoint barricades where streets meet the wall and
    /// street clutter inside. The fight zone grows to zoneMaxRadius (just inside the wall); small props beyond the wall
    /// are removed (nobody can reach them), the tall buildings out there stay as skyline.
    [CreateAssetMenu(menuName = "Zombie Rush/Perimeter Config", fileName = "PerimeterConfig")]
    public class PerimeterConfig : ScriptableObject
    {
        [Header("Size")]
        [Tooltip("Half the wall square's side, metres from the base (146 = the inner kerb of the second street ring).")]
        public float halfSize = 146f;
        [Tooltip("The fight zone's full size (ZoneManager.maxRadius).")]
        public float zoneMaxRadius = 145f;

        [Header("Wall")]
        [Tooltip("Things whose bounds reach this close to the wall line are cleared out of its way.")]
        public float clearBand = 2.5f;
        [Tooltip("Small props further than this outside the wall are deleted (unreachable).")]
        public float pruneBeyond = 25f;

        [Header("Towers")]
        [Tooltip("Towers along each side as shares of the side (corners always get one).")]
        public float[] towerShares = { 0.25f, 0.75f };
        [Tooltip("How far inside the wall line a tower stands.")]
        public float towerInset = 3.6f;
        [Tooltip("Searchlight on the roof: height above the tower's base, tilt up (degrees), sweep arc and speed.")]
        public float lightHeight = 11.6f;
        public float lightTilt = 32f;
        public float sweepArc = 55f;
        public float sweepSpeed = 0.05f;
        [Tooltip("Searchlight shaft length (metres) and brightness.")]
        public float beamLength = 70f;
        [Tooltip("Searchlight shaft width scale (the model's cone is 0.08 m at the lamp, 0.3 m across at 1 m).")]
        public float beamWidth = 22f;
        public float beamIntensity = 0.55f;
        public Color beamColor = new Color(1f, 0.9f, 0.78f, 1f);
        [Tooltip("The base compound's towers: searchlight tilt (negative = down at the yard) and shaft length.")]
        public float baseLightTilt = -24f;
        public float baseBeamLength = 30f;

        [Header("Barricades")]
        [Tooltip("Checkpoint where a street meets the wall: how far inside the wall it sits.")]
        public float checkpointInset = 10f;
        [Tooltip("Clutter along the inside streets: spacing along the road and how far from its middle.")]
        public float clutterSpacing = 22f;
        public float clutterFromCentre = 4.2f;
        [Range(0f, 1f)] public float clutterChance = 0.7f;
        [Tooltip("No clutter this close to the base (metres).")]
        public float keepClearOfBase = 60f;
        public int seed = 7;
    }
}
