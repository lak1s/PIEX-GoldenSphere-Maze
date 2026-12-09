using UnityEngine;

public class HorizonMistGenerator : MonoBehaviour
{
    [Header("Required Material Asset (Prevents Unity 6 Shader Stripping)")]
    [SerializeField] private Material mistMaterialAsset; // Drag M_HorizonMist (URP/Unlit, Transparent) here

    [Header("Horizon Mist Ring Placement")]
    [SerializeField] private float horizonDistance = 120f; // Distance from center (inside fog and camera clip range)
    [SerializeField] private float minHeight = -2f;          // Hugs the purple sea surface
    [SerializeField] private float maxHeight = 42f;          // Fills the upper sky above the horizon
    [SerializeField] private int mistCloudCount = 75;        // Number of overlapping storm cloud banks

    [Header("Mist Appearance & Drift")]
    [SerializeField] private float minCloudSize = 65f;       // Minimum width of each cloud billboard
    [SerializeField] private float maxCloudSize = 130f;      // Maximum width of each cloud billboard
    [SerializeField] private Color darkStormTint = new Color32(12, 3, 20, 220);    // Deep plum-black storm banks
    [SerializeField] private Color lightHazeTint = new Color32(140, 60, 185, 175); // Scattered violet-plum mist highlights
    [SerializeField] private float driftSpeed = 1.5f;        // Gentle horizontal orbit speed around the horizon

    private Transform[] cloudTransforms; // Stores spawned cloud quads for orbiting and billboarding
    private float[] cloudAngles;         // Current angle around the horizon ring for each cloud
    private float[] cloudRadii;          // Distance from center for each cloud
    private float[] cloudHeights;        // Vertical Y elevation for each cloud
    private Camera mainCam;              // Cached Main Camera reference

    // Start() runs once when Play mode begins
    private void Start()
    {
        // Guard clause so Unity logs a clear error if M_HorizonMist wasn't assigned in the Inspector
        if (mistMaterialAsset == null)
        {
            Debug.LogError("HorizonMistGenerator: Please drag M_HorizonMist into the Mist Material Asset slot!");
            return;
        }

        mainCam = Camera.main;

        // Generate the soft feathered cloud puff texture in memory
        Texture2D puffTex = GenerateSoftCloudPuffTexture(256);

        SpawnCloudQuads(puffTex);
    }

    // Procedurally paints a soft, noise-sculpted cloud puff with feathered transparent edges
    private Texture2D GenerateSoftCloudPuffTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp; // Clamp prevents edge pixels from wrapping across borders

        Vector2 center = new Vector2(0.5f, 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size; // Normalized X coordinate (0.0 to 1.0)
                float v = (float)y / size; // Normalized Y coordinate (0.0 to 1.0)

                // Distance from center (0 at middle, 1 at texture border)
                float dist = Vector2.Distance(new Vector2(u, v), center) * 2f;

                // Smooth radial fade to 0 before touching texture borders so quads never show square edges
                float radialMask = Mathf.Clamp01(1f - Mathf.SmoothStep(0.10f, 0.90f, dist));

                // 3 octaves of Perlin noise break up the circle into organic storm cloud wisps
                float noise = Mathf.PerlinNoise(u * 4.0f + 1.3f, v * 4.0f + 2.7f) * 0.55f
                            + Mathf.PerlinNoise(u * 8.5f + 5.1f, v * 8.5f + 8.4f) * 0.30f
                            + Mathf.PerlinNoise(u * 16.0f + 2.2f, v * 16.0f + 6.9f) * 0.15f;

                // Combine radial mask with contrasted noise to compute final pixel alpha transparency
                float alpha = radialMask * Mathf.SmoothStep(0.15f, 0.78f, noise);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply(); // Uploads pixel data from CPU RAM to GPU memory
        return tex;
    }

    // Spawns lightweight Quad GameObjects around the horizon using two shared runtime material instances
    private void SpawnCloudQuads(Texture2D puffTex)
    {
        cloudTransforms = new Transform[mistCloudCount];
        cloudAngles = new float[mistCloudCount];
        cloudRadii = new float[mistCloudCount];
        cloudHeights = new float[mistCloudCount];

        // Create two shared material variants (dark storm & light haze) so all 75 clouds batch cleanly in URP
        Material darkCloudMat = ConfigureCloudMaterial(mistMaterialAsset, puffTex, darkStormTint);
        Material lightCloudMat = ConfigureCloudMaterial(mistMaterialAsset, puffTex, lightHazeTint);

        for (int i = 0; i < mistCloudCount; i++)
        {
            // Create a built-in Unity Quad (2 triangles) and parent it under HorizonMist
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"MistCloud_{i}";
            quad.transform.SetParent(transform, false);

            // Destroy the MeshCollider immediately so clouds never interfere with gameplay physics
            Destroy(quad.GetComponent<Collider>());

            // Calculate cylindrical ring coordinates around the horizon
            float angle = ((float)i / mistCloudCount) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
            float radius = horizonDistance + Random.Range(-25f, 25f);
            float height = Random.Range(minHeight, maxHeight);
            float size = Random.Range(minCloudSize, maxCloudSize);

            cloudAngles[i] = angle;
            cloudRadii[i] = radius;
            cloudHeights[i] = height;

            quad.transform.position = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            quad.transform.localScale = new Vector3(size, size * 0.6f, 1f); // Wider than tall like stratus storm clouds

            MeshRenderer mr = quad.GetComponent<MeshRenderer>();
            // Alternate between the dark storm material and the scattered violet haze material
            mr.sharedMaterial = (i % 2 == 0) ? darkCloudMat : lightCloudMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // Clouds don't cast harsh shadows
            mr.receiveShadows = false;

            cloudTransforms[i] = quad.transform;
        }
    }

    // Clones M_HorizonMist, assigns the cloud texture/tint, and disables backface culling (_Cull = 0)
    private Material ConfigureCloudMaterial(Material baseMat, Texture2D puffTex, Color tint)
    {
        Material mat = new Material(baseMat);
        mat.SetTexture("_BaseMap", puffTex);
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Cull", 0f); // 0 = Render Both Faces (Front & Back) so clouds never disappear from angle flips
        return mat;
    }

    // LateUpdate() runs after camera movement so cloud billboards always face the Main Camera without jitter
    private void LateUpdate()
    {
        if (cloudTransforms == null || mainCam == null) return;

        float angularStep = (driftSpeed / horizonDistance) * Time.deltaTime;
        Vector3 camPos = mainCam.transform.position;

        for (int i = 0; i < mistCloudCount; i++)
        {
            // Advance angle slightly to orbit the horizon
            cloudAngles[i] += angularStep;
            float a = cloudAngles[i];
            float r = cloudRadii[i];

            Vector3 pos = new Vector3(Mathf.Cos(a) * r, cloudHeights[i], Mathf.Sin(a) * r);
            cloudTransforms[i].position = pos;

            // LookAt points local +Z at the camera; rotating 180 on Y aims the Quad's visible -Z face at the viewer
            cloudTransforms[i].LookAt(camPos);
            cloudTransforms[i].Rotate(0f, 180f, 0f);
        }
    }
}