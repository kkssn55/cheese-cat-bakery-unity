#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using System;
using CheeseCat;
using UnityEngine;

// One local guest per pilot install. Never read the web app's save or login state.
internal sealed class BakeryGuest
{
    const string Key = "cheesecat.unity.guest.v1";
    const string Previous = Key + ".previous";
    public BakeryLoop Loop { get; }
    public bool ReadOnly { get; }

    public BakeryGuest(long now)
    {
        string raw = PlayerPrefs.GetString(Key, "");
        BakerySave data = null;
        if (!string.IsNullOrEmpty(raw))
        {
            try
            {
                data = JsonUtility.FromJson<BakerySave>(raw);
            }
            catch (ArgumentException) { /* Keep a damaged record for recovery. */ }

            if (data == null || data.version < 1 || data.lastMs <= 0)
            {
                PlayerPrefs.SetString(Previous, raw);
                data = null;
            }
            else if (data.version > 1)
            {
                // A downgrade must not replace a newer record with a fresh guest.
                ReadOnly = true;
                data = null;
            }
        }
        Loop = new BakeryLoop(now, data);
        Save();
    }

    public void Save()
    {
        if (ReadOnly) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Loop.Snapshot()));
        PlayerPrefs.Save();
    }
}
#endif
