using System;
using System.Collections.Generic;
using System.Reflection;

// Test-only substitutes for the browser persistence boundary, compiled outside Unity.
namespace UnityEngine
{
    public static class Time { public static float realtimeSinceStartup; }
    public static class PlayerPrefs
    {
        public static bool Blocked;
        public static int Flushes;
        private static readonly Dictionary<string, object> data = new Dictionary<string, object>();
        private static void Check() { if (Blocked) throw new InvalidOperationException("Storage denied"); }
        public static bool HasKey(string key) { Check(); return data.ContainsKey(key); }
        public static int GetInt(string key, int fallback) { Check(); return data.ContainsKey(key) ? (int)data[key] : fallback; }
        public static float GetFloat(string key, float fallback) { Check(); return data.ContainsKey(key) ? (float)data[key] : fallback; }
        public static void SetInt(string key, int value) { Check(); data[key] = value; }
        public static void SetFloat(string key, float value) { Check(); data[key] = value; }
        public static void Save() { Check(); Flushes++; }
    }
}

public static class GameDistributionLocalStoreChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void ClearSessionCache()
    {
        ((Dictionary<string, object>)typeof(GameDistributionLocalStore).GetField("values", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Clear();
    }
    public static string Run()
    {
        GameDistributionLocalStore.SetInt("gd_check_level", 12);
        GameDistributionLocalStore.SetFloat("gd_check_volume", .25f);
        GameDistributionLocalStore.Flush(true);
        ClearSessionCache();
        Check(GameDistributionLocalStore.GetInt("gd_check_level") == 12, "Level did not survive a fresh session cache.");
        Check(GameDistributionLocalStore.GetFloat("gd_check_volume") == .25f, "Audio setting did not survive.");
        Check(GameDistributionLocalStore.HasKey("gd_check_level"), "Persisted key missing.");
        int flushes = UnityEngine.PlayerPrefs.Flushes;
        GameDistributionLocalStore.SetInt("gd_check_coins", 150);
        UnityEngine.Time.realtimeSinceStartup = 2;
        GameDistributionLocalStore.Flush();
        Check(UnityEngine.PlayerPrefs.Flushes == flushes, "Writes were not coalesced for 3 seconds.");
        UnityEngine.Time.realtimeSinceStartup = 3.1f;
        GameDistributionLocalStore.Flush();
        Check(UnityEngine.PlayerPrefs.Flushes == flushes + 1, "Deferred write did not flush.");
        GameDistributionLocalStore.SetInt("gd_check_coins", 200);
        GameDistributionLocalStore.Flush(true);
        Check(UnityEngine.PlayerPrefs.Flushes == flushes + 2, "Background/exit forced flush failed.");
        UnityEngine.PlayerPrefs.Blocked = true;
        Check(GameDistributionLocalStore.GetInt("gd_missing", 17) == 17, "Denied read did not return fallback.");
        Check(!GameDistributionLocalStore.HasKey("gd_missing"), "Denied HasKey failed.");
        GameDistributionLocalStore.SetInt("gd_ephemeral", 99);
        GameDistributionLocalStore.SetFloat("gd_ephemeral_float", .75f);
        GameDistributionLocalStore.Flush(true);
        Check(GameDistributionLocalStore.GetInt("gd_ephemeral") == 99, "Progress lost during storage denial.");
        Check(GameDistributionLocalStore.GetFloat("gd_ephemeral_float") == .75f, "Settings lost during storage denial.");
        return "PASS: local reload, int/float settings, 3-second coalescing, forced background save, denied reads/writes/save with in-session progress retained.";
    }
}
