using System.Collections.Generic;
using UnityEngine;

public class BlackLodgeMazeGenerator : MonoBehaviour
{
    private enum RoomKind { Empty, DeadEndSpawn, Lounge, PortalCorridor, ConnectingCorridor, TrapSycamore, PortalSquare }

    private class RoomDef
    {
        public string name;
        public int x, z, w, l;
        public RoomKind kind;

        public RoomDef(string name, int x, int z, int w, int l, RoomKind kind)
        {
            this.name = name;
            this.x = x;
            this.z = z;
            this.w = w;
            this.l = l;
            this.kind = kind;
        }

        public Vector3 CenterLocal(float cellSize)
        {
            return new Vector3((x + w * 0.5f) * cellSize, 0f, (z + l * 0.5f) * cellSize);
        }
    }

    [Header("Required Prefab & Floor Material")]
    [SerializeField] private GameObject redCurtainWallPrefab;
    [SerializeField] private Material chevronFloorMaterial;

    [Header("Optional Final Props (Auto-Placeholders if Empty)")]
    [SerializeField] private GameObject venusStatuePrefab;  // Venus de Milo (rectangle rooms / doorways)
    [SerializeField] private GameObject venusMediciPrefab;  // Venus de Medici (square lounge rooms)
    [SerializeField] private GameObject sycamoreTreePrefab;

    [Header("Lounge Furniture Prefabs (Auto-Placeholders if Empty)")]
    [SerializeField] private GameObject armchairPrefab;   // Drag PF_Armchair here
    [SerializeField] private GameObject floorLampPrefab;  // Drag PF_FloorLamp here
    [SerializeField] private GameObject saturnLampPrefab; // Drag PF_SaturnLamp here
    [SerializeField] private GameObject tablePrefab;      // Drag PF_Table here

    [Header("Lounge Furniture Alignment Tweaks")]
    [SerializeField] private float armchairRotationOffset = 0f; // Try 90 / -90 / 180 in Inspector
    [SerializeField] private float tableRotationOffset = 0f;
    [SerializeField] private float mediciRotationOffset = 0f;
    [SerializeField] private bool placeSaturnOnTable = true;

    [Header("Dimensions")]
    [SerializeField] private float cellSize = 2.38f;
    [SerializeField] private float floorElevation = 0.08f;

    [Header("Portal Playtest Toggle")]
    [SerializeField] private bool oneWayPortal = true;

    [Header("Chevron Floor Colors")]
    [SerializeField] private Color chevronLightColor = new Color32(237, 230, 214, 255);
    [SerializeField] private Color chevronDarkColor = new Color32(18, 16, 20, 255);
    [SerializeField] private int chevronStripesPerCell = 5;

    private Transform lodgeContainer;
    private Material whiteMat;
    private Material darkWoodMat;
    private Material portalMat;
    private Material treeMat;

    private readonly List<RoomDef> rooms = new List<RoomDef>();
    private readonly Dictionary<Vector2Int, RoomDef> cellOwner = new Dictionary<Vector2Int, RoomDef>();
    private readonly HashSet<string> allowedDoorPairs = new HashSet<string>();

    public Transform PlayerSpawnPoint { get; private set; }
    public Transform SourcePortal { get; private set; }
    public Transform TargetPortal { get; private set; }
    public bool OneWayPortal => oneWayPortal;

    private void Start()
    {
        if (redCurtainWallPrefab == null)
        {
            Debug.LogError("BlackLodgeMazeGenerator: Assign PF_RedCurtainWall in the Inspector!");
            return;
        }

        lodgeContainer = new GameObject("GeneratedBlackLodge").transform;
        lodgeContainer.SetParent(transform, false);

        InitPlaceholderMaterials();
        DefineLargerLabyrinth();
        BuildFloorsAndProps();
        BuildGuaranteedWallsAndDoors();
        BuildOverheadLight();
    }

    private void InitPlaceholderMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");

        whiteMat = new Material(lit) { color = new Color32(242, 240, 235, 255) };
        whiteMat.SetFloat("_Smoothness", 0.35f);

        darkWoodMat = new Material(lit) { color = new Color32(48, 32, 28, 255) };
        treeMat = new Material(lit) { color = new Color32(180, 175, 165, 255) };

