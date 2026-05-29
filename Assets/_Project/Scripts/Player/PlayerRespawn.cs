using System.Collections;
using MyShooter.Combat;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// Respawns the player at its starting transform a short time after death. Listens to the player's
    /// <see cref="Health"/> (which enemy bots damage through <see cref="IDamageable"/>). The
    /// <see cref="CharacterController"/> is toggled off while teleporting so it doesn't fight the move.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerRespawn : MonoBehaviour
    {
        [SerializeField] private float _respawnDelay = 2f;

        private Health _health;
        private CharacterController _controller;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _controller = GetComponent<CharacterController>();
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        private void OnEnable() => _health.Died += OnDied;
        private void OnDisable() => _health.Died -= OnDied;

        private void OnDied(DamageInfo _) => StartCoroutine(RespawnRoutine());

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(_respawnDelay);
            _controller.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _controller.enabled = true;
            _health.ResetHealth();
        }
    }
}
