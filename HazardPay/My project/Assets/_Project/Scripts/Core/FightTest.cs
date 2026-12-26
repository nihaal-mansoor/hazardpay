using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace HazardPay.Core
{
    /// <summary>
    /// One animal, one crossbow, an empty field (a build started with <c>-fight</c>, Play-fight.bat). No ship, money or hauling: it
    /// answers one question, whether fighting this animal is fun. Every kill in a row makes the next one a little faster and the day
    /// a little later. Each fight is one line in PlaytestLogs/fight/fight-*.csv.
    /// </summary>
    public class FightTest : MonoBehaviour
    {
        public static readonly bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "-fight") >= 0;
        public static FightTest Instance { get; private set; }

        /// <summary>What this one is like, so that no two fights go the same way.</summary>
        public struct Temper
        {
            public string Name;
            /// <summary>Seconds it circles before it strikes, blows before it slips away.</summary>
            public float StalkMin, StalkMax;
            public int ChainMin, ChainMax;
            /// <summary>How often the tongue instead of a jump, how often it only pretends to jump, how far ahead of you it jumps (seconds).</summary>
            public float TongueShare, Feint, Lead;
        }

        private static readonly Temper[] Tempers =
        {
            new Temper { Name = "bold", StalkMin = 2.5f, StalkMax = 6f, ChainMin = 3, ChainMax = 4, TongueShare = 0.25f, Feint = 0.15f, Lead = 0.18f },
            new Temper { Name = "patient", StalkMin = 7f, StalkMax = 14f, ChainMin = 1, ChainMax = 3, TongueShare = 0.35f, Feint = 0.1f, Lead = 0.3f },
            new Temper { Name = "sly", StalkMin = 4f, StalkMax = 9f, ChainMin = 2, ChainMax = 3, TongueShare = 0.5f, Feint = 0.45f, Lead = 0.25f }
        };

        /// <summary>The hour of the day after so many kills in a row: it hides better in the dark.</summary>
        private static readonly float[] Hours = { 9f, 13f, 16.5f, 18f, 18.8f, 19.4f };
        private const int Bolts = 24;
        private const float CardDelay = 1.6f;

        public static Temper Nature { get; private set; } = Tempers[0];
        public static int Streak { get; private set; }
        public static int FightsPlayed { get; private set; }
        /// <summary>Scales its wind-ups and pauses: shorter with every kill in a row.</summary>
        public static float Tempo => Mathf.Max(0.7f, 1f - 0.06f * Streak);

        /// <summary>The words on the screen after a fight (null while it lasts).</summary>
        public string CardTitle { get; private set; }
        public string CardText { get; private set; }
        public string CardAction { get; private set; }
        public float CardAge => Time.unscaledTime - cardAt;
        public bool CardReady => CardTitle != null && Time.unscaledTime > cardAt + CardDelay;

        private static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        private static readonly HashSet<string> told = new HashSet<string>();
        private static int lastBlow;

        private readonly List<GameObject> rocks = new List<GameObject>();
        private Creature animal;
        private Vector3 centre;
        private float startedAt, cardAt = -99f, slowUntil;
        private int best, boltsAtStart, temper = -1;
        private bool fighting, starting;
        private string logPath;

        private static GameManager GM => GameManager.Instance;

        private void Awake() => Instance = this;

        /// <summary>Called by GameManager once everything has started.</summary>
        public void Begin()
        {
            PlayerMovement.DodgeOn = true;
            GM.BeginFight();
            Streak = FightsPlayed = 0;
            centre = FindField();
            ClearPlants();
            StartCoroutine(StartFight());
        }

        private void Update()
        {
            if (!UIState.Paused) Time.timeScale = Time.unscaledTime < slowUntil ? 0.25f : 1f;
            if (CardReady && !starting && !UIState.CursorNeeded && Keys.Down(GameKey.Interact)) StartCoroutine(StartFight());
        }

        private void OnApplicationQuit()
        {
            if (fighting) Log("quit during the fight");
            else if (CardTitle != null) Write($"{Stamp()},stopped after {FightsPlayed} fights");
        }

        // ---------- a fight ----------

        private IEnumerator StartFight()
        {
            starting = true;
            Hud.FadeFromBlack(0.7f);
            if (CardTitle != null) Write($"{Stamp()},next after {Time.unscaledTime - cardAt:0.0} s");
            CardTitle = null;
            if (animal != null) Destroy(animal.gameObject);
            animal = null;
            Carcass.DestroyAll();
            WorldItem.DestroyAllOutside(GM.Ship);
            counts.Clear();
            lastBlow = -1;
            FightsPlayed++;

            GM.DayCycle.HoldAt(Hours[Mathf.Min(Streak, Hours.Length - 1)]);
            GM.StandUpForFight(OnLand(centre), Random.Range(0f, 360f));
            Land.Streamer?.Refresh(true);
            PlaceRocks();
            GM.Player.Interactor.enabled = true;
            GM.Player.Inventory.FightLoadout(Bolts);
            boltsAtStart = CrossbowBolt.Launched;
            yield return null; // the rocks cut their holes into the walkable ground
            yield return null;
            Physics.SyncTransforms();

            int next = FightsPlayed == 1 ? 0 : Random.Range(0, Tempers.Length);
            if (next == temper) next = (next + 1) % Tempers.Length;
            temper = next;
            Nature = Tempers[next];

            CreatureData data = SpeciesKits.For("Great Chameleon").Data;
            data.maxHealth = GreatChameleon.BaseHealth * (1f + 0.08f * Streak);
            Vector3 at = InFront(out float yaw);
            GM.StandUpForFight(OnLand(centre), yaw);
            animal = GM.Spawner.SpawnAt(data, at, true, false, false, CreatureVariant.Normal);
            if (animal == null) Debug.LogError("[Fight] the animal could not be placed");
            else animal.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f);

            startedAt = Time.time;
            fighting = animal != null;
            starting = false;
            TellOnce("dodge", $"Step aside with A, D or S and press Space to dodge.   [1] Knife   [2] Crossbow   [{Keys.Label(GameKey.Reload)}] Reload");
        }

        /// <summary>It died.</summary>
        public void AnimalDied(Creature who)
        {
            if (!fighting || who != animal) return;
            fighting = false;
            Streak++;
            best = Mathf.Max(best, Streak);
            slowUntil = Time.unscaledTime + 0.9f;
            GM.Player.Interactor.enabled = false; // nothing to carry or cut here: E starts the next one
            Log("killed it");
            Show("YOU KILLED IT", $"{Clock}   ·   {Hits}   ·   {Shots}\n{Streak} in a row" + (best > Streak ? $" (best {best})" : ""),
                Streak < Hours.Length ? "The next one: faster, and later in the day" : "The next one: faster still");
        }

        /// <summary>Called by GameManager when the player goes down.</summary>
        public void PlayerDied()
        {
            if (!fighting) return;
            fighting = false;
            float left = animal != null ? animal.Health / animal.MaximumHealth : 0f;
            Log("died");
            string row = Streak > 0 ? $"You had killed {Streak} in a row.   " : "";
            Show("IT GOT YOU", $"{Why}\n{row}It had {Mathf.Max(1, Mathf.RoundToInt(left * 100f))}% of its health left.   {Clock}", "Again");
            Streak = 0;
        }

        private void Show(string title, string text, string action)
        {
            CardTitle = title;
            CardText = text;
            CardAction = action;
            cardAt = Time.unscaledTime;
        }

        /// <summary>What went wrong, and what to do about it.</summary>
        private static string Why => lastBlow switch
        {
            GreatChameleonRules.Pounce => "It jumped on you. Red skin: dodge sideways, late.",
            GreatChameleonRules.Tongue => "Its tongue pulled you in. Purple skin: get behind a rock, or hit it while it pulls.",
            GreatChameleonRules.Tail => "Its tail hit you. Blue skin: get away from it, or jump over the tail.",
            GreatChameleonRules.Snap => "It bit you. Blue skin: get away from its head.",
            _ => "It was too fast for you."
        };

        private string Clock => $"{(int)(Time.time - startedAt) / 60}:{(int)(Time.time - startedAt) % 60:00}";
        private static string Hits => Of("hurt") == 0 ? "it never touched you" : Of("hurt") == 1 ? "it hit you once" : $"it hit you {Of("hurt")} times";
        private string Shots => $"{Of("bolts hit")} of {CrossbowBolt.Launched - boltsAtStart} bolts hit";

        // ---------- what the animal reports ----------

        /// <summary>The blow it is about to land (it may be the last one).</summary>
        public static void Blow(int move) => lastBlow = move;
        public static void Hurt() => Count("hurt");
        public static void Count(string what) => counts[what] = Of(what) + 1;
        private static int Of(string what) => counts.TryGetValue(what, out int n) ? n : 0;

        public void Tell(string line) => Hud.Toast(line, 5f);

        /// <summary>A line that is only needed the first time.</summary>
        public void TellOnce(string key, string line)
        {
            if (told.Add(key)) Hud.Toast(line, 7f);
        }

        // ---------- the field ----------

        /// <summary>The emptiest flat piece of The Flats, away from the ship and the roads.</summary>
        private static Vector3 FindField()
        {
            Region flats = Regions.Get(1);
            Vector3 found = new Vector3(flats.Centre.x + 100f, 0f, flats.Centre.y);
            float least = float.MaxValue;
            for (float far = 85f; far <= 165f; far += 10f)
                for (int a = 0; a < 360; a += 8)
                {
                    float x = flats.Centre.x + Mathf.Cos(a * Mathf.Deg2Rad) * far, z = flats.Centre.y + Mathf.Sin(a * Mathf.Deg2Rad) * far;
                    float full = Rise(x, z, 32f) * 4f; // a metre of hill is as bad as four things in the way
                    if (full >= least) continue;
                    foreach (Collider c in Physics.OverlapSphere(new Vector3(x, 1f, z), 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (!(c is MeshCollider) && c.GetComponentInParent<SoftPlant>() == null) full += 1f;
                    for (int i = -3; i <= 3; i++)
                    for (int k = -3; k <= 3; k++)
                        if (GroundMask.Road(x + i * 9f, z + k * 9f) > 0.2f) full += 0.7f;
                    if (full >= least) continue;
                    least = full;
                    found = new Vector3(x, 0f, z);
                }
            Debug.Log($"[Fight] the field is at {found}: {Rise(found.x, found.z, 32f):0.0} m of hills, {least:0.0} against it");
            return found;
        }

        /// <summary>From the lowest to the highest ground in a disc.</summary>
        private static float Rise(float x, float z, float radius)
        {
            float low = Land.Height(x, z), high = low;
            for (float r = 8f; r <= radius; r += 8f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f, h = Land.Height(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
            return high - low;
        }

        private void ClearPlants()
        {
            foreach (Collider c in Physics.OverlapSphere(centre, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                SoftPlant plant = c.GetComponentInParent<SoftPlant>();
                if (plant != null) plant.gameObject.SetActive(false);
            }
        }

        /// <summary>Boulders to hide behind, and for it to run into. New places for every fight.</summary>
        private void PlaceRocks()
        {
            foreach (GameObject old in rocks)
            {
                old.SetActive(false);
                Destroy(old);
            }
            rocks.Clear();
            Material stone = WorldPalette.Instance.Get(new Color(0.8f, 0.77f, 0.66f), Surface.Rock);
            for (int attempt = 0; attempt < 200 && rocks.Count < 11; attempt++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), far = Random.Range(7f, 31f);
                Vector3 p = OnLand(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * far);
                if (rocks.Exists(r => (r.transform.position - p).sqrMagnitude < 8.5f * 8.5f)) continue;
                if (Physics.CheckBox(p + Vector3.up * 2.2f, new Vector3(3.2f, 1.6f, 3.2f))) continue;
                var size = new Vector3(Random.Range(2.4f, 4f), Random.Range(2.1f, 3f), Random.Range(2.2f, 3.4f));
                GameObject rock = PropKit.Boulder(null, p, size, Random.Range(0, 1000)).gameObject;
                foreach (Renderer r in rock.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stone;
                var hole = rock.AddComponent<NavMeshObstacle>();
                hole.shape = NavMeshObstacleShape.Box;
                hole.center = new Vector3(0f, size.y / 2f, 0f);
                hole.size = new Vector3(size.x * 0.85f, size.y, size.z * 0.85f);
                hole.carveOnlyStationary = false;
                hole.carving = true;
                rocks.Add(rock);
            }
        }

        /// <summary>Somewhere in plain sight of the player, and the way they must face to see it.</summary>
        private Vector3 InFront(out float yaw)
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < 36; i++)
            {
                yaw = turn + i * 10f;
                Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                if (Physics.SphereCast(centre + Vector3.up * 1.6f, 1.2f, way, out _, 19f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return OnLand(centre + way * 16f);
            }
            yaw = turn;
            return OnLand(centre + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 12f);
        }

        /// <summary>A place behind a rock, seen from the prey, between two distances from it.</summary>
        public static bool HidingPlace(Vector3 me, Vector3 prey, float min, float max, out Vector3 at)
        {
            at = me;
            if (Instance == null) return false;
            float nearest = float.MaxValue;
            foreach (GameObject rock in Instance.rocks)
            {
                Vector3 away = rock.transform.position - prey;
                away.y = 0f;
                if (away.magnitude < min || away.magnitude > max) continue;
                Vector3 behind = rock.transform.position + away.normalized * 4f;
                float d = (behind - me).magnitude * Random.Range(0.7f, 1.3f);
                if (d >= nearest || !NavMesh.SamplePosition(OnLand(behind), out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                nearest = d;
                at = hit.position;
            }
            return nearest < float.MaxValue;
        }

        private static Vector3 OnLand(Vector3 p) => new Vector3(p.x, Land.Height(p.x, p.z), p.z);

        // ---------- the log ----------

        private static string Stamp() => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        private void Log(string result)
        {
            float left = animal != null ? Mathf.Clamp01(animal.Health / animal.MaximumHealth) : 0f;
            Write(string.Join(",", Stamp(), result, FightsPlayed, Streak, Nature.Name, (Time.time - startedAt).ToString("0", CultureInfo.InvariantCulture),
                (left * 100f).ToString("0", CultureInfo.InvariantCulture), CrossbowBolt.Launched - boltsAtStart, Of("bolts hit"), Of("stabs"), Of("kicks"), Of("throats"),
                Of("spotted"), Of("rocks"), Of("caught"), Of("hurt"), PlayerMovement.Dodges, lastBlow));
            PlayerMovement.Dodges = 0;
        }

        private void Write(string line)
        {
            try
            {
                if (logPath == null)
                {
                    Directory.CreateDirectory(Profile.LogFolder);
                    logPath = Path.Combine(Profile.LogFolder, $"fight-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
                    File.AppendAllText(logPath, "time,result,fight,streak,temper,seconds,animalHealthPct,shots,boltsHit,stabs,kicks,throatHits,foundHidden,ranIntoRock,caughtByTongue,timesHurt,dodges,lastBlow(0 jump 1 tongue 2 tail 3 bite)\n");
                }
                File.AppendAllText(logPath, line + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Fight] " + e.Message);
            }
        }
    }
}
