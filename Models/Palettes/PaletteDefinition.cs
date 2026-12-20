using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Resources;

namespace Zylafaun.Models.Palettes
{
    /// <summary>
    /// One palette, as stored (ruling D252). A palette is a named, ordered list of
    /// button references plus the physical specification its buttons must meet.
    /// <para>
    /// What is deliberately NOT here:
    /// </para>
    /// <list type="bullet">
    ///   <item>No overall size. The palette control's height and width are configured
    ///   by its consumer (D252 point 1), so a stored size would be meaningless.</item>
    ///   <item>No per-button width. Widths vary and come from each button's own
    ///   visual, which belongs to the referenced type, not to the palette
    ///   (D252 points 2 and 10).</item>
    ///   <item>No category restriction. Which categories a palette holds is decided
    ///   by the consumer and by what was put into it (D252 point 11).</item>
    ///   <item>No asset, and no copy of any attribute: a button refers to one attribute
    ///   (D252 points 3 and 5, sixteenth amendment).</item>
    /// </list>
    /// </summary>
    public sealed class PaletteDefinition : IEditableAsset
    {
        /// <summary>
        /// The token the Views layer's editor registry maps to the Palette Creation
        /// Studio, so a palette listed in the Assets panel reopens there for editing
        /// — the same route a rhythm takes to the Rhythm Studio.
        /// </summary>
        public const string PaletteEditorKey = "Palette";

        /// <inheritdoc/>
        public string EditorKey => PaletteEditorKey;

        /// <summary>
        /// The height every button on this palette takes, in device-independent
        /// pixels — the "given fixed height" half of the physical specification
        /// (D252 point 2). One number for the whole palette; widths vary per button.
        /// The default is the 21 the sketch's existing palette plates use; it is a
        /// knob, set per palette in the creation studio.
        /// </summary>
        public const double DefaultButtonHeight = 21;

        /// <summary>The palette's identity, unique within its own tree.</summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Which tree this palette itself lives in. A System palette may hold System
        /// references only; a Local palette may hold references to the open composition's
        /// attributes as well as to those of the system attribute library
        /// (D252 point 4).
        /// </summary>
        public PaletteScope Scope { get; set; } = PaletteScope.System;

        /// <summary>The height every button on this palette takes. See <see cref="DefaultButtonHeight"/>.</summary>
        public double ButtonHeight { get; set; } = DefaultButtonHeight;

        /// <summary>
        /// Whether the user may add buttons to this palette while using it — the
        /// studio's "User Extensible"; false is its "System Fixed".
        /// <para>
        /// A LOCAL palette is always extensible (D252 thirteenth amendment, his words
        /// 2026-11-30: "Local palettes are always extensible. System palettes may or
        /// may not be extensible"): on a Local palette this reads true whatever was
        /// set. On a SYSTEM palette it is the choice made in the studio, and that
        /// choice is what a set here records; a palette switched from Local back to
        /// System reads that choice again.
        /// </para>
        /// <para>
        /// What it permits (D252 fourth amendment as the thirteenth and fourteenth amend
        /// it): the user may add buttons of a type the palette already holds and of no
        /// other type. None of a saved System palette's own entries can be removed —
        /// in the Palette Creation Studio too (fourteenth amendment) — only buttons the
        /// user added (<see cref="PaletteReference.AddedByUser"/>); any button of a
        /// Local palette can be removed. The studio acts on the removal rule; where a
        /// palette is used nothing acts on any of this yet (ISS-204).
        /// </para>
        /// </summary>
        public bool IsUserExtensible
        {
            get => Scope == PaletteScope.Local || _extensibleAsSystemPalette;
            set => _extensibleAsSystemPalette = value;
        }

        /// <summary>The studio's choice for this palette as a System palette; a Local palette does not read it.</summary>
        private bool _extensibleAsSystemPalette;

        /// <summary>
        /// The buttons, in the order they flow into the lanes (D252 point 7 — the
        /// buttons flow in order, each lane taking those that fit and centering
        /// them).
        /// </summary>
        public List<PaletteReference> Buttons { get; set; } = new();

        /// <summary>
        /// Whether this palette is allowed to hold the given reference. The only
        /// standing restriction is the scope rule of D252 point 4: a System palette
        /// may not refer to a Local attribute. A Local palette
        /// takes either scope.
        /// </summary>
        public bool CanHold(PaletteReference reference) =>
            reference is not null
            && reference.IsComplete
            && (Scope == PaletteScope.Local || reference.Scope == PaletteScope.System);

