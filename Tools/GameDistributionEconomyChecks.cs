using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public static class Mathf { public static int Clamp(int x, int min, int max) => Math.Max(min, Math.Min(max, x)); }
    public struct Color { public Color(float r, float g, float b) { } public static Color Lerp(Color a, Color b, float t) => a; }
    public class Object { public static T[] FindObjectsOfType<T>() => new T[0]; }
}
public class ThemeBackdropGraphic { public void SetVerticesDirty() { } public void SetMaterialDirty() { } }
public class ConveyorSurfaceGraphic { public void SetVerticesDirty() { } }
public class ConveyorHoodGraphic { public void SetVerticesDirty() { } }
public static class Analytic
{
    public static void CosmeticSelected(string a, string b, int c) { }
    public static void CosmeticAcquired(string a, string b, int c, string d, string e) { }
}
public static class GameProgressStore
{
    private static readonly Dictionary<string, int> values = new Dictionary<string, int>();
    public static int GetInt(string key, int fallback = 0) => values.ContainsKey(key) ? values[key] : fallback;
    public static bool GetBool(string key) => GetInt(key) != 0;
    public static void SetInt(string key, int value) { values[key] = value; }
    public static void SetBool(string key, bool value) { SetInt(key, value ? 1 : 0); }
    public static void Save() { }
}
public static class GameDistributionEconomyChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Run()
    {
        Check(!SandPlatform.PurchasesAllowed, "GD must disable purchases.");
        int count = 0;
        foreach (ThemeCatalog.Part part in Enum.GetValues(typeof(ThemeCatalog.Part)))
            for (int i = 0; i < ThemeCatalog.CountFor(part); i++)
            {
                if (!ThemeCatalog.IsAvailable(i, part)) continue;
                count++;
                Check(ThemeCatalog.AccessFor(i, part) != ThemeCatalog.Access.Money, "Money item remains in GD catalog.");
            }
        foreach (var part in new[] { ThemeCatalog.Part.Conveyor, ThemeCatalog.Part.Casings })
            for (int i = 8; i <= 11; i++)
                Check(ThemeCatalog.AccessFor(i, part) == ThemeCatalog.Access.Coins && ThemeCatalog.CoinPrice(i, part) == 1000,
                    "Former IAP material must cost 1000 gold.");
        for (int i = 12; i < ThemeCatalog.PremiumBackgroundEnd; i++)
            Check(ThemeCatalog.AccessFor(i, ThemeCatalog.Part.Background) == ThemeCatalog.Access.Coins
                && ThemeCatalog.CoinPrice(i, ThemeCatalog.Part.Background) == 2000, "Former IAP background must cost 2000 gold.");
        Check(ThemeCatalog.AccessFor(ThemeCatalog.DefaultBackground, ThemeCatalog.Part.Background) == ThemeCatalog.Access.Free, "Default background must stay free.");
        Check(ThemeCatalog.AccessFor(1, ThemeCatalog.Part.Conveyor) == ThemeCatalog.Access.Rewarded, "Existing rewarded option changed.");
        ThemeCatalog.Acquire(8, ThemeCatalog.Part.Conveyor, "coins");
        Check(ThemeCatalog.Select(8, ThemeCatalog.Part.Conveyor) && ThemeCatalog.Selected == 8, "Acquired gold cosmetic cannot be selected.");
        Check(!ThemeCatalog.IsUnlocked(8, ThemeCatalog.Part.Casings), "Buying a conveyor must not grant its casing.");
        return "PASS: " + count + " available cosmetic entries contain no money purchases; former IAP materials cost 1000 gold, backgrounds 2000 gold; free/rewarded access retained; acquired conveyor selectable independently of casing. Source: YouTube d8d463c.";
    }
}
