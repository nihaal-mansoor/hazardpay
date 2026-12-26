using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The modelled Kiter and Bull Kiter (tools/blender/kiter_parts.py): one mesh per joint, hung on the rig. The numbers here are
    /// the ones the parts were made to, in metres for an animal 2.2 m tall; change them only together with the script.
    /// </summary>
    public static class KiterModel
    {
        public const float Tall = 2.2f;

        private static readonly string[] Parts =
        {
            "body", "beads", "neck", "neck_top", "head", "thigh_front", "thigh_back", "shin", "hoof", "bag", "stalk", "ribbon", "slack"
        };

        private static readonly Vector3 NeckAt = new Vector3(0f, 0.185f, 0.4f), TopAt = new Vector3(0f, 0.46f, 0.545f), HeadAt = new Vector3(0f, 0.85f, 0.652f);
        /// <summary>Neck, upper neck, head: how far each is tipped forward. Zero is the raised lookout.</summary>
        public static readonly Vector3 RestPose = new Vector3(14f, 8f, -22f), GrazePose = new Vector3(60f, 42f, -44f);

        private const float Thigh = 0.49f, Shin = 0.505f, Ankle = 0.075f;
        private static readonly Vector3 HipAt = new Vector3(0.125f, -0.1f, 0.29f), HoofAt = new Vector3(0.22f, 0f, 0.33f);
        private const float BullStance = 1.288f;

        private static readonly Vector3 BagAt = new Vector3(0f, 0.98f, -0.06f), BullBagAt = new Vector3(0.263f, 0.718f, -0.05f);
        private const float BagWide = 0.92f, BagReach = 0.51f, BullBagSize = 0.72f, BullBagLean = 13f;
        private static readonly Vector3 SlackAt = new Vector3(0f, 0.2f, 0f);

        // The cut runs along the beads on each flank.
        public const float SeamHalf = 0.36f, SeamDip = 0.045f;

        public static readonly Color Teal = new Color(0.306f, 0.522f, 0.502f), BullTeal = new Color(0.227f, 0.431f, 0.447f);
        public static readonly Color BagGold = new Color(0.88f, 0.63f, 0.25f), DullGold = new Color(0.72f, 0.5f, 0.22f);

        public static bool Ready(bool bull)
        {
            foreach (string p in Parts) if (!Models.Has(Name(bull, p))) return false;
            return true;
        }

        private static string Name(bool bull, string part) => (bull ? "bullkiter_" : "kiter_") + part;

        public static void Build(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look, bool bull)
        {
            float k = size.y / Tall;
            CreatureRig rig = model.Rig;
            // Variants shift the hide colour: the same shift goes over the whole model.
            Color own = bull ? BullTeal : Teal;
            Color tint = look.Gold ? Color.white : new Color(Shift(look.Main.r, own.r), Shift(look.Main.g, own.g), Shift(look.Main.b, own.b));
            Material hide = ModelHide.Living(tint);
            Transform Put(string part, Transform joint) => ModelHide.Attach(Name(bull, part), joint, k, hide, look.Gold);

            Put("body", body);
            Transform beads = Put("beads", body);
            Transform stalk = Put("stalk", body);

            Transform neck = Joint(body, "Neck", NeckAt * k, RestPose.x);
            Put("neck", neck);
            Transform top = Joint(neck, "NeckTop", (TopAt - NeckAt) * k, RestPose.y);
            Put("neck_top", top);
            Transform level = Joint(top, "HeadLevel", (HeadAt - TopAt) * k, RestPose.z);
            Transform head = Joint(level, "Head", Vector3.zero, 0f);
            Put("head", head);
            rig.Head = head;

            float stance = bull ? BullStance : 1f;
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Joint(body, "Hip", new Vector3(s * HipAt.x * stance, HipAt.y, f * HipAt.z) * k, 0f);
                CreatureRig.Leg leg = rig.AddModelLeg(hip, Thigh * k, Shin * k, Ankle * k, new Vector3(s * HoofAt.x * stance, 0f, f * HoofAt.z) * k,
                    new Vector3(s * 0.2f, 0.6f, f * 0.8f), s * f > 0 ? 0 : 1);
                Put(f > 0 ? "thigh_front" : "thigh_back", leg.Upper);
                Put("shin", leg.Lower);
                Put("hoof", leg.Foot);
            }
            rig.StepHeight = (bull ? 0.2f : 0.24f) * k;
            rig.StepDuration = bull ? 0.3f : 0.26f;
            rig.StepThreshold = 0.3f * k;
            rig.SwayAmount = 3f;

            var worn = root.gameObject.AddComponent<KiterParts>();
            worn.Scale = k;
            worn.Bull = bull;
            worn.Gold = look.Gold;
            worn.Hide = hide;
            worn.Body = body;
            worn.Stalk = stalk;
            worn.Beads = beads;
            for (int s = bull ? -1 : 0; s <= (bull ? 1 : 0); s += 2)
                worn.Ribbons.Add(ModelHide.Attach(Name(bull, "ribbon"), body, k * (bull ? BullBagSize : 1f), hide, look.Gold, BagAnchor(bull, s) * k));

            for (int s = bull ? -1 : 0; s <= (bull ? 1 : 0); s += 2)
                model.Weak.Add(new WeakSpec
                {
                    Position = BagMiddle(bull, s) * k, Diameter = BagWide * (bull ? BullBagSize : 1f) * k, Colour = BagGold, Always = true, Bladder = !bull
                });

            if (bull)
            {
                var b = root.gameObject.AddComponent<BullKiterBody>();
                b.Neck = neck;
                b.SweepPitch = 50f; // it carries its neck higher than the code-built one
            }
            else
            {
                var b = root.gameObject.AddComponent<KiterBody>();
                b.Neck = neck;
                b.NeckTop = top;
                b.HeadLevel = level;
                b.Rig = rig;
            }
        }

        private static float Shift(float now, float own) => Mathf.Clamp(now / own, 0.6f, 1.6f);

        private static Vector3 BagMiddle(bool bull, int side) => bull ? new Vector3(side * BullBagAt.x, BullBagAt.y, BullBagAt.z) : BagAt;
        private static Vector3 BagAnchor(bool bull, int side) => BagMiddle(bull, side) - BagTurn(side) * Vector3.up * BagReach * (bull ? BullBagSize : 1f);
        private static Quaternion BagTurn(int side) => Quaternion.Euler(0f, 0f, -side * BullBagLean);

        private static Transform Joint(Transform parent, string name, Vector3 at, float pitch)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            return t;
        }

        /// <summary>The balloon on a weak point: the point keeps its collider and its size, the model is what you see.</summary>
        internal static void DressBag(WeakPoint point, KiterParts worn)
        {
            float size = worn.Bull ? BullBagSize : 1f;
            Transform t = point.transform;
            int side = worn.Bull ? (t.localPosition.x > 0f ? 1 : -1) : 0;
            t.localRotation = BagTurn(side);
            Transform bag = ModelHide.Attach(Name(worn.Bull, "bag"), t, 1f / BagWide, worn.Hide, worn.Gold);
            if (bag == null) return;
            var gas = point.gameObject.AddComponent<GasBag>();
            gas.Model = bag.gameObject;
            gas.Home = t.localPosition;
            gas.Reach = t.localRotation * Vector3.up * BagReach * size * worn.Scale;
            gas.Wide = BagWide * size * worn.Scale;
        }

        /// <summary>Dead: the balloons are empty and hang from the back by their cords.</summary>
        internal static void HangSlack(KiterParts worn)
        {
            for (int s = worn.Bull ? -1 : 0; s <= (worn.Bull ? 1 : 0); s += 2)
            {
                Vector3 at = SlackAt + new Vector3(s * 0.08f, 0f, s * 0.05f);
                Transform t = ModelHide.Attach(Name(worn.Bull, "slack"), worn.Body, worn.Scale, ModelHide.Dead(worn.Hide), worn.Gold, at * worn.Scale);
                if (t != null) t.gameObject.AddComponent<SlackBag>().Side = s;
            }
        }
    }

    /// <summary>The loose things a modelled Kiter wears: balloons, ribbons in the wind, the beads along the cut.</summary>
    public class KiterParts : MonoBehaviour
    {
        public float Scale = 1f;
        public bool Bull, Gold;
        public Material Hide;
        public Transform Body, Stalk, Beads;
        public readonly System.Collections.Generic.List<Transform> Ribbons = new System.Collections.Generic.List<Transform>();

        private const float WindPull = 4f; // m/s of wind at full strength: running faster than this turns the ribbons backward
        private CreatureRig rig;

        private void Start()
        {
            rig = GetComponent<CreatureRig>();
            foreach (WeakPoint point in GetComponentsInChildren<WeakPoint>()) KiterModel.DressBag(point, this);
        }

        private void LateUpdate()
        {
            Vector3 pull = Wind.Dir * (Wind.Strength * WindPull) - (rig != null ? rig.Velocity : Vector3.zero);
            pull.y = 0f;
            if (pull.sqrMagnitude < 0.01f) pull = -transform.forward;
            for (int i = 0; i < Ribbons.Count; i++)
            {
                if (Ribbons[i] == null) continue;
                float t = Time.time * 2.3f + i * 1.9f + transform.position.x;
                Quaternion want = Quaternion.LookRotation(-pull, Vector3.up) * Quaternion.Euler(Mathf.Sin(t) * 9f, Mathf.Sin(t * 0.63f) * 16f, 0f);
                Ribbons[i].rotation = Quaternion.RotateTowards(Ribbons[i].rotation, want, 160f * Time.deltaTime);
            }
        }

        public void OnDeath()
        {
            enabled = false;
            foreach (Transform r in Ribbons) Remove(r);
            Ribbons.Clear();
            Remove(Stalk);
            KiterModel.HangSlack(this);
        }

        private static void Remove(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false); // gone this frame, so nothing measures or recolours it any more
            Destroy(t.gameObject);
        }
    }

    /// <summary>Keeps a swelling balloon's foot on its stalk. In a colourblind mode the plain marked weak point shows instead.</summary>
    public class GasBag : MonoBehaviour
    {
        public GameObject Model;
        public Vector3 Home, Reach;
        public float Wide = 1f;
        private Renderer plain;

        private void Awake() => plain = GetComponent<Renderer>();

        private void LateUpdate()
        {
            transform.localPosition = Home + Reach * (transform.localScale.y / Wide - 1f);
            bool marked = Settings.Colourblind != ColourblindMode.Off;
            if (plain != null) plain.enabled = marked;
            if (Model.activeSelf == marked) Model.SetActive(!marked);
        }
    }

    /// <summary>An empty balloon on a dead back: it hangs to whichever side is lower.</summary>
    public class SlackBag : MonoBehaviour
    {
        public int Side;
        private const float Hang = 105f, Lie = 24f, Speed = 220f;
        private float angle;

        private void LateUpdate()
        {
            Vector3 down = transform.parent.InverseTransformDirection(Vector3.down);
            float side = Mathf.Abs(down.x) > 0.15f ? Mathf.Sign(down.x) : Side != 0 ? Side : angle < 0f ? 1f : -1f;
            float reach = down.y < 0f ? Mathf.Lerp(Lie, Hang, -down.y) : Mathf.Lerp(Lie, 0f, down.y);
            angle = Mathf.MoveTowards(angle, -side * reach, Speed * Time.deltaTime);
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
