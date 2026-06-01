using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// An ammo box on the ground that refills the player's reserve ammo on contact. Spawned in code via
    /// <see cref="Spawn"/>. Passive data+visual holder, read by the player-side <c>PlayerLooter</c>, so the
    /// Weapons assembly needs no reference to the player.
    /// </summary>
    public class AmmoPickup : MonoBehaviour
    {
        public int Amount { get; private set; } = 60;

        public static AmmoPickup Spawn(int amount, Vector3 position)
        {
            var go = new GameObject("AmmoPickup");
            go.transform.position = position + Vector3.up * 0.4f;

            var pickup = go.AddComponent<AmmoPickup>();
            pickup.Amount = amount;

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.4f, 1.4f, 1.4f);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "AmmoBox";
            if (box.TryGetComponent(out Collider c)) Destroy(c);
            box.transform.SetParent(go.transform, false);
            box.transform.localScale = new Vector3(0.5f, 0.32f, 0.34f);
            var mr = box.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.45f, 0.38f, 0.18f, 1f));
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.95f, 0.6f);
            light.range = 2.8f;
            light.intensity = 1f;
            return pickup;
        }

        private void Update()
        {
            transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
        }
    }
}
