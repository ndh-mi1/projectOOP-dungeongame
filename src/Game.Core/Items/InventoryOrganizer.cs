using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    public enum InventorySortMode
    {
        RarityDescending = 0,
        NameAscending = 1,
        KindThenPower = 2
    }

    /// <summary>
    /// Quality-of-Life helper providing non-destructive sorting, category filtering,
    /// and one-click junk selling over <see cref="Inventory"/> using polymorphic <see cref="Item.Describe"/>.
    /// </summary>
    public static class InventoryOrganizer
    {
        public static IReadOnlyList<Item> GetSortedView(Inventory inventory, InventorySortMode sortMode)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));

            var copy = new List<Item>(inventory.Items);
            copy.Sort((a, b) => CompareItems(a, b, sortMode));
            return copy.AsReadOnly();
        }

        public static IReadOnlyList<Item> FilterByKind(Inventory inventory, string kind)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (string.IsNullOrWhiteSpace(kind)) return inventory.Items;

            var filtered = new List<Item>();
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                Item item = inventory.Items[i];
                if (string.Equals(item.Describe().Kind, kind.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(item);
                }
            }

            return filtered.AsReadOnly();
        }

        /// <summary>
        /// One-click QoL: sells all Common non-potion items (junk gear) from inventory via <see cref="ShopSystem"/>.
        /// Returns total gold earned.
        /// </summary>
        public static int SellAllCommonGear(
            Inventory inventory,
            Wallet wallet,
            ShopSystem shop,
            int basePricePerItem = 20)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            if (shop == null) throw new ArgumentNullException(nameof(shop));

            var toSell = new List<Item>();
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                Item item = inventory.Items[i];
                ItemDescriptor desc = item.Describe();
                bool isGear = desc.Kind == "Weapon" || desc.Kind == "Armor";
                if (isGear && item.Rarity == ItemRarity.Common)
                {
                    toSell.Add(item);
                }
            }

            int totalGold = 0;
            for (int i = 0; i < toSell.Count; i++)
            {
                totalGold += shop.Sell(toSell[i], basePricePerItem, wallet, inventory);
            }

            return totalGold;
        }

        private static int CompareItems(Item a, Item b, InventorySortMode mode)
        {
            switch (mode)
            {
                case InventorySortMode.RarityDescending:
                    int rarityCmp = ((int)b.Rarity).CompareTo((int)a.Rarity);
                    return rarityCmp != 0 ? rarityCmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

                case InventorySortMode.NameAscending:
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

                case InventorySortMode.KindThenPower:
                    ItemDescriptor da = a.Describe();
                    ItemDescriptor db = b.Describe();
                    int kindCmp = string.Compare(da.Kind, db.Kind, StringComparison.OrdinalIgnoreCase);
                    return kindCmp != 0 ? kindCmp : db.PrimaryValue.CompareTo(da.PrimaryValue);

                default:
                    return 0;
            }
        }
    }
}
