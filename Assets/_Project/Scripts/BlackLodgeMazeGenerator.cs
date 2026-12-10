using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BlackLodgeMazeGenerator : MonoBehaviour
{
    [Header("Required Prefab & Floor Material")]
    [SerializeField] private GameObject redCurtainWallPrefab; // Drag PF_RedCurtainWall here in the Inspector
    [SerializeField] private Material chevronFloorMaterial;   // Drag M_ChevronFloor (URP/Lit) here in the Inspector

    [Header("Maze Grid Dimensions & Seamless Curtain Fit")]
    [SerializeField] private int gridWidth = 13;              // Odd numbers create symmetric outer boundaries
    [SerializeField] private int gridHeight = 13;
    [SerializeField] private float cellSize = 2.38f;          // Clean 5cm tuck per side on your 2.48m curtain (eliminates fold clipping!)
    [SerializeField] private float wallWidthOverlap = 1.0f;   // Keep at 1.0 so pleated folds don't poke through perpendicular walls
    [SerializeField] private float floorElevation = 0.08f;    // Floats just above PurpleSea (Y = 0)
    [SerializeField] private float wallHeight = 9.2f;         // Matches your towering ~8.8m scaled curtain height so sunken walls hide completely

    [Header("Elongated Rectangular Corridor Bias")]
    [Range(0f, 0.95f)]
    [SerializeField] private float straightCorridorBias = 0.78f; // High bias carves long Black Lodge galleries instead of square pockets

    [Header("Black Lodge Chevron Floor Colors")]
    [SerializeField] private Color chevronLightColor = new Color32(237, 230, 214, 255); // Warm cream-white (prevents bloom glare)
    [SerializeField] private Color chevronDarkColor = new Color32(18, 16, 20, 255);     // Deep obsidian-charcoal
    [SerializeField] private int chevronStripesPerCell = 5;   // Crisp, fine-grained Twin Peaks zigzag stripes

    [Header("Surreal Lodge Shifting Behavior (Unexpected Events)")]
    [SerializeField] private bool enableShiftingWalls = true; // Toggles periodic wall reconfigurations
    [SerializeField] private float shiftInterval = 9.0f;      // Seconds between surreal maze shifts
    [SerializeField] private float shiftDuration = 2.2f;      // Slightly longer glide for towering 9m velvet curtains
    [SerializeField] private int wallsToShiftPerCycle = 4;    // How many interior walls swap places each cycle
    [SerializeField] private float playerSafeRadius = 3.2f; // Prevents a wall from rising directly on top of the player

    // Internal representation of a single wall slot between two adjacent maze cells
    private class WallSlot
    {
        public Vector3 basePosition;       // Resting world position on the floor
        public Quaternion baseRotation;    // Resting orientation (0° for horizontal walls, 90° for vertical walls)
        public bool isPerimeter;           // True for outer boundary walls (never sink, keeping player in the maze)
        public bool isRaised;              // True if this wall is currently active and blocking movement
        public GameObject wallInstance;    // Spawned PF_RedCurtainWall GameObject
    }

    private List<WallSlot> allWallSlots = new List<WallSlot>(); // Master list of all possible wall edges
    private Transform playerTransform; // Optional reference to Golden Sphere so walls don't rise on top of it
    private Transform mazeContainer;   // Parent object keeping the Hierarchy clean

    // Public properties so GoldenSphereController, BlackSphereAI, and SocketPortals can query maze bounds
    public float CellSize => cellSize;
    public int GridWidth => gridWidth;
    public int GridHeight => gridHeight;
    public float FloorY => floorElevation;

    // Start() builds the Black Lodge floor, carves the elongated labyrinth, and starts the shift timer
    private void Start()
    {
        if (redCurtainWallPrefab == null)
        {
            Debug.LogError("BlackLodgeMazeGenerator: Please assign PF_RedCurtainWall in the Inspector!");
            return;
        }

        mazeContainer = new GameObject("GeneratedBlackLodge").transform;
        mazeContainer.SetParent(transform, false);

        BuildChevronFloor();
        GenerateInitialMaze();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) playerTransform = playerObj.transform;

        if (enableShiftingWalls)
        {
            StartCoroutine(MazeShiftRoutine());
        }
    }

    // Generates the iconic Twin Peaks Black Lodge zigzag floor with finer, smaller chevrons
    private void BuildChevronFloor()
    {
        float totalWidth = gridWidth * cellSize;
        float totalDepth = gridHeight * cellSize;

        GameObject floorObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floorObj.name = "BlackLodge_ChevronFloor";
        floorObj.transform.SetParent(mazeContainer, false);
        floorObj.transform.position = new Vector3(0f, floorElevation - 0.1f, 0f);
        floorObj.transform.localScale = new Vector3(totalWidth + 0.25f, 0.2f, totalDepth + 0.25f);

        Texture2D chevronTex = GenerateZigzagChevronTexture(1024);

        MeshRenderer mr = floorObj.GetComponent<MeshRenderer>();
        if (chevronFloorMaterial != null)
        {
            Material runtimeFloorMat = new Material(chevronFloorMaterial);
            runtimeFloorMat.SetTexture("_BaseMap", chevronTex);
            runtimeFloorMat.SetTextureScale("_BaseMap", new Vector2(gridWidth * 0.85f, gridHeight * 0.85f));
            mr.sharedMaterial = runtimeFloorMat;
        }
        else
        {
            mr.material.SetTexture("_BaseMap", chevronTex);
        }

        // Raised overhead lodge light so the towering 9m crimson drapes are richly lit from top to bottom
        GameObject lodgeLightObj = new GameObject("BlackLodge_OverheadLight");
        lodgeLightObj.transform.SetParent(mazeContainer, false);
        lodgeLightObj.transform.position = new Vector3(0f, 24f, 0f);
        Light lodgeLight = lodgeLightObj.AddComponent<Light>();
        lodgeLight.type = LightType.Point;
        lodgeLight.range = Mathf.Max(totalWidth, totalDepth) * 2.2f;
        lodgeLight.intensity = 180f;
        lodgeLight.color = new Color32(255, 220, 228, 255);
    }

    // Procedurally paints a seamless black-and-white zigzag chevron pattern
    private Texture2D GenerateZigzagChevronTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.anisoLevel = 8;

        float frequency = chevronStripesPerCell * 2f;

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                float triangleWave = Mathf.Abs((u * 2f) % 2f - 1f);
                float pattern = (v * frequency + triangleWave * (frequency * 0.5f)) % 1f;

                Color pixelColor = (pattern < 0.5f) ? chevronLightColor : chevronDarkColor;
                tex.SetPixel(x, y, pixelColor);
            }
        }

        tex.Apply();
        return tex;
    }

    // Carves an elongated rectangular labyrinth using momentum-biased DFS + wide rectangular chambers
    private void GenerateInitialMaze()
    {
        allWallSlots.Clear();

        bool[,] visited = new bool[gridWidth, gridHeight];
        bool[,] horizontalWallOpen = new bool[gridWidth, gridHeight + 1];
        bool[,] verticalWallOpen = new bool[gridWidth + 1, gridHeight];

        int startX = gridWidth / 2;
        int startZ = gridHeight / 2;
        CarveElongatedMazeDFS(startX, startZ, -1, visited, horizontalWallOpen, verticalWallOpen);
        CarveRectangularGalleries(horizontalWallOpen, verticalWallOpen, count: 3);

        float originX = -(gridWidth * cellSize) * 0.5f;
        float originZ = -(gridHeight * cellSize) * 0.5f;

        // 1. Build all Horizontal Wall Slots (running along X axis)
        for (int z = 0; z <= gridHeight; z++)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                bool isOuterBoundary = (z == 0 || z == gridHeight);
                bool shouldBeRaised = isOuterBoundary || !horizontalWallOpen[x, z];

                Vector3 pos = new Vector3(
                    originX + (x + 0.5f) * cellSize,
                    floorElevation,
                    originZ + z * cellSize
                );

                CreateWallSlot(pos, Quaternion.identity, isOuterBoundary, shouldBeRaised);
            }
        }

        // 2. Build all Vertical Wall Slots (running along Z axis, rotated 90 degrees around Y)
        for (int x = 0; x <= gridWidth; x++)
        {
            for (int z = 0; z < gridHeight; z++)
            {
                bool isOuterBoundary = (x == 0 || x == gridWidth);
                bool shouldBeRaised = isOuterBoundary || !verticalWallOpen[x, z];

                Vector3 pos = new Vector3(
                    originX + x * cellSize,
                    floorElevation,
                    originZ + (z + 0.5f) * cellSize
                );

                CreateWallSlot(pos, Quaternion.Euler(0f, 90f, 0f), isOuterBoundary, shouldBeRaised);
            }
        }
    }

    // Momentum-biased DFS: favors continuing in lastDir (straightCorridorBias) to create long rectangular hallways
    private void CarveElongatedMazeDFS(int cx, int cz, int lastDir, bool[,] visited, bool[,] horizOpen, bool[,] vertOpen)
    {
        visited[cx, cz] = true;

        List<int> dirs = new List<int> { 0, 1, 2, 3 };
        for (int i = dirs.Count - 1; i > 0; i--)
        {
            int rnd = Random.Range(0, i + 1);
            (dirs[i], dirs[rnd]) = (dirs[rnd], dirs[i]);
        }

        if (lastDir != -1 && Random.value < straightCorridorBias)
        {
            dirs.Remove(lastDir);
            dirs.Insert(0, lastDir);
        }

        foreach (int dir in dirs)
        {
            int nx = cx;
            int nz = cz;

            if (dir == 0) nz += 1;
            else if (dir == 1) nz -= 1;
            else if (dir == 2) nx += 1;
            else if (dir == 3) nx -= 1;

            if (nx >= 0 && nx < gridWidth && nz >= 0 && nz < gridHeight && !visited[nx, nz])
            {
                if (dir == 0) horizOpen[cx, cz + 1] = true;
                else if (dir == 1) horizOpen[cx, cz] = true;
                else if (dir == 2) vertOpen[cx + 1, cz] = true;
                else if (dir == 3) vertOpen[cx, cz] = true;

                CarveElongatedMazeDFS(nx, nz, dir, visited, horizOpen, vertOpen);
            }
        }
    }

    // Knocks down interior walls inside a few 2x4 or 4x2 rectangular footprints to form elongated Lodge chambers
    private void CarveRectangularGalleries(bool[,] horizOpen, bool[,] vertOpen, int count)
    {
        for (int i = 0; i < count; i++)
        {
            bool horizontalGallery = (i % 2 == 0);
            int roomW = horizontalGallery ? 4 : 2;
            int roomH = horizontalGallery ? 2 : 4;

            int rx = Random.Range(1, Mathf.Max(2, gridWidth - roomW - 1));
            int rz = Random.Range(1, Mathf.Max(2, gridHeight - roomH - 1));

            for (int x = rx; x < rx + roomW; x++)
            {
                for (int z = rz; z < rz + roomH; z++)
                {
                    if (x + 1 < rx + roomW) vertOpen[x + 1, z] = true;
                    if (z + 1 < rz + roomH) horizOpen[x, z + 1] = true;
                }
            }
        }
    }

    private void CreateWallSlot(Vector3 pos, Quaternion rot, bool isPerimeter, bool isRaised)
    {
        GameObject wall = Instantiate(redCurtainWallPrefab, pos, rot, mazeContainer);
        wall.name = isPerimeter ? "OuterCurtainWall" : "InteriorCurtainWall";

        Vector3 s = wall.transform.localScale;
        wall.transform.localScale = new Vector3(s.x * wallWidthOverlap, s.y, s.z);

        if (!isRaised)
        {
            wall.transform.position = pos + Vector3.down * (wallHeight + 0.4f);
            wall.SetActive(false);
        }

        allWallSlots.Add(new WallSlot
        {
            basePosition = pos,
            baseRotation = rot,
            isPerimeter = isPerimeter,
            isRaised = isRaised,
            wallInstance = wall
        });
    }

    private IEnumerator MazeShiftRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(shiftInterval);

            if (playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) playerTransform = p.transform;
            }

            List<WallSlot> raisedCandidates = new List<WallSlot>();
            List<WallSlot> sunkenCandidates = new List<WallSlot>();

            foreach (WallSlot slot in allWallSlots)
            {
                if (slot.isPerimeter) continue;

                if (slot.isRaised)
                {
                    raisedCandidates.Add(slot);
                }
                else
                {
                    bool safeFromPlayer = (playerTransform == null) ||
                        Vector3.Distance(playerTransform.position, slot.basePosition) > playerSafeRadius;

                    if (safeFromPlayer)
                    {
                        sunkenCandidates.Add(slot);
                    }
                }
            }

            int countToSwap = Mathf.Min(wallsToShiftPerCycle, raisedCandidates.Count, sunkenCandidates.Count);
            if (countToSwap > 0)
            {
                List<WallSlot> toSink = PickRandomSubset(raisedCandidates, countToSwap);
                List<WallSlot> toRise = PickRandomSubset(sunkenCandidates, countToSwap);

                yield return StartCoroutine(AnimateWallShift(toSink, toRise));
            }
        }
    }

    private IEnumerator AnimateWallShift(List<WallSlot> toSink, List<WallSlot> toRise)
    {
        foreach (WallSlot slot in toRise)
        {
            slot.wallInstance.SetActive(true);
            slot.wallInstance.transform.position = slot.basePosition + Vector3.down * (wallHeight + 0.4f);
            slot.isRaised = true;
        }

        float elapsed = 0f;
        while (elapsed < shiftDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / shiftDuration);

            foreach (WallSlot slot in toSink)
            {
                Vector3 hiddenPos = slot.basePosition + Vector3.down * (wallHeight + 0.4f);
                slot.wallInstance.transform.position = Vector3.Lerp(slot.basePosition, hiddenPos, t);
            }

            foreach (WallSlot slot in toRise)
            {
                Vector3 hiddenPos = slot.basePosition + Vector3.down * (wallHeight + 0.4f);
                slot.wallInstance.transform.position = Vector3.Lerp(hiddenPos, slot.basePosition, t);
            }

            yield return null;
        }

        foreach (WallSlot slot in toSink)
        {
            slot.isRaised = false;
            slot.wallInstance.SetActive(false);
        }

        foreach (WallSlot slot in toRise)
        {
            slot.wallInstance.transform.position = slot.basePosition;
        }
    }

    private List<WallSlot> PickRandomSubset(List<WallSlot> source, int count)
    {
        List<WallSlot> copy = new List<WallSlot>(source);
        List<WallSlot> result = new List<WallSlot>();

        for (int i = 0; i < count && copy.Count > 0; i++)
        {
            int idx = Random.Range(0, copy.Count);
            result.Add(copy[idx]);
            copy.RemoveAt(idx);
        }

        return result;
    }

    public Vector3 GetCellWorldPosition(int cellX, int cellZ, float heightOffset = 0.5f)
    {
        float originX = -(gridWidth * cellSize) * 0.5f;
        float originZ = -(gridHeight * cellSize) * 0.5f;

        return new Vector3(
            originX + (cellX + 0.5f) * cellSize,
            floorElevation + heightOffset,
            originZ + (cellZ + 0.5f) * cellSize
        );
    }
}