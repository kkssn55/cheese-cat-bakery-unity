// iOS 내보내기에 UIScene 선언을 넣는다. 이 선언이 없는 앱은 iOS 27 SDK로 빌드했을 때 실행 직후 종료된다(Apple TN3187).
// 선언이 가리키는 델리게이트는 Assets/Plugins/iOS/CheeseCatScene.mm에 있다. 검증: Tools/CI/verify_result.py ios
#if UNITY_IOS
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

sealed class IosScene : IPostprocessBuildWithReport
{
    const string SceneDelegate = "CheeseCatSceneDelegate";

    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        string path = Path.Combine(report.summary.outputPath, "Info.plist");
        var info = new PlistDocument();
        info.ReadFromFile(path);
        var manifest = info.root.CreateDict("UIApplicationSceneManifest");
        manifest.SetBoolean("UIApplicationSupportsMultipleScenes", false);
        var scene = manifest.CreateDict("UISceneConfigurations")
            .CreateArray("UIWindowSceneSessionRoleApplication").AddDict();
        scene.SetString("UISceneConfigurationName", "Default Configuration");
        scene.SetString("UISceneDelegateClassName", SceneDelegate);
        info.WriteToFile(path);
        Debug.Log("[IosScene] UIScene manifest with " + SceneDelegate + " in " + path);
    }
}

// CI가 실제 앱을 iOS 시뮬레이터에서 켜 보기 위한 내보내기(.github/workflows/ios-launch.yml). 출시 빌드에는 쓰지 않는다.
public static class IosSimulatorExport
{
    public static void Build()
    {
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = "build/iOS/CheeseCatBakery",
            target = BuildTarget.iOS,
            // Per-export only. Never write the symbol into the project's player settings.
            extraScriptingDefines = new[] { "BAKERY_SIMULATOR_REVIEW" },
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("iOS simulator export " + report.summary.result);
    }
}
#endif
