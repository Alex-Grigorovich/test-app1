using System;
using System.Collections.Generic;
using UnityEngine;

namespace TestApp2.Inventory
{
    [Serializable]
    public struct SlotEntry
    {
        public ItemKind Kind;
        public int Count;

        public bool IsEmpty => Kind == ItemKind.None || Count <= 0;
    }

    public class InventoryModel
    {
        public const int SlotCount = 30;
        public const int DefaultUnlockedSlots = 15;

        private readonly SlotEntry[] _slots = new SlotEntry[SlotCount];
        private readonly bool[] _unlocked = new bool[SlotCount];

        public int Coins { get; private set; }

        public event Action Changed;

        public InventoryModel()
        {
            for (int i = 0; i < DefaultUnlockedSlots; i++)
                _unlocked[i] = true;
        }

        public bool IsUnlocked(int index) => index >= 0 && index < SlotCount && _unlocked[index];

        public SlotEntry GetSlot(int index) => _slots[index];

        public void SetCoins(int value)
        {
            Coins = Mathf.Max(0, value);
            Changed?.Invoke();
        }

        public void AddCoins(int amount)
        {
            Coins += amount;
            Changed?.Invoke();
        }

        public bool TryUnlockSlot(int index, int price, out string error)
        {
            error = null;
            if (index < 0 || index >= SlotCount)
            {
                error = "Неверный индекс слота.";
                return false;
            }

            if (_unlocked[index])
            {
                error = "Слот уже разблокирован.";
                return false;
            }

            if (Coins < price)
            {
                error = $"Недостаточно монет для разблокировки (нужно {price}, есть {Coins}).";
                return false;
            }

            Coins -= price;
            _unlocked[index] = true;
            Changed?.Invoke();
            return true;
        }

