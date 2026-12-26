using System.Collections;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Probe commands for the rest of the loop (see CoopProbe): recipes, mix i j k, caption, props, pour, creature id, hit id damage times height,
    /// carcass id, record species, seedcuts species n, clearrecords, wall, carrying, watch id seconds, progress.
    /// </summary>
    public static partial class CoopProbe
    {
        private static bool SweepCommand(string[] a, PlayerRefs me, out IEnumerator body)
        {
            body = null;
            switch (a[0])
            {
                case "recipes": Answer(RecipeLine()); return true;
                case "mix": body = Mix(a); return true;
                case "caption": Answer("caption text=" + OneWord(HudView.LastCaption)); return true;
                case "props": Answer(PropsLine()); return true;
                case "pour": body = Pour(me); return true;
                case "creature": Answer(CreatureLine(Id(a, 1))); return true;
                case "hit": body = Hit(me, Id(a, 1), P(a, 2), (int)P(a, 3), P(a, 4)); return true;
                case "carcass": Answer(CarcassLine(Id(a, 1))); return true;
                case "record": Answer(RecordLine(a[1].Replace('_', ' '))); return true;
                case "seedcuts": SeedCuts(a[1].Replace('_', ' '), (int)P(a, 2)); Answer(RecordLine(a[1].Replace('_', ' '))); return true;
                case "clearrecords": HuntRecords.Clear(); Answer($"cleared {HuntRecords.FileName}"); return true;
                case "wall": Answer($"wall text={OneWord(WallText())}"); return true;
                case "carrying": Answer(CarryingLine(me)); return true;
                case "watch": body = Watch(me, Id(a, 1), P(a, 2)); return true;
                case "progress":
                {
                    GameManager gm = GameManager.Instance;
                    Buggy b = Buggy.Instance;
                    Answer($"progress day={gm.Day} state={gm.State} deeds={Deeds.Mask} recipes={Recipes.Mask} unlocked={gm.RegionsUnlocked} open={RegionGate.OpenMask()} issued={gm.BuggyIssued} " +
                           $"buggy={(b != null)} networked={(b != null && b.Networked)} credits={gm.Credits} quota={gm.Quota}");
                    return true;
                }
            }
            return false;
        }

        /// <summary>Answers are split at spaces: a sentence travels as one word.</summary>
        public static string OneWord(string text) => string.IsNullOrEmpty(text) ? "-" : text.Replace(' ', '_').Replace('\n', '|');

        public static string WallText()
        {
            RecordWall wall = Object.FindAnyObjectByType<RecordWall>();
            return wall != null && wall.Text != null ? wall.Text.text : "";
        }

        private static string RecipeLine() => $"recipes mask={Recipes.Mask} book={HuntRecords.RecipeMask} stock={ShipStock.Count} busy={(Vat.Instance != null && Vat.Instance.Busy)}";

        /// <summary>Mixes these entries of this machine's own copy of the stock, as the vat panel does.</summary>
        private static IEnumerator Mix(string[] a)
        {
            Vat vat = Vat.Instance;
            if (vat == null) { Answer("mix error: no vat"); yield break; }
            var picks = new List<OrganInstance>();
            for (int i = 1; i < a.Length; i++) picks.Add(ShipStock.Items[(int)P(a, i)]);
            string made = Recipes.Resolve(picks).Recipe.ToString();
            bool asked = vat.TryMix(picks);
            float until = Time.time + 1f;
            bool bubbled = false;
            while (Time.time < until) { bubbled |= vat.Busy; yield return null; }
            Answer($"mix asked={asked} expects={made} bubbled={bubbled} stock={ShipStock.Count}");
        }

        private static string PropsLine()
        {
            LureSac lure = LureSac.Lures.Count > 0 ? LureSac.Lures[0] : null;
            JerryCan can = JerryCan.Cans.Count > 0 ? JerryCan.Cans[0] : null;
            return $"props lures={LureSac.Lures.Count} cans={JerryCan.Cans.Count} heat={(lure != null ? F(lure.Heat) : "-")} region={(lure != null ? lure.Region : 0)} prime={(lure != null && lure.Prime)} " +
                   $"lureOwner={(lure != null && lure.HasAuthority)} lureKin={(lure != null && lure.Root.isKinematic)} canPos={(can != null ? V(can.transform.position) : "-")}";
        }

        private static IEnumerator Pour(PlayerRefs me)
        {
            Buggy b = Buggy.Instance;
            BuggyService hood = b != null ? b.GetComponentInChildren<BuggyService>() : null;
            if (hood == null || !PlayerCarry.LocalActive) { Answer($"pour error: hood {hood != null}, carrying {PlayerCarry.LocalActive}"); yield break; }
            Vector3 at = b.transform.position + b.transform.forward * 3.2f;
            TeleportExact(me, new Vector3(at.x, Ground(at.x, at.z, b.transform.position.y) + 0.1f, at.z), me.transform.eulerAngles.y);
            Face(me, b.transform.position + Vector3.up * 0.8f);
            yield return new WaitForSeconds(0.8f);
            InteractionInfo info = hood.Describe(me);
            bool ok = hood.Interact(me);
            yield return new WaitForSeconds(1.2f);
            Answer($"poured ok={ok} action={OneWord(info.Action)} fuel={F(b.Fuel)} cans={JerryCan.Cans.Count} carrying={PlayerCarry.LocalActive}");
        }

        private static Creature FindCreature(ulong id)
        {
            NetworkObject o = Obj(id);
            return o != null ? o.GetComponent<Creature>() : null;
        }

        private static string CreatureLine(ulong id)
        {
            Creature c = FindCreature(id);
            if (c == null) return $"creature {id} missing";
            return $"creature kind={OneWord(c.Data.displayName)} replica={c.IsReplica} dead={c.IsDead} boss={c.IsBoss} health={F(c.Health)} state={c.StateName} coil={c.NetCoil} bladders={c.GetComponentsInChildren<WeakPoint>().Length} pos={V(c.transform.position)}";
        }

        /// <summary>Hits a creature through the crewmate's normal path (the host is told and applies it).</summary>
        private static IEnumerator Hit(PlayerRefs me, ulong id, float damage, int times, float height)
        {
            Creature c = FindCreature(id);
            if (c == null) { Answer($"hit error: no creature {id}"); yield break; }
            for (int i = 0; i < times && c != null && !c.IsDead; i++)
            {
                Vector3 at = c.transform.position + Vector3.up * height;
                c.TakeHit(new HitInfo { Damage = damage, WeakMultiplier = 1f, Collider = c.GetComponent<BoxCollider>(), Point = at, Direction = (at - me.EyePosition).normalized });
                yield return new WaitForSeconds(0.1f);
            }
            yield return new WaitForSeconds(1f);
            Answer(CreatureLine(id));
        }

        private static string CarcassLine(ulong id)
        {
            NetworkObject o = Obj(id);
            Carcass c = o != null ? o.GetComponent<Carcass>() : null;
            if (c == null) return $"carcass {id} missing";
            return $"carcass kind={OneWord(c.SpeciesId)} size={F(c.Size)} mass={F(c.Mass)} boss={c.IsBoss} dragOnly={c.DragOnly} inHold={c.InHold} tuggers={c.Tuggers} owner={c.HasAuthority} pos={V(c.Root.worldCenterOfMass)}";
        }

        private static string RecordLine(string species)
        {
            SpeciesRecord r = HuntRecords.Find(species);
            return r == null
                ? $"record none learned={HuntRecords.CutLearned(species)} kills=0 clean=0"
                : $"record kills={r.kills} clean={r.cleanCuts} biggest={F(r.biggest)} by={OneWord(r.biggestBy)} learned={HuntRecords.CutLearned(species)}";
        }

        private static void SeedCuts(string species, int times)
        {
            var organs = new List<OrganInstance>();
            foreach (OrganDef def in Organs.For(species)) organs.Add(new OrganInstance { Def = def, Size = 1f, Value = def.BaseValue, Condition = OrganCondition.Intact });
            for (int i = 0; i < times; i++) HuntRecords.NoteCut(species, organs);
        }

        private static string CarryingLine(PlayerRefs me)
        {
            PlayerCarry pc = PlayerCarry.Of(me);
            var body = pc.Item as Carcass;
            return $"carrying active={PlayerCarry.LocalActive} tuggers={(body != null ? body.Tuggers : 0)} factor={F(PlayerCarry.SpeedFactor)} end={OneWord(pc.EndReason)} caption={OneWord(HudView.LastCaption)}";
        }

        /// <summary>Keeps looking straight at a creature for a while, turning with it.</summary>
        /// <summary>Logs how a body on the sled takes the hand-over to this machine, physics step by physics step.</summary>
        private static IEnumerator TraceRider(ulong sledId, ulong riderId)
        {
            Carryable sled = Obj(sledId)?.GetComponent<Carryable>(), rider = Obj(riderId)?.GetComponent<Carryable>();
            if (sled == null || rider == null) yield break;
            var log = new System.Text.StringBuilder("[CoopProbe] rider");
            var step = new WaitForFixedUpdate();
            float until = Time.time + 8f;
            while (Time.time < until && !sled.HasAuthority && !rider.HasAuthority) yield return step;
            if (rider is Carcass bent) log.Append($" bend {bent.WorstBend:0}");
            for (int i = 0; i < 60 && sled != null && rider != null; i++)
            {
                if (i < 16 || i % 6 == 0)
                {
                    Vector3 p = sled.transform.InverseTransformPoint(rider.Root.worldCenterOfMass);
                    string deepest = "-";
                    float most = 0.004f;
                    foreach (Collider a in rider.GetComponentsInChildren<Collider>())
                    {
                        if (a.isTrigger || !a.enabled) continue;
                        foreach (Collider b in Physics.OverlapBox(a.bounds.center, a.bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!b.transform.IsChildOf(rider.transform) && Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float d) && d > most)
                            {
                                most = d;
                                deepest = $"{a.name}/{b.name} {d:0.000}";
                            }
                    }
                    log.Append($" | {i} {(sled.Root.isKinematic ? "K" : "d")}{(rider.Root.isKinematic ? "K" : "d")} {F(p.x)},{F(p.y)},{F(p.z)} v{rider.Root.linearVelocity.magnitude:0.0} w{rider.Root.angularVelocity.magnitude:0.0} sled v{sled.Root.linearVelocity.magnitude:0.0} w{sled.Root.angularVelocity.magnitude:0.0} {deepest}");
                }
                yield return step;
            }
            Debug.Log(log.ToString());
        }

        private static IEnumerator Watch(PlayerRefs me, ulong id, float seconds)
        {
            float until = Time.time + seconds, coiled = 0f;
            Creature c = FindCreature(id);
            Vector3 from = c != null ? c.transform.position : default;
            while (c != null && !c.IsDead && Time.time < until)
            {
                Face(me, c.transform.position + Vector3.up * 0.4f);
                if (c.NetCoil) coiled += Time.deltaTime;
                yield return null;
            }
            Answer($"watched there={c != null} coiled={F(coiled)} moved={(c != null ? F(Vector3.Distance(from, c.transform.position)) : "-")} dist={(c != null ? F(Vector3.Distance(me.transform.position, c.transform.position)) : "-")}");
        }
    }
}
