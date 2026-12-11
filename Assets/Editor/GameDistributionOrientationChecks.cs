using System;
using System.IO;
using System.Reflection;
using UnityEngine;

/// <summary>Exercise the actual session controller without SDK mocks or a user save.</summary>
public static class GameDistributionOrientationChecks
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static GameDistributionSession session;
    private static void Set(string name, object value) => typeof(GameDistributionSession).GetField(name, Fields).SetValue(session, value);
    private static void Invoke(string name, params object[] args) => typeof(GameDistributionSession).GetMethod(name, Fields).Invoke(session, args);
    private static void Require(bool value, string description) { if (!value) throw new Exception(description); }
    private static void Reset()
    {
        foreach (string field in new[] { "waitingForSdk", "orientationBlocked", "requesting", "opened", "applicationPaused" }) Set(field, false);
        Set("focused", true); Set("savedScale", 1f);
        typeof(GameIsReady).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Time.timeScale = 1; AudioListener.pause = false;
    }
    public static void Run()
    {
        float originalScale = Time.timeScale;
        bool originalAudio = AudioListener.pause;
        var instanceField = typeof(GameDistributionSession).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        object originalInstance = instanceField.GetValue(null);
        var root = new GameObject("GDOrientationChecks");
        session = root.AddComponent<GameDistributionSession>();
        instanceField.SetValue(null, session);
        try
        {
            Reset();
            GameDistributionSession.SetPortraitOrientation(false, 844, 390);
            Require(!GameDistributionSession.BlocksGameplay && Time.timeScale == 1, "Desktop landscape must remain playable.");
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            Require(GameDistributionSession.BlocksGameplay && Time.timeScale == 0 && AudioListener.pause, "Mobile landscape must pause time, sound and input.");
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            GameDistributionSession.SetPortraitOrientation(true, 0, 0);
            Require(GameDistributionSession.BlocksGameplay, "Repeated/invalid resize must not clear orientation pause.");
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(!GameDistributionSession.BlocksGameplay && Time.timeScale == 1 && !AudioListener.pause, "Portrait must resume automatically without Continue.");

            Reset(); Time.timeScale = .5f;
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(Time.timeScale == .5f, "Rotation must preserve the previous time scale.");

            Reset(); Time.timeScale = 0;
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(Time.timeScale == 0 && AudioListener.pause, "An open menu must remain paused after rotation.");

            Reset(); Invoke("OnApplicationFocus", false);
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(GameDistributionSession.BlocksGameplay && Time.timeScale == 0, "Rotation must preserve a background pause.");
            Invoke("OnApplicationFocus", true); Require(Time.timeScale == 1, "Returning focus must resume automatically.");

            Reset(); Invoke("BeginRequest");
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(Time.timeScale == 0 && GameDistributionSession.AdPending, "Portrait must not unpause an unfinished ad.");
            Set("opened", true); Invoke("EndRequest", new object[] { null });
            Require(Time.timeScale == 1 && !GameDistributionSession.BlocksGameplay, "An opened midroll must resume automatically in portrait.");

            Reset(); GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            Invoke("BeginRequest"); Invoke("EndRequest", new object[] { null });
            Require(Time.timeScale == 0 && GameDistributionSession.BlocksGameplay, "Ad completion must not resume a landscape game.");
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(Time.timeScale == 1 && !GameDistributionSession.BlocksGameplay, "Portrait after ad no-fill must not leave the game stuck at zero time scale.");

            Reset(); Set("waitingForSdk", true); Time.timeScale = 0;
            GameDistributionSession.SetPortraitOrientation(true, 844, 390);
            Set("waitingForSdk", false);
            GameDistributionSession.SetPortraitOrientation(true, 390, 844);
            Require(Time.timeScale == 1, "Rotation during SDK startup must preserve the intended running scale.");

            Directory.CreateDirectory("tasks/gamedistribution-20261209/rotation");
            File.WriteAllText("tasks/gamedistribution-20261209/rotation/orientation-checks.txt",
                "PASS: actual C# session controller; mobile landscape pause/time/audio/input, automatic portrait resume, repeated/invalid resize, custom time scale, menu/background pause preservation, automatic focus/ad resume, unfinished ad, ad completion while rotated, SDK startup, desktop unaffected.");
            Debug.Log("GD_ORIENTATION_CHECKS_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            instanceField.SetValue(null, originalInstance);
            typeof(GameIsReady).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Time.timeScale = originalScale; AudioListener.pause = originalAudio;
        }
    }
}
