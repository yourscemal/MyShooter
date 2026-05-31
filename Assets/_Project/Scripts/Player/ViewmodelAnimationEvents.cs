using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Receiver for the animation events baked into the imported viewmodel clips (INFIMA Low Poly Shooter
    /// Pack). Those clips raise events such as <c>OnEjectCasing</c> and <c>OnAnimationEndedReload</c> via
    /// <see cref="GameObject.SendMessage(string)"/>; with the pack's own handler stripped out, Unity would
    /// log "has no receiver" warnings every time one fires. This component lives on the arms object and
    /// absorbs them. The methods are intentionally empty hooks — wire shell-casing VFX, bolt sounds, or
    /// reload SFX here later (routing through our own <c>ProceduralSfx</c>/<c>PlayerAudio</c>) rather than
    /// reviving the pack's audio service.
    /// </summary>
    public class ViewmodelAnimationEvents : MonoBehaviour
    {
        public void OnEjectCasing() { }
        public void OnSlideBack() { }
        public void OnAmmunitionFill() { }
        public void OnAnimationEndedReload() { }
        public void OnAnimationEndedInspect() { }
        public void OnAnimationEndedHolster() { }
    }
}
