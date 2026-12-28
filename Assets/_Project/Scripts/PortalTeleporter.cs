using UnityEngine;

public class PortalTeleporter : MonoBehaviour
{
    [SerializeField] private BlackLodgeMazeGenerator mazeGenerator;
    [SerializeField] private Transform player;
    [SerializeField] private float triggerRadius = 1.2f;
    [SerializeField] private float teleportCooldown = 1.5f;

    private float cooldownTimer = 0f;

    private void Start()
    {
        if (mazeGenerator == null)
            mazeGenerator = FindFirstObjectByType<BlackLodgeMazeGenerator>();

        if (player == null)
        {
            var controller = FindFirstObjectByType<GoldenSphereController>();
            if (controller != null) player = controller.transform;
        }
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
            return;
        }

        if (mazeGenerator == null || player == null) return;

        Transform source = mazeGenerator.SourcePortal;
        Transform target = mazeGenerator.TargetPortal;
        if (source == null || target == null) return;

        // Source -> Target (always active)
        if (Vector3.Distance(player.position, source.position) <= triggerRadius)
        {
            TeleportPlayer(target.position);
            return;
        }

        // Target -> Source (only active when One Way Portal is unchecked)
        if (!mazeGenerator.OneWayPortal && Vector3.Distance(player.position, target.position) <= triggerRadius)
        {
            TeleportPlayer(source.position);
        }
    }

    private void TeleportPlayer(Vector3 destination)
    {
        Vector3 exitPos = new Vector3(destination.x, mazeGenerator.transform.position.y + 0.6f, destination.z);
        player.position = exitPos;

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        cooldownTimer = teleportCooldown;
    }
}