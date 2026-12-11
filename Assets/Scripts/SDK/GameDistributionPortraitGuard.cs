using MirraGames.SDK;
using UnityEngine;

// Run before gameplay Update so a rotated mobile canvas cannot advance a frame
// behind the template's rotate-device screen. Desktop resize is unaffected.
[DefaultExecutionOrder(-20000)]
public sealed class GameDistributionPortraitGuard : MonoBehaviour
{
    private void Update()
    {
        bool mobile = Application.isMobilePlatform;
        if (GameSdkReadiness.IsReady)
        {
            try { mobile |= MirraSDK.Device.IsMobile; }
            catch { }
        }
        GameDistributionSession.SetPortraitOrientation(mobile, Screen.width, Screen.height);
    }
}
