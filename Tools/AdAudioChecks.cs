// Compile with AdPlatformStubs.cs and production SandPlatform.cs, GameAudio.cs, AdManager.cs and RewardedAttempt.cs.
// Only engine and SDK boundaries are substituted; no player saves or real ads.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using MirraGames.SDK;

#if !UNITY_5_3_OR_NEWER
static class AdAudioChecks
{
    static int checks;
    static void Check(bool value, string message)
    { if (!value) throw new Exception("FAIL: " + message); checks++; Console.WriteLine("PASS: " + message); }
    static void Call(object target, string name, params object[] args) => target.GetType()
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(target, args);
    static T Field<T>(object target, string name) => (T)target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    static GameAudio Audio()
    {
        if (GameAudio.Instance != null) { Call(GameAudio.Instance, "OnDisable"); Call(GameAudio.Instance, "OnDestroy"); }
        PlayerPrefs.Values.Clear(); GameProgressStore.NoAds = false;
        Time.timeScale = 1; Time.unscaledTime = Time.realtimeSinceStartup = 100;
        AudioListener.pause = false; YG.YG2.isPauseGame = false; YG.YG2.nowAdsShow = false;
        var audio = new GameAudio(); Call(audio, "Awake"); Call(audio, "OnEnable");
        typeof(GameAudio).GetField("pourAnimator", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(audio, new SandPourAnimator { ActiveGrainCount = 20 });
        Call(audio, "Update");
        Check(Field<AudioSource>(audio, "sandSource").isPlaying, "fixture starts real GameAudio sand loop");
        return audio;
    }
    static void Silent(GameAudio audio, string scenario)
    {
        foreach (string field in new[] { "audioSource", "sandSource", "musicSource" })
        {
            var voice = Field<AudioSource>(audio, field);
            Check(voice.mute && !voice.isPlaying, scenario + ": " + field + " is muted and stopped/paused");
        }
        Check(Field<AudioSource>(audio, "sandSource").volume == 0, scenario + ": sand fade cannot leak into ad");
    }
    static void Main()
    {
        foreach (bool rewarded in new[] { true, false })
        foreach (bool success in new[] { true, false })
        {
            var audio = Audio(); var manager = new AdManager(); MirraSDK.Ads = new FakeAds();
            bool silentAtRequest = false;
            MirraSDK.Ads.AtRequest = () =>
            {
                var sand = Field<AudioSource>(audio, "sandSource");
                silentAtRequest = sand.mute && !sand.isPlaying && sand.volume == 0;
            };
            if (rewarded) manager.StartRewarded("1", "test", () => { }, () => { });
            else manager.ShowInterstitial();
            Check(silentAtRequest, "sand loop is stopped and muted before SDK ad request");
            Call(audio, "Update"); audio.PlayTap();
            Silent(audio, "ad pending without focus loss");
            Call(audio, "OnApplicationFocus", false); Call(audio, "OnApplicationFocus", true);
            audio.SetSoundsEnabled(true); audio.SetMusicEnabled(true);
            Silent(audio, "focus and settings cannot resume ad audio");
            MirraSDK.Ads.Open?.Invoke(); MirraSDK.Ads.Close(success);
            Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "close/cancel permits active sand to resume");
        }
        {
            var audio = Audio(); var manager = new AdManager(); MirraSDK.Ads = new FakeAds { Throw = true };
            manager.StartRewarded("1", "test", () => { }, () => { }); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "SDK exception releases audio suspension");
            MirraSDK.Ads = new FakeAds(); manager.StartRewarded("1", "test", () => { }, () => { });
            audio.SetSoundsEnabled(false); MirraSDK.Ads.Close(false); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").mute, "user mute survives ad close");
        }
        {
            var audio = Audio(); var manager = new AdManager(); MirraSDK.Ads = new FakeAds();
            manager.StartRewarded("1", "test", () => { }, () => { });
            Call(audio, "OnApplicationFocus", false); MirraSDK.Ads.Close(false);
            Silent(audio, "ad close while backgrounded");
            Call(audio, "OnApplicationFocus", true); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "focus return resumes only after ad close");
            YG.YG2.isPauseGame = true; YG.YG2.onPauseGame?.Invoke(true);
            Silent(audio, "platform pause event");
            YG.YG2.isPauseGame = false; YG.YG2.onPauseGame?.Invoke(false); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "platform resume restores active sand");
        }
        {
            var audio = Audio(); var manager = new AdManager(); MirraSDK.Ads = new FakeAds();
            manager.StartRewarded("1", "first", () => { }, () => { });
            Action<bool> oldClose = MirraSDK.Ads.Close;
            manager.ShowInterstitial(); Action<bool> interClose = MirraSDK.Ads.Close;
            oldClose(false); Call(audio, "Update"); Silent(audio, "closing one request retains the other audio pause");
            interClose(false); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "last request releases audio pause");
            manager.StartRewarded("1", "second", () => { }, () => { });
            oldClose(true); Call(audio, "Update"); Silent(audio, "stale callback cannot resume a new ad");
            Call(manager, "OnDestroy"); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "manager destruction releases owned audio pauses");
        }
        {
            var audio = Audio(); var manager = new AdManager(); MirraSDK.Ads = new FakeAds { Throw = true };
            manager.ShowInterstitial(); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "interstitial exception releases audio pause");
            GameProgressStore.NoAds = true;
            manager.StartRewarded("1", "entitlement", () => { }, () => { }); Call(audio, "Update");
            Check(Field<AudioSource>(audio, "sandSource").isPlaying, "no-video entitlement leaves audio playing");
        }
        Console.WriteLine(checks + " ad audio checks passed.");
    }
}

