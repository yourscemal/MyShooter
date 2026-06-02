using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Weapons
{
    /// <summary>
    /// A weapon lying on the ground that the player can walk over to pick up. Holds the
    /// <see cref="WeaponConfig"/> it grants and shows a slowly spinning, bobbing model. Spawned in code via
    /// <see cref="Spawn"/> (scattered by the battle-royale manager, or dropped when a player swaps weapons).
    /// A short arm delay stops a just-dropped weapon being instantly re-collected. The player-side
    /// <c>PlayerLooter</c> reads <see cref="Config"/> on contact — this stays a passive data+visual holder
    /// so the Weapons assembly needs no reference to the player.
    /// </summary>
    public class WeaponPickup : MonoBehaviour
    {
        public WeaponConfig Config { get; private set; }

        private float _armedTime;
        private float _bobPhase;

        /// <summary>True once the arm delay has elapsed (prevents instant re-pickup of a dropped weapon).</summary>
        public bool CanPickup => Time.time >= _armedTime;

        public static WeaponPickup Spawn(WeaponConfig config, Vector3 position, float armDelay = 0f)
        {
            if (config == null) return null;
            var go = new GameObject("Pickup_" + config.DisplayName);
            go.transform.position = position + Vector3.up * 0.6f;

            var pickup = go.AddComponent<WeaponPickup>();
            pickup.Config = config;
            pickup._armedTime = Time.time + armDelay;
            pickup._bobPhase = Random.value * 6.283f;

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.6f, 1.6f, 1.6f);

            if (config.Model != null)
            {
                var model = Instantiate(config.Model, go.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localScale = Vector3.one * config.ModelScale;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Glow tinted by rarity so loot quality reads at a glance.
            Color glow = RarityPalette.Of(config.Rarity);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = glow;
            light.range = 3.5f;
            light.intensity = 1.4f + (int)config.Rarity * 0.5f; // brighter for higher tiers
            return pickup;
        }

        private void Update()
        {
            transform.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
        }
    }
}