        /// <summary>
        /// Adds the reference at the end of the buttons of its type, or at the end of
        /// the palette when its type is not there yet: the buttons of one type stand
        /// together (his order 2026-10-22). Refuses an incomplete reference, one this
        /// palette may not hold, and one already on it. Returns true when the palette
        /// changed.
        /// <para>
        /// <paramref name="typeOf"/> gives the key of the type a button stands with;
        /// two buttons stand together exactly when their keys are equal. The palette
        /// stores no type: what a button stands with is read from its attribute, which the
        /// model cannot reach, so the caller supplies the function
        /// (<c>PaletteButtonTypes.In(composition)</c>; D252 eleventh amendment).
        /// </para>
        /// </summary>
        public bool TryAdd(PaletteReference reference, Func<PaletteReference, string> typeOf)
        {
            ArgumentNullException.ThrowIfNull(typeOf);
            if (!CanHold(reference)) return false;
            if (Buttons.Contains(reference)) return false;

            string type = typeOf(reference);
            int lastOfType = Buttons.FindLastIndex(button => typeOf(button) == type);
            Buttons.Insert(lastOfType >= 0 ? lastOfType + 1 : Buttons.Count, reference);
            return true;
        }

        /// <summary>
        /// Puts the buttons of each type together, for a palette whose stored order
        /// no longer has them so: one saved before D252 eleventh amendment, when all
        /// attributes counted as one type, or one holding an attribute whose Type was
        /// changed after its button was put on. The types keep the order of their
        /// first buttons, and the buttons of one type keep their order among
        /// themselves; a button whose type changed lands among the buttons of its new
        /// type. Returns true when the order changed.
        /// </summary>
        public bool GatherByType(Func<PaletteReference, string> typeOf)
        {
            ArgumentNullException.ThrowIfNull(typeOf);

            var typesInOrder = new List<string>();
            var buttonsOfType = new Dictionary<string, List<PaletteReference>>(StringComparer.Ordinal);
            foreach (var button in Buttons)
            {
                string type = typeOf(button);
                if (!buttonsOfType.TryGetValue(type, out var ofType))
                {
                    ofType = new List<PaletteReference>();
                    buttonsOfType[type] = ofType;
                    typesInOrder.Add(type);
                }
                ofType.Add(button);
            }

            var gathered = typesInOrder.SelectMany(type => buttonsOfType[type]).ToList();

            bool changed = false;
            for (int i = 0; i < gathered.Count && !changed; i++)
                changed = !ReferenceEquals(gathered[i], Buttons[i]);
            if (!changed) return false;

            Buttons.Clear();
            Buttons.AddRange(gathered);
            return true;
        }

