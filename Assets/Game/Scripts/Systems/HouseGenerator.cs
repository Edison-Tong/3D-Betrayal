using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Seed-based procedural house generator. Starts from a start-room prefab and grows
/// outward by snapping room "connectors" (doorway markers) together on a fixed grid.
///
/// Deterministic: the same seed + same room list always produces the identical house
/// (essential for networked multiplayer later — server sends the seed, every client
/// rebuilds the same layout).
///
/// Right-click the component in the Inspector for: Generate, Generate New Seed,
/// Auto-Populate Rooms From Folder.
/// </summary>
public class HouseGenerator : MonoBehaviour
{
    [Header("Seed")]
    [SerializeField] private int seed = 12345;
    [SerializeField] private bool randomizeSeedOnPlay = false;

    [Header("Generation")]
    [Tooltip("Room counts for each floor of the house.")]
    [SerializeField] private FloorCounts roomsPerFloor = new FloorCounts();
    [Tooltip("How far an upper floor may spill beyond the floor below it. 0 = every upstairs room must sit fully within the footprint below; 1 = upper floors may float freely.")]
    [Range(0f, 1f)]
    [SerializeField] private float overhang = 0f;
    [Tooltip("After the house is built, adjacent back-to-back doorways are opened into passages with this probability (0 = tree-like, 1 = maximal loops / multiple paths).")]
    [Range(0f, 1f)]
    [SerializeField] private float loopChance = 0.5f;
    [Tooltip("How often single-door dead-end rooms are allowed while growing (0 = avoid them, 1 = unbiased). Low values yield more connected, multi-door layouts.")]
    [Range(0f, 1f)]
    [SerializeField] private float deadEndChance = 0.15f;
    [Tooltip("Chance to carve a brand-new doorway through the solid wall between two adjacent rooms that aren't already connected. Strongest anti-dead-end lever (0 = never, 1 = connect every neighbour).")]
    [Range(0f, 1f)]
    [SerializeField] private float extraDoorChance = 0.4f;
    [Tooltip("Keep every room behind the main-entrance wall — no room may spawn further out than the front-door wall line (the house presents a flat front with a clear yard).")]
    [SerializeField] private bool keepRoomsBehindEntrance = true;
    [Tooltip("How tightly rooms cluster around the house centre. 0 = organic/sprawling (random growth), 1 = compact blob (fills inward first, fewer long snakey routes).")]
    [Range(0f, 1f)]
    [SerializeField] private float compactness = 0.6f;
    [Tooltip("Optional per-floor colour multiplier so floors are easy to tell apart (e.g. floor 2 darker). Index matches roomsPerFloor; white = unchanged.")]
    [SerializeField] private List<Color> floorTints = new List<Color> { Color.white, new Color(0.5f, 0.5f, 0.58f) };
    [SerializeField] private bool generateOnStart = true;

    [Header("Prefabs")]
    [SerializeField] private GameObject startRoomPrefab;
    [SerializeField] private List<GameObject> roomPrefabs = new List<GameObject>();
    [Tooltip("Wall used to cap doorways that end up leading nowhere.")]
    [SerializeField] private GameObject solidWallPrefab;
    [Tooltip("Doorway wall used when carving new doorways between adjacent rooms. Auto-filled from the kit.")]
    [SerializeField] private GameObject doorwayWallPrefab;

    [Header("Staircases")]
    [Tooltip("Each kit: a staircase room + the matching landing spawned directly above it on the next floor up. Auto-filled from Assets/Game/Prefabs/Special.")]
    [SerializeField] private List<StairKit> stairKits = new List<StairKit>();
    [Tooltip("Rooms per up-staircase. Max up-stairs on a floor = floor(roomCount / this), min 1. e.g. 15 -> a 50-room floor gets up to 3.")]
    [SerializeField] private int roomsPerUpStair = 15;
    [Tooltip("Chance a staircase comes up through a random larger room's floor (cut open + railed) instead of the fixed landing prefab. Adds variety; falls back to the landing if no big room fits.")]
    [Range(0f, 1f)]
    [SerializeField] private float punchThroughChance = 0.6f;

    [Header("Basement")]
    [Tooltip("Rooms per down-staircase (ground -> basement). Max = floor(groundRooms / this), min 1. e.g. 30 -> a 60-room ground floor gets up to 2.")]
    [SerializeField] private int roomsPerDownStair = 30;
    [Tooltip("Colour multiplier for the basement floor so it reads distinct (e.g. dim/warm).")]
    [SerializeField] private Color basementTint = new Color(0.38f, 0.34f, 0.3f);

    [Header("Items")]
    [Tooltip("Optional. If assigned, items are scattered after the house is built (using the same seed).")]
    [SerializeField] private ItemSpawner itemSpawner;

    [Header("Kit Spec")]
    [SerializeField] private float cellSize = 10f;
    [Tooltip("Vertical spacing between floors (should match the wall height).")]
    [SerializeField] private float floorHeight = 4f;
    [SerializeField] private float wallThickness = 0.2f;
    [SerializeField] private string connectorsGroup = "Connectors";
    [SerializeField] private string floorGroupPath = "Geometry/Floor";
    [Tooltip("Connectors whose name contains this are left open as the level entrance (never stitched or capped).")]
    [SerializeField] private string mainEntryTag = "MainEntry";

