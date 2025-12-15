using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class Destructible : MonoBehaviour
{
    // Inspector fields
    [Header("Prefabs & Audio")]
    [SerializeField] private GameObject BrokenPrefab;
    [SerializeField] private AudioClip DestructionClip;

    [Header("Explosion Settings")]
    [SerializeField] private float ExplosiveForce = 1000f;
    [SerializeField] private float ExplosiveRadius = 2f;

    [Header("Piece Cleanup")]
    [SerializeField] private float PieceFadeSpeed = 0.25f;
    [SerializeField] private float PieceDestroyDelay = 5f;
    [SerializeField] private float PieceSleepCheckDelay = 0.1f;

    [Header("Hit / Break Settings")]
    [Tooltip("Impact (velocity * mass) required to trigger break")]
    public float BreakForceThreshold = 2.0f;

    [Tooltip("Enable internal collision-based breaking (disable if only using BatDamageProxy)")]
    [SerializeField] private bool enableInternalCollisionBreak = true;

    [Header("Debug")]
    [SerializeField] private bool debugLog = false;

    // internals
    private Rigidbody _rb;
    private AudioSource _audio;
    private bool _hasExploded = false;
    private bool _externalBreakTriggered = false;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _audio = GetComponent<AudioSource>();
    }

    /// <summary>
    /// External API: Called by BatDamageProxy to request a break via computed impact.
    /// This is the preferred method for bat-triggered destruction.
    /// </summary>
    public void BreakOnImpact(float impactForce)
    {
        BreakOnImpact(impactForce, Vector3.zero, Vector3.zero);
    }

    /// <summary>
    /// External API with contact info: Called by BatDamageProxy with additional context.
    /// </summary>
    public void BreakOnImpact(float impactForce, Vector3 contactPoint, Vector3 incomingVelocity)
    {
        if (_hasExploded) return;

        // Mark that an external source triggered this - prevents OnCollisionEnter from double-triggering
        _externalBreakTriggered = true;

        if (debugLog)
        {
            Debug.Log($"[Destructible] '{name}' BreakOnImpact called: impact={impactForce:F2}, threshold={BreakForceThreshold:F2}, " +
                      $"willBreak={impactForce >= BreakForceThreshold}");
        }

        if (impactForce >= BreakForceThreshold)
        {
            Debug.Log($"<color=yellow>[Destructible] '{name}' BROKEN BY: BAT (external trigger) | Impact: {impactForce:F2}</color>");
            Explode(contactPoint, incomingVelocity, impactForce, "BAT");
        }
    }

    /// <summary>
    /// Internal collision-based detection. Only triggers if:
    /// 1) enableInternalCollisionBreak is true
    /// 2) No external break has been triggered (prevents double-explosion from bat)
    /// </summary>
    private void OnCollisionEnter(Collision collision)
    {
        // Skip if external source (bat) already handled this
        if (_externalBreakTriggered || _hasExploded) return;

        // Skip if internal collision breaking is disabled
        if (!enableInternalCollisionBreak) return;

        // Skip collisions with the bat itself (it handles its own impact calculation)
        if (collision.collider.GetComponent<BatDamageProxy>() != null ||
            collision.collider.GetComponentInParent<BatDamageProxy>() != null)
        {
            return;
        }

        // Calculate impact from collision
        float impactForce = 0f;

        // Method 1: Use relative velocity and mass
        if (_rb != null)
        {
            impactForce = collision.relativeVelocity.magnitude * _rb.mass;
        }
        else
        {
            impactForce = collision.relativeVelocity.magnitude;
        }

        if (debugLog)
        {
            Debug.Log($"[Destructible] '{name}' internal collision with '{collision.collider.name}': " +
                      $"impact={impactForce:F2}, threshold={BreakForceThreshold:F2}");
        }

        if (impactForce >= BreakForceThreshold)
        {
            string breakCause = collision.collider.name;
            GameObject otherObject = collision.collider.gameObject;

            Debug.Log($"<color=cyan>[Destructible] '{name}' BROKEN BY: {breakCause} (internal collision) | " +
                      $"Impact: {impactForce:F2} | Other object: {otherObject.name}</color>");

            Vector3 contactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Vector3 inheritVelocity = _rb != null ? _rb.velocity : Vector3.zero;
            Explode(contactPoint, inheritVelocity, impactForce, breakCause);
        }
    }

    /// <summary>
    /// Main explosion function. Disables original object, spawns broken prefab, applies forces.
    /// </summary>
    private void Explode(Vector3 contactPoint, Vector3 inheritVelocity, float impactMetric, string breakSource = "UNKNOWN")
    {
        if (_hasExploded) return;
        _hasExploded = true;

        Debug.Log($"<color=orange>[Destructible] ═══ EXPLOSION TRIGGERED ═══\n" +
                  $"Object: '{name}'\n" +
                  $"Broken by: {breakSource}\n" +
                  $"Impact force: {impactMetric:F2}\n" +
                  $"Threshold: {BreakForceThreshold:F2}\n" +
                  $"Contact point: {contactPoint}\n" +
                  $"Velocity: {inheritVelocity}</color>");

        if (debugLog)
        {
            Debug.Log($"[Destructible] '{name}' EXPLODING! impact={impactMetric:F2}, " +
                      $"contactPoint={contactPoint}, inheritVelocity={inheritVelocity}");
        }

        // Disable all colliders and renderers in this object (root + children)
        foreach (var col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        foreach (var rend in GetComponentsInChildren<Renderer>())
            rend.enabled = false;

        // Disable rigidbody physics
        if (_rb != null)
        {
            _rb.isKinematic = true;
            _rb.detectCollisions = false;
        }

        // Play sound if assigned
        if (DestructionClip != null && _audio != null)
        {
            _audio.PlayOneShot(DestructionClip);
        }

        // Instantiate broken prefab
        if (BrokenPrefab == null)
        {
            Debug.LogWarning($"[Destructible] '{name}' has no BrokenPrefab assigned! Object will just disappear.");
            Destroy(gameObject, 0.5f); // Small delay to allow sound to play
            return;
        }

        GameObject brokenInstance = Instantiate(BrokenPrefab, transform.position, transform.rotation);

        if (debugLog)
        {
            Debug.Log($"[Destructible] Spawned broken prefab '{brokenInstance.name}' at {transform.position}");
        }

        // Validate broken prefab has the expected components
        Rigidbody[] pieceBodies = brokenInstance.GetComponentsInChildren<Rigidbody>();
        Renderer[] pieceRenderers = brokenInstance.GetComponentsInChildren<Renderer>();

        if (pieceBodies.Length == 0)
        {
            Debug.LogWarning($"[Destructible] BrokenPrefab '{BrokenPrefab.name}' has no Rigidbody components on children! " +
                            "Pieces won't have physics.");
        }

        if (pieceRenderers.Length == 0)
        {
            Debug.LogWarning($"[Destructible] BrokenPrefab '{BrokenPrefab.name}' has no Renderer components! " +
                            "Pieces won't be visible.");
        }

        // Ensure all piece renderers are enabled
        foreach (var rend in pieceRenderers)
        {
            if (rend != null)
                rend.enabled = true;
        }

        // Ensure all piece colliders are enabled
        foreach (var col in brokenInstance.GetComponentsInChildren<Collider>())
        {
            if (col != null)
                col.enabled = true;
        }

        // Apply inherited velocity and explosion force
        float impactScale = Mathf.Clamp(impactMetric / Mathf.Max(0.0001f, BreakForceThreshold), 0.5f, 6f);
        float explosionForceScaled = ExplosiveForce * impactScale;
        Vector3 explosionOrigin = contactPoint != Vector3.zero ? contactPoint : transform.position;

        if (debugLog)
        {
            Debug.Log($"[Destructible] Applying explosion: force={explosionForceScaled:F2}, " +
                      $"radius={ExplosiveRadius}, origin={explosionOrigin}, pieces={pieceBodies.Length}");
        }

        foreach (Rigidbody piece in pieceBodies)
        {
            if (piece == null) continue;

            // Ensure rigidbody is active
            piece.isKinematic = false;
            piece.detectCollisions = true;

            // Inherit incoming velocity
            piece.velocity = inheritVelocity;

            // Add explosion force
            piece.AddExplosionForce(explosionForceScaled, explosionOrigin, ExplosiveRadius);
        }

        // Start cleanup coroutine on the broken instance (not this object, which will be destroyed)
        StartCoroutine(FadeOutRigidBodies(brokenInstance, pieceBodies));
    }

    /// <summary>
    /// Waits for pieces to settle, then fades them out and destroys them.
    /// </summary>
    private IEnumerator FadeOutRigidBodies(GameObject brokenInstance, Rigidbody[] pieces)
    {
        if (pieces == null || pieces.Length == 0)
        {
            if (brokenInstance != null)
                Destroy(brokenInstance);
            Destroy(gameObject);
            yield break;
        }

        WaitForSeconds pollWait = new WaitForSeconds(PieceSleepCheckDelay);

        // Wait until all piece rigidbodies go to sleep (with timeout)
        float maxWaitTime = 30f; // Don't wait forever
        float waitTimer = 0f;

        while (waitTimer < maxWaitTime)
        {
            int sleepingCount = 0;
            foreach (var rb in pieces)
            {
                if (rb == null)
                    sleepingCount++;
                else if (rb.IsSleeping())
                    sleepingCount++;
            }

            if (sleepingCount >= pieces.Length) break;

            waitTimer += PieceSleepCheckDelay;
            yield return pollWait;
        }

        // Additional delay before cleanup
        yield return new WaitForSeconds(PieceDestroyDelay);

        // Gather renderers for the pieces (some may have been destroyed)
        Renderer[] pieceRenderers = new Renderer[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] != null)
                pieceRenderers[i] = pieces[i].GetComponent<Renderer>();
        }

        // Remove colliders and rigidbodies so pieces become purely visual while fading
        foreach (var rb in pieces)
        {
            if (rb == null) continue;
            var col = rb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Destroy(rb);
        }

        // Fade / sink pieces down and then destroy
        float timer = 0f;
        while (timer < 1f)
        {
            float step = Time.deltaTime * PieceFadeSpeed;
            foreach (Renderer rend in pieceRenderers)
            {
                if (rend == null) continue;
                float sizeY = Mathf.Max(0.0001f, rend.bounds.size.y);
                rend.transform.Translate(Vector3.down * (step / sizeY), Space.World);
            }
            timer += step;
            yield return null;
        }

        // Destroy the broken instance
        if (brokenInstance != null)
            Destroy(brokenInstance);

        // Finally destroy original root (the intact object)
        Destroy(gameObject);
    }
} 