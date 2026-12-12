using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.Items;

namespace Game.Core.World
{
    /// <summary>
    /// Context passed into conditional dialogue options and side-effect callbacks.
    /// </summary>
    public sealed class DialogueContext
    {
        public RoguePlayer Player { get; }
        public Wallet Wallet { get; }
        public int CurrentFloor { get; }

        public DialogueContext(RoguePlayer player, Wallet wallet, int currentFloor = 1)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            CurrentFloor = Math.Max(1, currentFloor);
        }
    }

    public sealed class DialogueOption
    {
        private readonly Func<DialogueContext, bool> _condition;
        private readonly Action<DialogueContext> _effect;

        public string Label { get; }
        public string NextNodeId { get; }

        public DialogueOption(
            string label,
            string nextNodeId = null,
            Func<DialogueContext, bool> condition = null,
            Action<DialogueContext> effect = null)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("Option label cannot be empty.", nameof(label));
            Label = label;
            NextNodeId = nextNodeId ?? string.Empty;
            _condition = condition;
            _effect = effect;
        }

        public bool IsAvailable(DialogueContext context) => _condition == null || _condition(context);
        internal void ExecuteEffect(DialogueContext context) => _effect?.Invoke(context);
    }

    public sealed class DialogueNode
    {
        private readonly List<DialogueOption> _options = new List<DialogueOption>();

        public string NodeId { get; }
        public string Speaker { get; }
        public string Text { get; }
        public IReadOnlyList<DialogueOption> Options => _options.AsReadOnly();

        public DialogueNode(string nodeId, string speaker, string text, IEnumerable<DialogueOption> options = null)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) throw new ArgumentException("NodeId cannot be empty.", nameof(nodeId));
            NodeId = nodeId;
            Speaker = speaker ?? string.Empty;
            Text = text ?? string.Empty;

            if (options != null)
            {
                foreach (DialogueOption opt in options)
                {
                    if (opt != null) _options.Add(opt);
                }
            }
        }
    }

    /// <summary>
    /// Stateful branching NPC dialogue runner enforcing valid transitions, conditional options, and clean termination.
    /// </summary>
    public sealed class DialogueSession
    {
        private readonly Dictionary<string, DialogueNode> _nodes = new Dictionary<string, DialogueNode>(StringComparer.OrdinalIgnoreCase);
        private readonly DialogueContext _context;

        public DialogueNode CurrentNode { get; private set; }
        public bool IsEnded => CurrentNode == null;

        public DialogueSession(IEnumerable<DialogueNode> nodes, string startNodeId, DialogueContext context)
        {
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));
            _context = context ?? throw new ArgumentNullException(nameof(context));

            foreach (DialogueNode node in nodes)
            {
                if (node != null) _nodes[node.NodeId] = node;
            }

            if (!_nodes.TryGetValue(startNodeId, out DialogueNode start))
            {
                throw new ArgumentException($"Start node '{startNodeId}' was not found.", nameof(startNodeId));
            }

            CurrentNode = start;
        }

        public IReadOnlyList<DialogueOption> GetAvailableOptions()
        {
            if (IsEnded) return Array.Empty<DialogueOption>();

            var available = new List<DialogueOption>();
            for (int i = 0; i < CurrentNode.Options.Count; i++)
            {
                if (CurrentNode.Options[i].IsAvailable(_context))
                {
                    available.Add(CurrentNode.Options[i]);
                }
            }

            return available.AsReadOnly();
        }

        public bool ChooseOption(int availableOptionIndex)
        {
            if (IsEnded) return false;

            IReadOnlyList<DialogueOption> available = GetAvailableOptions();
            if (availableOptionIndex < 0 || availableOptionIndex >= available.Count)
            {
                return false;
            }

            DialogueOption chosen = available[availableOptionIndex];
            chosen.ExecuteEffect(_context);

            if (string.IsNullOrEmpty(chosen.NextNodeId))
            {
                CurrentNode = null;
                return true;
            }

            if (_nodes.TryGetValue(chosen.NextNodeId, out DialogueNode next))
            {
                CurrentNode = next;
                return true;
            }

            CurrentNode = null;
            return true;
        }
    }

    /// <summary>
    /// Built-in factory creating branching dialogues for Crystal Depths' 3 dungeon NPCs.
    /// </summary>
    public static class DungeonNpcDialogueFactory
    {
        public const int SageBlessingCost = 30;

        public static DialogueSession CreateCrystalSageDialogue(DialogueContext context)
        {
            var nodes = new[]
            {
                new DialogueNode(
                    "root",
                    "Crystal Sage",
                    "The Crystal Heart lies shattered across eight depths. Seek wisdom or a crystal blessing?",
                    new[]
                    {
                        new DialogueOption(
                            $"Receive Crystal Blessing (-{SageBlessingCost}g: +40 HP & Full Mana)",
                            "blessed",
                            condition: ctx => ctx.Wallet.Gold >= SageBlessingCost,
                            effect: ctx =>
                            {
                                if (ctx.Wallet.TrySpend(SageBlessingCost))
                                {
                                    ctx.Player.Heal(40);
                                    ctx.Player.RestoreMana(ctx.Player.MaxMana);
                                }
                            }),
                        new DialogueOption("Ask about Elemental Reactions", "lore_reactions"),
                        new DialogueOption("Farewell", null)
                    }),
                new DialogueNode(
                    "blessed",
                    "Crystal Sage",
                    "May the shards shield your path through the locked chambers.",
                    new[] { new DialogueOption("Thank you", null) }),
                new DialogueNode(
                    "lore_reactions",
                    "Crystal Sage",
                    "Freeze foes with Frost then shatter them with a blunt hammer for 2.5x damage, or cool Lava into safe Basalt!",
                    new[]
                    {
                        new DialogueOption("Back", "root"),
                        new DialogueOption("Leave", null)
                    })
            };

            return new DialogueSession(nodes, "root", context);
        }

        public static DialogueSession CreateMerchantDialogue(DialogueContext context)
        {
            var nodes = new[]
            {
                new DialogueNode(
                    "root",
                    "Wandering Merchant",
                    "Coin keeps the torch burning down here! Browse my wares or sell extra gear?",
                    new[]
                    {
                        new DialogueOption("Claim loyal customer tip (+10g on Floor 3+)", "tip",
                            condition: ctx => ctx.CurrentFloor >= 3,
                            effect: ctx => ctx.Wallet.AddGold(10)),
                        new DialogueOption("Just browsing", null)
                    }),
                new DialogueNode(
                    "tip",
                    "Wandering Merchant",
                    "Surviving this deep earns my respect. Take these coins!",
                    new[] { new DialogueOption("Appreciate it", null) })
            };

            return new DialogueSession(nodes, "root", context);
        }
    }
}
