using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RacingGame.Editor
{
    /// <summary>
    /// Builds a clean, self-contained Windows x86_64 release player into Builds/DaiChienShipper_Win64
    /// and validates scene inclusion and build report errors.
    /// </summary>
    public static class WindowsBuildPipeline
    {
        private const string BuildFolderRelative = "Builds/DaiChienShipper_Win64";
        private const string ExecutableName = "DaiChienShipper.exe";

        [MenuItem("Tools/RoadRash2D/Build Windows Release (x64)")]
        public static void BuildWindowsReleaseMenu()
        {
            bool ok = BuildWindowsReleaseInternal(exitOnFinish: false);
            if (ok)
            {
                EditorUtility.DisplayDialog(
                    "Build thành công",
                    $"Đã xuất bản game và nén .zip hoàn chỉnh tại:\n{Path.GetFullPath("Builds/DaiChienShipper_Win64.zip")}",
                    "Đóng");
            }
        }

        public static void BuildWindowsReleaseBatch()
        {
            bool ok = BuildWindowsReleaseInternal(exitOnFinish: true);
            if (!ok)
            {
                EditorApplication.Exit(1);
            }
        }

        private static bool BuildWindowsReleaseInternal(bool exitOnFinish)
        {
            string[] enabledScenes = EditorBuildSettings.scenes
                .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            if (enabledScenes.Length == 0)
            {
                Debug.LogError("[WindowsBuildPipeline] No enabled scenes in EditorBuildSettings.");
                return false;
            }

            if (!enabledScenes.Any(p => p.EndsWith("LobbyScene.unity", StringComparison.OrdinalIgnoreCase)) ||
                !enabledScenes.Any(p => p.EndsWith("SampleScene.unity", StringComparison.OrdinalIgnoreCase)))
            {
                Debug.LogError($"[WindowsBuildPipeline] Missing LobbyScene or SampleScene in EditorBuildSettings: {string.Join(", ", enabledScenes)}");
                return false;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputDir = Path.Combine(projectRoot, BuildFolderRelative);
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
            Directory.CreateDirectory(outputDir);

            string locationPath = Path.Combine(outputDir, ExecutableName);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = enabledScenes,
                locationPathName = locationPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.CompressWithLz4HC
            };

            Debug.Log($"[WindowsBuildPipeline] Starting StandaloneWindows64 build with scenes: {string.Join(", ", enabledScenes)} -> {locationPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log($"[WindowsBuildPipeline] Result={summary.result}, Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, Size={summary.totalSize / (1024f * 1024f):F2} MB, Duration={summary.totalTime.TotalSeconds:F1}s");

            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0)
            {
                Debug.LogError($"[WindowsBuildPipeline] Build FAILED: {summary.result} (errors={summary.totalErrors}).");
                return false;
            }

            RemoveUnityBackupFolders(outputDir);
            WriteGuideFile(outputDir);

            string zipPath = Path.Combine(projectRoot, "Builds", "DaiChienShipper_Win64.zip");
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }
            ZipFile.CreateFromDirectory(outputDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: true);

            Debug.Log($"[WindowsBuildPipeline] Build READY at {outputDir} and zipped to {zipPath}");

            if (exitOnFinish)
            {
                EditorApplication.Exit(0);
            }
            return true;
        }

        private static void RemoveUnityBackupFolders(string outputDir)
        {
            string[] backupDirs = Directory.GetDirectories(outputDir, "*BackUpThisFolder*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < backupDirs.Length; i++)
            {
                Directory.Delete(backupDirs[i], recursive: true);
            }
        }

        private static void WriteGuideFile(string outputDir)
        {
            string guidePath = Path.Combine(outputDir, "HUONG_DAN_CHOI.txt");
            string content =
@"================================================================
   ROAD RASH 2D: ĐẠI CHIẾN SHIPPER - HƯỚNG DẪN CHƠI NHANH
================================================================

1. CÁCH MỞ GAME (QUAN TRỌNG)
- Giải nén TOÀN BỘ thư mục trong file .zip ra một thư mục riêng
  trước khi mở game (không chạy trực tiếp bên trong cửa sổ .zip).
- Mở file: DaiChienShipper.exe
- Nếu Windows hiện bảng cảnh báo ""Windows protected your PC"":
  Bấm vào dòng chữ ""More info"" -> bấm ""Run anyway"".

2. ĐIỀU KHIỂN TRONG TRẬN ĐUA
- W / Mũi tên lên       : Tăng ga
- S / Mũi tên xuống     : Phanh / Giảm tốc
- A / D / Trái / Phải   : Chuyển làn đường
- Space                 : Đạp đối thủ (cần lại gần ngang xe)
- Esc hoặc P            : Tạm dừng / Xem hướng dẫn / Lưu trận
- Alt + Enter           : Chuyển đổi Toàn màn hình / Cửa sổ

Chúc bạn đua vui vẻ!
";
            File.WriteAllText(guidePath, content, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
    }
}
