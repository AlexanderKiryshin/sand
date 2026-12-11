using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Regression for the pause screen intercepting SDK ad controls.</summary>
[InitializeOnLoad]
public static class GameDistributionAdOverlayChecks
{
    private const string Request = "Temp/gd-ad-overlay-check";
    private const string Report = "tasks/gamedistribution-20261209/no-continue/checks.txt";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static GameDistributionAdOverlayChecks() { EditorApplication.update += Poll; }
    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string mode = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        try
        {
            Run();
            if (mode == "build") GameDistributionBuild.Build();
        }
        catch (Exception error) { File.WriteAllText(Report, "FAIL " + error); Debug.LogException(error); }
    }
    public static void Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Report));
        var instanceField = typeof(GameDistributionSession).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        object original = instanceField.GetValue(null);
        float scale = Time.timeScale;
        bool audio = AudioListener.pause;
        var root = new GameObject("GDAdOverlayRegression");
        var session = root.AddComponent<GameDistributionSession>();
        instanceField.SetValue(null, session);
        void Set(string field, object value) => typeof(GameDistributionSession).GetField(field, Private).SetValue(session, value);
        void Call(string method, params object[] args) => typeof(GameDistributionSession).GetMethod(method, Private).Invoke(session, args);
        void Require(bool value, string message) { if (!value) throw new Exception(message); }
        try
        {
            Set("waitingForSdk", false);
            Time.timeScale = 1;
            Call("BeginRequest"); Call("LateUpdate");
            Require(root.GetComponentsInChildren<Canvas>(true).Length == 0,
                "The session must not create an extra start/resume UI over SDK controls.");
            Require(GameDistributionSession.BlocksGameplay && Time.timeScale == 0 && AudioListener.pause,
                "Hiding pause UI must retain the gameplay/audio pause during advertising.");
            Call("OnAdOpen", 1); Call("EndRequest", new object[] { null }); Call("LateUpdate");
            Require(!GameDistributionSession.BlocksGameplay && Time.timeScale == 1,
                "Closing preroll must return directly to gameplay.");
            Call("BeginRequest"); Call("OnAdOpen", 2); Call("LateUpdate");
            int callbacks = 0;
            Call("EndRequest", (Action)(() => callbacks++)); Call("LateUpdate");
            Require(!GameDistributionSession.BlocksGameplay && Time.timeScale == 1 && !AudioListener.pause && callbacks == 1,
                "Closing midroll/rewarded must resume automatically and deliver its callback once.");
            Call("OnApplicationFocus", false); Call("BeginRequest");
            Call("EndRequest", (Action)(() => callbacks++));
            Require(Time.timeScale == 0 && callbacks == 2, "Ad completion in background must retain the visibility pause.");
            Call("OnApplicationPause", true); Call("OnApplicationFocus", true);
            Require(Time.timeScale == 0, "Focus alone must not clear an application pause.");
            Call("OnApplicationPause", false);
            Require(Time.timeScale == 1 && !AudioListener.pause, "Returning to the game must resume without Continue.");
            File.WriteAllText(Report, "PASS: no session UI; automatic resume after startup/midroll/rewarded and visibility return; callbacks once; time/audio pause during advertising and background preserved.");
            Debug.Log("GD_AD_OVERLAY_CHECKS_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            instanceField.SetValue(null, original);
            typeof(GameIsReady).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Time.timeScale = scale; AudioListener.pause = audio;
        }
    }
}
