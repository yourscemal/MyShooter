using UnityEngine;

namespace MyShooter.UI
{
    /// <summary>
    /// Builds the shared gameplay overlay (pause menu, minimap, full map, drop HUD, combat feed, downed HUD)
    /// once a player exists in the freshly-loaded scene. Spawned by <see cref="PauseMenu.Bootstrap"/> on every
    /// scene load; it then <b>waits</b> for a <c>Player</c>-tagged object before attaching the overlay
    /// components, and gives up (front-end scenes) after a short timeout.
    ///
    /// <para>This replaces a one-shot check at <c>sceneLoaded</c>, which missed modes where the player
    /// activates a few frames late — battle royale spawns the player into a skydive, so it isn't found on the
    /// very first frame and the overlay never appeared.</para>
    /// </summary>
    public class GameplayOverlaySpawner : MonoBehaviour
    {
        [SerializeField] private float _timeout = 4f;
        private float _elapsed;

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;

            if (GameObject.FindGameObjectWithTag("Player") != null)
            {
                Build();
                return;
            }

            if (_elapsed >= _timeout)
                Destroy(gameObject); // no player turned up — this is a front-end / non-gameplay scene
        }

        private void Build()
        {
            gameObject.name = "GameplayOverlay";
            gameObject.AddComponent<PauseMenu>();
            gameObject.AddComponent<Minimap>();
            gameObject.AddComponent<DropHud>();
            gameObject.AddComponent<FullMap>();
            gameObject.AddComponent<CombatFeedHUD>();
            gameObject.AddComponent<DownedHud>();
            gameObject.AddComponent<PingHud>();
            gameObject.AddComponent<ScoreboardHud>();
            gameObject.AddComponent<ScorestreakHud>();
            Destroy(this); // our job is done; the overlay components live on
        }
    }
}
