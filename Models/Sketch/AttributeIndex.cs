using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// A set of attributes held as REFERENCES to the <see cref="ZyAttribute"/> objects
    /// themselves — never flattened to their names — and indexed by name.
    ///
    /// An attribute's <see cref="ZyAttribute.Name"/> is its identity, so a name appears
    /// at most once in one index: <see cref="TryAdd"/> refuses a name already here, and
    /// that refusal is what enforces name uniqueness wherever an index is used. The
    /// attributes stay in the order they were added; the name is a way to find one, not
    /// what is stored.
    /// </summary>
    public sealed class AttributeIndex : ObservableCollection<ZyAttribute>
    {
        /// <summary>The attribute of this name, or null when the index has none.</summary>
        public ZyAttribute? this[string name] =>
            this.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>True when the index already holds an attribute of this name.</summary>
        public bool Contains(string name) => this[name] is not null;

        /// <summary>
        /// Adds the attribute unless its name is already taken, or it has no name.
        /// Returns false in either case, having changed nothing.
        /// </summary>
        public bool TryAdd(ZyAttribute attribute)
        {
            if (attribute is null || string.IsNullOrWhiteSpace(attribute.Name)) return false;
            if (Contains(attribute.Name)) return false;

            Add(attribute);
            return true;
        }

        /// <summary>
        /// Removes the attribute of this name. Returns false when the index has none.
        /// </summary>
        public bool Remove(string name)
        {
            var found = this[name];
            return found is not null && Remove(found);
        }
    }
}
