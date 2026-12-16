using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C140 first amendment (2026-11-17): what an agent does, in which
    // order, where a figure the style asks for does not fit the given material.
    // The options that change the FIGURE (not the user's melody, not the
    // rules), and since the fifth amendment (2026-11-18) the option to stop and
    // ask the user at that place in amanuensis mode, are a priority list the
    // user orders in the Counterpoint Agent Studio; it is part of the agent and
    // is saved with it.
    //
    // Pure data and pure operations (ruling D78): the list's whole behaviour —
    // the used / not used mark and moving — is here and takes no window. The
    // control in Views/Controls draws it.
    //
    // READ BY THE COMPOSER since C140's sixth amendment: the suspension figure
    // planner tries the options in order where a drawn figure does not fit the
    // standing notes (SuspensionFigurePlanner.Plan, misfitOrder); at a cadence
    // only "leave it out" and "stop and ask" apply. There is no amanuensis mode
    // yet: "stop and ask" marks the place for the user and leaves the figure out.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One thing the agent can do with a figure that does not fit.
    /// Stored by name in the agent's file: append only, never rename.</summary>
    public enum FigureMisfitOption
    {
        /// <summary>Leave the figure out at that place.</summary>
        ForgoFigure = 0,
        /// <summary>Move the figure a bar earlier or later.</summary>
        MoveFigure = 1,
        /// <summary>Give the figure to a different pair of voices.</summary>
        OtherVoicePair = 2,
        /// <summary>Shorten the striking note (a minim where a long note was wanted).</summary>
        ShortenStrikingNote = 3,
        /// <summary>Put a different figure of the same purpose there.</summary>
        SubstituteFigure = 4,
        /// <summary>Stop at that place and let the user decide, in amanuensis
        /// mode (C140 fifth amendment). The options numbered above it are tried
        /// without asking; the ones below it are offered to the user there.</summary>
        AskInAmanuensisMode = 5,
    }

    /// <summary>One item of a priority list as it stands: its key and whether
    /// it is on the "to be used" list at all. <c>Numbered</c> is kept for the
    /// agent's file only; since C140's fifth amendment every used item has a
    /// number (its place among the used items, from 1) and no other has one.</summary>
    public readonly record struct PriorityItem(string Key, bool Used, bool Numbered);

    /// <summary>
    /// A priority list ordered with the up and down arrows (ruling C140 fifth
    /// amendment, 2026-11-18, his words: "just give them all numbers, unless
    /// they've been unchecked ... Ordering them will be done with the up and
    /// down arrow keys"). The items stand in two groups, top to bottom: the
    /// USED items, numbered 1, 2, 3 ... in the order shown; the items NOT used,
    /// with no number, in their original order.
    /// <list type="bullet">
    /// <item>Unchecking an item takes its number away and puts it in the
    /// not-used group; the items under it move up a number. Checking it again
    /// gives it the next number, at the bottom of the used items.</item>
    /// <item>Moving a used item up or down exchanges it with its neighbour,
    /// and so exchanges numbers. An item not used does not move.</item>
    /// </list>
    /// Immutable: every operation returns the new list.
    /// </summary>
    public sealed class PriorityOrder : IEquatable<PriorityOrder>
    {
        private readonly IReadOnlyList<string> _original;

        /// <summary>The items in the order shown.</summary>
        public IReadOnlyList<PriorityItem> Items { get; }

        private PriorityOrder(IReadOnlyList<string> original, IEnumerable<PriorityItem> items)
        {
            _original = original;
            // Every used item carries a number; no other does.
            Items = items.Select(i => i with { Numbered = i.Used }).ToList();
        }

        /// <summary>A fresh list: every key used, numbered in the original order.</summary>
        public static PriorityOrder Fresh(IEnumerable<string> keys)
        {
            var original = keys.ToList();
            return new PriorityOrder(original, original.Select(k => new PriorityItem(k, true, true)));
        }

        /// <summary>A stored list read back. Keys the list does not know are
        /// dropped; known keys the store lacks are added as used, at the
        /// bottom of the used items (so an option added later appears in an
        /// older agent). A list stored before the fifth amendment keeps the
        /// order it showed: its numbered items first, then the rest.</summary>
        public static PriorityOrder Restore(IEnumerable<string> keys, IEnumerable<PriorityItem> stored)
        {
            var original = keys.ToList();
            var seen = new HashSet<string>();
            var items = new List<PriorityItem>();
            foreach (var item in stored)
                if (original.Contains(item.Key) && seen.Add(item.Key))
                    items.Add(item);
            foreach (string key in original)
                if (seen.Add(key)) items.Add(new PriorityItem(key, true, true));
            return new PriorityOrder(original, items).Arranged();
        }

        /// <summary>The number shown beside an item, or null when it is not used.</summary>
        public int? NumberOf(string key)
        {
            int number = 0;
            foreach (var item in Items)
            {
                if (!item.Used) continue;
                number++;
                if (item.Key == key) return number;
            }
            return null;
        }

        /// <summary>The keys the agent is to try, first to last.</summary>
        public IReadOnlyList<string> UsedInOrder => Items.Where(i => i.Used).Select(i => i.Key).ToList();

        /// <summary>The item's checkbox: on or off the "to be used" list. An
        /// item checked again takes the next number.</summary>
        public PriorityOrder SetUsed(string key, bool used)
        {
            int at = IndexOf(key);
            if (at < 0 || Items[at].Used == used) return this;
            var items = Items.ToList();
            var changed = items[at] with { Used = used };
            items.RemoveAt(at);
            items.Insert(used ? items.Count(i => i.Used) : items.Count, changed);
            return new PriorityOrder(_original, items).Arranged();
        }

        /// <summary>Moves a used item one place up (−1) or down (+1) among the
        /// used items. At the edge, or for an item not used, nothing moves.</summary>
        public PriorityOrder Move(string key, int by)
        {
            int at = IndexOf(key);
            int to = at + Math.Sign(by);
            if (at < 0 || by == 0 || to < 0 || to >= Items.Count) return this;
            if (!Items[at].Used || !Items[to].Used) return this;
            var items = Items.ToList();
            (items[at], items[to]) = (items[to], items[at]);
            return new PriorityOrder(_original, items);
        }

        private int IndexOf(string key)
        {
            for (int i = 0; i < Items.Count; i++) if (Items[i].Key == key) return i;
            return -1;
        }

        // The two groups in order; the used keep the order they stand in, the
        // not-used fall back to the original order.
        private PriorityOrder Arranged()
        {
            var used = Items.Where(i => i.Used);
            var unused = Items.Where(i => !i.Used).OrderBy(i => IndexIn(_original, i.Key));
            return new PriorityOrder(_original, used.Concat(unused));
        }

        private static int IndexIn(IReadOnlyList<string> list, string key)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == key) return i;
            return int.MaxValue;
        }

        public bool Equals(PriorityOrder? other) =>
            other is not null && Items.SequenceEqual(other.Items);

        public override bool Equals(object? obj) => Equals(obj as PriorityOrder);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            foreach (var item in Items) hash.Add(item);
            return hash.ToHashCode();
        }
    }

    /// <summary>The agent's list for a figure that does not fit: the options,
    /// their on-screen wording, and the fresh list.</summary>
    public static class FigureMisfitPriority
    {
        /// <summary>The options in their original order, with the words the
        /// Counterpoint Agent Studio shows for each.</summary>
        public static readonly IReadOnlyList<(FigureMisfitOption Option, string Label)> Options = new[]
        {
            (FigureMisfitOption.ForgoFigure, "Leave the figure out at that place"),
            (FigureMisfitOption.MoveFigure, "Move the figure a bar earlier or later"),
            (FigureMisfitOption.OtherVoicePair, "Give the figure to a different pair of voices"),
            (FigureMisfitOption.ShortenStrikingNote, "Shorten the striking note to a minim"),
            (FigureMisfitOption.SubstituteFigure, "Put a different figure of the same purpose there"),
            (FigureMisfitOption.AskInAmanuensisMode, "Stop at that place and let me decide (amanuensis mode)"),
        };

        public static IEnumerable<string> Keys => Options.Select(o => o.Option.ToString());

        /// <summary>Every option used, numbered in the original order: what a
        /// fresh agent holds.</summary>
        public static PriorityOrder Fresh => PriorityOrder.Fresh(Keys);

        /// <summary>The options the agent is to try, first to last.</summary>
        public static IReadOnlyList<FigureMisfitOption> InOrder(PriorityOrder order) =>
            order.UsedInOrder
                .Select(k => Enum.TryParse<FigureMisfitOption>(k, out var o) ? o : (FigureMisfitOption?)null)
                .Where(o => o is not null).Select(o => o!.Value).ToList();
    }
}
