using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Lets Claude Code drive the Unity Editor from outside, through files in the project folder:
    /// - Auto-refreshes (imports and compiles) when files under Assets change, even when Unity isn't focused.
    /// - Runs commands dropped into ClaudeBridge/inbox/*.cmd and writes results to ClaudeBridge/outbox/.
    /// - Mirrors the Console and compiler messages into ClaudeBridge/console.log.
    /// - Writes ClaudeBridge/status.json (compiling, playing, active scene) about once a second.
    /// Editor-only: this never ships in the game. Send commands with tools/unity.ps1.
    /// </summary>
    [InitializeOnLoad]
    public static class ClaudeBridge
    {
        private static readonly string Root =
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ClaudeBridge"));
        private static readonly string Inbox = Path.Combine(Root, "inbox");
        private static readonly string Outbox = Path.Combine(Root, "outbox");
        private static readonly string Screenshots = Path.Combine(Root, "screenshots");
        private static readonly string ConsolePath = Path.Combine(Root, "console.log");
        private static readonly string StatusPath = Path.Combine(Root, "status.json");
        private static readonly object LogLock = new object();

        private static FileSystemWatcher watcher;
        private static volatile bool assetsChanged;
        private static double nextTick;
        private static double nextStatus;
        private static double holdCommandsUntil;

        static ClaudeBridge()
        {
            Directory.CreateDirectory(Inbox);
            Directory.CreateDirectory(Outbox);
            Directory.CreateDirectory(Screenshots);
            RotateLogIfLarge();

            Application.logMessageReceivedThreaded -= OnLog;
            Application.logMessageReceivedThreaded += OnLog;
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompiled;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= StopWatcher;
            AssemblyReloadEvents.beforeAssemblyReload += StopWatcher;
            EditorApplication.quitting -= StopWatcher;
            EditorApplication.quitting += StopWatcher;

            StartWatcher();
            holdCommandsUntil = EditorApplication.timeSinceStartup + 1.0;
            Append("[bridge] ready");
        }

        // ---------- Main loop ----------

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < nextTick) return;
            nextTick = now + 0.25;

            if (now >= nextStatus)
            {
                nextStatus = now + 1.0;
                WriteStatus();
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            if (assetsChanged && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                assetsChanged = false;
                AssetDatabase.Refresh();
                holdCommandsUntil = now + 1.5; // Give compilation time to start before running commands.
                return;
            }

            if (now < holdCommandsUntil) return;
            ProcessNextCommand();
        }

        private static void ProcessNextCommand()
        {
            string file = Directory.GetFiles(Inbox, "*.cmd").OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
            if (file == null) return;

            string id = Path.GetFileNameWithoutExtension(file);
            string text;
            try
            {
                text = File.ReadAllText(file).Trim();
                File.Delete(file);
            }
            catch (IOException)
            {
                return; // Still being written; try next tick.
            }

            string result;
            try
            {
                result = Execute(text);
            }
            catch (Exception ex)
            {
                result = "error: " + (ex is TargetInvocationException tie && tie.InnerException != null
                    ? tie.InnerException.ToString()
                    : ex.ToString());
            }

            string tmp = Path.Combine(Outbox, id + ".tmp");
            string final = Path.Combine(Outbox, id + ".result");
            File.WriteAllText(tmp, result);
            if (File.Exists(final)) File.Delete(final);
            File.Move(tmp, final);

            string firstLine = result.Split('\n')[0];
            Append($"[bridge] {text} -> {firstLine}");
        }

        // ---------- Commands ----------

        private static string Execute(string text)
        {
            int space = text.IndexOf(' ');
            string cmd = (space < 0 ? text : text.Substring(0, space)).ToLowerInvariant();
            string arg = space < 0 ? string.Empty : text.Substring(space + 1).Trim();

            switch (cmd)
            {
                case "ping":
                    return "pong";

                case "status":
                    return StatusJson();

                case "refresh":
                    AssetDatabase.Refresh();
                    holdCommandsUntil = EditorApplication.timeSinceStartup + 1.5;
                    return "ok";

                case "menu":
                    return EditorApplication.ExecuteMenuItem(arg) ? "ok" : "error: menu item not found: " + arg;

                case "play":
                    EditorUtility.audioMasterMute = true; // Claude's test sessions are silent (the user asked)
                    EditorApplication.isPlaying = true;
                    return "ok";

                case "stop":
                    EditorApplication.isPlaying = false;
                    EditorUtility.audioMasterMute = false; // your own play sessions keep their sound
                    return "ok";

                case "save":
                    return EditorSceneManager.SaveOpenScenes() ? "ok" : "error: could not save scenes";

                case "open":
                    if (AnyDirtyScene()) return "error: unsaved changes in the open scene; send 'save' first";
                    EditorSceneManager.OpenScene(arg, OpenSceneMode.Single);
                    return "ok: opened " + arg;

                case "exec":
                    return Exec(arg);

                case "screenshot":
                    return Screenshot(arg);

                case "hierarchy":
                    return Hierarchy();

                case "gameshot":
                {
                    // The real Game view including the UI (Play mode only). Written at the end of the frame.
                    if (!EditorApplication.isPlaying) return "error: gameshot needs Play mode";
                    string name = string.IsNullOrEmpty(arg) ? DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-game.png" : arg;
                    if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name += ".png";
                    string path = Path.Combine(Screenshots, name);
                    if (File.Exists(path)) File.Delete(path);
                    ScreenCapture.CaptureScreenshot(path);
                    return path;
                }

                default:
                    return "error: unknown command '" + cmd + "'. Known: ping, status, refresh, menu, play, stop, " +
                           "save, open, exec, screenshot, hierarchy";
            }
        }

        /// <summary>exec Namespace.Type.Method [optional string argument]</summary>
        private static string Exec(string arg)
        {
            int space = arg.IndexOf(' ');
            string target = space < 0 ? arg : arg.Substring(0, space);
            string param = space < 0 ? null : arg.Substring(space + 1).Trim();

            int dot = target.LastIndexOf('.');
            if (dot <= 0) return "error: use exec Namespace.Type.Method";
            string typeName = target.Substring(0, dot);
            string methodName = target.Substring(dot + 1);

            Type type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName, false))
                .FirstOrDefault(t => t != null);
            if (type == null) return "error: type not found: " + typeName;

            MethodInfo method = type
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.Name == methodName)
                .OrderBy(m => m.GetParameters().Length == (param == null ? 0 : 1) ? 0 : 1)
                .FirstOrDefault(m => m.GetParameters().Length <= 1);
            if (method == null) return "error: static method not found: " + target;

            object[] args = method.GetParameters().Length == 1 ? new object[] { param } : null;
            object value = method.Invoke(null, args);
            return value?.ToString() ?? "ok";
        }

        /// <summary>
        /// screenshot            -> renders the main camera
        /// screenshot overview   -> renders a temporary bird's-eye camera over the level
        /// screenshot scene      -> renders the Scene view camera
        /// Optional second word: file name.
        /// </summary>
        private static string Screenshot(string arg)
        {
            string[] parts = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string mode = parts.Length > 0 ? parts[0].ToLowerInvariant() : "main";
            string name = parts.Length > 1 ? parts[1] : DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + mode;
            if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name += ".png";

            Camera cam;
            bool overview = false;
            switch (mode)
            {
                case "overview":
                    // Borrow the main camera for a bird's-eye view, then put it back afterwards.
                    cam = Camera.main;
                    overview = true;
                    break;
                case "scene":
                    cam = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null;
                    break;
                default:
                    cam = Camera.main;
                    break;
            }

            if (cam == null) return "error: no camera found for mode '" + mode + "'";

            Transform camTransform = cam.transform;
            Vector3 savedPosition = camTransform.position;
            Quaternion savedRotation = camTransform.rotation;
            float savedFov = cam.fieldOfView;
            float savedFar = cam.farClipPlane;

            const int width = 1280, height = 720;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = cam.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                if (overview)
                {
                    camTransform.position = new Vector3(0f, 45f, -45f);
                    camTransform.rotation = Quaternion.LookRotation(Vector3.zero - camTransform.position);
                    cam.fieldOfView = 60f;
                    cam.farClipPlane = 500f;
                }

                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
                if (overview)
                {
                    camTransform.SetPositionAndRotation(savedPosition, savedRotation);
                    cam.fieldOfView = savedFov;
                    cam.farClipPlane = savedFar;
                }
            }

            string path = Path.Combine(Screenshots, name);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }

        /// <summary>Lists every object in the open scenes with its components and position.</summary>
        private static string Hierarchy()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                sb.AppendLine($"Scene: {(string.IsNullOrEmpty(scene.path) ? "(untitled)" : scene.path)}" +
                              $"{(scene.isDirty ? " [unsaved changes]" : "")}");
                foreach (GameObject root in scene.GetRootGameObjects())
                    AppendObject(sb, root.transform, 1);
            }
            return sb.ToString().TrimEnd();
        }

        private static void AppendObject(System.Text.StringBuilder sb, Transform t, int depth)
        {
            string components = string.Join(", ", t.GetComponents<Component>()
                .Where(c => c != null && !(c is Transform))
                .Select(c => c.GetType().Name));
            Vector3 p = t.localPosition;
            sb.AppendLine($"{new string(' ', depth * 2)}- {t.name}  pos({p.x:0.##}, {p.y:0.##}, {p.z:0.##})" +
                          $"{(components.Length > 0 ? "  [" + components + "]" : "")}");
            foreach (Transform child in t) AppendObject(sb, child, depth + 1);
        }

        // ---------- Auto refresh ----------

        private static void StartWatcher()
        {
            StopWatcher();
            try
            {
                watcher = new FileSystemWatcher(Application.dataPath)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName
                };
                watcher.Changed += OnFileEvent;
                watcher.Created += OnFileEvent;
                watcher.Deleted += OnFileEvent;
                watcher.Renamed += (s, e) => assetsChanged = true;
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                Append("[bridge] could not start file watcher: " + ex.Message);
            }
        }

        private static void OnFileEvent(object sender, FileSystemEventArgs e)
        {
            string fileName = Path.GetFileName(e.FullPath);
            if (fileName.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) return;
            if (fileName.StartsWith(".") || fileName.EndsWith("~")) return;
            assetsChanged = true;
        }

        private static void StopWatcher()
        {
            if (watcher == null) return;
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
            watcher = null;
        }

        // ---------- Console mirror ----------

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] [{type}] {condition}";
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                if (!string.IsNullOrWhiteSpace(stackTrace))
                    line += "\n    " + stackTrace.Trim().Replace("\n", "\n    ");
            }
            Append(line, timestamp: false);
        }

        private static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages)
        {
            foreach (CompilerMessage m in messages)
            {
                if (m.type == CompilerMessageType.Error || m.type == CompilerMessageType.Warning)
                    Append($"[compile-{m.type.ToString().ToLowerInvariant()}] {m.message}");
            }
        }

        private static void Append(string line, bool timestamp = true)
        {
            if (timestamp) line = $"[{DateTime.Now:HH:mm:ss}] {line}";
            lock (LogLock)
            {
                try { File.AppendAllText(ConsolePath, line + "\n"); }
                catch (IOException) { /* Never let logging break the editor. */ }
            }
        }

        private static void RotateLogIfLarge()
        {
            try
            {
                var info = new FileInfo(ConsolePath);
                if (!info.Exists || info.Length < 1_000_000) return;
                string old = Path.Combine(Root, "console.old.log");
                if (File.Exists(old)) File.Delete(old);
                File.Move(ConsolePath, old);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // a reader holding the old log must never kill the bridge
        }

        // ---------- Status ----------

        private static void WriteStatus()
        {
            try { File.WriteAllText(StatusPath, StatusJson()); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // a reader holding the old log must never kill the bridge
        }

        private static string StatusJson()
        {
            string B(bool v) => v ? "true" : "false";
            string scene = SceneManager.GetActiveScene().path.Replace("\\", "/").Replace("\"", "'");
            return "{" +
                   $"\"time\":\"{DateTime.Now:O}\"," +
                   $"\"compiling\":{B(EditorApplication.isCompiling)}," +
                   $"\"updating\":{B(EditorApplication.isUpdating)}," +
                   $"\"playing\":{B(EditorApplication.isPlaying)}," +
                   $"\"focused\":{B(InternalEditorUtility.isApplicationActive)}," +
                   $"\"scene\":\"{scene}\"," +
                   $"\"sceneDirty\":{B(AnyDirtyScene())}" +
                   "}";
        }

        private static bool AnyDirtyScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty) return true;
            }
            return false;
        }
    }
}
