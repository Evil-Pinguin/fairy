using System.Collections;
using UnityEngine;

/// <summary>Controls the cinematic activation and lifetime of FAYA's Eden ultimate.</summary>
public sealed class UltimateController : MonoBehaviour
{
    [SerializeField] private KeyCode activationKey = KeyCode.G;
    [SerializeField, Min(0.5f)] private float domainRadius = 12f;
    [SerializeField, Min(1f)] private float domainDuration = 12f;
    [SerializeField, Min(0.1f)] private float cinematicDuration = 3.1f;
    [SerializeField] private bool freeActivationForBeta = true;

    private Player player;
    private UltimateEnergy energy;
    private CombatHealth health;
    private ThirdPersonCamera gameCamera;
    private DialogueManager dialogueManager;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private UltimateCinematicVfx cinematicVfx;
    private bool isPlaying;

    public bool IsPlaying => isPlaying;
    public bool IsDomainActive => FairyDomain.IsActive;
    public float DomainDuration => domainDuration;
    public bool FreeActivationForBeta => freeActivationForBeta;

    private void Awake()
    {
        player = GetComponent<Player>();
        energy = GetComponent<UltimateEnergy>();
        health = GetComponent<CombatHealth>();
        gameCamera = FindObjectOfType<ThirdPersonCamera>();
        dialogueManager = DialogueManager.Instance;
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
    }

    private void Update()
    {
        if (energy == null) energy = GetComponent<UltimateEnergy>();
        if (health == null) health = GetComponent<CombatHealth>();
        if (Time.timeScale <= 0.001f || !Input.GetKeyDown(activationKey) || isPlaying || player == null || energy == null ||
            health == null || !health.IsAlive || !player.IsFairyFormActive || player.IsAnnaFormActive || FairyDomain.IsActive)
            return;

        if (dialogueManager == null) dialogueManager = DialogueManager.Instance;
        if (dialogueManager != null && dialogueManager.IsDialogueActive) return;
        if (battleDirector == null) battleDirector = FindObjectOfType<BattleDirector>();
        if (battleDirector != null && battleDirector.IsCutscenePlaying) return;
        if (darkFayaEncounter == null) darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        if (darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying) return;

        if (freeActivationForBeta || energy.TrySpendAll())
            StartCoroutine(PlayUltimate());
    }

    private IEnumerator PlayUltimate()
    {
        isPlaying = true;
        Vector3 center = player.transform.position;
        Quaternion originalRotation = player.transform.rotation;
        player.SetCinematicInvulnerable(true);
        player.SetUltimateCinematicLock(true);

        GameObject vfxObject = new GameObject("FAYA Ultimate - Ascending Star Charge");
        cinematicVfx = vfxObject.AddComponent<UltimateCinematicVfx>();
        cinematicVfx.Initialize(center, domainRadius);
        cinematicVfx.SetCharge(0.24f);

        if (gameCamera == null) gameCamera = FindObjectOfType<ThirdPersonCamera>();
        if (gameCamera != null)
        {
            gameCamera.BeginCutscene();
            Vector3 back = -player.transform.forward;
            gameCamera.SetCutsceneShot(center + back * 4.2f + Vector3.up * 2.0f, center + Vector3.up * 1.2f);
        }

        float elapsed = 0f;
        while (elapsed < cinematicDuration * 0.28f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (cinematicVfx != null) cinematicVfx.SetCharge(0.52f);

        // Sweep past FAYA to reveal the scale of the forming celestial crown.
        if (gameCamera != null)
            gameCamera.SetCutsceneShot(center + player.transform.right * 2.8f +
                Vector3.up * 1.9f + player.transform.forward * 1.5f, center + Vector3.up * 2.0f);

        elapsed = 0f;
        while (elapsed < cinematicDuration * 0.22f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (cinematicVfx != null) cinematicVfx.SetCharge(0.76f);

        // A brief elevated view foreshadows the enormous invocation seal beneath the arena.
        if (gameCamera != null)
            gameCamera.SetCutsceneShot(center - player.transform.forward * 3.8f +
                Vector3.up * 6.2f + player.transform.right * 1.2f, center + Vector3.up * 0.4f);

        elapsed = 0f;
        while (elapsed < cinematicDuration * 0.22f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (cinematicVfx != null) cinematicVfx.SetCharge(0.92f);

        if (gameCamera != null)
            gameCamera.SetCutsceneShot(center - player.transform.forward * 8.5f +
                Vector3.up * 5.2f, center + Vector3.up * 2.1f);

        elapsed = 0f;
        while (elapsed < cinematicDuration * 0.28f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (cinematicVfx != null)
        {
            cinematicVfx.SetCharge(1f);
            cinematicVfx.Release();
        }

        GameObject domainObject = new GameObject("FAYA Ultimate - Eden Crown of Creation");
        FairyDomain domain = domainObject.AddComponent<FairyDomain>();
        domain.Initialize(center, domainRadius, domainDuration);

        if (gameCamera != null)
        {
            gameCamera.AddCameraShake(0.27f, 0.72f);
            gameCamera.AddImpactZoom(0.6f, 0.62f);
            gameCamera.EndCutscene();
        }
        player.transform.rotation = originalRotation;
        player.SetUltimateCinematicLock(false);
        player.SetCinematicInvulnerable(false);
        isPlaying = false;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.SetUltimateCinematicLock(false);
            player.SetCinematicInvulnerable(false);
        }
        if (gameCamera != null) gameCamera.EndCutscene();
        if (cinematicVfx != null)
        {
            cinematicVfx.Cancel();
            cinematicVfx = null;
        }
        isPlaying = false;
    }
}
