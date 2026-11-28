using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OperationMoonbase
{
    public enum MissionPhase
    {
        Briefing,
        Zone1_MiningCore,
        Zone2_LunarSurface,
        Zone3_ReachConsole,
        Zone3_Holdout,
        Zone3_BoardPod,
        Launching,
        Victory,
        Defeat
    }

    public enum AlienType
    {
        Stalker,
        Spitter,
        Enforcer
    }

    public enum PickupType
    {
        MedGel,
        PlasmaCell,
        RareEarthCore
    }

    public enum EscapePodState
    {
        Idle,
        WarmingUp,
        ReadyToBoard,
        Launching,
        Launched
    }

    [Serializable]
    public struct MissionStats
    {
        public float ElapsedSeconds;
        public int AliensEliminated;
        public int RareEarthCoresCollected;
        public int TotalRareEarthCores;
        public int ShotsFired;
        public int ShotsHit;
        public int Deaths;
    }

    [Serializable]
    public struct CommsMessage
    {
        public string Speaker;
        public string Body;
        public float Duration;
        public Color AccentColor;
    }

    /// <summary>
    /// Unified input helper using Unity 6 Input System (with Legacy Input fallback).
    /// </summary>
    public static class MoonbaseInput
    {
        public static Vector2 GetMoveAxis()
        {
            float x = 0f;
            float y = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            }
            else
            {
                x = Input.GetAxisRaw("Horizontal");
                y = Input.GetAxisRaw("Vertical");
            }
            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        public static Vector2 GetLookDelta()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                return mouse.delta.ReadValue() * 0.14f;
            }
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f;
        }

        public static bool IsFireHeld()
        {
            return Mouse.current != null ? Mouse.current.leftButton.isPressed : Input.GetMouseButton(0);
        }

        public static bool IsAimHeld()
        {
            return Mouse.current != null ? Mouse.current.rightButton.isPressed : Input.GetMouseButton(1);
        }

        public static bool WasJumpPressed()
        {
            return Keyboard.current != null ? Keyboard.current.spaceKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.Space);
        }

        public static bool WasDashPressed()
        {
            return Keyboard.current != null ? Keyboard.current.leftShiftKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.LeftShift);
        }

        public static bool WasReloadPressed()
        {
            return Keyboard.current != null ? Keyboard.current.rKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.R);
        }

        public static bool WasMeleePressed()
        {
            var kb = Keyboard.current;
            return kb != null ? (kb.fKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame) : (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.V));
        }

        public static bool WasInteractPressed()
        {
            return Keyboard.current != null ? Keyboard.current.eKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.E);
        }

        public static bool WasDeployPressed()
        {
            var kb = Keyboard.current;
            return kb != null ? (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) : Input.GetKeyDown(KeyCode.Return);
        }

        public static bool WasPausePressed()
        {
            return Keyboard.current != null ? Keyboard.current.escapeKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.Escape);
        }
    }
}