        portalMat = new Material(lit) { color = new Color32(140, 90, 255, 255) };
        portalMat.EnableKeyword("_EMISSION");
        portalMat.SetColor("_EmissionColor", new Color(0.55f, 0.25f, 1f) * 2f);
    }

    private void DefineLargerLabyrinth()
    {
        rooms.Clear();
        cellOwner.Clear();
        allowedDoorPairs.Clear();

        // 14 non-overlapping rooms on an integer cell grid (1 cell = 2.38m)
        var r1  = AddRoom("DeadEndCorridor_Spawn",   0,  0, 2, 4, RoomKind.DeadEndSpawn);
        var r2  = AddRoom("SquareConnecting_1",      2,  0, 4, 4, RoomKind.Lounge);
        var r3  = AddRoom("PortalCorridor_1",        2, -2, 4, 2, RoomKind.PortalCorridor);
        var r4  = AddRoom("ConnectingCorridor_1",    6,  0, 2, 5, RoomKind.ConnectingCorridor);
        var r5  = AddRoom("TrapSquare_Sycamore_1",   8,  1, 4, 4, RoomKind.TrapSycamore);
        var r6  = AddRoom("ConnectingCorridor_2",    8, -1, 4, 2, RoomKind.ConnectingCorridor);
        var r7  = AddRoom("ConnectingCorridor_3",   12,  1, 2, 5, RoomKind.ConnectingCorridor);
        var r8  = AddRoom("SquarePortal_Target",    14,  2, 4, 4, RoomKind.PortalSquare);

        // Expansion wings for a larger, looping Black Lodge
        var r9  = AddRoom("NorthGallery_1",          3,  5, 5, 2, RoomKind.ConnectingCorridor);
        var r10 = AddRoom("NorthWest_Hub",          -1,  5, 4, 4, RoomKind.Lounge);
        var r11 = AddRoom("NorthDeadEnd_Milo",       0,  9, 2, 3, RoomKind.ConnectingCorridor);
        var r12 = AddRoom("SouthWing_Corridor",      9, -5, 2, 4, RoomKind.ConnectingCorridor);
        var r13 = AddRoom("SouthEast_Lounge",       11, -6, 4, 4, RoomKind.Lounge);
        var r14 = AddRoom("EastLower_Corridor",     12, -2, 2, 3, RoomKind.ConnectingCorridor);

        // Register room connections (a door is ONLY ever carved on a shared seam between these pairs)
        Connect(r1, r2);   // Spawn corridor -> Square Connecting Room
        Connect(r2, r3);   // Square Connecting Room -> Source Portal Corridor
        Connect(r2, r4);   // Square Connecting Room -> Connecting Corridor 1
        Connect(r4, r5);   // Connecting Corridor 1 -> Sycamore Trap Room
        Connect(r4, r9);   // Connecting Corridor 1 -> North Gallery
        Connect(r9, r10);  // North Gallery -> North West Hub
        Connect(r10, r11); // North West Hub -> North Dead End
        Connect(r5, r6);   // Sycamore Trap Room -> Connecting Corridor 2
        Connect(r5, r7);   // Sycamore Trap Room -> Connecting Corridor 3
        Connect(r7, r8);   // Connecting Corridor 3 -> Target Portal Square
        Connect(r6, r12);  // Connecting Corridor 2 -> South Wing Corridor
        Connect(r12, r13); // South Wing Corridor -> South East Lounge
        Connect(r13, r14); // South East Lounge -> East Lower Corridor
        Connect(r14, r7);  // East Lower Corridor -> Connecting Corridor 3 (creates a full loop!)
    }

    private RoomDef AddRoom(string name, int x, int z, int w, int l, RoomKind kind)
    {
        var r = new RoomDef(name, x, z, w, l, kind);
        rooms.Add(r);

        for (int cx = x; cx < x + w; cx++)
        {
            for (int cz = z; cz < z + l; cz++)
            {
                var key = new Vector2Int(cx, cz);
                if (cellOwner.ContainsKey(key))
                    Debug.LogError($"Room overlap detected at cell {key} between {cellOwner[key].name} and {name}!");
                cellOwner[key] = r;
            }
        }
        return r;
    }

    private void Connect(RoomDef a, RoomDef b)
    {
        allowedDoorPairs.Add(PairKey(a.name, b.name));
    }

    private static string PairKey(string a, string b)
    {
        return string.CompareOrdinal(a, b) < 0 ? $"{a}|{b}" : $"{b}|{a}";
    }

    private void BuildFloorsAndProps()
    {
        foreach (var r in rooms)
        {
            GameObject roomObj = new GameObject(r.name);
            roomObj.transform.SetParent(lodgeContainer, false);
            Vector3 center = r.CenterLocal(cellSize);
            roomObj.transform.position = new Vector3(center.x, floorElevation, center.z);

            // Chevron Floor Slab
            float wWorld = r.w * cellSize;
            float lWorld = r.l * cellSize;
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(roomObj.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            floor.transform.localScale = new Vector3(wWorld, 0.2f, lWorld);

            Texture2D tex = GenerateZigzagChevronTexture(512);
            MeshRenderer mr = floor.GetComponent<MeshRenderer>();
            if (chevronFloorMaterial != null)
            {
                Material mat = new Material(chevronFloorMaterial);
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(r.w * 0.85f, r.l * 0.85f));
                mr.sharedMaterial = mat;
            }
            else
            {
                mr.material.SetTexture("_BaseMap", tex);
            }

            // Room-specific landmarks & markers
            switch (r.kind)
            {
                case RoomKind.DeadEndSpawn:
                    PlayerSpawnPoint = CreateMarker("PlayerSpawnPoint", roomObj.transform, new Vector3(0f, 0.5f, -1.5f));
                    break;
                case RoomKind.Lounge:
                    SpawnLoungeFurniture(roomObj);
                    break;
                case RoomKind.PortalCorridor:
                    SourcePortal = SpawnPortal("Portal_Source", roomObj, new Vector3(2.2f, 0f, 0f));
                    break;
                case RoomKind.PortalSquare:
                    SpawnLoungeFurniture(roomObj);
                    TargetPortal = SpawnPortal("Portal_Target", roomObj, new Vector3(1.8f, 0f, -1.8f));
                    break;
                case RoomKind.TrapSycamore:
                    SpawnSycamoreTree(roomObj, Vector3.zero);
                    break;
            }
        }
    }

    private void BuildGuaranteedWallsAndDoors()
    {
        var openedPairs = new HashSet<string>();

        foreach (var kvp in cellOwner)
        {
            Vector2Int cell = kvp.Key;
            RoomDef roomA = kvp.Value;

            CheckSeam(cell, roomA, Vector2Int.up,    isVerticalSeam: false, openedPairs);
            CheckSeam(cell, roomA, Vector2Int.right, isVerticalSeam: true,  openedPairs);
            CheckOuterBoundaryOnly(cell, Vector2Int.down, isVerticalSeam: false);
            CheckOuterBoundaryOnly(cell, Vector2Int.left, isVerticalSeam: true);
        }
    }

    private void CheckOuterBoundaryOnly(Vector2Int cell, Vector2Int dir, bool isVerticalSeam)
    {
        if (!cellOwner.ContainsKey(cell + dir))
        {
            SpawnSeamWall(cell, dir, isVerticalSeam);
        }
    }

    private void CheckSeam(Vector2Int cell, RoomDef roomA, Vector2Int dir, bool isVerticalSeam, HashSet<string> openedPairs)
    {
        Vector2Int neighborCell = cell + dir;

        if (!cellOwner.TryGetValue(neighborCell, out RoomDef roomB))
        {
            SpawnSeamWall(cell, dir, isVerticalSeam);
            return;
        }

        if (roomA == roomB) return;

        string pair = PairKey(roomA.name, roomB.name);
        if (allowedDoorPairs.Contains(pair) && !openedPairs.Contains(pair))
        {
            openedPairs.Add(pair);

            Vector3 edgePos = EdgeWorldPosition(cell, dir);
            Vector3 statueOffset = isVerticalSeam ? new Vector3(-0.75f, 0f, 0.85f) : new Vector3(0.85f, 0f, -0.75f);
            SpawnMilo(edgePos + statueOffset);
            return;
        }

        SpawnSeamWall(cell, dir, isVerticalSeam);
    }

    private Vector3 EdgeWorldPosition(Vector2Int cell, Vector2Int dir)
    {
        float x = (cell.x + 0.5f + dir.x * 0.5f) * cellSize;
        float z = (cell.y + 0.5f + dir.y * 0.5f) * cellSize;
        return new Vector3(x, floorElevation, z);
    }

    private void SpawnSeamWall(Vector2Int cell, Vector2Int dir, bool isVerticalSeam)
    {
        Vector3 pos = EdgeWorldPosition(cell, dir);
        Quaternion rot = isVerticalSeam ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
        GameObject wall = Instantiate(redCurtainWallPrefab, lodgeContainer);
        wall.transform.position = pos;
        wall.transform.rotation = rot;
    }

    // Venus de Milo: doorway signifier for rectangular/connecting passages
    private void SpawnMilo(Vector3 worldPos)
    {
        if (venusStatuePrefab != null)
        {
            GameObject s = Instantiate(venusStatuePrefab, lodgeContainer);
            s.transform.position = worldPos;
            s.name = "VenusDeMilo_Signifier";
            return;
        }

        GameObject holder = new GameObject("VenusDeMilo_Placeholder");
        holder.transform.SetParent(lodgeContainer, false);
        holder.transform.position = worldPos;

        CreatePrimitive(PrimitiveType.Cube, "Pedestal", holder.transform, new Vector3(0, 0.45f, 0), new Vector3(0.55f, 0.9f, 0.55f), whiteMat);
        CreatePrimitive(PrimitiveType.Capsule, "Statue", holder.transform, new Vector3(0, 1.85f, 0), new Vector3(0.4f, 0.95f, 0.35f), whiteMat);
    }

    private void SpawnSycamoreTree(GameObject room, Vector3 localPos)
    {
        if (sycamoreTreePrefab != null)
        {
            GameObject t = Instantiate(sycamoreTreePrefab, room.transform);
            t.transform.localPosition = localPos;
            t.name = "SycamoreTree_Trap";
            return;
        }

        GameObject tree = new GameObject("SycamoreTree_TrapPlaceholder");
        tree.transform.SetParent(room.transform, false);
        tree.transform.localPosition = localPos;
        CreatePrimitive(PrimitiveType.Cylinder, "Trunk", tree.transform, new Vector3(0, 2.2f, 0), new Vector3(0.7f, 2.2f, 0.7f), treeMat);
    }

    private Transform SpawnPortal(string name, GameObject room, Vector3 localPos)
    {
        GameObject portal = CreatePrimitive(PrimitiveType.Cube, name, room.transform, localPos + new Vector3(0, 1.2f, 0), new Vector3(0.8f, 0.8f, 0.8f), portalMat);
        portal.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
        return portal.transform;
    }

    // Matches the exact L-layout from your top-down placement:
    //   [Floor Lamp L]   [Floor Lamp R]   (behind seating & medici)
    //   [Armchair 1][Armchair 2] [Venus de Medici]
    //   [Armchair 3]   (facing right into the center)
    //   [Table] (+ Saturn Lamp on top)
    private void SpawnLoungeFurniture(GameObject room)
    {
        // Back row: 2 Floor Lamps behind the seating and Medici statue
        SpawnPropOrFallback(floorLampPrefab, "FloorLamp_L", room.transform,
            new Vector3(-2.15f, 0f, 3.05f), Quaternion.identity,
            PrimitiveType.Cylinder, new Vector3(0.3f, 0.9f, 0.3f), whiteMat,
            autoGroundToFloor: true);

        SpawnPropOrFallback(floorLampPrefab, "FloorLamp_R", room.transform,
            new Vector3(1.85f, 0f, 3.05f), Quaternion.identity,
            PrimitiveType.Cylinder, new Vector3(0.3f, 0.9f, 0.3f), whiteMat,
            autoGroundToFloor: true);

        // Top pair of armchairs — snugly side-by-side (2.15m center-to-center) and shifted right
        SpawnPropOrFallback(armchairPrefab, "Armchair_BackLeft", room.transform,
            new Vector3(-1.5f, 0f, 1.65f), Quaternion.Euler(0f, 180f + armchairRotationOffset, 0f),
            PrimitiveType.Cube, new Vector3(0.95f, 0.85f, 0.95f), darkWoodMat,
            autoGroundToFloor: true);

        SpawnPropOrFallback(armchairPrefab, "Armchair_BackRight", room.transform,
            new Vector3(0.65f, 0f, 1.65f), Quaternion.Euler(0f, 180f + armchairRotationOffset, 0f),
            PrimitiveType.Cube, new Vector3(0.95f, 0.85f, 0.95f), darkWoodMat,
            autoGroundToFloor: true);

        // Venus de Medici statue right beside the right armchair
        SpawnMedici(room.transform,
            new Vector3(2.65f, 0f, 1.5f),
            Quaternion.Euler(0f, 180f + mediciRotationOffset, 0f));

        // Third armchair aligned along the left wall forming the L-layout
        SpawnPropOrFallback(armchairPrefab, "Armchair_SideL", room.transform,
            new Vector3(-2.75f, 0f, -0.55f), Quaternion.Euler(0f, 90f + armchairRotationOffset, 0f),
            PrimitiveType.Cube, new Vector3(0.95f, 0.85f, 0.95f), darkWoodMat,
            autoGroundToFloor: true);

        // Table below the third armchair (bottom-left of the L)
        GameObject table = SpawnPropOrFallback(tablePrefab, "Table", room.transform,
            new Vector3(-2.75f, 0f, -2.25f), Quaternion.Euler(0f, tableRotationOffset, 0f),
            PrimitiveType.Cube, new Vector3(0.9f, 0.5f, 0.9f), darkWoodMat,
            autoGroundToFloor: true);

        // Saturn Lamp snapped cleanly onto the top of the table
        float saturnY = 0f;
        if (placeSaturnOnTable && table != null && TryGetCombinedBounds(table, out Bounds tableBounds))
        {
            saturnY = tableBounds.max.y - room.transform.position.y;
        }

        GameObject saturn = SpawnPropOrFallback(saturnLampPrefab, "SaturnLamp", room.transform,
            new Vector3(-2.75f, saturnY, -2.25f), Quaternion.identity,
            PrimitiveType.Sphere, new Vector3(0.45f, 0.45f, 0.45f), whiteMat,
            autoGroundToFloor: !placeSaturnOnTable);

        if (placeSaturnOnTable && saturn != null && TryGetCombinedBounds(saturn, out Bounds saturnBounds))
        {
            float targetY = room.transform.position.y + saturnY;
            saturn.transform.position += new Vector3(0f, targetY - saturnBounds.min.y, 0f);
        }
    }

    // Venus de Medici: distinct statue for the square connecting / lounge rooms
    private void SpawnMedici(Transform parent, Vector3 localPos, Quaternion localRot)
    {
        if (venusMediciPrefab != null)
        {
            GameObject s = Instantiate(venusMediciPrefab, parent);
            s.name = "VenusDeMedici";
            s.transform.localPosition = localPos;
            s.transform.localRotation = localRot;

            if (TryGetCombinedBounds(s, out Bounds b))
            {
                float liftY = floorElevation - b.min.y;
                s.transform.position += new Vector3(0f, liftY, 0f);
            }
            return;
        }

        GameObject holder = new GameObject("VenusDeMedici_Placeholder");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPos;
        holder.transform.localRotation = localRot;

        CreatePrimitive(PrimitiveType.Cube, "Pedestal", holder.transform, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.6f), whiteMat);
        CreatePrimitive(PrimitiveType.Capsule, "Statue", holder.transform, new Vector3(0, 1.85f, 0), new Vector3(0.42f, 0.95f, 0.36f), whiteMat);
    }

    private GameObject SpawnPropOrFallback(
        GameObject prefab, string objName, Transform parent,
        Vector3 localPos, Quaternion localRot,
        PrimitiveType fallbackType, Vector3 fallbackScale, Material fallbackMat,
        bool autoGroundToFloor)
    {
        GameObject instance;

        if (prefab != null)
        {
            instance = Instantiate(prefab, parent);
            instance.name = objName;
            instance.transform.localPosition = localPos;
            instance.transform.localRotation = localRot;
        }
        else
        {
            Vector3 fallbackOffset = new Vector3(0f, fallbackScale.y * 0.5f, 0f);
            instance = CreatePrimitive(fallbackType, objName + "_Placeholder", parent, localPos + fallbackOffset, fallbackScale, fallbackMat);
        }

        if (autoGroundToFloor && TryGetCombinedBounds(instance, out Bounds b))
        {
            float liftY = floorElevation - b.min.y;
            instance.transform.position += new Vector3(0f, liftY, 0f);
        }

        return instance;
    }

    private bool TryGetCombinedBounds(GameObject root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            bounds = default;
            return false;
        }

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return true;
    }

    private GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return obj;
    }

    private Transform CreateMarker(string name, Transform parent, Vector3 localPos)
    {
        GameObject m = new GameObject(name);
        m.transform.SetParent(parent, false);
        m.transform.localPosition = localPos;
        return m.transform;
    }

    private Texture2D GenerateZigzagChevronTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 8
        };

        float frequency = chevronStripesPerCell * 2f;
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float tri = Mathf.Abs((u * 2f) % 2f - 1f);
                float pattern = (v * frequency + tri * (frequency * 0.5f)) % 1f;
                tex.SetPixel(x, y, (pattern < 0.5f) ? chevronLightColor : chevronDarkColor);
            }
        }
        tex.Apply();
        return tex;
    }

    private void BuildOverheadLight()
    {
        GameObject lightObj = new GameObject("BlackLodge_OverheadLight");
        lightObj.transform.SetParent(lodgeContainer, false);
        lightObj.transform.position = new Vector3(8f * cellSize, 28f, 2f * cellSize);
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 100f;
        l.intensity = 240f;
        l.color = new Color32(255, 220, 228, 255);
    }
}