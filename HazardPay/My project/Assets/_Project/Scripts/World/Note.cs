using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A sheet of paper you can read: tap E and it comes up in front of you (UI/NoteReader). Tap E again, press Esc
    /// or walk away to put it down. Purely local: reading never needs the network.
    /// </summary>
    public class Note : Interactable
    {
        public Lore.Page Page;

        public override string TaskName => "Read";

        /// <summary>A sheet lying on a surface (localPos = the surface point), slightly askew.</summary>
        public static Note Build(Transform parent, Vector3 localPos, float yaw, Lore.Page page)
        {
            var root = new GameObject("Note").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            using (PropKit.Use(Surface.Clean))
            {
                PropKit.Block(root, new Vector3(0f, 0.0065f, 0f), new Vector3(0.21f, 0.003f, 0.297f), new Color(0.86f, 0.82f, 0.7f)); // 5 mm off the surface
                // Typed lines (dark strips) so it reads as a document from a distance.
                for (int i = 0; i < 7; i++)
                    PropKit.Block(root, new Vector3(-0.01f + (i % 3) * 0.004f, 0.0115f, 0.11f - i * 0.03f), new Vector3(i == 0 ? 0.1f : 0.16f - (i % 2) * 0.03f, 0.001f, 0.008f),
                        new Color(0.25f, 0.22f, 0.2f));
            }
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.03f, 0f);
            col.size = new Vector3(0.3f, 0.06f, 0.38f);
            var note = root.gameObject.AddComponent<Note>();
            note.Page = page;
            return note;
        }

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Note",
            Details = Page.Title,
            Action = NoteReader.Reading == this ? "E: Put down" : "E: Read",
            Allowed = true
        };

        public override bool Interact(PlayerRefs player)
        {
            if (NoteReader.Reading == this) NoteReader.Close();
            else NoteReader.Open(this);
            return true;
        }
    }
}