    private const string RootName = "GeneratedHouse";

    [System.Serializable]
    public class FloorCounts
    {
        [Tooltip("Rooms on the ground/main floor.")] public int mainFloor = 50;
        [Tooltip("Rooms on the upper floor (0 = no upstairs).")] public int level2 = 30;
        [Tooltip("Rooms in the basement (0 = no basement).")] public int basement = 30;
    }

    [System.Serializable]
    public class StairKit { public GameObject stairRoom; public GameObject landing; }

    private class StairLink { public GameObject landing; public Vector3 pos; public Quaternion rot; public List<Vector2Int> footprint; }

    private class ConnMeta { public Vector3 localPos; public Vector3 localDir; public bool mainEntry; }

    private class RoomMeta
    {
        public GameObject prefab;
        public List<Vector3> cellCenters = new List<Vector3>();
        public List<ConnMeta> connectors = new List<ConnMeta>();
    }

    private class OpenConn { public Vector3 worldPos; public Vector3 worldDir; } // worldDir points OUT of the room

    private System.Random rng;
    private readonly Dictionary<GameObject, RoomMeta> metaCache = new Dictionary<GameObject, RoomMeta>();
    private readonly HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
    private readonly Dictionary<Vector2Int, GameObject> cellOwner = new Dictionary<Vector2Int, GameObject>();
    private readonly List<OpenConn> frontier = new List<OpenConn>();
    private readonly List<OpenConn> leftover = new List<OpenConn>();
    private Transform root;
    private Transform currentFloorRoot;      // container for the floor currently being generated
    private HashSet<Vector2Int> belowCells;  // occupied cells of the floor below (support test)
    private int currentFloor;
    private int stairTargetThisFloor;        // up-staircases to place while growing this floor
    private List<StairLink> pendingLandings = new List<StairLink>(); // landings to place on the floor above

    // ground-floor data kept for the basement pass (basement stairs punch up into the ground floor)
    private Transform groundRoot;
    private HashSet<Vector2Int> groundCells;
    private int groundRoomCount;

    // Front-wall limit: rooms may not spawn beyond the main-entrance wall line.
    private bool entranceActive;
    private Vector2Int entranceStep;
    private int entranceFrontAlong;

    private void Start()
    {
        if (!generateOnStart) return;
        if (randomizeSeedOnPlay) seed = new System.Random().Next();
        Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (startRoomPrefab == null) { Debug.LogError("HouseGenerator: Start Room Prefab is not assigned."); return; }

        rng = new System.Random(seed);
        metaCache.Clear(); // rebuild room metadata each run so edited prefabs are picked up
        ClearRoot();

        root = new GameObject(RootName).transform;
        root.SetParent(transform, false);

        List<int> above = new List<int> { roomsPerFloor.mainFloor };
        if (roomsPerFloor.level2 > 0) above.Add(roomsPerFloor.level2);
        int floors = above.Count;
        HashSet<Vector2Int> below = null;
        pendingLandings = new List<StairLink>();
        int total = 0;

        for (int f = 0; f < floors; f++)
        {
            int count = above[f];
            if (count <= 0) { below = null; continue; }

            occupied.Clear();
            cellOwner.Clear();
            frontier.Clear();
            leftover.Clear();
            currentFloor = f;
            belowCells = below;
            // entranceActive is computed once on the ground floor (PlaceStart) and kept for all
            // floors, so upper floors also stay behind the front-door wall line.

            // Ground floor is "Floor_1"; a future basement would be "Floor_0".
            currentFloorRoot = new GameObject("Floor_" + (f + 1)).transform;
            currentFloorRoot.SetParent(root, false);
            currentFloorRoot.localPosition = new Vector3(0f, f * floorHeight, 0f);

            // landings requested by the floor below (above its staircases); start a fresh list for ours
            List<StairLink> landingsForThisFloor = pendingLandings;
            pendingLandings = new List<StairLink>();

            bool seeded = f == 0 ? PlaceStart() : SeedUpstairs(landingsForThisFloor);
            if (!seeded) { Debug.LogWarning($"HouseGenerator: floor {f + 1} could not be seeded; stopping."); break; }

            // up-staircases to place while growing — only if there's a floor above to reach
            int maxStairs = Mathf.Max(1, count / Mathf.Max(1, roomsPerUpStair));
            stairTargetThisFloor = (f < floors - 1 && stairKits.Count > 0) ? 1 + rng.Next(maxStairs) : 0;

            Grow(count);
            TintFloor(currentFloorRoot, f < floorTints.Count ? floorTints[f] : Color.white);
            below = new HashSet<Vector2Int>(occupied);
            total += occupied.Count;

            if (f == 0) { groundRoot = currentFloorRoot; groundCells = new HashSet<Vector2Int>(occupied); groundRoomCount = count; }
        }

        if (roomsPerFloor.basement > 0 && groundRoot != null && stairKits.Count > 0)
            GenerateBasement();

        if (itemSpawner != null) itemSpawner.Populate(rng, root);

        // Ceilings on while playing (enclosed house), off in the editor (readable top-down layout).
        SetCeilings(Application.isPlaying);

        Debug.Log($"HouseGenerator: seed {seed} -> {floors} floor(s), {total} cells placed.");
    }

