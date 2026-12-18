#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using MirraGames.SDK;
using UnityEditor;
using UnityEngine;

// Copy into Assets/Editor in the disposable audio validation project.
[InitializeOnLoad]
public static class AdAudioUnityChecks
{
    const string Key = "Sand.AdAudioUnityChecks";
    static AdAudioUnityChecks() { EditorApplication.update += Tick; }
    public static void Run() { SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
    static void Tick()
    {
        if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying && UnityEngine.Object.FindObjectOfType<AdAudioUnityRunner>() == null)
            new GameObject("AdAudioUnityRunner").AddComponent<AdAudioUnityRunner>();
    }
    public static void Finish(bool passed, string message)
    {
        File.WriteAllText("result.txt", (passed ? "PASS: " : "FAIL: ") + message);
        SessionState.SetBool(Key, false); EditorApplication.Exit(passed ? 0 : 1);
    }
}
public class AdAudioUnityRunner : MonoBehaviour
{
    IEnumerator Start()
    {
        IEnumerator checks = Check();
        while (true)
        {
            object step;
            try { if (!checks.MoveNext()) break; step = checks.Current; }
            catch (Exception error) { AdAudioUnityChecks.Finish(false, error.ToString()); yield break; }
            yield return step;
        }
        AdAudioUnityChecks.Finish(true, "Native AudioSources stop before rewarded/interstitial, remain stopped during updates/focus changes, and resume after close; platform pause stops sand immediately.");
    }
    static AudioSource Voice(GameAudio audio, string name) => (AudioSource)typeof(GameAudio)
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(audio);
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    static void Silent(GameAudio audio)
    {
        foreach (string field in new[] { "audioSource", "sandSource", "musicSource" })
        {
            var source = Voice(audio, field);
            Require(source.mute && !source.isPlaying, field + " remains active under advertising");
        }
        Require(Voice(audio, "sandSource").volume == 0, "sand source retains a fade tail");
    }
    IEnumerator Check()
    {
        Application.runInBackground = true;
        new GameObject("Pour").AddComponent<SandPourAnimator>().ActiveGrainCount = 20;
        var audio = new GameObject("Audio").AddComponent<GameAudio>();
        var manager = new GameObject("Ads").AddComponent<AdManager>();
        Time.timeScale = 1; AudioListener.pause = false;
        yield return new WaitForSecondsRealtime(.5f);
        Require(Voice(audio, "sandSource").clip != null && Voice(audio, "sandSource").isPlaying, "native sand loop did not start");
        foreach (bool rewarded in new[] { true, false })
        {
            bool stoppedBeforeRequest = false;
            MirraSDK.Ads = new FakeAds();
            MirraSDK.Ads.AtRequest = () => stoppedBeforeRequest = !Voice(audio, "sandSource").isPlaying && Voice(audio, "sandSource").mute;
            if (rewarded) manager.StartRewarded("1", "native-test", () => { }, () => { });
            else manager.ShowInterstitial();
            Require(stoppedBeforeRequest, "native loop was not stopped synchronously before SDK request");
            Silent(audio);
            yield return null;
            audio.SendMessage("OnApplicationFocus", false); audio.SendMessage("OnApplicationFocus", true);
            yield return null;
            audio.PlayTap(); Silent(audio);
            MirraSDK.Ads.Open?.Invoke(); MirraSDK.Ads.Close(true);
            yield return null;
            Require(Voice(audio, "sandSource").isPlaying, "native sand loop failed to resume after close");
        }
        YG.YG2.isPauseGame = true; YG.YG2.onPauseGame?.Invoke(true); Silent(audio);
        yield return null;
        Silent(audio);
        YG.YG2.isPauseGame = false; YG.YG2.onPauseGame?.Invoke(false);
        yield return null;
        Require(Voice(audio, "sandSource").isPlaying, "native sand loop failed to resume after platform pause");
    }
}
#endif
