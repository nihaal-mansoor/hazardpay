using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Everything the game needs to know about one animal of Regions 2 to 5, in one place: its numbers, brain, body, organs, how
    /// its body is cut and carried, and (for a boss) what is said about it. Its behaviour is a <see cref="BrainModule"/> (calm
    /// time) and a <see cref="SpeciesRules"/> component (fighting and looks). Add a new kit to <see cref="SpeciesKits.All"/>.
    /// </summary>
    public abstract class SpeciesKit
    {
        // ---------- who it is ----------

        /// <summary>The display name, also the key for organs, saves and the Field Guide.</summary>
        public abstract string Name { get; }
        public abstract int Region { get; }
        public virtual bool Boss => false;

        public CreatureData Data { get; internal set; }

        /// <summary>Its numbers. Start from <see cref="Stats"/>.</summary>
        public abstract CreatureData MakeData();

        /// <summary>A CreatureData with the usual defaults filled in. <paramref name="size"/> is the hit box (width, height, length).</summary>
        protected CreatureData Stats(float health, float damage, float speed, Vector3 size, Color colour, int xp)
        {
            var c = ScriptableObject.CreateInstance<CreatureData>();
            c.displayName = Name;
            c.role = Boss ? CreatureRole.Boss : CreatureRole.Wild;
            c.maxHealth = health;
            c.attackDamage = damage;
            c.moveSpeed = speed;
            c.colour = colour;
            c.bodySize = size;
            c.xpReward = xp;
            c.lootCount = 1;
            c.rareVariantChance = Boss ? 0f : 0.03f;
            c.nightSpeedMultiplier = Boss ? 1f : 1.1f;
            c.staggerDamage = Boss ? 200f : health * 0.45f;
            c.attackCooldown = Boss ? 1.6f : 1.5f;
            c.tellDuration = Boss ? 1f : 0.6f;
            return c;
        }

        /// <summary>Its senses and temperament (null for a boss: the fight code runs it).</summary>
        public virtual BrainProfile Brain() => null;

        /// <summary>How many of it live in its region (a boss is never a resident).</summary>
        public virtual Resident[] Residents(bool night) => System.Array.Empty<Resident>();

        /// <summary>Sent after whoever carries a lure through its region, one at a time.</summary>
        public virtual bool Hunter => false;

        // ---------- its body ----------

        /// <summary>Sets the colours (variants and gilded are applied on top).</summary>
        public virtual void Colours(ref CreatureLook look) { }

        /// <summary>Builds the visible body and adds the <see cref="SpeciesRules"/> component to <paramref name="root"/>.</summary>
        public abstract void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look);

        /// <summary>What a body shot does (bosses: less than a weak point does).</summary>
        public virtual float BodyDamage => Boss ? 0.5f : 1f;

        // ---------- dead ----------

        /// <summary>Weight of the body in kg: up to 70 one hand is enough to run with, 120 two hands, over 250 it is towed or winched.</summary>
        public virtual float MassKg => Boss ? 900f : 120f;
        /// <summary>Large bodies pay more (they are harder to bring home).</summary>
        public bool Large => !Boss && MassKg > 250f;
        /// <summary>The dead body's collider (width, height, length). Zero: worked out from the living one. A boss must fit up the ramp: at most 2.2 x 1.8 x 3.6.</summary>
        public virtual Vector3 CarcassBox => Boss ? new Vector3(2.2f, 1.8f, 3.6f) : Vector3.zero;
        /// <summary>Common, common, uncommon, rare, epic, legendary.</summary>
        public abstract string[] OrganNames { get; }
        public virtual CutPattern Cut => null;

        // ---------- words ----------

        /// <summary>One or two short sentences for the Field Guide: how to hunt it.</summary>
        public abstract string FieldNote { get; }

        // ---------- bosses ----------

        /// <summary>Where the boss gets up when a lure is full, if not just out of sight (e.g. it was part of the scenery all along).</summary>
        public virtual bool SummonSpot(ICreatureTarget who, out Vector3 at) { at = default; return false; }
        public virtual string SummonLine => "Something big has answered the lure.";
        public virtual string EnrageLine => $"The {Name} is enraged!";
        public virtual string LeaveLine => $"The {Name} is leaving! It'll be gone at 02:30.";
        public virtual string LeaveSound => "[a roar, then grinding earth]";
        public virtual string GoneSound => "[the ground settles]";
        /// <summary>It leaves by rising out of sight instead of sinking.</summary>
        public virtual bool LeavesUpward => false;

        // ---------- helpers for bodies (sizes in metres) ----------

        protected static GameObject Piece(Transform parent, Mesh mesh, Vector3 at, Vector3 scale, Color colour, Vector3 euler = default, bool glow = false) =>
            PropKit.Piece(parent, mesh, at, scale, colour, euler, glow);

        /// <summary>An empty joint to hang pieces on and turn.</summary>
        protected static Transform Joint(Transform parent, string name, Vector3 at, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        /// <summary>A pair of eyes that shows through the fog.</summary>
        protected static void Eyes(Transform head, Vector3 at, float size, Color colour)
        {
            Material m = CreatureModels.EyeMaterial(colour);
            for (int s = -1; s <= 1; s += 2)
                Piece(head, LowPoly.Blob(6, 3), new Vector3(at.x * s, at.y, at.z), Vector3.one * size, colour).GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>
        /// A soft spot in body space. <paramref name="always"/>: open all the time, else only while it winds up or staggers.
        /// <paramref name="health"/> over 0: it can be destroyed.
        /// </summary>
        protected static void Weak(CreatureModel model, Vector3 at, float diameter, Color colour, bool always = false, float health = 0f) =>
            model.Weak.Add(new WeakSpec { Position = at, Diameter = diameter, Colour = colour, Always = always, Health = health });
    }
}
