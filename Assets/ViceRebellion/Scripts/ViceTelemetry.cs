using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ViceRebellion
{
    public static class ViceTelemetry
    {
        public static bool SilentQA = false;
        public static float RunStartTime = 0f;

        // Global player & world telemetry reported to QA JSON and HUD
        public static int WantedStars = 0;
        public static int PeakWantedStars = 0;
        public static int TotalKills = 0;
        public static int CopsKilled = 0;
        public static int SwatKilled = 0;
        public static int DronesDestroyed = 0;
        public static int VehiclesExploded = 0;
        public static int EarlySwatWipeouts = 0;
        public static int SignsFallen = 0;
        public static int HydrantsBurst = 0;
        public static int ChoppersDestroyed = 0;
        public static int PropsSmashed = 0;
        public static int RagdollActivations = 0;
        public static float MaxRagdollJointDeg = 0f;
        public static int CrowdFleeingCount = 0;
        public static int CrowdBubblesVisible = 0;
        public static int OllamaAiBubbles = 0;
        public static bool NearDeathTriggered = false;
        public static bool WastedDeathTriggered = false;
        public static float RestartRecoveredHp = 0f;
        public static bool StuntJumpTriggered = false;
        public static float MaxStuntJumpHeight = 0f;
        public static int ConsoleErrorsAtEnd = 0;
        public static bool PeacefulDoorOpened = false;
        public static bool PeacefulAiChatVerified = false;
        public static string PeacefulAiReplyPreview = "";

        public static List<float> FrameTimes = new List<float>(4096);

        private static Font _cachedCnFont;

        public static void ResetAll()
        {
            WantedStars = 0;
            PeakWantedStars = 0;
            TotalKills = 0;
            CopsKilled = 0;
            SwatKilled = 0;
            DronesDestroyed = 0;
            VehiclesExploded = 0;
            EarlySwatWipeouts = 0;
            SignsFallen = 0;
            HydrantsBurst = 0;
            ChoppersDestroyed = 0;
            PropsSmashed = 0;
            RagdollActivations = 0;
            MaxRagdollJointDeg = 0f;
            CrowdFleeingCount = 0;
            CrowdBubblesVisible = 0;
            OllamaAiBubbles = 0;
            NearDeathTriggered = false;
            WastedDeathTriggered = false;
            RestartRecoveredHp = 0f;
            StuntJumpTriggered = false;
            MaxStuntJumpHeight = 0f;
            ConsoleErrorsAtEnd = 0;
            PeacefulDoorOpened = false;
            PeacefulAiChatVerified = false;
            PeacefulAiReplyPreview = "";
            FrameTimes.Clear();
            RunStartTime = Time.realtimeSinceStartup;
        }

        public static Font GetChineseFont(int size = 24)
        {
            if (_cachedCnFont == null)
            {
                _cachedCnFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei Bold", "Microsoft YaHei", "SimHei", "SimSun", "Arial" },
                    Mathf.Max(18, size));
            }
            return _cachedCnFont;
        }

        public static bool DetectSilentMode()
        {
            if (SilentQA) return true;
            if (Environment.GetEnvironmentVariable("VICE_SILENT_QA") == "1")
            {
                SilentQA = true;
                return true;
            }
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-vice-silent-qa", StringComparison.OrdinalIgnoreCase))
                {
                    SilentQA = true;
                    return true;
                }
            }
            return false;
        }
    }

    public static class ViceInput
    {
        public static bool KeyHeld(Key k)
        {
            var kb = Keyboard.current;
            return kb != null && kb[k].isPressed;
        }

        public static bool KeyDown(Key k)
        {
            var kb = Keyboard.current;
            return kb != null && kb[k].wasPressedThisFrame;
        }

        public static bool LeftMouseHeld()
        {
            var m = Mouse.current;
            return m != null && m.leftButton.isPressed;
        }

        public static bool RightMouseHeld()
        {
            var m = Mouse.current;
            return m != null && m.rightButton.isPressed;
        }

        public static Vector2 MouseDelta()
        {
            var m = Mouse.current;
            return m != null ? m.delta.ReadValue() : Vector2.zero;
        }

        public static Vector2 MoveAxes()
        {
            float x = (KeyHeld(Key.D) || KeyHeld(Key.RightArrow) ? 1f : 0f) - (KeyHeld(Key.A) || KeyHeld(Key.LeftArrow) ? 1f : 0f);
            float y = (KeyHeld(Key.W) || KeyHeld(Key.UpArrow) ? 1f : 0f) - (KeyHeld(Key.S) || KeyHeld(Key.DownArrow) ? 1f : 0f);
            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
    }
}
