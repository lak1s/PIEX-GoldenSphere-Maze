using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(MeshRenderer))]
public class GoldenSphereController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BlackLodgeMazeGenerator mazeGenerator;
    [SerializeField] private Transform followCamera;

    [Header("Movement (Camera-Relative WASD)")]
    [SerializeField] private float moveForce = 18f;
    [SerializeField] private float maxSpeed = 6f;

    [Header("Mouse Orbit Camera")]
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float followDistance = 3.2f;
    [SerializeField] private float lookAtHeight = 0.6f;
    [SerializeField] private float minPitch = -10f;
    [SerializeField] private float maxPitch = 65f;
    [SerializeField] private float startPitch = 20f;
    [SerializeField] private float cameraSmoothSpeed = 14f;
    [SerializeField] private float cameraCollisionRadius = 0.25f;
    [SerializeField] private float wallPadding = 0.25f;
    [SerializeField] private LayerMask cameraCollisionMask = ~0;
    [SerializeField] private bool lockCursorOnStart = true;

    [Header("Chromatic Decay (Health)")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float passiveDecayPerSecond = 1.2f;
    [SerializeField] private Color healthyGold = new Color32(255, 200, 50, 255);
    [SerializeField] private Color decayedColor = new Color32(35, 30, 38, 255);

    private Rigidbody rb;
    private Material sphereMat;
    private float currentHealth;
    private float yaw;
    private float pitch;

    public float HealthNormalized => Mathf.Clamp01(currentHealth / maxHealth);

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearDamping = 1.5f;

        sphereMat = new Material(GetComponent<MeshRenderer>().sharedMaterial);
        GetComponent<MeshRenderer>().sharedMaterial = sphereMat;
        currentHealth = maxHealth;
        pitch = startPitch;
    }

    private void Start()
    {
        if (mazeGenerator == null)
            mazeGenerator = FindFirstObjectByType<BlackLodgeMazeGenerator>();

        if (followCamera == null && Camera.main != null)
            followCamera = Camera.main.transform;

        if (mazeGenerator != null && mazeGenerator.PlayerSpawnPoint != null)
        {
            transform.position = mazeGenerator.PlayerSpawnPoint.position;
        }

        if (lockCursorOnStart)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        UpdateChromaticVisuals();
    }

    private void Update()
    {
        if (currentHealth > 0f)
        {
            currentHealth = Mathf.Max(0f, currentHealth - passiveDecayPerSecond * Time.deltaTime);
            UpdateChromaticVisuals();
        }

        // Toggle cursor lock with Escape / left-click so you can still hit Stop in Unity
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Mouse look orbit
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
        }
    }

    private void FixedUpdate()
    {
        float h = 0f;
        float v = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) h += 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)  h -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)    v += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)  v -= 1f;
        }

        // Move relative to where the camera is currently facing
        Vector3 camForward = followCamera != null ? followCamera.forward : Vector3.forward;
        Vector3 camRight = followCamera != null ? followCamera.right : Vector3.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 input = (camForward * v + camRight * h).normalized;

        if (input.sqrMagnitude > 0.01f)
        {
            rb.AddForce(input * moveForce, ForceMode.Force);
        }

        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (flatVel.magnitude > maxSpeed)
        {
            flatVel = flatVel.normalized * maxSpeed;
            rb.linearVelocity = new Vector3(flatVel.x, rb.linearVelocity.y, flatVel.z);
        }
    }

    private void LateUpdate()
    {
        if (followCamera == null) return;

        Vector3 pivot = transform.position + Vector3.up * lookAtHeight;
        Quaternion orbitRot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPos = pivot + orbitRot * new Vector3(0f, 0f, -followDistance);

        Vector3 toCam = desiredPos - pivot;
        float desiredDist = toCam.magnitude;
        Vector3 camDir = toCam / Mathf.Max(desiredDist, 0.001f);

        // Anti-clip: pull camera in front of any curtain wall between player and camera
        Vector3 finalPos = desiredPos;
        if (Physics.SphereCast(pivot, cameraCollisionRadius, camDir, out RaycastHit hit, desiredDist, cameraCollisionMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != transform && !hit.transform.IsChildOf(transform))
            {
                float safeDist = Mathf.Max(0.6f, hit.distance - wallPadding);
                finalPos = pivot + camDir * safeDist;
            }
        }

        followCamera.position = Vector3.Lerp(followCamera.position, finalPos, cameraSmoothSpeed * Time.deltaTime);
        followCamera.LookAt(pivot);
    }

    private void UpdateChromaticVisuals()
    {
        float t = HealthNormalized;
        Color c = Color.Lerp(decayedColor, healthyGold, t);
        sphereMat.color = c;
        sphereMat.SetColor("_BaseColor", c);
        sphereMat.EnableKeyword("_EMISSION");
        sphereMat.SetColor("_EmissionColor", c * (t * 1.4f));
    }

    public void ApplyDecay(float amount)
    {
        currentHealth = Mathf.Max(0f, currentHealth - amount);
        UpdateChromaticVisuals();
    }
}