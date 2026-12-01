using UnityEngine;

namespace ZombieRush.Data
{
    /// The downtown street grid (Assets/Data/CityGridConfig.asset): street sizes (also written to
    /// Blender/road_kit_spec.json for Blender/build_road_kit.py, so the road pieces always fit), how far the grid
    /// reaches, how buildings line the blocks, and the street furniture. Used by Zombie Rush > Level > City Grid.
    [CreateAssetMenu(fileName = "CityGridConfig", menuName = "Zombie Rush/City Grid Config")]
    public class CityGridConfig : ScriptableObject
    {
        [Header("Streets (the road kit is built to these)")]
        [Tooltip("Metres from one crossing to the next. The fortress sits in the middle of the centre block.")]
        public float blockPitch = 104f;
        [Tooltip("Asphalt width, curb to curb, metres.")]
        public float roadWidth = 12f;
        [Tooltip("Sidewalk width each side, metres.")]
        public float sidewalkWidth = 4f;
        [Tooltip("Curb height, metres.")]
        public float curbHeight = 0.15f;
        [Tooltip("The asphalt sits this high over the terrain, metres (no flicker where they meet).")]
        public float asphaltLift = 0.03f;
        [Tooltip("Road paint sits this high over the asphalt, metres (enough that far streets don't flicker).")]
        public float paintLift = 0.015f;
        [Tooltip("Radius of the rounded curb at the crossing corners, metres.")]
        public float cornerRadius = 2.5f;
        [Tooltip("Metres per texture repeat: asphalt, sidewalk slabs, worn paint lines.")]
        public float asphaltTile = 12f, sidewalkTile = 4f, paintRepeat = 6f;
        [Tooltip("Centre line dash and gap, line width, edge line inset from the curb, metres.")]
        public float dash = 3f, dashGap = 6f, lineWidth = 0.15f, edgeLineInset = 0.6f;
        [Tooltip("Zebra crossing bar width, gap and length, metres.")]
        public float zebraBar = 0.5f, zebraGap = 0.55f, zebraLength = 3f;
        [Tooltip("Metres between storm drains along a curb.")]
        public float drainSpacing = 28f;
        [Tooltip("Road kit texture size, pixels.")]
        public int textureSize = 1024;

        [Header("Block ground (made with the road kit)")]
        [Tooltip("Block ground sits this high over the terrain, metres (under the sidewalk edge, over the grass).")]
        public float lotLift = 0.02f;
        [Tooltip("Metres per texture repeat: gravel and dirt lots, the concrete yard; and the yard's slab size.")]
        public float lotTile = 6f, concreteTile = 8f, slabSize = 4f;
        [Tooltip("Parking stall width and depth, metres; the yard's painted border inset from the sidewalk.")]
        public float stallWidth = 2.6f, stallDepth = 5.2f, yardBorder = 3f;
        [Tooltip("Share of city blocks whose ground is an old parking lot, and share that is dirt (the rest is gravel).")]
        [Range(0f, 1f)] public float parkingLotShare = 0.25f, dirtLotShare = 0.15f;

        [Header("Layout")]
        [Tooltip("Crossings within this distance of the fortress are laid (the city fades into the fog past the zone).")]
        public float cityRadius = 480f;
        [Tooltip("Gap between a building and the sidewalk, and between two buildings, metres.")]
        public float buildingSetback = 3f, buildingGap = 3f;
        [Tooltip("Footprints smaller than this (m2) are rubble, not buildings: they go to the ruined lots.")]
        public float minBuildingFootprint = 150f;
        [Tooltip("Blocks inside the zone kept as overgrown lots (plazas with a bonfire and trees) and as collapsed ruins.")]
        public int parkBlocks = 3, ruinBlocks = 3;
        [Tooltip("Blocks this many rings round the base hold no building taller than nearBaseMaxHeight (metres): the fortress " +
                 "is not dwarfed, the towers rise further out.")]
        public int nearBaseRings = 1;
        public float nearBaseMaxHeight = 70f;
        [Tooltip("Inside the zone, buildings taller than this (metres) are placed last: the tallest towers rise further out.")]
        public float tallInZone = 130f;
        [Tooltip("Share of city blocks that may hold one collapsed (ruined) building among the standing ones.")]
        [Range(0f, 1f)] public float ruinShare = 0.3f;
        [Tooltip("Buildings that don't fit in any block stand in a ring this far out, metres (a skyline in the fog).")]
        public Vector2 skylineRing = new Vector2(540f, 680f);
        [Tooltip("A roof unit (air conditioner, antenna) belongs to the building it stands on when it is within this many metres of its roof.")]
        public float rooftopReach = 4f;
        public int seed = 11;