    [ContextMenu("Generate New Seed")]
    public void GenerateNewSeed()
    {
        seed = new System.Random().Next();
        Generate();
    }

    private bool PlaceStart()
    {
        RoomMeta meta = BuildMeta(startRoomPrefab);
        GameObject inst = Spawn(startRoomPrefab, Vector3.zero, Quaternion.identity);

        List<Vector2Int> hubCells = new List<Vector2Int>();
        foreach (Vector3 cc in meta.cellCenters) { Vector2Int g = GridOf(cc); occupied.Add(g); cellOwner[g] = inst; hubCells.Add(g); }

        foreach (ConnMeta cm in meta.connectors)
        {
            if (cm.mainEntry) continue; // leave the grand entrance open
            frontier.Add(new OpenConn { worldPos = cm.localPos, worldDir = cm.localDir });
        }

        ComputeEntranceLimit(meta, hubCells);
        return true;
    }

    // Seed an upper floor above each staircase from the floor below. Each staircase either punches up
    // through a random larger room (cut open + railed, for variety) or uses its dedicated landing.
    private bool SeedUpstairs(List<StairLink> links)
    {
        bool any = false;
        foreach (StairLink link in links)
        {
            if (link.landing == null) continue;
            bool ok = false;
            if (rng.NextDouble() < punchThroughChance) ok = TryPunchThrough(link);
            if (!ok) ok = PlaceLandingRoom(link);
            if (ok) any = true;
        }
        return any;
    }

    // Register a floor-2 room above the staircase and wire its doorways into the frontier.
    private bool PlaceRoomAt(GameObject prefab, StairLink link, out GameObject inst, out List<Vector2Int> cells)
    {
        RoomMeta meta = BuildMeta(prefab);
        cells = new List<Vector2Int>(meta.cellCenters.Count);
        foreach (Vector3 cc in meta.cellCenters)
        {
            Vector2Int g = GridOf(link.pos + link.rot * cc);
            if (occupied.Contains(g)) { inst = null; cells = null; return false; }
            cells.Add(g);
        }
        inst = Spawn(prefab, link.pos, link.rot);
        foreach (Vector2Int g in cells) { occupied.Add(g); cellOwner[g] = inst; }
        for (int k = 0; k < meta.connectors.Count; k++)
        {
            ConnMeta oc = meta.connectors[k];
            if (oc.mainEntry) continue;
            frontier.Add(new OpenConn { worldPos = link.pos + link.rot * oc.localPos, worldDir = link.rot * oc.localDir });
        }
        return true;
    }

    // Place a random larger room above the staircase and cut its floor open (with a railing) where
    // the stairs come up, so you emerge into a variety of rooms rather than the fixed landing.
    private bool TryPunchThrough(StairLink link)
    {
        foreach (int ri in Shuffled(roomPrefabs.Count))
        {
            GameObject prefab = roomPrefabs[ri];
            RoomMeta meta = BuildMeta(prefab);
            if (meta.cellCenters.Count <= link.footprint.Count) continue; // must be bigger than the staircase

            // must cover the whole staircase footprint (so the opening lands inside it)
            HashSet<Vector2Int> roomCells = new HashSet<Vector2Int>();
            foreach (Vector3 cc in meta.cellCenters) roomCells.Add(GridOf(link.pos + link.rot * cc));
            bool covers = true;
            foreach (Vector2Int fc in link.footprint) if (!roomCells.Contains(fc)) { covers = false; break; }
            if (!covers) continue;

            if (!PlaceRoomAt(prefab, link, out GameObject inst, out _)) continue;
            CutStairwell(inst, link);
            return true;
        }
        return false;
    }

    // The dedicated landing prefab above the staircase (fallback when not punching through).
    private bool PlaceLandingRoom(StairLink link)
    {
        return PlaceRoomAt(link.landing, link, out _, out _);
    }

    // Disable the room's floor tiles over the staircase footprint and overlay the landing's opening
    // geometry (its slot floor + railing), so the stairs surface through a cut, railed hole.
    private void CutStairwell(GameObject roomInst, StairLink link)
    {
        HashSet<Vector2Int> fp = new HashSet<Vector2Int>(link.footprint);
        Transform fl = roomInst.transform.Find(floorGroupPath);
        if (fl != null)
        {
            List<Transform> tiles = new List<Transform>();
            foreach (Transform t in fl) tiles.Add(t);
            foreach (Transform t in tiles)
                if (fp.Contains(GridOf(t.position))) t.gameObject.SetActive(false);
        }

        GameObject slot = Spawn(link.landing, link.pos, link.rot);
        slot.name = "Stairwell_Slot";
        Transform geo = slot.transform.Find("Geometry");
        if (geo != null)
            foreach (Transform sub in geo)
                if (sub.name != "FloorVisual" && sub.name != "Rails") sub.gameObject.SetActive(false);
        Transform sc = slot.transform.Find("Connectors");
        if (sc != null) sc.gameObject.SetActive(false);
    }

