using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// WorkshopBuild and TownBuild fill the art references of the build's copy of each scene in
// OnProcessScene. Unity cannot see what those callbacks read. An incremental build that finds the
// scenes and their scripts unchanged reuses the player data of an earlier build, and with it the
// references of that build, so a picture swapped in WorkshopArt.Load() never reaches the player
// ("player data was not rebuilt" in the build report). Every build therefore starts without that
// earlier player data. CI removes the folder before Unity starts as well.
public sealed class FreshPlayerData : IPreprocessBuildWithReport
{
    public const string Cache = "Library/PlayerDataCache";
    public int callbackOrder => -1000;

    public void OnPreprocessBuild(BuildReport report)
    {
        bool cleared = FileUtil.DeleteFileOrDirectory(Cache);
        Debug.Log("Bakery build: earlier player data removed=" + cleared);
    }
}
