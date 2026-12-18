// iOS 앱 아이콘. 웹 앱이 TestFlight에 올리던 승인된 1024px 원본을 그대로 쓴다(그림을 바꾸지 않는다).
// Unity는 기본 아이콘 하나로 iOS의 모든 크기와 App Store 1024px 아이콘을 만든다.
// iOS 빌드에만 적용하고, 원본이 1024px가 아니면 빌드를 멈춘다. 검증: Tools/CI/verify_result.py ios
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

sealed class IosAppIcon : IPreprocessBuildWithReport
{
    public const string IconPath = "Assets/Art/AppIcon/app_icon_1024.png";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (icon == null || icon.width != 1024 || icon.height != 1024)
            throw new BuildFailedException("iOS app icon must be a 1024x1024 texture at " + IconPath);
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
        Debug.Log("[IosAppIcon] iOS app icon " + icon.width + "x" + icon.height + " from " + IconPath);
    }
}
