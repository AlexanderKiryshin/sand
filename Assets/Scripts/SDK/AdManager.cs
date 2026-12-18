using System;
using System.Collections.Generic;
using MirraGames.SDK;
using UnityEngine;

public class AdManager : MonoBehaviour
{
    public static AdManager instance;

    private string placement;
    private string progress;
    private RewardedAttempt rewardedAttempt;
    private float requestStartedAt;
    private Action onInterstitialClosed;
    private bool isWindowOpen;
    private float lastRewardedTime = -999f;
    private readonly HashSet<object> audioPauseSources = new HashSet<object>();

    [SerializeField] private float rewardedMinInterval;
    [SerializeField] private bool disablePeriodicAds = true;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    public bool CanStartRewarded()
    {
        // The no_ads purchase disables interstitials only; rewards always require a video.
        if (SandPlatform.IsGameDistribution && GameDistributionSession.AdPending) return false;
        if (rewardedAttempt != null && !rewardedAttempt.IsSettled) return false;
        if (rewardedMinInterval > 0f && Time.unscaledTime - lastRewardedTime < rewardedMinInterval)
        {
            return false;
        }

        if (!GameSdkReadiness.IsReady) return false;

        try
        {
            return MirraSDK.Ads.IsRewardedReady;
        }
        catch
        {
            return false;
        }
    }

    public void StartRewarded(string progressMarker, string placementName, Action onSuccess, Action onNotReady)
    {
        if (SandPlatform.IsGameDistribution)
        {
            GameDistributionSession.ShowRewarded(placementName, onSuccess, onNotReady);
            return;
        }
        if (!CanStartRewarded()) { onNotReady?.Invoke(); return; }
        progress = progressMarker;
        placement = placementName;
        bool adOpened = false;
        RewardedAttempt attempt = null;
        attempt = new RewardedAttempt(() =>
        {
            ResumeAudio(attempt);
            if (rewardedAttempt == attempt) rewardedAttempt = null;
            RestoreTimeScale();
            if (adOpened) Analytic.RewardedWatched(progressMarker, placementName);
            onSuccess?.Invoke();
        }, () =>
        {
            ResumeAudio(attempt);
            if (rewardedAttempt == attempt) rewardedAttempt = null;
            RestoreTimeScale();
            onNotReady?.Invoke();
        });
        rewardedAttempt = attempt;
        requestStartedAt = Time.realtimeSinceStartup;
        lastRewardedTime = Time.unscaledTime;
        Analytic.RewardedStarted(progressMarker, placementName);
        try
        {
            PauseAudio(attempt);
            // Installed SDK signature is (onOpen, onClose(isSuccess), tag).
            MirraSDK.Ads.InvokeRewarded(() =>
            {
                if (adOpened || attempt.IsSettled) return;
                adOpened = true;
                Analytic.AdShown(progressMarker, placementName, "rewarded");
            }, watched => attempt.Complete(watched), placementName);
        }
        catch { attempt.Complete(false); }
    }

    public void ShowInterstitial(Action onClosed = null)
    {
        if (SandPlatform.IsGameDistribution)
        {
            GameDistributionSession.ShowInterstitial(onClosed);
            return;
        }
        object audioPauseSource = new object();
        onInterstitialClosed = onClosed;

        if (!GameSdkReadiness.IsReady || GameProgressStore.GetBool("no_ads"))
        {
            HandleInterstitialClosed();
            return;
        }

        try
        {
            if (MirraSDK.Ads.IsInterstitialReady)
            {
                string progressMarker = ProgressSaveService.CurrentLevelIndex.ToString();
                bool adOpened = false;
                PauseAudio(audioPauseSource);
                MirraSDK.Ads.InvokeInterstitial(() =>
                {
                    if (adOpened) return;
                    adOpened = true;
                    Analytic.AdShown(progressMarker, "interstitial", "interstitial");
                }, _ =>
                {
                    ResumeAudio(audioPauseSource);
                    HandleInterstitialClosed();
                });
            }
            else
            {
                HandleInterstitialClosed();
            }
        }
        catch
        {
            ResumeAudio(audioPauseSource);
            HandleInterstitialClosed();
        }
    }

    private void PauseAudio(object source)
    {
        audioPauseSources.Add(source);
        GameAudio.SetPlaybackSuspended(source, true);
    }

    private void ResumeAudio(object source)
    {
        audioPauseSources.Remove(source);
        GameAudio.SetPlaybackSuspended(source, false);
    }

    private void OnDestroy()
    {
        foreach (object source in audioPauseSources) GameAudio.SetPlaybackSuspended(source, false);
        audioPauseSources.Clear();
        if (instance == this) instance = null;
    }

    public void OnWindowEnabled(bool enabled)
    {
        isWindowOpen = enabled;
    }

    public bool IsWindowOpen => isWindowOpen;


    private void HandleInterstitialClosed()
    {
        RestoreTimeScale();
        Action cb = onInterstitialClosed;
        onInterstitialClosed = null;
        cb?.Invoke();
    }

    private static void RestoreTimeScale()
    {
        try
        {
            if (GameSdkReadiness.IsReady) MirraSDK.Time.Scale = 1f;
        }
        catch
        {
            // ignored
        }

        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (rewardedAttempt != null && Time.realtimeSinceStartup - requestStartedAt > 180)
            rewardedAttempt.Complete(false);
        if (disablePeriodicAds || isWindowOpen)
        {
            return;
        }
    }
}
