using UnityEngine;

[DisallowMultipleComponent]
public class BatDamageProxy : MonoBehaviour
{
    [Header("Controller / proxy")]
    [Tooltip("Drag the GameObject of your tracked controller (the right-hand controller).")]
    public GameObject rightHandController;

    [Tooltip("If the controller has an approximate 'mass' you want to multiply velocity by (optional).")]
    public float controllerMass = 1f;

    [Header("Impact scaling (tweak to taste)")]
    [Tooltip("Scale controller-velocity magnitude (m/s) -> impact units")]
    public float velocityMultiplier = 1f;

    [Tooltip("Scale collision impulse (N·s) -> impact units")]
    public float impulseMultiplier = 1f;

    [Tooltip("Minimum impact reported (avoid tiny noise)")]
    public float minImpactReported = 0.01f;

    [Header("Debug")]
    public bool debugLog = false;

    // internals
    private Vector3 _lastFixedPos;
    private Vector3 _cachedControllerVelocity; // m/s in world-space

    private void Start()
    {
        if (rightHandController != null)
            _lastFixedPos = rightHandController.transform.position;
    }

    // Sample controller position in FixedUpdate (physics timestep) — IMPORTANT
    private void FixedUpdate()
    {
        if (rightHandController == null) return;

        Vector3 curr = rightHandController.transform.position;
        _cachedControllerVelocity = (curr - _lastFixedPos) / Time.fixedDeltaTime;
        _lastFixedPos = curr;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (rightHandController == null) return;

        // 1) Impact from controller velocity (momentum-like proxy)
        float velImpact = _cachedControllerVelocity.magnitude * controllerMass * velocityMultiplier;

        // 2) Impact from physics impulse (reliable measure from Unity collision)
        // collision.impulse is total impulse applied to this collider to resolve the collision (N·s).
        float impulseImpact = 0f;
        if (collision.impulse != Vector3.zero)
            impulseImpact = collision.impulse.magnitude * impulseMultiplier; // scale as needed

        // Pick the maximum credible impact
        float impact = Mathf.Max(velImpact, impulseImpact, minImpactReported);

        // Debugging info
        if (debugLog)
        {
            string other = collision.collider != null ? collision.collider.name : "unknown";
            Debug.LogFormat("[BatDamageProxy] Hit {0} | velImpact={1:F2} | impulseImpact={2:F2} | chosenImpact={3:F2}",
                other, velImpact, impulseImpact, impact);
        }

        // Send impact to Destructible if present
        if (collision.collider.TryGetComponent<Destructible>(out Destructible destructible))
        {
            Debug.LogFormat("bat proxy on impact");
            destructible.BreakOnImpact(impact);
        }

        // Also update cached controller pos so repeated collisions in same frame don't amplify
        _lastFixedPos = rightHandController.transform.position;
        _cachedControllerVelocity = Vector3.zero;
    }
}

