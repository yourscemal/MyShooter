using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A weapon attachment on the ground. Spawned in code via <see cref="Spawn"/>; the player-side looter
    /// fits it to the active weapon's matching slot on interact. Passive data+visual holder.
    /// </summary>
    public class AttachmentPickup : MonoBehaviour
    {
        public WeaponAttachment Attachment { get; private set; }

        public static AttachmentPickup Spawn(WeaponAttachment attachment, Vector3 position)
        {
            if (attachment == null) return null;
            var go = new GameObject("Attachment_" + attachment.DisplayName);
            go.transform.position = position + Vector3.up * 0.4f;

            var pickup = go.AddComponent<AttachmentPickup>();
            pickup.Attachment = attachment;

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.2f, 1.2f, 1.2f);

            Color col = RarityPalette.Of(attachment.Rarity);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            if (body.TryGetComponent(out Collider c)) Destroy(c);
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = new Vector3(0.4f, 0.16f, 0.26f);
            var mr = body.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.range = 2.4f;
            light.intensity = 1f;
            return pickup;
        }

        private void Update() => transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
    }
}
