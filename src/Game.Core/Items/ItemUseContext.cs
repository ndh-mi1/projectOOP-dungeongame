using System;
using Game.Core.Entities;

namespace Game.Core.Items
{
    /// <summary>
    /// Parameter object grouping everything an item may touch when used:
    /// the player, their equipment slots and their inventory.
    /// Keeps <see cref="Item.Use"/> signature stable when new item kinds are added (OCP).
    /// </summary>
    public sealed class ItemUseContext
    {
        public RoguePlayer User { get; }
        public EquipmentSlots Equipment { get; }
        public Inventory Inventory { get; }

        public ItemUseContext(RoguePlayer user, EquipmentSlots equipment, Inventory inventory)
        {
            User = user ?? throw new ArgumentNullException(nameof(user));
            Equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }
    }
}
