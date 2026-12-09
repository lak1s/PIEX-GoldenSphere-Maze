using UnityEngine;

// Automatically attaches MeshFilter and MeshRenderer if missing from the GameObject
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PurpleSeaController : MonoBehaviour
{
    [Header("Sea Dimensions")]
    [SerializeField] private float seaSize = 1600f; // Wide enough (1600m) to extend past the camera's far clip plane

    [Header("Organic Choppy Ripple Settings")]
    [SerializeField] private int normalMapResolution = 512; // Pixel resolution (512x512) of each procedural water map
    [SerializeField] private float primaryRippleTiling = 36f; // Primary swell scale
    [SerializeField] private float detailRippleTiling = 95f;  // Finer crossing micro-ripples layered on top
    [SerializeField] private float normalStrength = 2.4f;     // Crispness of wave facets catching the purple light

    [Header("Visible Wave Motion (Churning & Boiling Ripples)")]
    [SerializeField] private Vector2 primaryScrollSpeed = new Vector2(0.06f, -0.09f);   // Main swell drift velocity
    [SerializeField] private Vector2 detailScrollSpeed = new Vector2(-0.08f, -0.05f);   // Cross-wind ripple drift velocity
    [SerializeField] private float rippleShimmerSpeed = 1.8f; // Speed at which wave crests rise and subside in place

    [Header("Dark Abyssal Plum Sea Colors (Live Editable in Play Mode)")]
    [SerializeField] private Color deepWaterColor = new Color32(18, 4, 28, 255);    // Deep plum-black base color
    [SerializeField] private Color crestEmissionColor = new Color32(8, 2, 16, 255); // Subtle inner violet glow so troughs stay purple
    [Range(0f, 1f)]
    [SerializeField] private float waterSmoothness = 0.48f; // Velvety sheen (keep around 0.45-0.55 to avoid white horizon glare)

    private Material seaMaterial; // Runtime instance of M_PurpleSea

    // Awake() executes once when the scene initializes, before Start()
    private void Awake()
    {
        BuildFlatSeaQuad();

        // Creates an isolated runtime material instance so script tweaks don't overwrite project assets
        seaMaterial = GetComponent<MeshRenderer>().material;
        ApplySeaMaterialSettings();
        GenerateDualWaterNormalMaps();
    }

    // Configures M_PurpleSea in URP Lit and syncs live Inspector color/smoothness changes
    private void ApplySeaMaterialSettings()
    {
        seaMaterial.SetColor("_BaseColor", deepWaterColor);
        seaMaterial.SetFloat("_Metallic", 0.05f);             // Low metallic prevents harsh white mirror reflections near the horizon
        seaMaterial.SetFloat("_Smoothness", waterSmoothness); // Controls specular highlight spread across the ripples

        // Enable emission whenever Crest Emission Color is brighter than pure black
        if (crestEmissionColor.r > 0f || crestEmissionColor.g > 0f || crestEmissionColor.b > 0f)
        {
            seaMaterial.EnableKeyword("_EMISSION");
            seaMaterial.SetColor("_EmissionColor", crestEmissionColor);
        }
        else
        {
            seaMaterial.DisableKeyword("_EMISSION");
        }
    }

    // Builds a single 2-triangle quad (4 vertices) for high WebGL FPS while dual Normal Maps render all wave detail
    private void BuildFlatSeaQuad()
    {
        Mesh mesh = new Mesh { name = "FlatSeaSurface" };
        float h = seaSize * 0.5f; // Half-size so (0,0,0) sits at the center of the sea

        mesh.vertices = new Vector3[]
        {
            new Vector3(-h, 0f, -h),
            new Vector3(-h, 0f,  h),
            new Vector3( h, 0f, -h),
            new Vector3( h, 0f,  h)
        };

        mesh.uv = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f)
        };

        mesh.triangles = new int[] { 0, 1, 2, 2, 1, 3 };
        mesh.RecalculateNormals();  // Computes upward surface normals
        mesh.RecalculateTangents(); // Computes surface tangents (mandatory in URP for Normal Map lighting)

        GetComponent<MeshFilter>().mesh = mesh;
    }

    // Generates TWO distinct organic normal maps (primary swells + cross-ripples) that collide in Update()
    private void GenerateDualWaterNormalMaps()
    {
        // Primary wave normal map (seed offset 0)
        Texture2D primaryNormal = CreateOrganicRippleNormalTexture(normalMapResolution, 0f, normalStrength);

        // Secondary detail normal map (seed offset 17.3f) for crossing wind chop
        Texture2D detailNormal = CreateOrganicRippleNormalTexture(normalMapResolution, 17.3f, normalStrength * 0.9f);

        // Bind Primary Normal Map to _BumpMap
        seaMaterial.EnableKeyword("_NORMALMAP");
        seaMaterial.SetTexture("_BumpMap", primaryNormal);
        seaMaterial.SetFloat("_BumpScale", 1.3f);
        seaMaterial.SetTextureScale("_BaseMap", new Vector2(primaryRippleTiling, primaryRippleTiling));

        // Bind Secondary Detail Normal Map to _DetailNormalMap (scrolls at an opposing angle in Update!)
        seaMaterial.EnableKeyword("_DETAIL_MULX2");
        seaMaterial.SetTexture("_DetailNormalMap", detailNormal);
        seaMaterial.SetFloat("_DetailNormalMapScale", 1.05f);
        seaMaterial.SetTextureScale("_DetailAlbedoMap", new Vector2(detailRippleTiling, detailRippleTiling));
    }

    // Creates a seamless, non-grid normal map using 4D torus-mapped domain-warped Perlin noise
    private Texture2D CreateOrganicRippleNormalTexture(int res, float seedOffset, float strength)
    {
        float[,] heights = new float[res, res];

        // 1. Sample 4 octaves of domain-warped seamless noise (zero straight sine-wave grid lines)
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = (float)x / res;
                float v = (float)y / res;

                // Domain warping twists coordinates organically like wind gusts across water
                float warpX = SampleTorusNoise(u, v, 2.5f, seedOffset + 3.1f) * 0.14f;
                float warpY = SampleTorusNoise(u, v, 2.5f, seedOffset + 8.7f) * 0.14f;

                float wu = u + warpX;
                float wv = v + warpY;

                // Layer 4 octaves of organic turbulence from swells down to tiny water ripples
                float h = SampleTorusNoise(wu, wv, 3f, seedOffset) * 0.45f
                        + SampleTorusNoise(wu, wv, 6f, seedOffset + 11f) * 0.30f
                        + SampleTorusNoise(wu, wv, 12f, seedOffset + 23f) * 0.16f
                        + SampleTorusNoise(wu, wv, 24f, seedOffset + 37f) * 0.09f;

                heights[x, y] = h;
            }
        }

        // 2. Convert heightfield slopes into RGB tangent-space normal vectors
        Texture2D normalTex = new Texture2D(res, res, TextureFormat.RGBA32, true, true);
        normalTex.wrapMode = TextureWrapMode.Repeat;
        normalTex.filterMode = FilterMode.Trilinear;

        for (int y = 0; y < res; y++)
        {
            int yPrev = (y - 1 + res) % res;
            int yNext = (y + 1) % res;

            for (int x = 0; x < res; x++)
            {
                int xPrev = (x - 1 + res) % res;
                int xNext = (x + 1) % res;

                float dX = (heights[xNext, y] - heights[xPrev, y]) * strength;
                float dY = (heights[x, yNext] - heights[x, yPrev]) * strength;

                Vector3 normal = new Vector3(-dX, -dY, 1f).normalized;
                Color packed = new Color(
                    normal.x * 0.5f + 0.5f,
                    normal.y * 0.5f + 0.5f,
                    normal.z * 0.5f + 0.5f,
                    1f
                );

                normalTex.SetPixel(x, y, packed);
            }
        }

        normalTex.Apply();
        return normalTex;
    }

    // Maps 2D (u, v) texture coordinates onto two perpendicular circles (a 4D torus)
    // so Perlin noise wraps seamlessly at all four borders without rigid grid repetition
    private float SampleTorusNoise(float u, float v, float scale, float seed)
    {
        float angleU = u * Mathf.PI * 2f;
        float angleV = v * Mathf.PI * 2f;

        float n1 = Mathf.PerlinNoise(
            Mathf.Cos(angleU) * scale + seed,
            Mathf.Sin(angleU) * scale + Mathf.Cos(angleV) * scale + seed
        );

        float n2 = Mathf.PerlinNoise(
            Mathf.Sin(angleV) * scale + seed + 5.2f,
            Mathf.Cos(angleV) * scale + Mathf.Sin(angleU) * scale + seed + 5.2f
        );

        return (n1 + n2) * 0.5f;
    }

    // Animates both wave layers at crossing angles + syncs live Inspector color/smoothness changes
    private void Update()
    {
        if (seaMaterial != null)
        {
            // Syncs Deep Water Color, Crest Emission Color, and Water Smoothness live in Play mode
            ApplySeaMaterialSettings();

            // Moves the primary swells visibly across the sea
            seaMaterial.SetTextureOffset("_BaseMap", Time.time * primaryScrollSpeed);

            // Moves the finer cross-ripples in an opposing direction so wave interference looks alive
            seaMaterial.SetTextureOffset("_DetailAlbedoMap", Time.time * detailScrollSpeed);

            // Subtly oscillates the normal strengths out of phase so ripples rise, shimmer, and subside organically
            float bumpPulse = 1.25f + Mathf.Sin(Time.time * rippleShimmerSpeed) * 0.25f;
            float detailPulse = 1.05f + Mathf.Cos(Time.time * (rippleShimmerSpeed * 1.3f)) * 0.25f;
            seaMaterial.SetFloat("_BumpScale", bumpPulse);
            seaMaterial.SetFloat("_DetailNormalMapScale", detailPulse);
        }
    }
}