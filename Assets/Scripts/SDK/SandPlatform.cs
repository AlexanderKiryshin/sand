public static class SandPlatform
{
    public static bool PurchasesAllowed => !IsGameDistribution;
    public static bool IsGameDistribution
    {
        get
        {
#if SAND_GAMEDISTRIBUTION
            return true;
#else
            return false;
#endif
        }
    }
}
