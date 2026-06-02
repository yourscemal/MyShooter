using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A healing/armour item on the ground. Spawned in code via <see cref="Spawn"/>; read by the player-side
    /// looter, which adds it to the player's inventory on interact. Passive data+visual holder.
    /// </summary>
    public class ConsumablePickup : MonoBehaviour
    {
        public ConsumableConfig Config { get; private set; }

        public static ConsumablePickup Spawn(ConsumableConfig config, Vector3 position)
        {
            if (config == null) return null;
            var go = new GameObject("Consumable_" + config.DisplayName);
            go.transform.position = position + Vector3.up * 0.4f;

            var pickup = go.AddComponent<ConsumablePickup>();
            pickup.Config = config;

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.3f, 1.3f, 1.3f);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Body";
            if (box.TryGetComponent(out Collider c)) Destroy(c);
            box.transform.SetParent(go.transform, false);
            box.transform.localScale = new Vector3(0.34f, 0.34f, 0.34f);
            var mr = box.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", config.Color);
            mr.sharedMaterial = mat;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = config.Color;
            light.range = 2.6f;
            light.intensity = 1.1f;
            return pickup;
        }

        private void Update() => transform.Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);
    }
}
