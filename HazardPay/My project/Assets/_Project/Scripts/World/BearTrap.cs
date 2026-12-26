using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A set Bear Trap: a world item (Content.BearTrapSet) that lies where it was put. The host watches for the first creature to
    /// walk over it (not a flying one, not a boss) and holds it; the item's value says whether it is shut (1), which is what
    /// every machine shows. Contractors never set it off. Hold E to take it back.
    /// </summary>
    public class BearTrap : MonoBehaviour
    {
        public const float HoldFor = 10f, StalkerHoldFor = 2f, Damage = 15f, SnapNoise = 20f, SetSeconds = 0.8f;
        /// <summary>How near the middle of the jaws a creature's centre has to pass, on top of a share of its own girth.</summary>
        private const float Jaws = 0.4f;

        public static readonly List<BearTrap> All = new List<BearTrap>();

        private WorldItem item;
        private Transform left, right;
        private bool placed, shownShut;

        public bool Sprung => item != null && item.Value != 0;
        /// <summary>Who is in it (host), for tests.</summary>
        public Creature Caught { get; private set; }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Init(WorldItem owner)
        {
            item = owner;
            left = transform.Find("Trap/JawL");
            right = transform.Find("Trap/JawR");
        }

        /// <summary>The code-built placeholder: a base ring, a pressure plate and two toothed jaws that lie flat or stand up.</summary>
        public static Transform BuildModel(Transform parent)
        {
            using var surface = PropKit.Use(Surface.Metal);
            var root = new GameObject("Trap").transform;
            root.SetParent(parent, false);
            var iron = new Color(0.28f, 0.27f, 0.26f);
            var rust = new Color(0.56f, 0.23f, 0.15f);
            var mustard = new Color(0.79f, 0.59f, 0.18f);
            PropKit.Block(root, new Vector3(0f, 0.02f, 0f), new Vector3(0.08f, 0.03f, 0.62f), iron);
            PropKit.Piece(root, LowPoly.Prism(8), new Vector3(0f, 0.045f, 0f), new Vector3(0.24f, 0.03f, 0.24f), mustard);
            for (int side = -1; side <= 1; side += 2)
            {
                var jaw = new GameObject(side < 0 ? "JawL" : "JawR").transform;
                jaw.SetParent(root, false);
                jaw.localPosition = new Vector3(0f, 0.055f, 0f);
                PropKit.Block(jaw, new Vector3(side * 0.3f, 0f, 0f), new Vector3(0.04f, 0.035f, 0.52f), rust);
                for (int end = -1; end <= 1; end += 2)
                    PropKit.Block(jaw, new Vector3(side * 0.15f, 0f, end * 0.27f), new Vector3(0.3f, 0.03f, 0.04f), rust);
                for (int i = -2; i <= 2; i++)
                    PropKit.Block(jaw, new Vector3(side * 0.3f, 0.055f, i * 0.1f + side * 0.025f), new Vector3(0.025f, 0.09f, 0.025f), iron);
            }
            return root;
        }

        private void Show(bool shut)
        {
            shownShut = shut;
            if (left != null) left.localRotation = Quaternion.Euler(0f, 0f, shut ? -78f : 0f);
            if (right != null) right.localRotation = Quaternion.Euler(0f, 0f, shut ? 78f : 0f);
        }

        /// <summary>It stays where it was set: flat on the ground, and nothing bumps into it.</summary>
        private void Settle()
        {
            placed = true;
            var body = GetComponent<Rigidbody>();
            var box = GetComponent<BoxCollider>();
            if (body != null)
            {
                bool host = !body.isKinematic;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                if (host)
                    foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up * 0.6f, Vector3.down, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider == box || hit.collider.GetComponentInParent<Creature>() != null || hit.collider.GetComponentInParent<WorldItem>() != null) continue;
                        if (hit.point.y > transform.position.y - 1.5f && hit.point.y < transform.position.y + 0.5f)
                        {
                            transform.position = hit.point;
                            body.position = hit.point;
                        }
                        break;
                    }
            }
            if (box != null)
            {
                box.isTrigger = true;
                if (!Interactable.ExtraColliders.Contains(box)) Interactable.ExtraColliders.Add(box);
            }
        }

        private void OnDestroy()
        {
            if (TryGetComponent(out BoxCollider box)) Interactable.ExtraColliders.Remove(box);
        }

        private void FixedUpdate()
        {
            if (item == null) return;
            if (!placed) Settle();
            if (Sprung != shownShut) Show(Sprung);
            if (Sprung || Networking.Net.IsClientOnly) return;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || !c.CanBeTrapped) continue;
                Vector3 d = c.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 1.2f) continue;
                d.y = 0f;
                if (d.magnitude > Jaws + c.BodyRadius * 0.5f) continue;
                Snap(c);
                return;
            }
        }

        /// <summary>Host: it shuts on this one.</summary>
        private void Snap(Creature c)
        {
            Caught = c;
            item.Value = 1;
            if (TryGetComponent(out Networking.NetItem link) && link.IsSpawned) link.Value.Value = 1;
            Show(true);
            Sfx.PlayAt(Sfx.Crack, transform.position, 1f);
            Sfx.PlayAt(Sfx.Armor, transform.position, 1f);
            Noise.Make(transform.position, SnapNoise);
            c.Trap(c.Data.role == CreatureRole.Stalker ? StalkerHoldFor : HoldFor, Damage);
        }
    }
}
