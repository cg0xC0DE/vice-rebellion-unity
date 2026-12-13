using System.IO;
using UnityEditor;
using UnityEngine;

namespace ViceRebellion.Editor
{
    [InitializeOnLoad]
    public static class AssetPackGuard
    {
        private const string SessionKey = "ViceRebellion.AssetPackGuard.Warned";

        private static readonly string[] RequiredAssets =
        {
            "Assets/ViceRebellion/Models/vice_ocean_drive.glb",
            "Assets/ViceRebellion/Textures/belfast_sunset_puresky_4k.hdr",
            "Assets/ViceRebellion/Audio/V3/vo_sol_buy_clothes.wav",
        };

        static AssetPackGuard()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += CheckAssetsOnLoad;
        }

        [MenuItem("ViceRebellion/Check Release Asset Pack")]
        public static void CheckAssetsMenu()
        {
            SessionState.EraseBool(SessionKey);
            CheckAssets(forceDialog: true);
        }

        private static void CheckAssetsOnLoad() => CheckAssets(forceDialog: false);

        private static void CheckAssets(bool forceDialog)
        {
            string missing = null;
            foreach (string rel in RequiredAssets)
            {
                if (!File.Exists(rel))
                {
                    missing = rel;
                    break;
                }
            }

            if (missing == null)
            {
                if (forceDialog)
                {
                    EditorUtility.DisplayDialog(
                        "Vice Rebellion Asset Pack",
                        "All Release binary assets (.glb, .hdr, .wav) are present and ready.",
                        "OK"
                    );
                }
                return;
            }

            Debug.LogWarning(
                $"[ViceRebellion] Missing Release binary asset pack (first missing: {missing}). " +
                "Run `python scripts/fetch_assets.py` (or `.\\scripts\\fetch_assets.ps1` on Windows), " +
                "then run `Assets -> Refresh` in Unity."
            );

            if (!forceDialog && SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            EditorUtility.DisplayDialog(
                "Missing Vice Rebellion Asset Pack",
                "This open-source repository separates large 3D models, HDR sky, and WAV audio into GitHub Releases (assets-v1).\n\n" +
                $"First missing asset:\n{missing}\n\n" +
                "Please run in the repository root:\n" +
                "  python scripts/fetch_assets.py\n" +
                "or in Windows PowerShell:\n" +
                "  .\\scripts\\fetch_assets.ps1\n\n" +
                "Then focus back on Unity (Assets -> Refresh) before opening Assets/Scenes/ViceMiamiUltra.unity.",
                "OK"
            );
        }
    }
}
