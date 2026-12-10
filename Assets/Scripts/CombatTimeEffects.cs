using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coordinates brief gameplay time-dilation requests without letting overlapping effects
/// overwrite each other's scale or restore a paused/cinematic game to the wrong value.
/// </summary>
[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
public sealed class CombatTimeEffects : MonoBehaviour
{
    public struct Handle
    {
        internal int Id;
        public bool IsValid => Id != 0;
    }

    private sealed class TimeScaleRequest
    {
        public int Id;
        public Object Owner;
        public float Scale;
        public float StartTime;
        public float TotalDuration;
        public float FadeInDuration;
        public float FadeOutDuration;

        public float Evaluate(float now)
        {
            float elapsed = Mathf.Max(0f, now - StartTime);
            if (elapsed >= TotalDuration)
            {
                return 1f;
            }

            if (FadeInDuration > 0f && elapsed < FadeInDuration)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / FadeInDuration);
                return Mathf.Lerp(1f, Scale, progress);
            }

            float fadeOutStartsAt = TotalDuration - FadeOutDuration;
            if (FadeOutDuration > 0f && elapsed >= fadeOutStartsAt)
            {
                float progress = Mathf.SmoothStep(0f, 1f, (elapsed - fadeOutStartsAt) / FadeOutDuration);
                return Mathf.Lerp(Scale, 1f, progress);
            }

            return Scale;
        }
    }

    private static CombatTimeEffects instance;
    private static int nextRequestId;

    private readonly List<TimeScaleRequest> requests = new List<TimeScaleRequest>();
    private float baseTimeScale = 1f;
    private float lastAppliedTimeScale = 1f;
    private bool hasAppliedTimeScale;

    public static Handle RequestSlowMotion(Object owner, float scale, float totalDuration,
        float fadeInDuration, float fadeOutDuration)
    {
        if (!IsOwnerActive(owner) || totalDuration <= 0f || scale <= 0f)
        {
            return default(Handle);
        }

        CombatTimeEffects coordinator = GetOrCreate();
        coordinator.ObserveExternalTimeScale();
        if (coordinator.IsGameplayTimeEffectBlocked())
        {
            return default(Handle);
        }

        int id = ++nextRequestId;
        if (id == 0)
        {
            id = ++nextRequestId;
        }

        float safeDuration = Mathf.Max(0.01f, totalDuration);
        float safeFadeIn = Mathf.Clamp(fadeInDuration, 0f, safeDuration);
        float safeFadeOut = Mathf.Clamp(fadeOutDuration, 0f, safeDuration - safeFadeIn);
        coordinator.requests.Add(new TimeScaleRequest
        {
            Id = id,
            Owner = owner,
            Scale = Mathf.Clamp(scale, 0.01f, 1f),
            StartTime = Time.unscaledTime,
            TotalDuration = safeDuration,
            FadeInDuration = safeFadeIn,
            FadeOutDuration = safeFadeOut
        });

        return new Handle { Id = id };
    }

    public static Handle RequestHitStop(Object owner, float duration, float scale, float fadeOutDuration)
    {
        return RequestSlowMotion(owner, scale, duration, 0.005f, fadeOutDuration);
    }

    public static void Release(Handle handle)
    {
        if (!handle.IsValid || instance == null)
        {
            return;
        }

        instance.RemoveRequest(handle.Id);
    }

    private static CombatTimeEffects GetOrCreate()
    {
        if (instance != null)
        {
            return instance;
        }

        instance = FindObjectOfType<CombatTimeEffects>();
        if (instance != null)
        {
            return instance;
        }

        GameObject coordinatorObject = new GameObject("FAYA Combat Time Effects");
        instance = coordinatorObject.AddComponent<CombatTimeEffects>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        baseTimeScale = Mathf.Max(0f, Time.timeScale);
        lastAppliedTimeScale = Time.timeScale;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        ObserveExternalTimeScale();
        RemoveExpiredOrUnavailableRequests();

        if (requests.Count == 0 || IsGameplayTimeEffectBlocked())
        {
            requests.Clear();
            RestoreBaseTimeScale();
            return;
        }

        float combinedScale = 1f;
        float now = Time.unscaledTime;
        for (int i = 0; i < requests.Count; i++)
        {
            combinedScale = Mathf.Min(combinedScale, requests[i].Evaluate(now));
        }

        float desiredTimeScale = baseTimeScale * combinedScale;
        if (!Mathf.Approximately(Time.timeScale, desiredTimeScale))
        {
            Time.timeScale = desiredTimeScale;
        }
        lastAppliedTimeScale = desiredTimeScale;
        hasAppliedTimeScale = true;
    }

    private void ObserveExternalTimeScale()
    {
        if (hasAppliedTimeScale)
        {
            if (!Mathf.Approximately(Time.timeScale, lastAppliedTimeScale))
            {
                // Treat an external pause or slow effect as the new base instead of overwriting it.
                baseTimeScale = Mathf.Max(0f, Time.timeScale);
                hasAppliedTimeScale = false;
            }
        }
        else
        {
            baseTimeScale = Mathf.Max(0f, Time.timeScale);
        }
    }

    private bool IsGameplayTimeEffectBlocked()
    {
        if (baseTimeScale <= 0.001f || Time.timeScale <= 0.001f)
        {
            return true;
        }

        DialogueManager dialogueManager = DialogueManager.Instance;
        if (dialogueManager != null && dialogueManager.IsDialogueActive)
        {
            return true;
        }

        BattleDirector battleDirector = FindObjectOfType<BattleDirector>();
        if (battleDirector != null && battleDirector.IsCutscenePlaying)
        {
            return true;
        }

        DarkFayaEncounter darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        return darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying;
    }

    private void RemoveExpiredOrUnavailableRequests()
    {
        float now = Time.unscaledTime;
        for (int i = requests.Count - 1; i >= 0; i--)
        {
            TimeScaleRequest request = requests[i];
            if (!IsOwnerActive(request.Owner) || now - request.StartTime >= request.TotalDuration)
            {
                requests.RemoveAt(i);
            }
        }
    }

    private void RemoveRequest(int id)
    {
        for (int i = requests.Count - 1; i >= 0; i--)
        {
            if (requests[i].Id == id)
            {
                requests.RemoveAt(i);
                return;
            }
        }
    }

    private void RestoreBaseTimeScale()
    {
        if (hasAppliedTimeScale && Mathf.Approximately(Time.timeScale, lastAppliedTimeScale))
        {
            Time.timeScale = baseTimeScale;
        }

        lastAppliedTimeScale = Time.timeScale;
        hasAppliedTimeScale = false;
    }

    private static bool IsOwnerActive(Object owner)
    {
        if (owner == null)
        {
            return false;
        }

        Behaviour behaviour = owner as Behaviour;
        if (behaviour != null)
        {
            return behaviour.isActiveAndEnabled;
        }

        GameObject gameObject = owner as GameObject;
        return gameObject == null || gameObject.activeInHierarchy;
    }

    private void OnDestroy()
    {
        if (instance != this)
        {
            return;
        }

        RestoreBaseTimeScale();
        requests.Clear();
        instance = null;
    }
}
