using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HazardPay.Core
{
    /// <summary>
    /// Rebinding for the Input System actions (movement, jump, crouch, sprint, attack); the single keys (E, G, R...)
    /// live in <see cref="Keys"/>. Changes are stored as "binding overrides" (the asset itself is never edited),
    /// saved as JSON in PlayerPrefs and loaded at startup.
    ///
    /// Web analogy: the .inputactions asset is the default stylesheet; overrides are the user's custom rules on top.
    /// </summary>
    public static class ActionBindings
    {
        private const string PrefKey = "HazardPay.Bindings";

        public readonly struct Entry
        {
            public readonly string Label, Action, Part;

            /// <param name="part">For composites (Move): "up", "down", "left" or "right". Null for plain buttons.</param>
            public Entry(string label, string action, string part = null)
            {
                Label = label;
                Action = action;
                Part = part;
            }
        }

        /// <summary>The rebindable keyboard/mouse bindings, in menu order.</summary>
        public static readonly Entry[] Entries =
        {
            new Entry("Move forward", "Player/Move", "up"),
            new Entry("Move back", "Player/Move", "down"),
            new Entry("Move left", "Player/Move", "left"),
            new Entry("Move right", "Player/Move", "right"),
            new Entry("Jump", "Player/Jump"),
            new Entry("Crouch", "Player/Crouch"),
            new Entry("Sprint", "Player/Sprint"),
            new Entry("Attack", "Player/Attack"),
        };

        private static InputActionRebindingExtensions.RebindingOperation operation;
        private static InputAction rebindingAction;
        private static bool rebindingWasEnabled;

        /// <summary>An interactive rebind is waiting for a key or button.</summary>
        public static bool Rebinding => operation != null;

        /// <summary>The frame the last rebind was cancelled (Esc), so the settings menu doesn't also close on it.</summary>
        public static int CancelledFrame { get; private set; } = -1;

        /// <summary>Loads the saved overrides onto the project-wide actions (safe to call more than once).</summary>
        public static void Load()
        {
            InputActionAsset actions = InputSystem.actions;
            if (actions == null) return;
            string json = PlayerPrefs.GetString(PrefKey, "");
            try
            {
                if (string.IsNullOrEmpty(json)) actions.RemoveAllBindingOverrides();
                else actions.LoadBindingOverridesFromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("ActionBindings: couldn't load saved bindings, using defaults. " + e.Message);
                actions.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(PrefKey);
            }
        }

        public static void Save()
        {
            InputActionAsset actions = InputSystem.actions;
            if (actions == null) return;
            PlayerPrefs.SetString(PrefKey, actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            Cancel();
            InputSystem.actions?.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefKey);
        }

        /// <summary>Finds the keyboard/mouse binding an entry edits (the first one, e.g. W rather than the up arrow).</summary>
        public static bool Find(Entry e, out InputAction action, out int index)
        {
            index = -1;
            action = InputSystem.actions?.FindAction(e.Action);
            if (action == null) return false;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding b = bindings[i];
                if (b.isComposite) continue;
                if (e.Part != null)
                {
                    if (!b.isPartOfComposite || !string.Equals(b.name, e.Part, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (b.isPartOfComposite) continue;
                string path = b.path ?? "";
                if (!path.StartsWith("<Keyboard>", StringComparison.Ordinal) && !path.StartsWith("<Mouse>", StringComparison.Ordinal)) continue;
                index = i;
                return true;
            }
            return false;
        }

        /// <summary>What the binding is now, for the key chip ("W", "LMB", "Left Shift").</summary>
        public static string Label(Entry e)
        {
            if (!Find(e, out InputAction action, out int index)) return "-";
            string s = action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            return string.IsNullOrEmpty(s) ? "-" : s;
        }

        /// <summary>The effective control path, lower case ("&lt;keyboard&gt;/w"), for spotting duplicates.</summary>
        public static string Path(Entry e)
        {
            if (!Find(e, out InputAction action, out int index)) return null;
            return action.bindings[index].effectivePath?.ToLowerInvariant();
        }

        /// <summary>The same kind of path for a single key from <see cref="Keys"/>.</summary>
        public static string KeyPath(Key key)
        {
            if (key == Key.None) return null;
            KeyControl control = Keyboard.current != null ? Keyboard.current[key] : null;
            string name = control != null ? control.name : key.ToString();
            return ("<keyboard>/" + name).ToLowerInvariant();
        }

        /// <summary>Waits for the next key or mouse button and binds it. Esc cancels. <paramref name="done"/> gets true when bound.</summary>
        public static void StartRebind(Entry e, Action<bool> done = null)
        {
            Cancel();
            if (!Find(e, out InputAction action, out int index)) return;
            rebindingAction = action;
            rebindingWasEnabled = action.enabled;
            action.Disable(); // actions must be off while rebinding

            operation = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>/leftButton")
                .WithControlsHavingToMatchPath("<Mouse>/rightButton")
                .WithControlsHavingToMatchPath("<Mouse>/middleButton")
                .WithControlsHavingToMatchPath("<Mouse>/forwardButton")
                .WithControlsHavingToMatchPath("<Mouse>/backButton")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(_ => Finish(true, done))
                .OnCancel(_ =>
                {
                    CancelledFrame = Time.frameCount;
                    Finish(false, done);
                });
            operation.Start();
        }

        public static void Cancel()
        {
            if (operation == null) return;
            operation.Cancel(); // calls Finish through OnCancel
        }

        private static void Finish(bool bound, Action<bool> done)
        {
            InputActionRebindingExtensions.RebindingOperation op = operation;
            operation = null;
            op?.Dispose();
            if (rebindingAction != null && rebindingWasEnabled) rebindingAction.Enable();
            rebindingAction = null;
            if (bound) Save();
            done?.Invoke(bound);
        }
    }
}
