using System;
using MirraGames.SDK;
using UnityEngine;

/// <summary>GameDistribution ad, focus and orientation pauses without extra UI.</summary>
[DefaultExecutionOrder(10000)]
public sealed class GameDistributionSession : MonoBehaviour
{
    private static GameDistributionSession instance;
    private bool requesting, opened, focused = true;
    private bool applicationPaused;
    private bool waitingForSdk = true;
    private bool orientationBlocked;
    private readonly object orientationPauseSource = new object();
    private float savedScale = 1, startedAt, lastInterstitial = -999;
    private int requestId;
    private Action<bool> finishRequest;
    private bool OtherPauseReasons => waitingForSdk || requesting || !focused || applicationPaused;
    public static bool BlocksGameplay => instance != null && (instance.orientationBlocked || instance.OtherPauseReasons);
    public static bool AdPending => instance != null && instance.requesting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (!SandPlatform.IsGameDistribution) return;
        var root = new GameObject("GameDistributionSession");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<GameDistributionSession>();
        root.AddComponent<GameDistributionPortraitGuard>();
    }

    public static void SetPortraitOrientation(bool mobile, int width, int height)
    {
        if (instance == null || width <= 0 || height <= 0) return;
        bool blocked = mobile && width > height;
        if (instance.orientationBlocked == blocked) return;
        if (blocked && !instance.OtherPauseReasons) instance.savedScale = Time.timeScale;
        instance.orientationBlocked = blocked;
        GameIsReady.SetWindowOpen(instance.orientationPauseSource, blocked);
        if (blocked)
        {
            GameDistributionLocalStore.Flush(true);
            instance.EnforcePause();
        }
        else if (!instance.OtherPauseReasons) instance.RestorePlayback();
    }

    private System.Collections.IEnumerator Start()
    {
        yield return null;
        float waitingSince = Time.realtimeSinceStartup;
        while (!GameSdkReadiness.IsReady && Time.realtimeSinceStartup - waitingSince < 15) yield return null;
        waitingForSdk = false;
        RefreshPause();
        // Portal Play starts the game; no additional start/resume screen.
        if (GameSdkReadiness.IsReady) ShowInterstitial(null, true);
    }

    private void RefreshPause()
    {
        GameIsReady.SetWindowOpen(this, OtherPauseReasons);
        RestorePlayback();
    }

    public static void ShowInterstitial(Action continuation, bool preroll = false)
    {
        if (instance == null) { continuation?.Invoke(); return; }
        if (instance.requesting) return;
        if (!GameSdkReadiness.IsReady || (!preroll && Time.realtimeSinceStartup - instance.lastInterstitial < 120))
        { continuation?.Invoke(); return; }
        try
        {
            if (!MirraSDK.Ads.IsInterstitialReady) { continuation?.Invoke(); return; }
            instance.BeginRequest();
            int id = instance.requestId;
            bool settled = false;
            instance.finishRequest = _ => {
                if (settled || instance.requestId != id) return;
                settled = true;
                if (instance.opened) instance.lastInterstitial = Time.realtimeSinceStartup;
                instance.EndRequest(continuation);
            };
            Action<bool> complete = instance.finishRequest;
            MirraSDK.Ads.InvokeInterstitial(() => instance.OnAdOpen(id), complete);
        }
        catch { instance.finishRequest?.Invoke(false); }
    }

    public static void ShowRewarded(string placement, Action success, Action failure)
    {
        if (instance == null || instance.requesting || !GameSdkReadiness.IsReady) { failure?.Invoke(); return; }
        try
        {
            if (!MirraSDK.Ads.IsRewardedReady) { failure?.Invoke(); return; }
            instance.BeginRequest();
            int id = instance.requestId;
            bool settled = false;
            instance.finishRequest = watched => {
                if (settled || instance.requestId != id) return;
                settled = true;
                instance.EndRequest(watched ? success : failure);
            };
            Action<bool> complete = instance.finishRequest;
            MirraSDK.Ads.InvokeRewarded(() => instance.OnAdOpen(id), complete, placement);
        }
        catch { instance.finishRequest?.Invoke(false); }
    }

    private void BeginRequest()
    {
        if (!BlocksGameplay) savedScale = Time.timeScale;
        requestId++; requesting = true; opened = false; startedAt = Time.realtimeSinceStartup;
        GameIsReady.SetWindowOpen(this, true);
        EnforcePause();
    }

    private void OnAdOpen(int id)
    {
        if (requesting && id == requestId) opened = true;
    }

    private void EndRequest(Action continuation)
    {
        requesting = false; finishRequest = null;
        RefreshPause();
        continuation?.Invoke();
        if (BlocksGameplay) EnforcePause();
    }

    private void LateUpdate()
    {
        GameDistributionLocalStore.Flush();
        if (requesting && Time.realtimeSinceStartup - startedAt > 180)
        {
            bool visible = false;
            try { visible = MirraSDK.Ads.IsInterstitialVisible || MirraSDK.Ads.IsRewardedVisible; } catch { }
            if (!visible) finishRequest?.Invoke(false);
        }
        if (BlocksGameplay) EnforcePause();
        else { savedScale = Time.timeScale; AudioListener.pause = Time.timeScale <= 0; }
    }

    private void EnforcePause() { Time.timeScale = 0; AudioListener.pause = true; }
    private void RestorePlayback()
    {
        Time.timeScale = orientationBlocked || OtherPauseReasons ? 0 : savedScale;
        AudioListener.pause = Time.timeScale <= 0;
    }
    private void OnApplicationFocus(bool value)
    {
        if (!value && !BlocksGameplay) savedScale = Time.timeScale;
        focused = value;
        HandleVisibilityChange();
    }
    private void OnApplicationPause(bool value)
    {
        if (value && !BlocksGameplay) savedScale = Time.timeScale;
        applicationPaused = value;
        HandleVisibilityChange();
    }
    private void HandleVisibilityChange()
    {
        if (!focused || applicationPaused) GameDistributionLocalStore.Flush(true);
        RefreshPause();
    }

    private void OnApplicationQuit() => GameDistributionLocalStore.Flush(true);
}
