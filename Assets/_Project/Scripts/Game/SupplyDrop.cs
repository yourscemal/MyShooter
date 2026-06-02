using MyShooter.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyShooter.Game
{
    /// <summary>
    /// An airdropped supply crate: descends from the sky under a parachute (reusing
    /// <see cref="ParachuteDescent"/>) with a glowing beacon, and on landing scatters high-tier loot (a
    /// weapon + consumables) as ground pickups. Built from primitives, no prefab.
    /// </summary>
    public static class SupplyDrop
    {
        public static void Spawn(Vector3 groundPoint, WeaponConfig weapon, ConsumableConfig[] consumables)
        {
            GameObject crate = BuildCrate();
            crate.transform.position = groundPoint + Vector3.up * Random.Range(180f, 240f);

            ParachuteDescent.Begin(crate, groundPoint, 16f, () =>
            {
                if (weapon != null) WeaponPickup.Spawn(weapon, groundPoint + Vector3.forward * 0.9f);
                if (consumables != null)
                    for (int i = 0; i < consumables.Length; i++)
                        if (consumables[i] != null)
                            ConsumablePickup.Spawn(consumables[i], groundPoint + new Vector3((i + 1) * 0.8f, 0f, -0.9f));
                if (crate != null) Object.Destroy(crate, 10f); // linger as a marker, then clean up
            });
        }

        private static GameObject BuildCrate()
        {
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "SupplyDrop";
            if (crate.TryGetComponent(out Collider c)) Object.Destroy(c);
            crate.transform.localScale = new Vector3(1.4f, 1.2f, 1.4f);

            var mr = crate.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.9f, 0.6f, 0.15f));
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.1f) * 1.5f);
            }
            mr.sharedMaterial = mat;

            var light = crate.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.2f);
            light.range = 9f;
            light.intensity = 2.6f;
            return crate;
        }
    }
}