        public float TotalWeight()
        {
            float w = 0f;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i] || _slots[i].IsEmpty) continue;
                w += ItemCatalog.WeightPerUnit(_slots[i].Kind) * _slots[i].Count;
            }

            return w;
        }

        public bool TryShoot(out string log, out string error)
        {
            log = null;
            error = null;
            var ammoTypes = new[] { ItemKind.PistolAmmo, ItemKind.RifleAmmo };
            if (UnityEngine.Random.value < 0.5f)
                (ammoTypes[0], ammoTypes[1]) = (ammoTypes[1], ammoTypes[0]);

            foreach (var ammo in ammoTypes)
            {
                if (GetTotalAmmo(ammo) <= 0) continue;
                var weapon = FindRandomWeaponUsing(ammo);
                if (weapon == ItemKind.None) continue;
                if (!ConsumeOneAmmo(ammo, out int slotAmmo))
                {
                    error = "Не удалось потратить патрон.";
                    return false;
                }

                int wSlot = FindFirstSlotWith(weapon);
                int dmg = ItemCatalog.WeaponDamage(weapon);
                log =
                    $"Выстрел: оружие «{ItemCatalog.GetDisplayName(weapon)}» (слот {wSlot}), патроны «{ItemCatalog.GetDisplayName(ammo)}» (стек слот {slotAmmo}), урон {dmg}.";
                Changed?.Invoke();
                return true;
            }

            error =
                "Выстрел невозможен: нет пары «оружие + соответствующие патроны» в инвентаре.";
            return false;
        }

        private int GetTotalAmmo(ItemKind ammo)
        {
            int n = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i]) continue;
                if (_slots[i].Kind == ammo)
                    n += _slots[i].Count;
            }

            return n;
        }

        private ItemKind FindRandomWeaponUsing(ItemKind ammo)
        {
            var list = new List<ItemKind>();
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i] || _slots[i].IsEmpty) continue;
                if (ItemCatalog.Category(_slots[i].Kind) != ItemCategory.Weapon) continue;
                if (ItemCatalog.WeaponAmmoType(_slots[i].Kind) != ammo) continue;
                list.Add(_slots[i].Kind);
            }

            if (list.Count == 0) return ItemKind.None;
            return list[UnityEngine.Random.Range(0, list.Count)];
        }

        private bool ConsumeOneAmmo(ItemKind ammo, out int slotIndex)
        {
            slotIndex = -1;
            var candidates = new List<int>();
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i]) continue;
                if (_slots[i].Kind == ammo && _slots[i].Count > 0)
                    candidates.Add(i);
            }

            if (candidates.Count == 0) return false;
            int idx = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            _slots[idx].Count--;
            if (_slots[idx].Count <= 0)
                _slots[idx] = default;
            slotIndex = idx;
            return true;
        }

        private int FindFirstSlotWith(ItemKind kind)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i]) continue;
                if (_slots[i].Kind == kind && _slots[i].Count > 0)
                    return i;
            }

            return -1;
        }

        public bool TryAddAmmo(ItemKind ammo, int count, List<(int slot, int added)> logSlots,
            out string error)
        {
            logSlots.Clear();
            error = null;
            if (!ItemCatalog.IsAmmo(ammo))
            {
                error = "Внутренняя ошибка: не патроны.";
                return false;
            }

            int remaining = count;
            int stackMax = ItemCatalog.StackMax(ammo);

            while (remaining > 0)
            {
                int bestIdx = -1;
                int bestRoom = 0;
                for (int i = 0; i < SlotCount; i++)
                {
                    if (!_unlocked[i]) continue;
                    if (_slots[i].Kind != ammo) continue;
                    int room = stackMax - _slots[i].Count;
                    if (room > bestRoom)
                    {
                        bestRoom = room;
                        bestIdx = i;
                    }
                }

                if (bestIdx >= 0 && bestRoom > 0)
                {
                    int add = Mathf.Min(remaining, bestRoom);
                    _slots[bestIdx].Kind = ammo;
                    _slots[bestIdx].Count += add;
                    logSlots.Add((bestIdx, add));
                    remaining -= add;
                    continue;
                }

                int empty = FindEmptyUnlockedSlot();
                if (empty < 0)
                {
                    error =
                        $"Нет свободных слотов для патронов «{ItemCatalog.GetDisplayName(ammo)}» (осталось не разместить {remaining}).";
                    return false;
                }

                int put = Mathf.Min(remaining, stackMax);
                _slots[empty] = new SlotEntry { Kind = ammo, Count = put };
                logSlots.Add((empty, put));
                remaining -= put;
            }

            Changed?.Invoke();
            return true;
        }

        public bool TryAddAmmoBothTypes(int perType, out string pistolLog, out string rifleLog,
            out string error)
        {
            pistolLog = rifleLog = null;
            error = null;
            var backup = new SlotEntry[SlotCount];
            Array.Copy(_slots, backup, SlotCount);

            var logP = new List<(int, int)>();
            if (!TryAddAmmo(ItemKind.PistolAmmo, perType, logP, out error))
                return false;

            var logR = new List<(int, int)>();
            if (!TryAddAmmo(ItemKind.RifleAmmo, perType, logR, out error))
            {
                Array.Copy(backup, _slots, SlotCount);
                Changed?.Invoke();
                return false;
            }

            pistolLog = FormatAmmoLog(ItemKind.PistolAmmo, logP);
            rifleLog = FormatAmmoLog(ItemKind.RifleAmmo, logR);
            return true;
        }

        private static string FormatAmmoLog(ItemKind ammo, List<(int slot, int added)> parts)
        {
            var s = $"{ItemCatalog.GetDisplayName(ammo)}: всего добавлено {SumAdded(parts)} → слоты: ";
            s += string.Join(", ", parts.ConvertAll(p => $"#{p.slot} (+{p.added})"));
            return s;
        }

        private static int SumAdded(List<(int slot, int added)> parts)
        {
            int n = 0;
            foreach (var p in parts) n += p.added;
            return n;
        }

        private int FindEmptyUnlockedSlot()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i]) continue;
                if (_slots[i].IsEmpty)
                    return i;
            }

            return -1;
        }

        public bool TryAddRandomGear(out ItemKind added, out int slotIndex, out string error)
        {
            added = ItemKind.None;
            slotIndex = -1;
            error = null;
            var pool = new[]
            {
                ItemKind.Pistol, ItemKind.Rifle, ItemKind.Jacket, ItemKind.Vest, ItemKind.Cap,
                ItemKind.Helmet
            };
            added = pool[UnityEngine.Random.Range(0, pool.Length)];
            int slot = FindEmptyUnlockedSlot();
            if (slot < 0)
            {
                error = "Нет свободных слотов для предмета.";
                return false;
            }

            _slots[slot] = new SlotEntry { Kind = added, Count = 1 };
            slotIndex = slot;
            Changed?.Invoke();
            return true;
        }

        public bool TryRemoveRandomOccupied(out ItemKind removedKind, out int removedCount,
            out int slotIndex, out string error)
        {
            removedKind = ItemKind.None;
            removedCount = 0;
            slotIndex = -1;
            error = null;
            var occupied = new List<int>();
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_unlocked[i]) continue;
                if (!_slots[i].IsEmpty)
                    occupied.Add(i);
            }

            if (occupied.Count == 0)
            {
                error = "Все слоты пустые — удалять нечего.";
                return false;
            }

            int idx = occupied[UnityEngine.Random.Range(0, occupied.Count)];
            removedKind = _slots[idx].Kind;
            removedCount = _slots[idx].Count;
            slotIndex = idx;
            _slots[idx] = default;
            Changed?.Invoke();
            return true;
        }

        public void ClearSlot(int index)
        {
            if (index < 0 || index >= SlotCount) return;
            _slots[index] = default;
            Changed?.Invoke();
        }

        public void SetSlot(int index, SlotEntry entry)
        {
            if (index < 0 || index >= SlotCount || !_unlocked[index]) return;
            _slots[index] = entry;
            Changed?.Invoke();
        }

        public bool TryMoveOrMerge(int from, int to, out string error)
        {
            error = null;
            if (from == to) return true;
            if (!IsValidDrag(from, to, out error)) return false;

            var a = _slots[from];
            var b = _slots[to];

            if (a.IsEmpty) return true;

            if (b.IsEmpty)
            {
                _slots[to] = a;
                _slots[from] = default;
                Changed?.Invoke();
                return true;
            }

            if (ItemCatalog.IsAmmo(a.Kind) && a.Kind == b.Kind)
            {
                int max = ItemCatalog.StackMax(a.Kind);
                int room = max - b.Count;
                if (room <= 0)
                {
                    (_slots[from], _slots[to]) = (_slots[to], _slots[from]);
                    Changed?.Invoke();
                    return true;
                }

                int move = Mathf.Min(room, a.Count);
                _slots[to].Count += move;
                _slots[from].Count -= move;
                if (_slots[from].Count <= 0)
                    _slots[from] = default;
                Changed?.Invoke();
                return true;
            }

            (_slots[from], _slots[to]) = (_slots[to], _slots[from]);
            Changed?.Invoke();
            return true;
        }

        private bool IsValidDrag(int from, int to, out string error)
        {
            error = null;
            if (!IsUnlocked(from) || !IsUnlocked(to))
            {
                error = "Слот заблокирован.";
                return false;
            }

            return true;
        }

        public static string BuildItemDescription(ItemKind k, int count)
        {
            if (k == ItemKind.None) return "";
            var cat = ItemCatalog.Category(k);
            float w = ItemCatalog.WeightPerUnit(k) * Mathf.Max(1, count);
            string s =
                $"Название: {ItemCatalog.GetDisplayName(k)}\nКатегория: {cat}\nКоличество: {count}\nВес (в слоте): {w:F2} кг\n";
            if (ItemCatalog.IsAmmo(k))
                s += $"Стак (макс.): {ItemCatalog.StackMax(k)}\n";
            if (cat == ItemCategory.Weapon)
            {
                s +=
                    $"Патроны: {ItemCatalog.GetDisplayName(ItemCatalog.WeaponAmmoType(k))}\nУрон за выстрел: {ItemCatalog.WeaponDamage(k)}\n";
            }

            if (ItemCatalog.TorsoDefense(k) > 0)
                s += $"Защита торса: +{ItemCatalog.TorsoDefense(k)}\n";
            if (ItemCatalog.HeadDefense(k) > 0)
                s += $"Защита головы: +{ItemCatalog.HeadDefense(k)}\n";
            return s.TrimEnd();
        }
    }
}