    // Generate the basement (Floor_0) below the ground floor: seed a room within the ground footprint,
    // grow it, and let its staircases punch UP into the existing ground floor (holes + railings).
    private void GenerateBasement()
    {
        currentFloorRoot = new GameObject("Floor_0").transform;
        currentFloorRoot.SetParent(root, false);
        currentFloorRoot.localPosition = new Vector3(0f, -floorHeight, 0f);

        occupied.Clear();
        cellOwner.Clear();
        frontier.Clear();
        leftover.Clear();
        belowCells = groundCells;   // basement stays within the ground-floor footprint
        currentFloor = -1;

        if (!PlaceBasementSeed(groundCells)) { Debug.LogWarning("HouseGenerator: basement could not be seeded; skipping."); return; }

        stairTargetThisFloor = 1 + rng.Next(Mathf.Max(1, groundRoomCount / Mathf.Max(1, roomsPerDownStair)));
        pendingLandings = new List<StairLink>();

        Grow(roomsPerFloor.basement);

        foreach (StairLink link in pendingLandings) CutGroundHole(link, groundRoot);

        TintFloor(currentFloorRoot, basementTint);
    }

    // Place the basement's first room near the centre of the floor above, inside its footprint.
    private bool PlaceBasementSeed(HashSet<Vector2Int> aboveCells)
    {
        long sx = 0, sy = 0;
        foreach (Vector2Int c in aboveCells) { sx += c.x; sy += c.y; }
        Vector2Int ctr = new Vector2Int(Mathf.RoundToInt(sx / (float)aboveCells.Count), Mathf.RoundToInt(sy / (float)aboveCells.Count));
        Vector3 pos = new Vector3(ctr.x * cellSize, 0f, ctr.y * cellSize);

        foreach (int ri in Shuffled(roomPrefabs.Count))
        {
            GameObject prefab = roomPrefabs[ri];
            RoomMeta meta = BuildMeta(prefab);
            foreach (int r in new[] { 0, 90, 180, 270 })
            {
                Quaternion q = Quaternion.Euler(0f, r, 0f);
                List<Vector2Int> cells = new List<Vector2Int>(meta.cellCenters.Count);
                bool ok = true;
                foreach (Vector3 cc in meta.cellCenters)
                {
                    Vector2Int g = GridOf(pos + q * cc);
                    if (occupied.Contains(g) || !aboveCells.Contains(g) || BeyondFrontWall(g)) { ok = false; break; }
                    cells.Add(g);
                }
                if (!ok) continue;
                GameObject inst = Spawn(prefab, pos, q);
                foreach (Vector2Int g in cells) { occupied.Add(g); cellOwner[g] = inst; }
                for (int k = 0; k < meta.connectors.Count; k++)
                {
                    ConnMeta oc = meta.connectors[k];
                    if (oc.mainEntry) continue;
                    frontier.Add(new OpenConn { worldPos = pos + q * oc.localPos, worldDir = q * oc.localDir });
                }
                return true;
            }
        }
        return false;
    }

    // Cut the floor above a basement staircase open (disable its floor tiles + overlay the slot floor &
    // railing on that floor), so you can descend from the floor above into this basement level.
    private void CutGroundHole(StairLink link, Transform aboveRoot)
    {
        if (aboveRoot == null) return;
        HashSet<Vector2Int> fp = new HashSet<Vector2Int>(link.footprint);
        List<Transform> tiles = new List<Transform>();
        foreach (Transform t in aboveRoot.GetComponentsInChildren<Transform>())
            if (t.name == "Floor_Tile" && Mathf.Approximately(t.localScale.x, 1f) && fp.Contains(GridOf(t.position))) tiles.Add(t);
        foreach (Transform t in tiles) t.gameObject.SetActive(false);

        GameObject slot = SpawnUnder(link.landing, link.pos, link.rot, aboveRoot);
        slot.name = "Stairwell_Slot";
        Transform geo = slot.transform.Find("Geometry");
        if (geo != null)
            foreach (Transform sub in geo)
                if (sub.name != "FloorVisual" && sub.name != "Rails") sub.gameObject.SetActive(false);
        Transform sc = slot.transform.Find("Connectors");
        if (sc != null) sc.gameObject.SetActive(false);
    }

    // Enable/disable ceilings across the house. When on, a ceiling tile is hidden if a floor sits
    // directly above it (the floor above is that room's ceiling) — so the two never poke through
    // each other; only the top of each stack keeps its ceiling as a roof.
    private void SetCeilings(bool on)
    {
        if (root == null) return;

        if (!on)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Ceiling") t.gameObject.SetActive(false);
            return;
        }

