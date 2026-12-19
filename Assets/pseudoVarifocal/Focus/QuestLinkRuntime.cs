#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace FocusWeave
{
    internal static class QuestLinkRuntime
    {
        // XR Management initializes the loader at AfterAssembliesLoaded. Choose
        // the runtime earlier so the first OpenXR instance can request eye gaze.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void PreferMetaRuntime()
        {
            // Preserve explicit developer overrides, including XR simulators.
            const string variable = "XR_RUNTIME_JSON";
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) return;

            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Oculus", "Support", "oculus-runtime");
            string manifest = Path.Combine(folder, "oculus_openxr_64.json");
            if (!Environment.Is64BitProcess || !File.Exists(manifest) ||
                !File.Exists(Path.Combine(folder, "LibOVRRTImpl64_1.dll"))) return;

            // SteamVR can render the scene without exposing XR_FB_eye_tracking_social.
            // This override lasts only for this player and never edits the Windows default.
            Environment.SetEnvironmentVariable(variable, manifest, EnvironmentVariableTarget.Process);
            Debug.Log("[FocusWeave] Selected Meta OpenXR for this Quest Link session.");
        }
    }
}
#endif
