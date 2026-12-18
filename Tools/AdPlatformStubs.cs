using System;

// Standalone ad checks run the default platform and must never route through GD.
public static class GameDistributionSession
{
    public static bool BlocksGameplay => false;
    public static bool AdPending => false;
    public static void ShowRewarded(string placement, Action success, Action failure) => throw new InvalidOperationException();
    public static void ShowInterstitial(Action continuation) => throw new InvalidOperationException();
}

public static class GameDistributionLocalStore
{
    public static int GetInt(string key, int fallback) => throw new InvalidOperationException();
    public static void SetInt(string key, int value) => throw new InvalidOperationException();
    public static void Flush() => throw new InvalidOperationException();
}
