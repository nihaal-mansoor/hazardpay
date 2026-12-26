using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The F9 test menu. The component is only added when <see cref="DevMode.Enabled"/> (editor or <c>-dev</c>), so a
    /// normal build has no way to open it.
    /// </summary>
    public class DevMenu : MonoBehaviour
    {
        private string last = "F9 or Esc closes this menu.";
        private Vector2 scroll;

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            GameManager gm = GameManager.Instance;
            if (kb == null || gm == null || !kb.f9Key.wasPressedThisFrame) return;
            if (UIState.DevOpen) { UIState.DevOpen = false; return; }
            bool inRun = gm.State == RunState.Orbit || gm.State == RunState.Landed;
            if (inRun && !UIState.AnyMenuOpen && !Net.IsClientOnly) UIState.DevOpen = true;
        }

        private void OnGUI()
        {
            if (!UIState.DevOpen) return;
            float scale = Mathf.Max(0.7f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -100;
            var rect = new Rect(20f, 20f, 320f, Screen.height / scale - 40f);
            GUI.Box(rect, "TEST MENU (F9)");
            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 26f, rect.width - 20f, rect.height - 34f));
            GUILayout.Label(last);
            scroll = GUILayout.BeginScrollView(scroll);
            string group = null;
            foreach (var button in DevActions.All)
            {
                if (button.Group != group) GUILayout.Label((group = button.Group).ToUpperInvariant());
                if (GUILayout.Button(button.Label)) last = button.Run();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
