using UnityEngine;

namespace MyShooter.Audio
{
    /// <summary>
    /// Marks a collider's acoustic <see cref="SurfaceType"/> so footstep/impact audio can vary by what the
    /// player is standing on. Attach to any walkable collider (or a parent of one). Audio systems resolve
    /// the surface by walking up from the hit collider via <see cref="Resolve"/>; untagged geometry falls
    /// back to <see cref="SurfaceType.Concrete"/>, so tagging is optional and incremental.
    /// </summary>
    public class SurfaceTag : MonoBehaviour
    {
        [SerializeField] private SurfaceType _surface = SurfaceType.Concrete;

        /// <summary>The acoustic surface this object represents.</summary>
        public SurfaceType Surface => _surface;

        /// <summary>Sets the surface — for code-built geometry (e.g. the runtime arena) that adds this
        /// component at build time rather than authoring it in a scene.</summary>
        public void Configure(SurfaceType surface) => _surface = surface;

        /// <summary>
        /// Returns the <see cref="SurfaceType"/> for a hit collider — the nearest <see cref="SurfaceTag"/>
        /// at or above it, or <see cref="SurfaceType.Concrete"/> when none is present.
        /// </summary>
        public static SurfaceType Resolve(Collider collider)
        {
            if (collider == null)
                return SurfaceType.Concrete;
            var tag = collider.GetComponentInParent<SurfaceTag>();
            return tag != null ? tag.Surface : SurfaceType.Concrete;
        }
    }
}
