using UnityEngine;

namespace MyShooter.Core
{
    /// <summary>
    /// The operator appearance catalog: a fixed set of named colour schemes applied to the shared Soldier
    /// rig (which ships textureless, so a body tint IS the skin until authored textures land). Foundation
    /// -level so both the menu (live hero preview) and the player's in-game third-person model apply the
    /// same selection, persisted via <see cref="GameSettings.OperatorSkin"/>.
    /// </summary>
    public static class OperatorSkins
    {
        /// <summary>One selectable appearance: a display name plus the body tint.</summary>
        public readonly struct Skin
        {
            public readonly string Name;
            public readonly Color Body;
            public Skin(string name, Color body) { Name = name; Body = body; }
        }

        /// <summary>Every selectable skin. Index 0 is the default (matches the old hardcoded tactical tint).</summary>
        public static readonly Skin[] All =
        {
            new("TACTICAL", new Color(0.18f, 0.21f, 0.16f, 1f)), // olive drab (the original default)
            new("SHADOW",   new Color(0.09f, 0.09f, 0.11f, 1f)), // near-black night ops
            new("DESERT",   new Color(0.45f, 0.38f, 0.26f, 1f)), // tan
            new("ARCTIC",   new Color(0.78f, 0.80f, 0.83f, 1f)), // winter pale
            new("CRIMSON",  new Color(0.38f, 0.10f, 0.10f, 1f)), // deep red
            new("COBALT",   new Color(0.12f, 0.18f, 0.36f, 1f)), // navy blue
        };

        public static int ClampIndex(int index) => Mathf.Clamp(index, 0, All.Length - 1);

        /// <summary>
        /// Tints every skinned (body) renderer under <paramref name="root"/> with the chosen skin.
        /// Skinned-only on purpose: mounted weapon models are static meshes and keep their own look.
        /// Uses material instances so the shared assets are never mutated.
        /// </summary>
        public static void ApplyTo(GameObject root, int skinIndex)
        {
            if (root == null) return;
            Color body = All[ClampIndex(skinIndex)].Body;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = smr.materials; // instances
                foreach (var mat in mats)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", body); // URP/Lit
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", body);          // legacy
                    mat.color = body;
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
                }
                smr.materials = mats;
            }
        }
    }
}
