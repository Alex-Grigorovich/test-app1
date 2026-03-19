using UnityEngine;

namespace TestApp2.Inventory
{
    public enum ItemCategory
    {
        None,
        Ammo,
        Weapon,
        Torso,
        Head
    }

    public static class ItemCatalog
    {
        private static int _ammoStackMax = 50;

        public static void SetAmmoStackMax(int max)
        {
            _ammoStackMax = Mathf.Max(1, max);
        }

        public static string GetDisplayName(ItemKind k)
        {
            return k switch
            {
                ItemKind.PistolAmmo => "Патроны пистолета",
                ItemKind.RifleAmmo => "Патроны автомата",
                ItemKind.Pistol => "Пистолет",
                ItemKind.Rifle => "Автомат",
                ItemKind.Jacket => "Куртка",
                ItemKind.Vest => "Бронежилет",
                ItemKind.Cap => "Кепка",
                ItemKind.Helmet => "Шлем",
                _ => "—"
            };
        }

        public static float WeightPerUnit(ItemKind k)
        {
            return k switch
            {
                ItemKind.PistolAmmo or ItemKind.RifleAmmo => 0.01f,
                ItemKind.Pistol => 1f,
                ItemKind.Rifle => 5f,
                ItemKind.Jacket => 1f,
                ItemKind.Vest => 10f,
                ItemKind.Cap => 0.2f,
                ItemKind.Helmet => 1f,
                _ => 0f
            };
        }

        public static int StackMax(ItemKind k)
        {
            return k is ItemKind.PistolAmmo or ItemKind.RifleAmmo ? _ammoStackMax : 1;
        }

        public static ItemCategory Category(ItemKind k)
        {
            return k switch
            {
                ItemKind.PistolAmmo or ItemKind.RifleAmmo => ItemCategory.Ammo,
                ItemKind.Pistol or ItemKind.Rifle => ItemCategory.Weapon,
                ItemKind.Jacket or ItemKind.Vest => ItemCategory.Torso,
                ItemKind.Cap or ItemKind.Helmet => ItemCategory.Head,
                _ => ItemCategory.None
            };
        }

        public static bool IsAmmo(ItemKind k) => Category(k) == ItemCategory.Ammo;

        public static ItemKind WeaponAmmoType(ItemKind weapon)
        {
            return weapon switch
            {
                ItemKind.Pistol => ItemKind.PistolAmmo,
                ItemKind.Rifle => ItemKind.RifleAmmo,
                _ => ItemKind.None
            };
        }

        public static int WeaponDamage(ItemKind weapon)
        {
            return weapon switch
            {
                ItemKind.Pistol => 10,
                ItemKind.Rifle => 20,
                _ => 0
            };
        }

        public static int TorsoDefense(ItemKind k)
        {
            return k switch
            {
                ItemKind.Jacket => 3,
                ItemKind.Vest => 10,
                _ => 0
            };
        }

        public static int HeadDefense(ItemKind k)
        {
            return k switch
            {
                ItemKind.Cap => 3,
                ItemKind.Helmet => 10,
                _ => 0
            };
        }

    }
}