#endif

#if !UNITY_5_3_OR_NEWER
namespace UnityEngine
{
    public class MonoBehaviour
    {
        public GameObject gameObject = new GameObject(); public bool isActiveAndEnabled = true;
        protected static T FindObjectOfType<T>() where T : class => null;
        protected static void Destroy(object value) { }
    }
    public class GameObject { public T AddComponent<T>() where T : new() => new T(); }
    public class SerializeField : Attribute { }
    public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { } }
    public static class Time
    { public static float time = 10, timeScale = 1, unscaledTime = 100, realtimeSinceStartup = 100, deltaTime = .1f, unscaledDeltaTime = .1f; }
    public static class AudioListener { public static bool pause; }
    public class AudioClip { }
    public class AudioSource
    {
        public bool playOnAwake, loop, ignoreListenerPause, mute, isPlaying;
        public float volume, spatialBlend; public int priority; public AudioClip clip;
        public void Play() { isPlaying = true; } public void PlayOneShot(AudioClip value, float scale = 1) { isPlaying = true; }
        public void Stop() { isPlaying = false; } public void Pause() { paused = isPlaying; isPlaying = false; }
        bool paused; public void UnPause() { if (paused) isPlaying = true; paused = false; }
    }
    public static class Resources { public static T Load<T>(string name) where T : new() => new T(); }
    public static class Mathf
    {
        public static float Clamp01(float x) => Math.Max(0, Math.Min(1, x));
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float MoveTowards(float a, float b, float d) => Math.Abs(b - a) <= d ? b : a + Math.Sign(b - a) * d;
    }
    public static class PlayerPrefs
    { public static Dictionary<string, int> Values = new Dictionary<string, int>();
      public static int GetInt(string key, int fallback) => Values.ContainsKey(key) ? Values[key] : fallback;
      public static void SetInt(string key, int value) { Values[key] = value; } public static void Save() { } }
}
#endif
namespace YG
{
    public static class YG2
    { public static bool isPauseGame, nowAdsShow; public static Action<bool> onPauseGame;
      public static Action onOpenAnyAdv, onCloseAnyAdv, onErrorAnyAdv; }
}
public class ConveyorBelt : MonoBehaviour { public event Action<Bucket> OnBucketFilled; }
public class SandCollector : MonoBehaviour { public event Action<byte, int> OnGrainCollected; }
public class WinConditionChecker : MonoBehaviour { public event Action OnLevelComplete; }
public class SandPourAnimator : MonoBehaviour { public int ActiveGrainCount; }
public class LevelIntroSandAnimator : MonoBehaviour { public bool IsPlaying; }
public class Bucket { }
public class BucketCompletionAnimation { public const float Duration = .5f; }
public static class GameSdkReadiness { public static bool IsReady = true; }
public static class ProgressSaveService { public static int CurrentLevelIndex = 1; }
public static class GameProgressStore
{ public static bool NoAds; public static bool IsPreview => true;
  public static bool GetBool(string key, bool fallback = false) => key == "no_ads" ? NoAds : fallback;
  public static void SetBool(string key, bool value) { } }
public static class Analytic
{ public static void RewardedStarted(string a, string b) { } public static void RewardedWatched(string a, string b) { }
  public static void AdShown(string a, string b, string c) { } }
namespace MirraGames.SDK
{
    public static class MirraSDK
    { public static FakeAds Ads = new FakeAds(); public static class Time { public static float Scale; } }
    public class FakeAds
    {
        public bool IsRewardedReady = true, IsInterstitialReady = true, Throw;
        public Action Open, AtRequest; public Action<bool> Close;
        public void InvokeRewarded(Action open, Action<bool> close, string tag)
        { AtRequest?.Invoke(); if (Throw) throw new Exception("SDK failure"); Open = open; Close = close; }
        public void InvokeInterstitial(Action open, Action<bool> close) => InvokeRewarded(open, close, "interstitial");
    }
}
