using System.Linq;
using CheeseCat.Atelier;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public sealed class TownBuild : IProcessSceneWithReport
{
    public const string ScenePath = "Assets/Scenes/Town.unity";
    public int callbackOrder => -100;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (scene.path != ScenePath) return;
        // Fill only the build copy. AssetDatabase lookups never reach the player.
        var entry = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<TownEntry>(true)).Single();
        entry.BindArt();
        UnityEngine.Debug.Log("Bakery build: art bound in " + scene.path);
    }
}