        /// <summary>
        /// Removes the button holding this reference. Returns true when the palette
        /// changed.
        /// </summary>
        public bool Remove(PaletteReference reference)
        {
            int index = Buttons.IndexOf(reference);
            if (index < 0) return false;

            Buttons.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Whether a button here stands for this attribute. The name is compared without
        /// regard to letter case, as both trees compare it when they look an attribute up.
        /// </summary>
        public bool HoldsButtonOf(PaletteReference attribute) =>
            Buttons.Any(button => button.NamesSameAttributeAs(attribute));

        /// <summary>
        /// Takes off every button that stands for this attribute, one of the palette's own
        /// entries included: the attribute itself is being deleted (D258 fourteenth
        /// amendment), and a button without one draws nothing. Returns how many went.
        /// </summary>
        public int RemoveButtonsOf(PaletteReference attribute) =>
            Buttons.RemoveAll(button => button.NamesSameAttributeAs(attribute));

        /// <summary>
        /// Moves the button at <paramref name="fromIndex"/> so that it sits at
        /// <paramref name="toIndex"/> in the flow order. A button moves among the
        /// buttons of its type only (his order 2026-10-22). Out-of-range indices, a
        /// move past the buttons of its type, and a move to where the button already
        /// is all leave the palette alone and return false. <paramref name="typeOf"/>
        /// is the function <see cref="TryAdd"/> takes.
        /// </summary>
        public bool Move(int fromIndex, int toIndex, Func<PaletteReference, string> typeOf)
        {
            if (fromIndex < 0 || fromIndex >= Buttons.Count) return false;
            if (toIndex < 0 || toIndex >= Buttons.Count) return false;
            if (fromIndex == toIndex) return false;
            if (!CanMove(fromIndex, toIndex, typeOf)) return false;

            var moved = Buttons[fromIndex];
            Buttons.RemoveAt(fromIndex);
            Buttons.Insert(toIndex, moved);
            return true;
        }

        /// <summary>
        /// Whether the button at <paramref name="fromIndex"/> may move to
        /// <paramref name="toIndex"/>: both in range, and every button from the one
        /// to the other of the same type, so the move keeps it among the buttons of
        /// its type. <paramref name="typeOf"/> is the function <see cref="TryAdd"/>
        /// takes.
        /// </summary>
        public bool CanMove(int fromIndex, int toIndex, Func<PaletteReference, string> typeOf)
        {
            ArgumentNullException.ThrowIfNull(typeOf);
            if (fromIndex < 0 || fromIndex >= Buttons.Count) return false;
            if (toIndex < 0 || toIndex >= Buttons.Count) return false;

            string type = typeOf(Buttons[fromIndex]);
            for (int i = Math.Min(fromIndex, toIndex); i <= Math.Max(fromIndex, toIndex); i++)
                if (typeOf(Buttons[i]) != type) return false;
            return true;
        }

        /// <summary>
        /// The palette's own entries: every button the user did not add
        /// (<see cref="PaletteReference.AddedByUser"/> false). On a saved System
        /// palette these are the buttons that can never be removed (D252 fourteenth
        /// amendment).
        /// </summary>
        public IReadOnlyList<PaletteReference> OwnEntries() =>
            Buttons.Where(b => !b.AddedByUser).ToList();

        /// <summary>
        /// Marks who added each button, as a System palette is saved (D252 fourteenth
        /// amendment). <paramref name="ownEntriesWhenOpened"/> are the own entries of
        /// the saved System palette this one was opened from (empty for a palette begun
        /// afresh); they stay its own entries. A button the user added earlier stays
        /// added by the user. Every other button — one put on since — is marked added by
        /// the user when <paramref name="asUserAdditions"/> (the palette was opened from
        /// the system store and is User Extensible), and otherwise becomes one of the
        /// palette's own entries.
        /// </summary>
        public void MarkWhoAdded(IReadOnlyCollection<PaletteReference> ownEntriesWhenOpened, bool asUserAdditions)
        {
            ArgumentNullException.ThrowIfNull(ownEntriesWhenOpened);
            var own = new HashSet<PaletteReference>(ownEntriesWhenOpened);
            foreach (var button in Buttons)
            {
                if (own.Contains(button)) button.AddedByUser = false;
                else if (!button.AddedByUser) button.AddedByUser = asUserAdditions;
            }
        }

        /// <summary>
        /// Every reference this palette holds that its own scope forbids — empty for
        /// a Local palette, and for a System palette every Local reference on it.
        /// A System palette should never hold one; this reports the case rather than
        /// discarding data silently when an older or hand-edited file carries it.
        /// </summary>
        public IReadOnlyList<PaletteReference> ForbiddenReferences() =>
            Buttons.Where(b => !CanHold(b)).ToList();

        /// <summary>
        /// The one line the Assets panel shows under the palette's name: how many
        /// buttons it holds, the button height, and whether it is user extensible.
        /// </summary>
        public string DescribeBriefly()
        {
            string buttons = $"{Buttons.Count} button{(Buttons.Count == 1 ? "" : "s")}";
            string extensible = IsUserExtensible ? "  ·  user extensible" : "";
            return $"{buttons}  ·  height {ButtonHeight:0}{extensible}";
        }

        /// <summary>A deep, independent copy — every reference cloned.</summary>
        public PaletteDefinition Clone() => new()
        {
            Name = Name,
            Scope = Scope,
            ButtonHeight = ButtonHeight,
            // The choice itself, not what a Local palette reads: the copy of a Local
            // palette switched back to System reads the choice as the original would.
            _extensibleAsSystemPalette = _extensibleAsSystemPalette,
            Buttons = Buttons.Select(b => b.Clone()).ToList(),
        };

        /// <summary>
        /// Takes over every property of <paramref name="other"/>, by copy, without
        /// becoming a different object: its name, tree, button height, the System
        /// palette's extensibility choice and every button. The Palette Creation
        /// Studio's Undo and Redo put a recorded state back this way (D258 seventh
        /// amendment).
        /// </summary>
        public void CopyFrom(PaletteDefinition other)
        {
            ArgumentNullException.ThrowIfNull(other);
            if (ReferenceEquals(other, this)) return;
            Name = other.Name;
            Scope = other.Scope;
            ButtonHeight = other.ButtonHeight;
            _extensibleAsSystemPalette = other._extensibleAsSystemPalette;
            Buttons = other.Buttons.Select(b => b.Clone()).ToList();
        }

        public override string ToString() =>
            $"{Scope} palette \"{Name}\" ({Buttons.Count} button{(Buttons.Count == 1 ? "" : "s")})";
    }
}
