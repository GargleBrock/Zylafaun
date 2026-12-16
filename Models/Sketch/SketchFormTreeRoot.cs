using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// An <see cref="INavigableTreeRoot"/> built from a sketch's
    /// <see cref="FormDefinition"/>, so the sketch timeline's nested members are
    /// shown in the 3D Navigator as the composition tree they map onto (his order
    /// of 2026-08-01: "These nested lists map directly onto a composition tree
    /// structure. The navigator window should open up and show the tree as it is
    /// built with Sheaf Nodes").
    ///
    /// <para>
    /// The nodes ARE <see cref="Sheaf"/> nodes, segmented through
    /// <see cref="Sheaf.Express(IEnumerable{Sheaf}, bool)"/> with contiguity
    /// validation on — the same construction the composer's own form-tree uses.
    /// Each timeline member becomes one child sheaf of the member holding it: a
    /// top-level member is a child of the root, a division's sections are its
    /// children, and a section's subsections are its children in turn.
    /// </para>
    ///
    /// <para>
    /// SPANS. The sketch carries no durations — a member's
    /// <see cref="FormSection.RelativeWeight"/> is a proportional claim and never
    /// a length (the standing no-duration-squeeze rule). A sheaf, though, is a
    /// temporal span, so the weights are mapped onto an ABSTRACT span: the root
    /// spans <see cref="RootSpan"/> units and each level divides its parent's span
    /// by the members' shares of that level's weight, exactly as the timeline
    /// divides the strip. The unit is not a duration and nothing reads it as one;
    /// it exists so the tree has the tiling a sheaf requires.
    /// </para>
    ///
    /// <para>
    /// A single instance is kept by the sketch view for as long as one composition
    /// is bound, and <see cref="Rebuild"/> updates it in place; the Navigator
    /// listens for <see cref="INotifyPropertyChanged"/> on RootNode and refreshes
    /// without re-framing the camera, so the tree grows under the eye as the
    /// sketch is built.
    /// </para>
    /// </summary>
    public sealed class SketchFormTreeRoot : INavigableTreeRoot, INotifyPropertyChanged
    {
        /// <summary>
        /// The abstract span the whole sketch covers. Large enough that twelve
        /// levels of nesting (<see cref="FormSection.MaxNestingDepth"/>) still
        /// leave every member a span of its own after the divisions by weight.
        /// It is not a duration — see the class summary.
        /// </summary>
        public const ulong RootSpan = 1_000_000_000_000;

        private string _displayName;
        private DeepStructureNode _rootNode;

        /// <summary>
        /// Which sheaf node stands for which timeline member, so the sketch can
        /// say where it is standing and have the Navigator light the same place
        /// (his order of 2026-08-02: "as I go through the sketch, going through
        /// different divisions and down into sections, the corresponding sheave
        /// nodes on the tree should highlight"). Keyed by REFERENCE — two
        /// sections with the same name and weight are still two members — and
        /// replaced whole on every rebuild, since a rebuild makes new nodes.
        /// </summary>
        private Dictionary<FormTimelineMember, DeepStructureNode> _nodeByMember;

        /// <summary>
        /// What the tree was last built from, in one string: the members' kinds,
        /// names and weights in order. The sketch view rebuilds on every edit,
        /// including edits that change nothing structural (a selection, a scroll,
        /// a re-layout), and a rebuild that produced an identical tree would still
        /// make the Navigator throw its scene away and build it again. Comparing
        /// this first keeps the Navigator still unless the structure really moved.
        /// </summary>
        private string _signature;

        public string DisplayName
        {
            get => _displayName;
            private set { if (_displayName != value) { _displayName = value; OnPropertyChanged(); } }
        }

        public DeepStructureNode RootNode
        {
            get => _rootNode;
            private set { if (!ReferenceEquals(_rootNode, value)) { _rootNode = value; OnPropertyChanged(); } }
        }

        public NavigableRootKind RootKind => NavigableRootKind.Composition;

        private SketchFormTreeRoot(
            string displayName, DeepStructureNode rootNode, string signature,
            Dictionary<FormTimelineMember, DeepStructureNode> nodeByMember)
        {
            _displayName = displayName;
            _rootNode = rootNode;
            _signature = signature;
            _nodeByMember = nodeByMember;
        }

        public void RecalculateDeepStructureDistances() => RootNode.CalculateDistanceToSurface();

        /// <summary>
        /// The sheaf node standing for a timeline member, or null for a member
        /// this tree was not built from — which includes every member of a form
        /// edited since the last <see cref="Rebuild"/>.
        /// </summary>
        public DeepStructureNode? NodeFor(FormTimelineMember? member) =>
            member != null && _nodeByMember.TryGetValue(member, out var node) ? node : null;

        /// <summary>
        /// Forgets the last-built signature, so the next <see cref="Rebuild"/>
        /// rebuilds even when nothing the signature records has moved. An undo
        /// restore (D199) replaces every member OBJECT while the members' kinds,
        /// names and weights may be identical — the signature would call that
        /// unchanged and leave the reference-keyed node index pointing at
        /// members no longer in the form.
        /// </summary>
        public void ForceNextRebuild() => _signature = "";

        /// <summary>
        /// Builds a tree root from a sketch form. Returns null when the form holds
        /// no members — an empty sketch has no tree to show.
        /// </summary>
        public static SketchFormTreeRoot? From(string displayName, FormDefinition form)
        {
            if (form == null) throw new ArgumentNullException(nameof(form));
            if (form.Members.Count == 0) return null;

            var index = NewIndex();
            return new SketchFormTreeRoot(
                NameOrDefault(displayName),
                BuildTree(displayName, form, index),
                SignatureOf(displayName, form),
                index);
        }

        private static Dictionary<FormTimelineMember, DeepStructureNode> NewIndex() =>
            new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Rebuilds the tree in place from the form as it now stands. Returns true
        /// when the tree actually changed — a caller can take that as "the
        /// Navigator has been given something new". Returns false when nothing
        /// structural has moved since the last build, and leaves the tree exactly as
        /// it was. A form emptied of its members rebuilds to the root alone, the
        /// undivided composition (his report 2026-11-25: Delete All Children on the
        /// Navigator's root emptied the Sketch, but the Navigator kept showing the
        /// sections, since an empty form was not rebuilt at all).
        /// </summary>
        public bool Rebuild(string displayName, FormDefinition form)
        {
            if (form == null) throw new ArgumentNullException(nameof(form));

            string signature = SignatureOf(displayName, form);
            if (string.Equals(signature, _signature, StringComparison.Ordinal)) return false;

            var index = NewIndex();
            var rebuilt = BuildTree(displayName, form, index);

            _signature = signature;
            _nodeByMember = index;
            DisplayName = NameOrDefault(displayName);
            RootNode = rebuilt;
            return true;
        }

        private static string NameOrDefault(string displayName) =>
            string.IsNullOrWhiteSpace(displayName) ? "Sketch" : displayName;

        // -- Building ---------------------------------------------------------

        private static DeepStructureNode BuildTree(
            string displayName, FormDefinition form,
            Dictionary<FormTimelineMember, DeepStructureNode> index)
        {
            var root = new Sheaf
            {
                Name = NameOrDefault(displayName),
                Offset = 0,
                Length = RootSpan,
                Role = "Foundation",
                IsUserAuthored = true,
                SourceNode = form,
            };

            Express(root, form.Members, index);

            root.BuildNavigationLinks();
            root.CalculateDistanceToSurface();
            return root;
        }

        /// <summary>
        /// Segments one sheaf into a child sheaf per member, the parent's span
        /// divided by the members' shares of the level's weight, and recurses into
        /// every member that holds members of its own.
        /// <para>
        /// The spans are allocated by CUMULATIVE rounding — each child ends where
        /// the running share says it ends — so the children tile the parent
        /// exactly whatever the weights are, which is what
        /// <see cref="Sheaf.Express(IEnumerable{Sheaf}, bool)"/> validates. A
        /// parent too short to give every child a span of its own is left a leaf
        /// rather than expressed into invalid children; at
        /// <see cref="RootSpan"/> that cannot arise from any sketch the timeline
        /// permits, and it is a guard rather than a case.
        /// </para>
        /// </summary>
        private static void Express(
            Sheaf parent, IReadOnlyList<FormTimelineMember> members,
            Dictionary<FormTimelineMember, DeepStructureNode> index)
        {
            if (members.Count == 0) return;
            if (parent.Length < (ulong)members.Count) return;

            double totalWeight = members.Sum(WeightOf);
            if (totalWeight <= 0) return;

            var children = new List<Sheaf>(members.Count);
            ulong used = 0;
            double cumulativeWeight = 0;

            for (int i = 0; i < members.Count; i++)
            {
                var member = members[i];
                cumulativeWeight += WeightOf(member);

                // The last child ends at the parent's end by construction, so the
                // rounding remainder can never leave a gap or an overrun.
                ulong end = i == members.Count - 1
                    ? parent.Length
                    : (ulong)System.Math.Round(cumulativeWeight / totalWeight * parent.Length);

                // Every child keeps a span of its own, and none may reach past the
                // parent or leave the children after it no room.
                ulong floor = used + 1;
                ulong ceiling = parent.Length - (ulong)(members.Count - 1 - i);
                if (end < floor) end = floor;
                if (end > ceiling) end = ceiling;

                var child = BuildMember(member, used, end - used);
                index[member] = child;
                children.Add(child);
                used = end;
            }

            parent.Express(children, validateContiguity: true);

            for (int i = 0; i < members.Count; i++)
            {
                var held = ChildrenOf(members[i]);
                if (held is { Count: > 0 })
                    Express(children[i], held, index);
            }
        }

        private static Sheaf BuildMember(FormTimelineMember member, ulong offset, ulong length) => new()
        {
            Name = NameOf(member),
            Offset = offset,
            Length = length,
            Role = member is FormDivision ? "Division" : "Section",
            IsUserAuthored = true,
            SourceNode = member,
        };

        /// <summary>
        /// The members a member holds: a division's sections, a section's
        /// subsections. Empty for a member holding none.
        /// </summary>
        private static IReadOnlyList<FormTimelineMember>? ChildrenOf(FormTimelineMember member) => member switch
        {
            FormDivision division => division.Sections,
            FormSection section => section.Subsections,
            _ => null,
        };

        /// <summary>
        /// A member's claim on the level it stands in — the same claim the
        /// timeline lays out (ruling D55: a division has its own, a section has
        /// its own, and what is put inside either changes neither).
        /// </summary>
        private static double WeightOf(FormTimelineMember member) => member switch
        {
            FormDivision division => System.Math.Max(0.05, division.EffectiveWeight),
            FormSection section => System.Math.Max(0.05, section.RelativeWeight),
            _ => 1.0,
        };

        /// <summary>
        /// What the node is called in the Navigator: the member's own name, or its
        /// kind when it has not been named yet, so an unnamed section is never a
        /// nameless node.
        /// </summary>
        private static string NameOf(FormTimelineMember member) => member switch
        {
            FormDivision division => string.IsNullOrWhiteSpace(division.Label) ? "Division" : division.Label,
            FormSection section => string.IsNullOrWhiteSpace(section.Label)
                ? (section.Kind == FormSectionKind.Custom ? "Section" : section.Kind.ToString())
                : section.Label,
            _ => "Member",
        };

        // -- Change detection -------------------------------------------------

        private static string SignatureOf(string displayName, FormDefinition form)
        {
            var text = new StringBuilder();
            text.Append(displayName).Append('|');
            AppendLevel(text, form.Members);
            return text.ToString();
        }

        private static void AppendLevel(StringBuilder text, IReadOnlyList<FormTimelineMember> members)
        {
            text.Append('(');
            foreach (var member in members)
            {
                text.Append(member is FormDivision ? 'D' : 'S')
                    .Append(NameOf(member))
                    .Append(':')
                    .Append(WeightOf(member).ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                var held = ChildrenOf(member);
                if (held is { Count: > 0 }) AppendLevel(text, held);
                text.Append(',');
            }
            text.Append(')');
        }

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        #endregion
    }
}
