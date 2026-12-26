using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// PLACEHOLDER body for the Stalker: 2.6 m tall and thin, arms to the ground, dark violet-black, two small coral eyes. It
    /// creeps on all fours and stands up to be seen, to pin and to shoot. The eyes are shut unless it wants to be noticed.
    /// Reads only what the host publishes (Creature.StalkerNet), so every machine shows the same.
    /// </summary>
    public class StalkerBody : MonoBehaviour
    {
        private Creature creature;
        private CreatureRig rig;
        private CreatureRig.Leg armL, armR;
        private Transform hand;
        private Renderer[] eyes;
        private int shownGun = -1;
        private GameObject gun;

        public bool EyesOpen => eyes != null && eyes[0].enabled;
        public bool ShowsGun => gun != null;

        public static void Build(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / 2.6f;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;
            CreatureRig rig = model.Rig;
            Mesh blob = LowPoly.Blob(8, 5), limb = LowPoly.Limb(5, 0.55f), knob = LowPoly.Blob(6, 3);

            // A long narrow trunk, hollow at the waist, shoulder blades standing out; a thin neck and a long, low skull.
            PropKit.Piece(body, blob, V(0f, -0.18f, -0.02f), V(0.27f, 0.32f, 0.24f), look.Dark);
            PropKit.Piece(body, limb, V(0f, -0.15f, -0.02f), V(0.17f, 0.45f, 0.15f), look.Main);
            PropKit.Piece(body, blob, V(0f, 0.5f, 0f), V(0.4f, 0.72f, 0.3f), look.Main);
            for (int s = -1; s <= 1; s += 2)
                PropKit.Piece(body, knob, V(s * 0.13f, 0.72f, -0.13f), V(0.16f, 0.3f, 0.1f), look.Second, new Vector3(0f, 0f, s * 14f));
            float[] back = { -0.1f, -0.13f, -0.11f, -0.055f, -0.055f }; // follows the trunk, so no spine floats
            for (int i = 0; i < 5; i++)
                PropKit.Piece(body, limb, V(0f, 0.72f - i * 0.2f, back[i]), V(0.04f, 0.09f, 0.06f), look.Dark, new Vector3(-55f, 0f, 0f));
            PropKit.Piece(body, limb, V(0f, 0.8f, 0.02f), V(0.12f, 0.3f, 0.12f), look.Main, new Vector3(22f, 0f, 0f));

            var head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = V(0f, 1.09f, 0.14f);
            PropKit.Piece(head, blob, V(0f, 0.02f, 0.06f), V(0.2f, 0.22f, 0.38f), look.Main);
            PropKit.Piece(head, knob, V(0f, -0.06f, 0.16f), V(0.12f, 0.1f, 0.24f), look.Dark);
            rig.Head = head;
            Material shine = CreatureModels.EyeMaterial(look.Eye);
            var eyes = new Renderer[2];
            for (int s = 0; s < 2; s++)
            {
                eyes[s] = PropKit.Piece(head, knob, V(s == 0 ? -0.048f : 0.048f, 0.055f, 0.19f), Vector3.one * 0.042f * k, look.Eye).GetComponent<Renderer>();
                eyes[s].sharedMaterial = shine;
            }

            var self = root.gameObject.AddComponent<StalkerBody>();
            self.rig = rig;
            self.eyes = eyes;
            for (int s = -1; s <= 1; s += 2)
            {
                Transform hip = new GameObject("Hip").transform;
                hip.SetParent(body, false);
                hip.localPosition = V(s * 0.11f, -0.22f, 0f);
                rig.AddLeg(hip, 0.6f * k, 0.66f * k, 0.085f * k, look.Limb, V(s * 0.2f, 0f, -0.12f), new Vector3(s * 0.15f, 0.3f, 1f),
                    s > 0 ? 0 : 1, false, knob, V(0.12f, 0.06f, 0.3f));

                PropKit.Piece(body, knob, V(s * 0.17f, 0.74f, 0.01f), V(0.2f, 0.15f, 0.16f), look.Main); // joins the arm to the trunk
                Transform shoulder = new GameObject("Shoulder").transform;
                shoulder.SetParent(body, false);
                shoulder.localPosition = V(s * 0.2f, 0.76f, 0.02f);
                CreatureRig.Leg arm = rig.AddLeg(shoulder, 0.78f * k, 0.86f * k, 0.065f * k, look.Limb, V(s * 0.36f, 0f, 0.95f), new Vector3(s * 0.7f, 0.5f, -0.6f),
                    s > 0 ? 1 : 0, false, knob, V(0.11f, 0.05f, 0.24f));
                for (int f = -1; f <= 1; f++) // three long fingers
                    PropKit.Piece(arm.Foot, limb, V(f * 0.035f, 0f, 0.08f), V(0.025f, 0.2f, 0.025f), look.Dark, new Vector3(80f, f * 16f, 0f));
                if (s < 0) self.armL = arm;
                else { self.armR = arm; self.hand = arm.Foot; }
            }
            // A long, loping stride.
            rig.StepHeight = 0.26f * k;
            rig.StepDuration = 0.2f;
            rig.StepThreshold = 0.6f * k;
            rig.SwayAmount = 5f;
        }

        private void Start() => creature = GetComponent<Creature>();

        private void Update()
        {
            if (creature == null) return;
            StalkerLook look = StalkerLook.Unpack(creature.StalkerNet);
            bool dead = creature.IsDead;
            bool open = look.EyesOpen && !dead;
            foreach (Renderer e in eyes) if (e != null && e.enabled != open) e.enabled = open;

            if (dead || !look.Tall) armL.Hold = armR.Hold = null; // on all fours
            else if (look.Phase == StalkerPhase.Pin)
            {
                armL.Hold = new Vector3(-0.24f, 1.35f, 0.85f);
                armR.Hold = new Vector3(0.24f, 1.35f, 0.85f);
            }
            else if (look.Phase == StalkerPhase.Aim)
            {
                armR.Hold = new Vector3(0.14f, 1.72f, 0.95f);
                armL.Hold = new Vector3(0.02f, 1.62f, 1.05f);
            }
            else
            {
                armL.Hold = new Vector3(-0.36f, 0.62f, 0.2f);
                armR.Hold = new Vector3(0.36f, 0.62f, 0.2f);
            }

            int want = dead ? -1 : look.GunItem;
            if (want != shownGun) ShowGun(want);
            // The feet the rig places have no roll of their own: the gun points where it faces.
            if (gun != null) gun.transform.rotation = Quaternion.LookRotation(look.Phase == StalkerPhase.Aim ? transform.forward : transform.forward + Vector3.down * 0.7f);
        }

        private void ShowGun(int item)
        {
            shownGun = item;
            if (gun != null) Destroy(gun);
            gun = null;
            ItemData data = item >= 0 ? Content.ItemById(item) : null;
            if (data == null || hand == null) return;
            gun = new GameObject("StolenGun");
            gun.transform.SetParent(hand, false);
            gun.transform.localPosition = new Vector3(0f, 0.03f, 0.1f);
            if (data.weapon == Content.Smg)
            {
                GunModels.BuildSmg(gun.transform).localPosition = new Vector3(0f, 0f, 0.14f);
                return;
            }
            if (data.weapon == Content.Sniper || data.weapon == Content.Rifle)
            {
                Transform longGun = data.weapon == Content.Sniper ? GunModels.BuildSniper(gun.transform) : GunModels.BuildRifle(gun.transform);
                longGun.localPosition = new Vector3(0f, 0f, 0.14f);
                return;
            }
            string slug = ItemModels.SlugFor(data);
            if (slug != null && Models.Attach(slug, gun.transform, Vector3.zero, Vector3.zero) != null) return;
            PropKit.Block(gun.transform, new Vector3(0f, 0.02f, 0.18f), new Vector3(0.06f, 0.08f, 0.5f), data.colour);
            foreach (Collider c in gun.GetComponentsInChildren<Collider>()) Destroy(c);
        }
    }
}
