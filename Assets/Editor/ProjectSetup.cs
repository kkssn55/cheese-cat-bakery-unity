// 치즈냥 베이커리 — Unity 프로젝트 초기 설정 (2022.3 LTS)
// 용도: 프로젝트를 처음 만든 뒤 모바일 빌드 설정을 한 번에 적용한다.
//   1) 에디터 메뉴:  CheeseCat > Apply Mobile Settings
//   2) 배치(CI/로컬):  unity-editor -batchmode -quit -projectPath . -executeMethod ProjectSetup.SetupAll -logFile -
// ProjectSettings 나머지 파일은 Unity가 처음 열 때 기본값으로 생성하므로,
// 저장소에는 ProjectVersion.txt · Packages/manifest.json · 이 스크립트만 있으면 된다.
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProjectSetup
{
    const string Company = "Studio Ashbell";
    const string Product = "CheeseCatBakery";
    const string BundleId = "com.studioashbell.cheesecatbakery";
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("CheeseCat/Apply Mobile Settings")]
    public static void SetupAll()
    {
        ApplyIdentity();
        ApplyScripting();
        ApplyAndroid();
        ApplyIOS();
        ApplyOrientation();
        ApplyQuality();
        CreateMainSceneIfMissing();
        AddSceneToBuild();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ProjectSetup] 모바일 빌드 설정 적용 완료: " + BundleId);
    }

    static void ApplyIdentity()
    {
        PlayerSettings.companyName = Company;
        PlayerSettings.productName = Product;
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.iOS.buildNumber = "1";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
    }

    static void ApplyScripting()
    {
        // iOS는 IL2CPP 필수. Android도 스토어(AAB) 기준으로 IL2CPP + ARM64.
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Android, ApiCompatibilityLevel.NET_Standard_2_0);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard_2_0);
    }

    static void ApplyAndroid()
    {
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.useCustomKeystore = false; // CI에서는 서명 없이 빌드만 검증
    }

    static void ApplyIOS()
    {
        PlayerSettings.iOS.appleDeveloperTeamID = "";
        PlayerSettings.iOS.targetOSVersionString = "13.0";
        PlayerSettings.iOS.requiresFullScreen = true;
    }

    static void ApplyOrientation()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
    }

    static void ApplyQuality()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
    }

    static void CreateMainSceneIfMissing()
    {
        if (File.Exists(ScenePath)) return;
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(1f, 0.96f, 0.90f);
        camGo.transform.position = new Vector3(0, 0, -10);

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[ProjectSetup] 씬 생성: " + ScenePath);
    }

    static void AddSceneToBuild()
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == ScenePath)) return;
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
