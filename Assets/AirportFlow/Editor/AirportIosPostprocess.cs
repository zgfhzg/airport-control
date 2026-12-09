#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace AirportFlow.Editor
{
    internal static class AirportIosPostprocess
    {
        private const string FileName = "PrivacyInfo.xcprivacy";
        private const string CategoryKey = "NSPrivacyAccessedAPIType";
        private const string ReasonsKey = "NSPrivacyAccessedAPITypeReasons";
        private const string AccessedKey = "NSPrivacyAccessedAPITypes";
        private const string UserDefaults = "NSPrivacyAccessedAPICategoryUserDefaults";
        private const string LocalPreferences = "CA92.1";

        [PostProcessBuild(999)]
        public static void Finish(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string manifestPath = Path.Combine(path, FileName);
            if (File.Exists(manifestPath)) MergeUserDefaultsReason(manifestPath);
            else File.Copy(Path.Combine(AirportFlowSetup.Root, "Editor", FileName), manifestPath);

            var project = new PBXProject();
            string pbxPath = PBXProject.GetPBXProjectPath(path);
            project.ReadFromFile(pbxPath);
            string file = project.FindFileGuidByProjectPath(FileName);
            if (string.IsNullOrEmpty(file)) file = project.AddFile(FileName, FileName, PBXSourceTree.Source);
            string targetGuid = project.GetUnityMainTargetGuid();
            project.AddFileToBuildSection(targetGuid, project.GetResourcesBuildPhaseByTarget(targetGuid), file);
            project.WriteToFile(pbxPath);
        }

        private static void MergeUserDefaultsReason(string path)
        {
            var manifest = new PlistDocument();
            manifest.ReadFromFile(path);
            var root = manifest.root;
            var accessed = root.values.TryGetValue(AccessedKey, out var list) ? list.AsArray() : root.CreateArray(AccessedKey);
            PlistElementDict defaults = null;
            foreach (var entry in accessed.values)
            {
                var category = entry.AsDict();
                if (category.values.TryGetValue(CategoryKey, out var key) && key.AsString() == UserDefaults)
                { defaults = category; break; }
            }
            if (defaults == null)
            {
                defaults = accessed.AddDict();
                defaults.SetString(CategoryKey, UserDefaults);
            }
            var reasons = defaults.values.TryGetValue(ReasonsKey, out var existing) ? existing.AsArray() : defaults.CreateArray(ReasonsKey);
            foreach (var reason in reasons.values) if (reason.AsString() == LocalPreferences) return;
            reasons.AddString(LocalPreferences);
            manifest.WriteToFile(path);
        }
    }
}
#endif
