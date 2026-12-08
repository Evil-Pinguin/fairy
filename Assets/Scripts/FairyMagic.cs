using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// First playable magic ability: hold Q to charge an orb, release Q to launch it.
/// The projectile is visual and physical only for now; interactive targets come in the next step.
/// </summary>
public sealed class FairyMagic : MonoBehaviour
{
    [Header("Charging")]
    [SerializeField] private KeyCode castKey = KeyCode.Q;
    [SerializeField] private float maxChargeTime = 1.5f;
    [SerializeField] private float minLaunchSpeed = 10f;
    [SerializeField] private float maxLaunchSpeed = 22f;

    [Header("Orb")]
    [SerializeField] private float orbRadius = 0.22f;
    [SerializeField] private float handHeight = 1.2f;
    [SerializeField] private float handForwardOffset = 0.48f;
    [SerializeField] private float handSideOffset = 0.38f;
    [SerializeField] private float projectileLifetime = 4f;

    private readonly List<Projectile> projectiles = new List<Projectile>();
    private Camera aimCamera;
    private Material orbMaterial;
    private GameObject heldOrb;
    private Light heldLight;
    private float chargeTime;
    private bool isCharging;

    private sealed class Projectile
    {
        public GameObject orb;
        public Vector3 velocity;
        public float age;
    }

    private void Awake()
    {
        aimCamera = Camera.main;
        orbMaterial = CreateOrbMaterial();
    }

    private void Update()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (Input.GetKeyDown(castKey))
        {
            BeginCharging();
        }

        if (isCharging && Input.GetKey(castKey))
        {
            chargeTime = Mathf.Min(chargeTime + Time.deltaTime, maxChargeTime);
            UpdateHeldOrb();
        }

        if (isCharging && Input.GetKeyUp(castKey))
        {
            ReleaseOrb();
        }

        UpdateProjectiles();
    }

    private void BeginCharging()
    {
        if (isCharging)
        {
            return;
        }

        isCharging = true;
        chargeTime = 0f;
        heldOrb = CreateOrb("Charged Fairy Orb");
        heldLight = heldOrb.GetComponentInChildren<Light>();
        UpdateHeldOrb();
    }

    private void UpdateHeldOrb()
    {
        if (heldOrb == null)
        {
            return;
        }

        Transform view = aimCamera != null ? aimCamera.transform : transform;
        Vector3 handPosition = transform.position
            + Vector3.up * handHeight
            + transform.right * handSideOffset
            + view.forward * handForwardOffset;

        float charge = maxChargeTime <= 0f ? 1f : chargeTime / maxChargeTime;
        float scale = orbRadius * 2f * Mathf.Lerp(0.75f, 1.65f, charge);
        heldOrb.transform.position = handPosition;
        heldOrb.transform.localScale = Vector3.one * scale;

        if (heldLight != null)
        {
            heldLight.intensity = Mathf.Lerp(1.2f, 3.5f, charge);
            heldLight.range = Mathf.Lerp(3f, 6f, charge);
        }
    }

    private void ReleaseOrb()
    {
        if (heldOrb == null)
        {
            isCharging = false;
            return;
        }

        Transform view = aimCamera != null ? aimCamera.transform : transform;
        Vector3 direction = view.forward.normalized;
        float charge = maxChargeTime <= 0f ? 1f : Mathf.Clamp01(chargeTime / maxChargeTime);
        float speed = Mathf.Lerp(minLaunchSpeed, maxLaunchSpeed, charge);

        heldOrb.transform.localScale = Vector3.one * (orbRadius * 2f * Mathf.Lerp(0.75f, 1.65f, charge));
        heldOrb.transform.position += direction * 0.35f;

        TrailRenderer trail = heldOrb.GetComponent<TrailRenderer>();
        if (trail != null)
        {
            trail.emitting = true;
        }

        projectiles.Add(new Projectile
        {
            orb = heldOrb,
            velocity = direction * speed,
            age = 0f
        });

        heldOrb = null;
        heldLight = null;
        isCharging = false;
        chargeTime = 0f;
    }

    private void UpdateProjectiles()
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            Projectile projectile = projectiles[i];
            if (projectile.orb == null)
            {
                projectiles.RemoveAt(i);
                continue;
            }

            float step = projectile.velocity.magnitude * Time.deltaTime;
            Vector3 direction = projectile.velocity.normalized;
            RaycastHit[] hits = Physics.SphereCastAll(
                projectile.orb.transform.position,
                orbRadius * 0.65f,
                direction,
                step,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool collided = false;
            float nearestDistance = float.MaxValue;
            for (int hitIndex = 0; hitIndex < hits.Length; hitIndex++)
            {
                Transform hitTransform = hits[hitIndex].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                {
                    continue;
                }

                if (hits[hitIndex].distance < nearestDistance)
                {
                    nearestDistance = hits[hitIndex].distance;
                    collided = true;
                }
            }

            if (collided)
            {
                Destroy(projectile.orb);
                projectiles.RemoveAt(i);
                continue;
            }

            projectile.orb.transform.position += projectile.velocity * Time.deltaTime;
            projectile.age += Time.deltaTime;

            if (projectile.age >= projectileLifetime)
            {
                Destroy(projectile.orb);
                projectiles.RemoveAt(i);
            }
        }
    }

    private GameObject CreateOrb(string objectName)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = objectName;
        orb.transform.localScale = Vector3.one * (orbRadius * 2f);
        Destroy(orb.GetComponent<Collider>());

        Renderer orbRenderer = orb.GetComponent<Renderer>();
        if (orbRenderer != null && orbMaterial != null)
        {
            orbRenderer.sharedMaterial = orbMaterial;
        }

        GameObject lightObject = new GameObject("Orb Glow");
        lightObject.transform.SetParent(orb.transform, false);
        Light pointLight = lightObject.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(0.35f, 0.9f, 1f);
        pointLight.intensity = 1.5f;
        pointLight.range = 4f;
        pointLight.shadows = LightShadows.None;

        TrailRenderer trail = orb.AddComponent<TrailRenderer>();
        trail.time = 0.28f;
        trail.startWidth = orbRadius * 1.15f;
        trail.endWidth = 0f;
        trail.sharedMaterial = orbMaterial;
        trail.startColor = new Color(0.55f, 0.96f, 1f, 0.9f);
        trail.endColor = new Color(0.55f, 0.7f, 1f, 0f);
        trail.emitting = false;

        return orb;
    }

    private Material CreateOrbMaterial()
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader);
        material.name = "FAYA Ether Orb (runtime)";
        material.color = new Color(0.42f, 0.88f, 1f, 1f);
        material.SetFloat("_Metallic", 0.08f);
        material.SetFloat("_Glossiness", 0.9f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", new Color(0.12f, 0.75f, 1f, 1f));
        return material;
    }

    private void OnDestroy()
    {
        if (heldOrb != null)
        {
            Destroy(heldOrb);
        }

        for (int i = 0; i < projectiles.Count; i++)
        {
            if (projectiles[i].orb != null)
            {
                Destroy(projectiles[i].orb);
            }
        }

        if (orbMaterial != null)
        {
            Destroy(orbMaterial);
        }
    }
}
