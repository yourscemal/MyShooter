using System;
using System.Collections;
using System.Collections.Generic;
using MyShooter.Combat;
using MyShooter.GameInput;
using MyShooter.Weapons;
using UnityEngine;

namespace MyShooter.Player
{
    /// <summary>
    /// The player's carried healing/armour items. Picked up by the looter, used on the Use input (H): a short
    /// channel restores health (when hurt) or armour, then decrements the stack. Auto-resolves its
    /// <see cref="Health"/> and shared <see cref="InputReader"/>; runtime-added by <see cref="PlayerLooter"/>
    /// so no per-scene wiring is needed. The HUD reads <see cref="HealCount"/> / <see cref="ArmorCount"/>.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        private Health _health;
        private InputReader _input;
        private readonly Dictionary<ConsumableConfig, int> _items = new();
        private bool _channeling;

        /// <summary>Raised when stacks change (HUD refresh).</summary>
        public event Action Changed;
        /// <summary>Raised at the start (true) and end (false) of a use channel, with normalized progress via <see cref="UseProgress"/>.</summary>
        public event Action<bool> UsingChanged;

        public float UseProgress { get; private set; }
        public int HealCount => TotalOf(ConsumableType.Heal);
        public int ArmorCount => TotalOf(ConsumableType.Armor);

        private void Awake()
        {
            _health = GetComponent<Health>();
            var loadout = GetComponent<PlayerLoadout>();
            if (loadout != null) _input = loadout.Input;
        }

        private void OnEnable() { if (_input != null) _input.UsePerformed += OnUse; }
        private void OnDisable() { if (_input != null) _input.UsePerformed -= OnUse; }

        /// <summary>Adds <paramref name="count"/> of a consumable to the inventory.</summary>
        public void Add(ConsumableConfig config, int count)
        {
            if (config == null || count <= 0) return;
            _items[config] = Count(config) + count;
            Changed?.Invoke();
        }

        public int Count(ConsumableConfig config) => _items.TryGetValue(config, out int n) ? n : 0;

        public int TotalOf(ConsumableType type)
        {
            int sum = 0;
            foreach (var kv in _items)
                if (kv.Key != null && kv.Key.Type == type) sum += kv.Value;
            return sum;
        }

        private void OnUse()
        {
            if (_channeling || _health == null) return;
            ConsumableConfig pick = PickUseful();
            if (pick != null) StartCoroutine(UseRoutine(pick));
        }

        /// <summary>Heal when hurt, else top up armour — only if it would actually do something.</summary>
        private ConsumableConfig PickUseful()
        {
            if (_health.Current < _health.Max)
            {
                ConsumableConfig heal = FirstOfType(ConsumableType.Heal);
                if (heal != null) return heal;
            }
            if (_health.Armor < _health.MaxArmor)
                return FirstOfType(ConsumableType.Armor);
            return null;
        }

        private ConsumableConfig FirstOfType(ConsumableType type)
        {
            ConsumableConfig best = null;
            foreach (var kv in _items)
            {
                if (kv.Value <= 0 || kv.Key == null || kv.Key.Type != type) continue;
                if (best == null || kv.Key.Amount < best.Amount) best = kv.Key; // smallest first (don't waste a med-kit)
            }
            return best;
        }

        private IEnumerator UseRoutine(ConsumableConfig config)
        {
            _channeling = true;
            UseProgress = 0f;
            UsingChanged?.Invoke(true);

            float t = 0f;
            float dur = Mathf.Max(0.01f, config.UseSeconds);
            while (t < dur)
            {
                t += Time.deltaTime;
                UseProgress = Mathf.Clamp01(t / dur);
                yield return null;
            }

            if (config.Type == ConsumableType.Heal) _health.Heal(config.Amount);
            else _health.AddArmor(config.Amount);

            int left = Count(config) - 1;
            if (left <= 0) _items.Remove(config); else _items[config] = left;

            _channeling = false;
            UsingChanged?.Invoke(false);
            Changed?.Invoke();
        }
    }
}
