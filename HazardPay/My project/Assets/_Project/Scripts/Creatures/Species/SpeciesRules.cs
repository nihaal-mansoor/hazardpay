using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// How one animal fights and looks (Regions 2 to 5). One on every machine: on the host its hooks steer the
    /// <see cref="Creature"/>; a crewmate's copy only draws, from <see cref="Mode"/>, <see cref="Point"/> and the creature's state,
    /// which the host sends. So: decide only when <see cref="IsHost"/>, draw everywhere (<see cref="Look"/>).
    /// Its attacks are numbered moves (0 to 3): wind-up (<see cref="TellStarted"/>), <see cref="Strike"/>, <see cref="Attacking"/>, recover.
    /// </summary>
    public abstract class SpeciesRules : MonoBehaviour
    {
        public Creature Owner { get; internal set; }
        /// <summary>Its soft spots, in the order the kit added them.</summary>
        public List<WeakPoint> WeakPoints { get; internal set; }
        public bool IsHost => Owner != null && !Owner.IsReplica;

        private int mode;
        /// <summary>What it is up to, in the species' own numbers. The host sets it, everyone reads it.</summary>
        public int Mode
        {
            get => mode;
            set
            {
                if (mode == value) return;
                int before = mode;
                mode = value;
                ModeSince = Time.time;
                OnMode(before, value);
            }
        }
        public float ModeSince { get; private set; }
        public float ModeTime => Time.time - ModeSince;
        /// <summary>A place that belongs to the mode (where it will come up, who it copies...). The host sets it, everyone reads it.</summary>
        public Vector3 Point { get; set; }

        // ---------- every machine ----------

        /// <summary>The body is complete (weak points too).</summary>
        public virtual void OnBuilt() { }
        /// <summary>The mode changed.</summary>
        public virtual void OnMode(int from, int to) { }
        /// <summary>Every frame while it lives: move its parts, show its warnings.</summary>
        public virtual void Look(float dt) { }
        /// <summary>The body's tilt and offset, on top of the usual ones.</summary>
        public virtual void Pose(ref float pitch, ref float roll, ref Vector3 offset) { }
        /// <summary>Overrides the rig's pose (null: from the state).</summary>
        public virtual RigPose? Rig => null;
        /// <summary>It died: drop rings and lights, let parts go slack. The body must end up lying low.</summary>
        public virtual void OnDied() { }
        /// <summary>Something short that everyone should see (<see cref="Cast"/>).</summary>
        public virtual void OnCast(int what, Vector3 at) { }
        /// <summary>Shots do nothing right now (under water, under sand).</summary>
        public virtual bool Immune => false;

        /// <summary>Host: runs <see cref="OnCast"/> on every machine.</summary>
        protected void Cast(int what, Vector3 at)
        {
            OnCast(what, at);
            Owner.SendCast(what, at);
        }

        /// <summary>Any machine: tells the host about something only this machine saw (<see cref="OnTold"/>).</summary>
        protected void Tell(int what, Vector3 at) => Owner.SendTold(what, at);

        // ---------- host only ----------

        /// <summary>A crewmate's machine (or this one) reports something (<see cref="Tell"/>).</summary>
        public virtual void OnTold(int what, Vector3 at) { }

        /// <summary>Every frame. True: it has moved the creature itself, nothing else may this frame (also while it is calm).</summary>
        public virtual bool HostTick(float dt, bool playerOk, float distance) => false;

        /// <summary>
        /// Hostile and in the open, every frame: walk (<see cref="Creature.RulesMove"/>) or wind up (<see cref="Creature.RulesTell"/>).
        /// <paramref name="ready"/>: the pause after the last attack is over. False: the plain lunge does.
        /// </summary>
        public virtual bool Chase(Vector3 playerPos, float distance, bool ready) => false;
        public virtual void TellStarted(int move) => Sfx.PlayAt(Sfx.Tell, transform.position, 1f);
        /// <summary>During the wind-up it keeps turning to its target (otherwise it commits to where the target stood).</summary>
        public virtual bool Tracks(int move) => false;
        /// <summary>The wind-up is over: the blow lands, or the dash starts.</summary>
        public virtual void Strike(int move) { }
        /// <summary>Every frame of the attack. False: over.</summary>
        public virtual bool Attacking(int move, float time, float dt) => false;
        public virtual float RecoverSeconds(int move) => 1f;

        /// <summary>Scales a hit's damage (e.g. 0 on a closed shell).</summary>
        public virtual float DamageFactor(HitInfo hit, HitZone zone) => 1f;
        public virtual void OnHit(HitInfo hit, HitZone zone, float damage) { }
        /// <summary>A soft spot with health is gone.</summary>
        public virtual void OnWeakPointGone(WeakPoint w, int left) { }
        /// <summary>Half its health is gone.</summary>
        public virtual void OnEnraged() { }
    }
}
