using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Local progress remains playable when browser persistence is unavailable.</summary>
public static class GameDistributionLocalStore
{
    private static readonly Dictionary<string, object> values = new Dictionary<string, object>();
    private static bool dirty;
    private static float lastFlush = -3;

    public static bool HasKey(string key)
    {
        if (values.ContainsKey(key)) return true;
        try { return PlayerPrefs.HasKey(key); } catch { return false; }
    }

    public static int GetInt(string key, int fallback = 0)
    {
        if (values.TryGetValue(key, out object value) && value is int number) return number;
        try { return PlayerPrefs.GetInt(key, fallback); } catch { return fallback; }
    }

    public static float GetFloat(string key, float fallback = 0)
    {
        if (values.TryGetValue(key, out object value) && value is float number) return number;
        try { return PlayerPrefs.GetFloat(key, fallback); } catch { return fallback; }
    }

    public static void SetInt(string key, int value)
    {
        values[key] = value; dirty = true;
        try { PlayerPrefs.SetInt(key, value); } catch { }
    }

    public static void SetFloat(string key, float value)
    {
        values[key] = value; dirty = true;
        try { PlayerPrefs.SetFloat(key, value); } catch { }
    }

    public static void Flush(bool force = false)
    {
        if (!dirty || (!force && Time.realtimeSinceStartup - lastFlush < 3)) return;
        try { PlayerPrefs.Save(); dirty = false; } catch { }
        lastFlush = Time.realtimeSinceStartup;
    }
}