        [Header("Street furniture")]
        [Tooltip("Metres between street lamps along each sidewalk (the two sides are staggered).")]
        public float lampSpacing = 34f;
        [Tooltip("Lamps stand this far from the curb, metres.")]
        public float lampFromCurb = 0.7f;
        [Tooltip("Share of lamps inside the zone that still work (with a light), and the most working lamps in all (lights cost on phones).")]
        [Range(0f, 1f)] public float lampsWorkingShare = 0.3f;
        public int maxWorkingLamps = 40;
        [Tooltip("Share of the working lamps that flicker.")]
        [Range(0f, 1f)] public float flickerShare = 0.3f;
        [Tooltip("Share of crossings with a (dead) traffic light on one corner.")]
        [Range(0f, 1f)] public float trafficLightShare = 0.35f;
        [Tooltip("Cars per street: parked along the curb and crashed across the lanes.")]
        public Vector2Int carsPerStreet = new Vector2Int(1, 4);
        [Range(0f, 1f)] public float crashedShare = 0.35f;
        [Tooltip("Share of streets with a wrecked bus, and of cars that are police cars.")]
        [Range(0f, 1f)] public float busShare = 0.06f, policeShare = 0.1f;
        [Tooltip("Parked cars sit this far from the curb, metres.")]
        public float parkedFromCurb = 1.3f;
        [Tooltip("No vehicles this close to the fortress centre, metres (the base streets stay open).")]
        public float vehicleClearOfBase = 70f;

        [Header("Dressing (Zombie Rush > Level > City Grid > Dress City, after the survival layout and city props)")]
        [Tooltip("Streets within this many rings of blocks round the base are dressed densely, the rest sparsely.")]
        public int denseRings = 2;
        [Tooltip("Metres between sidewalk items (hydrants, bins, benches...) on dense and on sparse streets.")]
        public float itemSpacingDense = 9f, itemSpacingSparse = 20f;
        [Tooltip("What each sidewalk slot gets (the rest stay empty): fire hydrant, trash bin, bench, newspaper box, trash bags, bus shelter.")]
        [Range(0f, 1f)] public float hydrantShare = 0.12f, binShare = 0.18f, benchShare = 0.1f, newsBoxShare = 0.08f, bagsShare = 0.16f, shelterShare = 0.04f;
        [Tooltip("Share of crossings with a street name sign, and with a stop sign.")]
        [Range(0f, 1f)] public float streetSignShare = 0.6f, stopSignShare = 0.3f;
        [Tooltip("Billboards standing in block courtyards inside the zone, facing a street.")]
        public int billboards = 8;
        [Tooltip("Share of streets with a row of power poles on one side, and the metres between poles.")]
        [Range(0f, 1f)] public float powerPoleShare = 0.3f;
        public float powerPoleSpacing = 40f;
        [Tooltip("Chain-link fences fill the gaps between buildings along the street, on blocks this many rings round the base " +
                 "(0: none), with this share of panels missing (zombies get through there).")]
        public int fenceRings = 1;
        [Range(0f, 1f)] public float fenceGapShare = 0.2f;
        [Tooltip("The base yard: a checkpoint (guard booth, boom barrier) where each street meets it, the HAVEN sign at the first one, " +
                 "a vehicle park and container stacks in the corners.")]
        public bool dressBase = true;
        [Tooltip("Gap kept round every dressed item, metres (so players and zombies can pass).")]
        public float dressGap = 0.6f;
    }
}
