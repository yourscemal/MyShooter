using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.GameInput;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// After the player is eliminated, takes over the camera and orbits a living combatant so the match can
    /// be spectated until it resolves. Fire cycles to the next target. Disables the FPS controller, weapons,
    /// the first-person viewmodel and the collider for the duration. Runtime-added by the match manager.
    /// </summary>
    public class SpectateController : MonoBehaviour
    {
        private Transform _camT;
        private FirstPersonController _fpc;
        private InputReader _input;
        private Combatant _target;
        private bool _active;
        private bool _firePrev;
        private float _orbit;

        public bool IsSpectating => _active;
        public Combatant Target => _target;

        public void Begin()
        {
            _fpc = GetComponent<FirstPersonController>();
            var loadout = GetComponent<PlayerLoadout>();
            _input = loadout != null ? loadout.Input : null;
            _camT = _fpc != null && _fpc.ViewCamera != null
                ? _fpc.ViewCamera.transform
                : GetComponentInChildren<Camera>()?.transform;

            if (_fpc != null) _fpc.enabled = false;
            var weapons = GetComponent<PlayerWeapons>(); if (weapons != null) weapons.enabled = false;
            var cc = GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            var vm = GetComponentInChildren<FpViewmodel>(); if (vm != null) vm.enabled = false;

            // Disabling the FPS controller above ran its OnDisable, which calls _input.Disable() — that kills
            // the whole input map, so Escape (pause/quit) and Fire (cycle spectate target) stop responding.
            // Re-enable it so the eliminated player can still open the menu and switch who they're watching.
            if (_input != null) _input.Enable();

            _active = true;
            PickNext();
        }

        private void LateUpdate()
        {
            if (!_active || _camT == null) return;

            bool fire = _input != null && _input.FireHeld;
            if (fire && !_firePrev) PickNext();
            _firePrev = fire;

            if (_target == null || !_target.IsAlive) PickNext();
            if (_target == null) return;

            _orbit += Time.deltaTime * 8f;
            Vector3 focus = _target.transform.position + Vector3.up * 1.5f;
            Vector3 offset = Quaternion.Euler(18f, _orbit, 0f) * new Vector3(0f, 0f, -7f);
            _camT.position = focus + offset;
            _camT.rotation = Quaternion.LookRotation(focus - _camT.position);
        }

        private void PickNext()
        {
            IReadOnlyList<Combatant> all = Combatant.All;
            if (all.Count == 0) { _target = null; return; }
            int start = _target != null ? IndexOf(all, _target) : -1;
            for (int k = 1; k <= all.Count; k++)
            {
                Combatant c = all[(start + k % all.Count + all.Count) % all.Count];
                if (c != null && c.IsAlive && c.transform != transform) { _target = c; return; }
            }
            _target = null;
        }

        private static int IndexOf(IReadOnlyList<Combatant> list, Combatant c)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == c) return i;
            return -1;
        }
    }
}
