using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HazardPay.Core
{
    /// <summary>Every rebindable game action that is read straight from the keyboard (movement/jump/crouch/sprint/look/attack use Input System actions instead).</summary>
    public enum GameKey
    {
        Interact,    // E (tap = use, hold = commit / area pickup)
        Drop,        // G
        Reload,      // R (also: re-issue when down)
        Kick,        // V
        Heal,        // Q
        Lamp,        // F
        Bag,         // Tab
        LastWeapon,  // X: swap back to the previous hotbar slot
        QuickChat,   // Z (hold): quick-chat wheel
        Ping,        // B: ping what you're looking at (middle mouse always pings too)
        PushToTalk,  // T: voice chat
        CrewPanel    // Left Alt (hold): crew status
    }

    /// <summary>
    /// The key map: one place every script asks "was this action pressed?", saved on this PC so the settings menu can
    /// rebind it. Use <see cref="Down"/>, <see cref="Held"/>, <see cref="Up"/>, and <see cref="Label"/> for prompts.
    /// </summary>
    public static class Keys
    {
        private const string Prefix = "HazardPay.Key.";

        public static Key Default(GameKey k) => k switch
        {
            GameKey.Interact => Key.E,
            GameKey.Drop => Key.G,
            GameKey.Reload => Key.R,
            GameKey.Kick => Key.V,
            GameKey.Heal => Key.Q,
            GameKey.Lamp => Key.F,
            GameKey.Bag => Key.Tab,
            GameKey.LastWeapon => Key.X,
            GameKey.QuickChat => Key.Z,
            GameKey.Ping => Key.B,
            GameKey.PushToTalk => Key.T,
            GameKey.CrewPanel => Key.LeftAlt,
            _ => Key.None
        };

        public static Key Get(GameKey k)
        {
            int v = PlayerPrefs.GetInt(Prefix + k, (int)Default(k));
            return System.Enum.IsDefined(typeof(Key), v) ? (Key)v : Default(k);
        }

        public static void Set(GameKey k, Key key) => PlayerPrefs.SetInt(Prefix + k, (int)key);

        public static void ResetAll()
        {
            foreach (GameKey k in System.Enum.GetValues(typeof(GameKey))) PlayerPrefs.DeleteKey(Prefix + k);
        }

        private static KeyControl Control(GameKey k)
        {
            Keyboard kb = Keyboard.current;
            Key key = Get(k);
            return kb == null || key == Key.None ? null : kb[key];
        }

        public static bool Down(GameKey k) => Control(k)?.wasPressedThisFrame ?? false;
        public static bool Held(GameKey k) => Control(k)?.isPressed ?? false;
        public static bool Up(GameKey k) => Control(k)?.wasReleasedThisFrame ?? false;

        /// <summary>The key's name for prompts ("E", "Tab", "L Alt").</summary>
        public static string Label(GameKey k)
        {
            Key key = Get(k);
            return key switch
            {
                Key.LeftAlt => "L Alt",
                Key.RightAlt => "R Alt",
                Key.LeftShift => "L Shift",
                Key.LeftCtrl => "L Ctrl",
                Key.Tab => "Tab",
                Key.Space => "Space",
                _ => key.ToString().Replace("Digit", "")
            };
        }
    }
}
