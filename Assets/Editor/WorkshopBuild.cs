using System.Linq;
using CheeseCat.Atelier;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public sealed class WorkshopBuild : IProcessSceneWithReport
{
    public int callbackOrder => -100;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (scene.path != "Assets/Scenes/Main.unity") return;
        // Fill only the build copy. AssetDatabase lookups never reach the player.
        var entry = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<WorkshopEntry>(true)).Single();
        entry.BindArt(forBuild: true);
        // In the build log, so a build that skipped this (reused player data) can be told apart.
        UnityEngine.Debug.Log("Bakery build: art bound in " + scene.path);
    }
}
