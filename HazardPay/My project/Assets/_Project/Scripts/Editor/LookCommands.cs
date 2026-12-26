using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Look pass (docs/POLISH-PLAN.md, Pass 1): the same 8 views in each art style, plus a render-cost benchmark.
    ///   exec HazardPay.EditorTools.LookCommands.View yard        (Play mode: set up a view and freeze time)
    ///   exec HazardPay.EditorTools.LookCommands.ShotStyles yard  (renders the current view in styles A, B and C -> docs/art/look/shots)
    ///   exec HazardPay.EditorTools.LookCommands.Perf 0           (ms per frame for style 0/1/2 at 1920x1080, current view)
    /// Views: ship, yard, quarry, pipe, t1, t3, creature (menu is a gameshot with the UI).
    /// </summary>
    public static class LookCommands
    {
        private static GameManager GM => GameManager.Instance;

        public static string ShotDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/art/look/shots"));

        private static string F(Vector3 v) =>
            string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", v.x, v.y, v.z);

        /// <summary>Sets up one of the comparison views and freezes time (timeScale 0) so all three styles see the same frame.</summary>
        public static string View(string name)
        {
            if (GM == null) return "error: needs Play mode";
            Time.timeScale = 1f;
            if (GM.State != RunState.Landed && name != "menu") PlaytestCommands.BeginAndLand();
            string result;
            switch (name)
            {
                case "ship":
                    EquipmentCommands.JumpToHour("10");
                    PlaytestCommands.GoToShip();
                    result = PlaytestCommands.LookAt("0,1.2,-30");
                    break;
                case "yard":
                    EquipmentCommands.JumpToHour("12");
                    result = PlaytestCommands.GoToSite("yard");
                    break;
                case "quarry":
                    EquipmentCommands.JumpToHour("19");
                    result = PlaytestCommands.GoToSite("quarry");
                    break;
                case "pipe":
                    EquipmentCommands.JumpToHour("23");
                    PlaytestCommands.UseStation("buy:Flashlight");
                    result = PlaytestCommands.GoToSite("pipe") + " | " + PlaytestCommands.Lamp("on");
                    break;
                case "t1":
                    EquipmentCommands.JumpToHour("14");
                    PlantCommands.BuildSeed("21");
                    result = PlantCommands.Goto("Lobby") + " | " + PlaytestCommands.Lamp("on");
                    break;
                case "t3":
                    EquipmentCommands.JumpToHour("14");
                    PlantCommands.BuildSeed("21"); // the same plant as t1 (other agents may have built another)
                    result = PlantCommands.Goto("Nest") + " | " + PlaytestCommands.Lamp("on");
                    break;
                case "creature":
                    EquipmentCommands.JumpToHour("16.5");
                    PlaytestCommands.GoToSite("yard");
                    PlaytestCommands.TeleportTo(F(GM.Player.transform.position + GM.Player.transform.forward * -6f));
                    PlaytestCommands.Lamp("off");
                    Ground();
                    result = PlaytestCommands.Showcase("rustback");
                    // Step in to ~3.6 m and look at its shoulder (Showcase puts it 6 m out).
                    HazardPay.Creatures.Creature nearest = null;
                    foreach (var c in Object.FindObjectsByType<HazardPay.Creatures.Creature>())
                        if (nearest == null || Vector3.Distance(c.transform.position, GM.Player.transform.position) < Vector3.Distance(nearest.transform.position, GM.Player.transform.position))
                            nearest = c;
                    if (nearest != null)
                    {
                        Vector3 cp = nearest.transform.position;
                        Vector3 from = GM.Player.transform.position - cp;
                        from.y = 0f;
                        Vector3 stand = cp + from.normalized * 3.6f + Vector3.right * 0.8f;
                        PlaytestCommands.TeleportTo(F(stand));
                        Ground();
                        PlaytestCommands.LookAt(F(cp + Vector3.up * 0.55f));
                    }
                    break;
                default:
                    return "error: views are ship, yard, quarry, pipe, t1, t3, creature";
            }
            if (name != "pipe" && name != "t1" && name != "t3") PlaytestCommands.Lamp("off");
            if (name == "yard" || name == "quarry" || name == "pipe" || name == "creature") Ground();
            Physics.SyncTransforms();
            GM.DayCycle.ApplyNow();
            return name + ": " + result + "\n" + PlaytestCommands.Status().Split('\n')[2];
        }

        /// <summary>Stands the player on the ground below/above where they are (the terrain has hills now; sites teleport to y = 0.1).</summary>
        public static string Ground()
        {
            Vector3 p = GM.Player.transform.position;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, 150f, p.z), Vector3.down, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits.Length == 0) return "no ground";
            float low = float.MaxValue;
            foreach (RaycastHit h in hits) low = Mathf.Min(low, h.point.y); // the lowest surface is the ground
            PlaytestCommands.TeleportTo(F(new Vector3(p.x, low + 0.1f, p.z)));
            Physics.SyncTransforms();
            return "ground y=" + low.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Diagnostic render of the current view with parts switched off: "nopost", "nofog", "nodust" (any combination,
        /// comma separated) -> docs/art/look/shots/diag_[flags].png. Everything is restored afterwards.
        /// </summary>
        public static string Diag(string flags)
        {
            flags ??= "";
            var volumes = Object.FindObjectsByType<UnityEngine.Rendering.Volume>();
            var weights = new float[volumes.Length];
            for (int i = 0; i < volumes.Length; i++) weights[i] = volumes[i].weight;
            var dust = Object.FindObjectsByType<ParticleSystemRenderer>();
            var dustOn = new bool[dust.Length];
            GM.DayCycle.ApplyNow();
            PostFx.Instance?.Snap();
            if (flags.Contains("nopost")) foreach (var v in volumes) v.weight = 0f;
            if (flags.Contains("nofog")) Shader.SetGlobalColor("_HP_Fog0", new Color(0, 0, 0, 0));
            if (flags.Contains("nodust"))
                for (int i = 0; i < dust.Length; i++) { dustOn[i] = dust[i].enabled; dust[i].enabled = false; }
            Directory.CreateDirectory(ShotDir);
            string path = Path.Combine(ShotDir, "diag_" + flags.Replace(',', '_') + ".png");
            try { Render(Camera.main, 1600, 900, path); }
            finally
            {
                for (int i = 0; i < volumes.Length; i++) volumes[i].weight = weights[i];
                if (flags.Contains("nodust")) for (int i = 0; i < dust.Length; i++) dust[i].enabled = dustOn[i];
                GM.DayCycle.ApplyNow();
            }
            return path;
        }

        /// <summary>Freeze or unfreeze game time ("on"/"off").</summary>
        public static string Freeze(string on)
        {
            Time.timeScale = on == "off" ? 1f : 0f;
            return "timeScale=" + Time.timeScale;
        }

        /// <summary>"x,y,z yaw pitch": put the player/camera exactly here.</summary>
        public static string Pose(string spec)
        {
            string[] p = spec.Split(' ');
            PlaytestCommands.TeleportTo(p[0]);
            float yaw = float.Parse(p[1], CultureInfo.InvariantCulture), pitch = float.Parse(p[2], CultureInfo.InvariantCulture);
            GM.Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            GM.Player.Look.SetPitch(pitch);
            Physics.SyncTransforms();
            return "ok";
        }

        /// <summary>Where the camera is (to note down good views).</summary>
        public static string Where()
        {
            Transform c = Camera.main.transform;
            return $"cam {F(c.position)} yaw {c.eulerAngles.y:0.0} pitch {c.eulerAngles.x:0.0} player {F(GM.Player.transform.position)}";
        }

        /// <summary>Renders the current view in all three styles: look_A_view.png, look_B_view.png, look_C_view.png.</summary>
        public static string ShotStyles(string view)
        {
            var sb = new StringBuilder();
            // Set the view up in the same call as the renders: other agents share Play mode and may move the player
            // between two bridge commands.
            sb.AppendLine(View(view));
            if (view == "pipe" || view == "t1" || view == "t3")
            {
                var lamp = GM.Player.GetComponent<HazardPay.Player.PlayerFlashlight>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(HazardPay.Player.PlayerFlashlight).GetMethod("Update", flags)?.Invoke(lamp, null);
                typeof(HazardPay.Player.PlayerFlashlight).GetMethod("Place", flags)?.Invoke(lamp, new object[] { 1f });
            }
            Directory.CreateDirectory(ShotDir);
            Render(Camera.main, 320, 180, Path.Combine(ShotDir, "_warmup.png")); // lights and SSAO settle
            for (int s = 0; s < 3; s++) sb.AppendLine(Shot(s + " " + view));
            return sb.ToString();
        }

        /// <summary>"style view [prefix]": sets the style and renders the main camera at 1600x900.</summary>
        public static string Shot(string spec)
        {
            string[] parts = spec.Split(' ');
            int style = int.Parse(parts[0]);
            string view = parts.Length > 1 ? parts[1] : "view";
            string prefix = parts.Length > 2 ? parts[2] : "look";
            ArtStyle.Set(style);
            GM.DayCycle.ApplyNow();
            PostFx.Instance?.Snap();
            Directory.CreateDirectory(ShotDir);
            string path = Path.Combine(ShotDir, $"{prefix}_{"ABC"[style]}_{view}.png");
            Render(Camera.main, 1600, 900, path);
            return path;
        }

        private static void Render(Camera cam, int w, int h, string path)
        {
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture, prevActive = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render(); // second frame: temporal bits (SSAO history, auto exposure) settle
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>
        /// Render cost of the current view: "style [frames]". Renders the main camera N times at 1920x1080 and waits for the
        /// GPU after each frame (1x1 read back), so the number is CPU + GPU time per frame. Compare styles at the same view.
        /// </summary>
        public static string Perf(string spec)
        {
            string[] parts = (spec ?? "0").Split(' ');
            int style = int.Parse(parts[0]);
            int frames = parts.Length > 1 ? int.Parse(parts[1]) : 120;
            string flags = parts.Length > 2 ? parts[2] : "";
            if (style >= 0) ArtStyle.Set(style);
            GM.DayCycle.ApplyNow();
            PostFx.Instance?.Snap();
            Camera cam = Camera.main;
            // "nopost" / "nosky": measure without the post volume / the sky dome (with the old shaders swapped in, this
            // reproduces the look before the pass: the player camera had no post-processing then).
            var volumes = Object.FindObjectsByType<UnityEngine.Rendering.Volume>();
            var weights = new float[volumes.Length];
            for (int i = 0; i < volumes.Length; i++) weights[i] = volumes[i].weight;
            if (flags.Contains("nopost")) foreach (var v in volumes) v.weight = 0f;
            GameObject sky = GameObject.Find("SkyDome");
            if (flags.Contains("nosky") && sky != null) sky.GetComponent<Renderer>().enabled = false;
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = data != null && data.renderPostProcessing;
            if (flags.Contains("nopost") && data != null) data.renderPostProcessing = false;
            RenderTexture rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture, prevActive = RenderTexture.active;
            var tex = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var times = new float[frames];
            try
            {
                cam.targetTexture = rt;
                for (int i = 0; i < 10; i++) cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                for (int i = 0; i < frames; i++)
                {
                    var sw = Stopwatch.StartNew();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the GPU
                    times[i] = (float)sw.Elapsed.TotalMilliseconds;
                }
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);
                for (int i = 0; i < volumes.Length; i++) volumes[i].weight = weights[i];
                if (sky != null) sky.GetComponent<Renderer>().enabled = true;
                if (data != null) data.renderPostProcessing = post;
            }
            System.Array.Sort(times);
            float median = times[frames / 2], p90 = times[(int)(frames * 0.9f)];
            float mean = 0f;
            foreach (float t in times) mean += t;
            mean /= frames;
            return $"style {style} {flags}: median {median:0.00} ms, mean {mean:0.00} ms, p90 {p90:0.00} ms over {frames} frames (1920x1080)";
        }
    }
}