        // which cells have a floor, per level (level = round(container Y / floorHeight))
        Dictionary<int, HashSet<Vector2Int>> floorCells = new Dictionary<int, HashSet<Vector2Int>>();
        foreach (Transform fc in root)
        {
            if (!fc.name.StartsWith("Floor_")) continue;
            int level = Mathf.RoundToInt(fc.localPosition.y / floorHeight);
            if (!floorCells.TryGetValue(level, out HashSet<Vector2Int> set)) { set = new HashSet<Vector2Int>(); floorCells[level] = set; }
            foreach (Transform t in fc.GetComponentsInChildren<Transform>(true))
                if (t.name == "Floor_Tile" && t.gameObject.activeInHierarchy)
                    set.Add(new Vector2Int(Mathf.RoundToInt(t.position.x / cellSize), Mathf.RoundToInt(t.position.z / cellSize)));
        }

        foreach (Transform fc in root)
        {
            if (!fc.name.StartsWith("Floor_")) continue;
            int level = Mathf.RoundToInt(fc.localPosition.y / floorHeight);
            floorCells.TryGetValue(level + 1, out HashSet<Vector2Int> above);
            foreach (Transform grp in fc.GetComponentsInChildren<Transform>(true))
            {
                if (grp.name != "Ceiling") continue;
                grp.gameObject.SetActive(true);
                foreach (Transform tile in grp)
                {
                    Vector2Int c = new Vector2Int(Mathf.RoundToInt(tile.position.x / cellSize), Mathf.RoundToInt(tile.position.z / cellSize));
                    tile.gameObject.SetActive(above == null || !above.Contains(c)); // keep only where nothing is above (roof)
                }
            }
        }
    }

    // Tint every renderer on a floor by a colour multiplier (via MaterialPropertyBlock, so the
    // shared kit materials aren't touched) — makes floors easy to tell apart.
    private void TintFloor(Transform floorRoot, Color tint)
    {
        if (floorRoot == null || tint == Color.white) return;
        // One tinted material instance per source material (assigned as sharedMaterial so it persists
        // in the saved scene, unlike a MaterialPropertyBlock).
        Dictionary<Material, Material> cache = new Dictionary<Material, Material>();
        foreach (Renderer rend in floorRoot.GetComponentsInChildren<Renderer>())
        {
            Material orig = rend.sharedMaterial;
            if (orig == null) continue;
            if (!cache.TryGetValue(orig, out Material tinted))
            {
                tinted = new Material(orig);
                Color baseC = orig.HasProperty("_BaseColor") ? orig.GetColor("_BaseColor") : orig.color;
                Color c = baseC * tint; c.a = 1f;
                if (tinted.HasProperty("_BaseColor")) tinted.SetColor("_BaseColor", c);
                tinted.color = c;
                cache[orig] = tinted;
            }
            rend.sharedMaterial = tinted;
        }
    }

    // Compute the front-wall limit line: the furthest hub row in the entrance direction. Rooms may
    // not spawn beyond it, so the whole house stays behind the main-entrance wall.
    private void ComputeEntranceLimit(RoomMeta meta, List<Vector2Int> hubCells)
    {
        entranceActive = false;
        if (!keepRoomsBehindEntrance) return;

        bool haveDir = false;
        Vector2Int step = Vector2Int.zero;
        foreach (ConnMeta cm in meta.connectors)
        {
            if (!cm.mainEntry) continue;
            step = new Vector2Int(Mathf.RoundToInt(cm.localDir.x), Mathf.RoundToInt(cm.localDir.z));
            haveDir = true;
            break;
        }
        if (!haveDir || step == Vector2Int.zero) return;

        int maxAlong = int.MinValue;
        foreach (Vector2Int c in hubCells)
        {
            int a = c.x * step.x + c.y * step.y;
            if (a > maxAlong) maxAlong = a;
        }

        entranceStep = step;
        entranceFrontAlong = maxAlong;
        entranceActive = true;
    }

    // True if the cell lies beyond the front-door wall line (outside, in the entrance direction).
    private bool BeyondFrontWall(Vector2Int c)
    {
        if (!entranceActive) return false;
        int along = c.x * entranceStep.x + c.y * entranceStep.y;
        return along > entranceFrontAlong;
    }

    private void Grow(int count)
    {
        int placed = 1; // the seed room (hub or landing)
        int stairsPlaced = 0;
        int safety = 0;
        while (placed < count && frontier.Count > 0 && safety < 100000)
        {
            safety++;
            int fi = PickFrontierIndex();
            OpenConn open = frontier[fi];
            frontier.RemoveAt(fi);

            // spread up-staircases across the floor's growth via evenly-spaced milestones
            bool wantStair = stairsPlaced < stairTargetThisFloor
                && placed >= (count * (stairsPlaced + 1)) / (stairTargetThisFloor + 1);

            List<OpenConn> newOpens = null;
            bool ok = false;
            if (wantStair && TryAttachStair(open, out newOpens)) { ok = true; stairsPlaced++; }
            if (!ok) ok = TryAttach(open, out newOpens);

            if (ok) { frontier.AddRange(newOpens); placed++; }
            else leftover.Add(open); // nothing grew here; resolve it in the stitch pass
        }

        // Everything still open after growth becomes a stitch candidate too.
        leftover.AddRange(frontier);
        frontier.Clear();

        // Guarantee the staircase target (min 1): try any still-open doorway.
        for (int i = leftover.Count - 1; i >= 0 && stairsPlaced < stairTargetThisFloor; i--)
        {
            if (TryAttachStair(leftover[i], out List<OpenConn> no))
            {
                leftover.RemoveAt(i);
                leftover.AddRange(no);
                stairsPlaced++;
            }
        }

        StitchLoops(leftover);
        leftover.Clear();

        PunchDoorways();
    }

    // Carve brand-new doorways through solid walls between adjacent rooms that aren't already
    // connected. This lifts the connectivity ceiling set by how the room prefabs were authored:
    // any two neighbours can be joined, so dead ends become rare and loops plentiful.
    private void PunchDoorways()
    {
        if (extraDoorChance <= 0f || currentFloorRoot == null) return;

        // Bucket this floor's walls by their grid-edge key (rounded floor-local XZ), so we can find
        // the walls on any shared edge. Adjacent rooms' walls (offset +/-WALL_T/2) round equal.
        Dictionary<Vector2Int, List<Transform>> byEdge = new Dictionary<Vector2Int, List<Transform>>();
        foreach (Transform t in currentFloorRoot.GetComponentsInChildren<Transform>())
        {
            if (!t.name.Contains("Wall")) continue;
            Vector3 lp = currentFloorRoot.InverseTransformPoint(t.position);
            Vector2Int key = new Vector2Int(Mathf.RoundToInt(lp.x), Mathf.RoundToInt(lp.z));
            if (!byEdge.TryGetValue(key, out List<Transform> list)) { list = new List<Transform>(); byEdge[key] = list; }
            list.Add(t);
        }

        Vector2Int[] dirs = { new Vector2Int(1, 0), new Vector2Int(0, 1) }; // visit each shared edge once
        List<Vector2Int> cells = new List<Vector2Int>(occupied);
        foreach (Vector2Int a in cells)
        {
            cellOwner.TryGetValue(a, out GameObject roomA);
            foreach (Vector2Int d in dirs)
            {
                Vector2Int b = a + d;
                if (!occupied.Contains(b)) continue;
                cellOwner.TryGetValue(b, out GameObject roomB);
                if (roomA == null || roomB == null) continue;  // reserved shaft / non-room cell
                if (roomA == roomB) continue;                  // same room -> no dividing wall

                Vector3 m = new Vector3((a.x + b.x) * 0.5f * cellSize, 0f, (a.y + b.y) * 0.5f * cellSize);
                Vector2Int key = new Vector2Int(Mathf.RoundToInt(m.x), Mathf.RoundToInt(m.z));
                if (!byEdge.TryGetValue(key, out List<Transform> here) || here.Count == 0) continue;

                bool hasCap = false, hasDoorway = false;
                foreach (Transform w in here)
                {
                    if (!w.gameObject.activeSelf) continue;
                    if (w.name.Contains("Doorway")) hasDoorway = true;
                    if (w.name.Contains("Cap")) hasCap = true;
                }
                if (hasDoorway && !hasCap) continue;              // already an open passage here
                if (rng.NextDouble() >= extraDoorChance) continue;

                // Carve: drop the solid/cap blockers and make sure a doorway frame is present.
                foreach (Transform w in here)
                    if (w.name.Contains("Solid") || w.name.Contains("Cap")) w.gameObject.SetActive(false);

                if (!hasDoorway && doorwayWallPrefab != null)
                {
                    float yaw = d.x != 0 ? 90f : 0f;
                    GameObject dw = Spawn(doorwayWallPrefab, new Vector3(m.x, 0f, m.z), Quaternion.Euler(0f, yaw, 0f));
                    dw.name = "Punched_Doorway";
                }
            }
        }
    }

    // Connectivity pass: back-to-back doorways from two different rooms are opened into
    // passages (loops / extra paths) with probability loopChance; every other open doorway
    // is sealed, so there are never holes to the void.
    private void StitchLoops(List<OpenConn> conns)
    {
        bool[] resolved = new bool[conns.Count];
        for (int i = 0; i < conns.Count; i++)
        {
            if (resolved[i]) continue;
            resolved[i] = true;
            OpenConn a = conns[i];

            int partner = -1;
            for (int j = i + 1; j < conns.Count; j++)
            {
                if (resolved[j]) continue;
                OpenConn b = conns[j];
                if ((a.worldPos - b.worldPos).sqrMagnitude < 0.01f && Vector3.Dot(a.worldDir, b.worldDir) < -0.9f)
                {
                    partner = j;
                    break;
                }
            }

            if (partner < 0)
            {
                CapConnector(a); // faces the void or a neighbour's solid wall -> seal
                continue;
            }

            resolved[partner] = true;
            if (rng.NextDouble() >= loopChance)
            {
                CapConnector(a);              // leave a wall between the two rooms
                CapConnector(conns[partner]);
            }
            // else: leave both open -> an extra passage between the rooms (loop)
        }
    }

    // Choose which open doorway to grow from. Higher compactness biases toward the doorway
    // nearest the current house centre, so growth fills inward instead of snaking outward.
    private int PickFrontierIndex()
    {
        if (compactness <= 0f || frontier.Count <= 1) return rng.Next(frontier.Count);

        Vector3 center = OccupiedCentroid();
        int samples = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(2f, 12f, compactness)), 2, frontier.Count);
        int best = rng.Next(frontier.Count);
        float bestSq = SqrPlanar(frontier[best].worldPos - center);
        for (int s = 1; s < samples; s++)
        {
            int idx = rng.Next(frontier.Count);
            float d = SqrPlanar(frontier[idx].worldPos - center);
            if (d < bestSq) { bestSq = d; best = idx; }
        }
        return best;
    }

    private Vector3 OccupiedCentroid()
    {
        if (occupied.Count == 0) return Vector3.zero;
        float sx = 0f, sz = 0f;
        foreach (Vector2Int c in occupied) { sx += c.x; sz += c.y; }
        return new Vector3(sx / occupied.Count * cellSize, 0f, sz / occupied.Count * cellSize);
    }

    private static float SqrPlanar(Vector3 v) { v.y = 0f; return v.x * v.x + v.z * v.z; }

    private bool TryAttach(OpenConn open, out List<OpenConn> newOpens)
    {
        newOpens = new List<OpenConn>();
        Vector3 targetDir = -open.worldDir; // the candidate's connector must face this way

        foreach (int ri in Shuffled(roomPrefabs.Count))
        {
            GameObject prefab = roomPrefabs[ri];
            RoomMeta meta = BuildMeta(prefab);

            // Bias away from single-door dead-end rooms so the layout stays connected.
            int doorCount = 0;
            foreach (ConnMeta c in meta.connectors) if (!c.mainEntry) doorCount++;
            if (doorCount <= 1 && rng.NextDouble() >= deadEndChance) continue;

            foreach (int ci in Shuffled(meta.connectors.Count))
            {
                ConnMeta cm = meta.connectors[ci];
                if (cm.mainEntry) continue;

                float yaw = Mathf.Round((Yaw(targetDir) - Yaw(cm.localDir)) / 90f) * 90f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 roomPos = open.worldPos - q * cm.localPos;

                // Overlap test against already-occupied cells.
                bool ok = true;
                List<Vector2Int> cells = new List<Vector2Int>(meta.cellCenters.Count);
                foreach (Vector3 cc in meta.cellCenters)
                {
                    Vector2Int g = GridOf(roomPos + q * cc);
                    if (occupied.Contains(g) || BeyondFrontWall(g)) { ok = false; break; }
                    cells.Add(g);
                }
                if (!ok) continue;

                // Upper floors: require enough support from the floor below (overhang tolerance).
                if (belowCells != null)
                {
                    int supported = 0;
                    foreach (Vector2Int g in cells) if (belowCells.Contains(g)) supported++;
                    if (supported < Mathf.CeilToInt(cells.Count * (1f - overhang))) continue;
                }

                // Commit.
                GameObject inst = Spawn(prefab, roomPos, q);
                foreach (Vector2Int g in cells) { occupied.Add(g); cellOwner[g] = inst; }

                for (int k = 0; k < meta.connectors.Count; k++)
                {
                    if (k == ci) continue;
                    ConnMeta oc = meta.connectors[k];
                    if (oc.mainEntry) continue;
                    newOpens.Add(new OpenConn { worldPos = roomPos + q * oc.localPos, worldDir = q * oc.localDir });
                }
                return true;
            }
        }
        return false;
    }

    // Like TryAttach but places a staircase room from the stair-kit pool, and records the matching
    // landing to be spawned directly above it on the next floor up.
    private bool TryAttachStair(OpenConn open, out List<OpenConn> newOpens)
    {
        newOpens = new List<OpenConn>();
        if (stairKits.Count == 0) return false;
        Vector3 targetDir = -open.worldDir;

        foreach (int ki in Shuffled(stairKits.Count))
        {
            StairKit kit = stairKits[ki];
            if (kit.stairRoom == null) continue;
            RoomMeta meta = BuildMeta(kit.stairRoom);

            foreach (int ci in Shuffled(meta.connectors.Count))
            {
                ConnMeta cm = meta.connectors[ci];
                if (cm.mainEntry) continue;

                float yaw = Mathf.Round((Yaw(targetDir) - Yaw(cm.localDir)) / 90f) * 90f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 roomPos = open.worldPos - q * cm.localPos;

                bool ok = true;
                List<Vector2Int> cells = new List<Vector2Int>(meta.cellCenters.Count);
                foreach (Vector3 cc in meta.cellCenters)
                {
                    Vector2Int g = GridOf(roomPos + q * cc);
                    if (occupied.Contains(g) || BeyondFrontWall(g)) { ok = false; break; }
                    cells.Add(g);
                }
                if (!ok) continue;

                if (belowCells != null)
                {
                    int supported = 0;
                    foreach (Vector2Int g in cells) if (belowCells.Contains(g)) supported++;
                    if (supported < Mathf.CeilToInt(cells.Count * (1f - overhang))) continue;
                }

                GameObject inst = Spawn(kit.stairRoom, roomPos, q);
                foreach (Vector2Int g in cells) { occupied.Add(g); cellOwner[g] = inst; }
                for (int k = 0; k < meta.connectors.Count; k++)
                {
                    if (k == ci) continue;
                    ConnMeta oc = meta.connectors[k];
                    if (oc.mainEntry) continue;
                    newOpens.Add(new OpenConn { worldPos = roomPos + q * oc.localPos, worldDir = q * oc.localDir });
                }

                // remember to build the upstairs above this staircase on the next floor up
                pendingLandings.Add(new StairLink { landing = kit.landing, pos = roomPos, rot = q, footprint = new List<Vector2Int>(cells) });
                return true;
            }
        }
        return false;
    }

    private void CapConnector(OpenConn open)
    {
        if (solidWallPrefab == null) return;
        Vector3 inward = -open.worldDir;
        Vector3 pos = open.worldPos + inward * (wallThickness * 0.5f);
        bool zAxis = Mathf.Abs(open.worldDir.z) > Mathf.Abs(open.worldDir.x);
        float wallYaw = zAxis ? 0f : 90f;
        GameObject go = Spawn(solidWallPrefab, pos, Quaternion.Euler(0f, wallYaw, 0f));
        go.name = "Cap_Wall";
    }

    private RoomMeta BuildMeta(GameObject prefab)
    {
        if (metaCache.TryGetValue(prefab, out RoomMeta cached)) return cached;

        RoomMeta m = new RoomMeta { prefab = prefab };
        GameObject temp = Instantiate(prefab);
        temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Transform t = temp.transform;

        Transform floor = t.Find(floorGroupPath);
        if (floor != null)
            foreach (Transform ft in floor) m.cellCenters.Add(t.InverseTransformPoint(ft.position));

        Transform conns = t.Find(connectorsGroup);
        if (conns != null)
        {
            foreach (Transform c in conns)
            {
                Vector3 dir = t.InverseTransformDirection(c.forward);
                dir.y = 0f;
                m.connectors.Add(new ConnMeta
                {
                    localPos = t.InverseTransformPoint(c.position),
                    localDir = dir.normalized,
                    mainEntry = c.name.Contains(mainEntryTag)
                });
            }
        }

        if (Application.isPlaying) Destroy(temp); else DestroyImmediate(temp);
        metaCache[prefab] = m;
        return m;
    }

    // pos/rot are floor-local; the floor container carries the per-floor Y offset.
    private GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        return SpawnUnder(prefab, pos, rot, currentFloorRoot != null ? currentFloorRoot : root);
    }

    private GameObject SpawnUnder(GameObject prefab, Vector3 pos, Quaternion rot, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            GameObject e = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            e.transform.localPosition = pos;
            e.transform.localRotation = rot;
            return e;
        }
