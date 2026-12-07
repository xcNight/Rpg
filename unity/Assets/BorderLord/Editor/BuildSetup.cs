// Unity 選單「邊境公會」：一鍵設好 Android 與 Windows 的打包設定，並打包。
// 打包需要至少一個場景：專案沒有場景時會自動建立 Assets/BorderLord/Main.unity（空場景，遊戲會自己啟動）。
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BorderLord.EditorTools
{
    public static class BuildSetup
    {
        const string ScenePath = "Assets/BorderLord/Main.unity";
        const string ProductName = "邊境公會";
        const string Company = "BorderGuild";
        /// <summary>上架前要改成你自己的（例如 com.你的名字.borderguild），上架後就不能再改</summary>
        const string AppId = "com.borderguild.game";

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void Common()
        {
            EnsureScene();
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = Company;
            PlayerSettings.bundleVersion = PlayerSettings.bundleVersion == "0.1" || string.IsNullOrEmpty(PlayerSettings.bundleVersion) ? "0.1.0" : PlayerSettings.bundleVersion;
        }

        [MenuItem("邊境公會/設定 Android 打包")]
        public static void SetupAndroid()
        {
            Common();
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            // Google Play 要求 64 位元：IL2CPP＋ARM64
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            // 直式
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            // Google Play 要求 AAB
            EditorUserBuildSettings.buildAppBundle = true;
            Debug.Log("Android 打包設定完成：IL2CPP、ARM64、Android 8.0 以上、直式、AAB。上架前記得把 AppId 改成自己的，並在 Player Settings → Publishing Settings 建立簽章金鑰（keystore）並備份。");
        }

        [MenuItem("邊境公會/設定 Windows 打包")]
        public static void SetupWindows()
        {
            Common();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            // 目前介面是直式設計，電腦版先用直式視窗；橫式介面做好後再改
            PlayerSettings.defaultScreenWidth = 720;
            PlayerSettings.defaultScreenHeight = 1280;
            Debug.Log("Windows 打包設定完成：視窗模式、可以調整大小（720×1280）。");
        }

        [MenuItem("邊境公會/打包 Android（AAB）")]
        public static void BuildAndroid()
        {
            SetupAndroid();
            Build(BuildTarget.Android, "Builds/Android/BorderGuild.aab");
        }

        [MenuItem("邊境公會/打包 Windows")]
        public static void BuildWindows()
        {
            SetupWindows();
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/BorderGuild.exe");
        }

        [MenuItem("邊境公會/打包 Windows（開發版，含測試工具）")]
        public static void BuildWindowsDev()
        {
            SetupWindows();
            Build(BuildTarget.StandaloneWindows64, "Builds/WindowsDev/BorderGuild.exe", BuildOptions.Development);
        }

        static void Build(BuildTarget target, string path, BuildOptions options = BuildOptions.None)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                options = options,
            });
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log($"打包完成：{Path.GetFullPath(path)}");
                EditorUtility.RevealInFinder(path);
            }
            else Debug.LogError($"打包失敗：{report.summary.result}，詳細原因看主控台上面的訊息。");
        }
    }
}
