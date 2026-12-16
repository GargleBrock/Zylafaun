using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Editing
{
    /// <summary>The kinds of change that can take a note out of the row, each asked about
    /// and allowed on its own (D390 eighteenth amendment).</summary>
    public enum RowRuleChange
    {
        /// <summary>Writing over a pitch class's only note: a lengthened note, a rest or an
        /// inserted note under Overwrite.</summary>
        WriteOver,

        /// <summary>Deleting a pitch class's only note.</summary>
        Delete,

        /// <summary>Moving a pitch class's only note with an arrow key.</summary>
        Move,
    }

    /// <summary>
    /// The kinds of change the rule box's checkbox has allowed in the span being edited, each
    /// with the answer it was given (his order 2026-11-02, D390 eighteenth amendment: "It's
    /// going to have to keep track of all the kinds of changes that have been allowed while
    /// working on a span and which settings are cleared once the span is closed"). A kind
    /// allowed with Override Rule goes ahead; a move allowed with Compensate Changed Notes is
    /// compensated (D388 ninth amendment). Held in memory with the staff and never saved:
    /// cleared when the span is closed. Kept out of the view so a caller with no window can
    /// read and set it (D78).
    /// </summary>
    public sealed class RowRulePermissions
    {
        private readonly Dictionary<RowRuleChange, bool> _allowed = new();

        /// <summary>True when changes of <paramref name="kind"/> go ahead without asking.</summary>
        public bool Allows(RowRuleChange kind) => _allowed.ContainsKey(kind);

        /// <summary>True when changes of <paramref name="kind"/> were allowed with Compensate
        /// Changed Notes.</summary>
        public bool Compensates(RowRuleChange kind) => _allowed.TryGetValue(kind, out bool compensate) && compensate;

        /// <summary>Allows changes of <paramref name="kind"/> from now on, compensated or not;
        /// a later answer for the same kind replaces the earlier one.</summary>
        public void Allow(RowRuleChange kind, bool compensate) => _allowed[kind] = compensate;

        /// <summary>The kinds allowed now.</summary>
        public IReadOnlyList<RowRuleChange> Kinds => _allowed.Keys.OrderBy(k => k).ToList();

        /// <summary>Forgets every kind. True when there was one to forget.</summary>
        public bool Clear()
        {
            bool had = _allowed.Count > 0;
            _allowed.Clear();
            return had;
        }
    }
}
