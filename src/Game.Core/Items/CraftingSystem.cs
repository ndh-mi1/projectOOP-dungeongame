using System;
using System.Collections.Generic;
using Game.Core.Contracts;

namespace Game.Core.Items
{
    public sealed class ItemCraftedEvent
    {
        public string RecipeId { get; }
        public string OutputItemName { get; }
        public int GoldSpent { get; }

        public ItemCraftedEvent(string recipeId, string outputItemName, int goldSpent)
        {
            RecipeId = recipeId;
            OutputItemName = outputItemName;
            GoldSpent = goldSpent;
        }
    }

    /// <summary>
    /// Data-driven crafting recipe combining gold and optional consumed items from <see cref="Inventory"/>
    /// into upgraded potions or elemental enchantment scrolls.
    /// </summary>
    public sealed class CraftingRecipe
    {
        private readonly Func<Item> _outputFactory;

        public string RecipeId { get; }
        public string OutputName { get; }
        public int GoldCost { get; }
        public string RequiredItemKind { get; }
        public int RequiredItemCount { get; }

        public CraftingRecipe(
            string recipeId,
            string outputName,
            int goldCost,
            string requiredItemKind,
            int requiredItemCount,
            Func<Item> outputFactory)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) throw new ArgumentException("RecipeId cannot be empty.", nameof(recipeId));
            if (string.IsNullOrWhiteSpace(outputName)) throw new ArgumentException("OutputName cannot be empty.", nameof(outputName));
            if (goldCost < 0) throw new ArgumentOutOfRangeException(nameof(goldCost), "GoldCost cannot be negative.");
            if (requiredItemCount < 0) throw new ArgumentOutOfRangeException(nameof(requiredItemCount), "RequiredItemCount cannot be negative.");

            RecipeId = recipeId;
            OutputName = outputName;
            GoldCost = goldCost;
            RequiredItemKind = requiredItemKind ?? string.Empty;
            RequiredItemCount = requiredItemCount;
            _outputFactory = outputFactory ?? throw new ArgumentNullException(nameof(outputFactory));
        }

        internal Item CreateOutput() => _outputFactory() ?? throw new InvalidOperationException("Crafting recipe factory returned null.");
    }

    /// <summary>
    /// Atomic crafting engine validating ingredients, gold, and bag capacity before mutating state.
    /// </summary>
    public sealed class CraftingSystem
    {
        private readonly List<CraftingRecipe> _recipes = new List<CraftingRecipe>();
        private readonly IGameEventBus _eventBus;

        public IReadOnlyList<CraftingRecipe> Recipes => _recipes.AsReadOnly();

        public CraftingSystem(IEnumerable<CraftingRecipe> recipes, IGameEventBus eventBus = null)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));
            foreach (CraftingRecipe recipe in recipes)
            {
                if (recipe != null) _recipes.Add(recipe);
            }

            _eventBus = eventBus;
        }

        public static CraftingSystem CreateDefault(IGameEventBus eventBus = null)
        {
            return new CraftingSystem(new[]
            {
                new CraftingRecipe("greater_hp", "Greater Health Potion", goldCost: 25, "HealthPotion", 2, () => new HealthPotion(80, ItemRarity.Rare)),
                new CraftingRecipe("fire_scroll", "Scroll of Fire", goldCost: 40, "ManaPotion", 1, () => new EnchantScroll("Scroll of Fire", w => new FireEnchantment(w), ItemRarity.Rare)),
                new CraftingRecipe("frost_scroll", "Scroll of Frost", goldCost: 40, "ManaPotion", 1, () => new EnchantScroll("Scroll of Frost", w => new FrostEnchantment(w), ItemRarity.Rare)),
                new CraftingRecipe("sharp_scroll", "Scroll of Sharpness", goldCost: 35, string.Empty, 0, () => new EnchantScroll("Scroll of Sharpness", w => new SharpnessEnchantment(w), ItemRarity.Uncommon))
            }, eventBus);
        }

        public bool CanCraft(string recipeId, Inventory inventory, Wallet wallet)
        {
            CraftingRecipe recipe = FindRecipe(recipeId);
            if (recipe == null || inventory == null || wallet == null) return false;
            if (wallet.Gold < recipe.GoldCost) return false;

            int matching = CountMatchingItems(inventory, recipe.RequiredItemKind);
            if (matching < recipe.RequiredItemCount) return false;

            // Resulting item fits if bag is not full OR at least 1 ingredient will be freed
            return !inventory.IsFull || recipe.RequiredItemCount > 0;
        }

        public bool TryCraft(string recipeId, Inventory inventory, Wallet wallet)
        {
            if (!CanCraft(recipeId, inventory, wallet)) return false;

            CraftingRecipe recipe = FindRecipe(recipeId);
            if (recipe.GoldCost > 0 && !wallet.TrySpend(recipe.GoldCost))
            {
                return false;
            }

            var consumed = CollectIngredients(inventory, recipe.RequiredItemKind, recipe.RequiredItemCount);
            for (int i = 0; i < consumed.Count; i++)
            {
                inventory.RemoveItem(consumed[i]);
            }

            Item output = recipe.CreateOutput();
            if (!inventory.AddItem(output))
            {
                // Atomic rollback
                for (int i = 0; i < consumed.Count; i++) inventory.AddItem(consumed[i]);
                if (recipe.GoldCost > 0) wallet.AddGold(recipe.GoldCost);
                return false;
            }

            _eventBus?.Publish(new ItemCraftedEvent(recipe.RecipeId, output.Name, recipe.GoldCost));
            return true;
        }

        private CraftingRecipe FindRecipe(string recipeId)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) return null;
            for (int i = 0; i < _recipes.Count; i++)
            {
                if (string.Equals(_recipes[i].RecipeId, recipeId, StringComparison.OrdinalIgnoreCase))
                {
                    return _recipes[i];
                }
            }

            return null;
        }

        private static int CountMatchingItems(Inventory inventory, string requiredKind)
        {
            if (string.IsNullOrWhiteSpace(requiredKind)) return 0;

            int count = 0;
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                if (string.Equals(inventory.Items[i].Describe().Kind, requiredKind, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }

            return count;
        }

        private static List<Item> CollectIngredients(Inventory inventory, string requiredKind, int needed)
        {
            var collected = new List<Item>(needed);
            if (needed <= 0 || string.IsNullOrWhiteSpace(requiredKind)) return collected;

            for (int i = 0; i < inventory.Items.Count && collected.Count < needed; i++)
            {
                Item candidate = inventory.Items[i];
                if (string.Equals(candidate.Describe().Kind, requiredKind, StringComparison.OrdinalIgnoreCase))
                {
                    collected.Add(candidate);
                }
            }

            return collected;
        }
    }
}
