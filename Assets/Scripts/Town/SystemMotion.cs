using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace CheeseCat.Atelier
{
    // The device's own "reduce motion" setting (checklist 4-9).
    //   iOS      Settings > Accessibility > Motion > Reduce Motion (Assets/Plugins/iOS/CheeseCatMotion.mm)
    //   Android  Settings > Accessibility > Remove animations, which sets the animator duration scale to 0
    // The Editor and desktop players have no such setting and say no. Asking never throws.
    public static class SystemMotion
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int CheeseCatReduceMotion();
#endif

        public static bool Reduced()
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var settings = new AndroidJavaClass("android.provider.Settings$Global"))
                    return settings.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) <= 0f;
#elif UNITY_IOS && !UNITY_EDITOR
                return CheeseCatReduceMotion() != 0;
#else
                return false;
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("Reduce motion setting could not be read: " + e.Message);
                return false;
            }
        }

        // The game moves less when the device asks for it or the player's own switch is on.
        public static bool Wanted(bool device, bool own) => device || own;
    }
}