#endif
        GameObject r = Instantiate(prefab, parent);
        r.transform.localPosition = pos;
        r.transform.localRotation = rot;
        return r;
    }

    private void ClearRoot()
    {
        Transform existing = transform.Find(RootName);
        if (existing == null) return;
        if (Application.isPlaying) Destroy(existing.gameObject); else DestroyImmediate(existing.gameObject);
    }

    private Vector2Int GridOf(Vector3 world)
    {
        return new Vector2Int(Mathf.RoundToInt(world.x / cellSize), Mathf.RoundToInt(world.z / cellSize));
    }

    // Yaw of an axis-aligned direction in degrees: +Z=0, +X=90, -Z=180, -X=270.
    private static float Yaw(Vector3 d)
    {
        d.y = 0f;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    // Deterministic Fisher-Yates index order using the seeded rng.
    private int[] Shuffled(int n)
    {
        int[] a = new int[n];
        for (int i = 0; i < n; i++) a[i] = i;
        for (int i = n - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Populate Rooms From Folder")]
    public void AutoPopulateRooms()
    {
        roomPrefabs.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Prefabs/Rooms" });
        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) continue;
            if (go.name == "Room_Start_Hub") { startRoomPrefab = go; continue; }
            roomPrefabs.Add(go);
        }
        if (solidWallPrefab == null)
            solidWallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Kit/Wall_Solid.prefab");
        if (doorwayWallPrefab == null)
            doorwayWallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Kit/Wall_Doorway.prefab");

        stairKits.Clear();
        GameObject sw = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Special/Room_Stair_Wall.prefab");
        GameObject lw = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Special/Room_Landing_Wall.prefab");
        if (sw != null && lw != null) stairKits.Add(new StairKit { stairRoom = sw, landing = lw });

        EditorUtility.SetDirty(this);
        Debug.Log($"HouseGenerator: populated {roomPrefabs.Count} rooms + {stairKits.Count} stair kit(s).");
    }
#endif
}
