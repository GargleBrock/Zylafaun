using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using AtBar = AlphaTab.Model.Bar;
using AtBeat = AlphaTab.Model.Beat;
using AtKeySignature = AlphaTab.Model.KeySignature;
using AtVoice = AlphaTab.Model.Voice;

namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Read by the .NET runtime by its name (the runtime's own DispatchProxy makes one the same
    /// way): an assembly carrying it may use the named assembly's internal types. Carried only by
    /// the small assembly <see cref="Zylafaun.Services.Notation.EngravedKeyChanges"/> makes in memory.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class IgnoresAccessChecksToAttribute : Attribute
    {
        public IgnoresAccessChecksToAttribute(string assemblyName) => AssemblyName = assemblyName;
        public string AssemblyName { get; }
    }
}

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Draws a key or mode that changes INSIDE a measure before the note it changes at (D399
    /// seventh amendment, 2026-12-12; his report: "Clicking on any event inside that measure, is
    /// supposed to set the place where the key signature is to be shown and to begin to be applied.
    /// It does not. The key signatures are always placed at the beginning of the measure").
    ///
    /// <para>alphaTab holds one key signature per bar. Its layout, though, sets whatever stands
    /// before a beat from left to right (<c>ScoreBeatPreNotesGlyph</c>: the accidentals), and gives
    /// that width room on every staff. So the changed key's signature is put there, first, as the
    /// engine's own key-signature glyph: naturals where C follows sharps or flats, the new sharps
    /// or flats, or the mode's letter. From that beat to the bar's end the accidentals are read
    /// against the new signature, with none yet drawn. The bar after draws no change of its own:
    /// it was shown already (at a line's start it draws its signature as every bar does).</para>
    ///
    /// <para>The engine's layout classes are internal, and nothing is called between a bar's
    /// creation and its layout, so three of them are extended in memory: the factory of the
    /// standard staff's bars, its bar, and the group before a beat. Each only calls the hooks below
    /// around the engine's own method. Only a bar holding a change, and the bar after it, is
    /// made of the extended class; every other bar is the engine's own. Pinned to alphaTab 1.8.3
    /// like <see cref="EngravedModeLetters"/>: where a member is missing nothing is installed
    /// (<see cref="IsInstalled"/>), and the change shows from the next bar, as before.</para>
    /// </summary>
    public static class EngravedKeyChanges
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Room left of the signature, from the note before it, and right of it, before
        /// the note it changes at, in staff spaces.</summary>
        private const double LeadStaffSpaces = 1.0, TrailStaffSpaces = 0.7;

        /// <summary>One change of key or mode drawn before a beat.</summary>
        public sealed class Change
        {
            internal Change(ChantModeMark? mark, int fifths, int naturalsOf, int keyFifths, ulong offset)
            {
                Mark = mark;
                Fifths = fifths;
                NaturalsOf = naturalsOf;
                KeyFifths = keyFifths;
                Offset = offset;
            }

            /// <summary>The mode's letter it draws, or null for sharps, flats or naturals.</summary>
            public ChantModeMark? Mark { get; }

            /// <summary>The sharps (positive) or flats (negative) in force from the beat; 0 under a letter.</summary>
            public int Fifths { get; }

            /// <summary>The signature its naturals cancel, where C follows sharps or flats; else 0.</summary>
            public int NaturalsOf { get; }

            /// <summary>The mode's own signature, shown while its letter is held (D408 tenth amendment).</summary>
            public int KeyFifths { get; }

            /// <summary>Where in the measure it stands, in chronons from the measure's start.</summary>
            public ulong Offset { get; }

            /// <summary>The room the signature takes, and the room left of it, in the units of
            /// the bounds tables; 0 until it has been laid out, and where it draws nothing.</summary>
            public double Width { get; internal set; }
            public double Lead { get; internal set; }

            internal object? Glyph;
            internal object? BarRenderer;
        }

        private sealed class BarRecord
        {
            public readonly List<(AtBeat Beat, Change Change)> Changes = new();
            public bool ShownAlready;               // the bar before drew this bar's signature
            public AtKeySignature? KeyAtStart;      // while the bar is laid out
            public AtKeySignature? PreviousKey;     // while its line-start glyphs are made
        }

        private static readonly ConditionalWeakTable<AtBeat, Change> Changes = new();
        private static readonly ConditionalWeakTable<AtBar, BarRecord> Bars = new();

        private static readonly object InstallLock = new();
        private static bool _installTried;
        private static ConstructorInfo? _preNotesCtor;

        /// <summary>True once the engine's bars can draw a key inside a measure.</summary>
        public static bool IsInstalled { get; private set; }

        // ------------------------------------------------------------------ registration (score build)

        /// <summary>
        /// Registers a change drawn before <paramref name="beat"/> of <paramref name="bar"/>.
        /// </summary>
        internal static void Register(AtBar bar, AtBeat beat, Change change)
        {
            Changes.AddOrUpdate(beat, change);
            Bars.GetValue(bar, static _ => new BarRecord()).Changes.Add((beat, change));
        }

        /// <summary>The bar's signature was drawn inside the bar before it: no change is drawn at its bar line.</summary>
        internal static void RegisterShownAlready(AtBar bar)
            => Bars.GetValue(bar, static _ => new BarRecord()).ShownAlready = true;

        /// <summary>The changes drawn inside a bar, each with its beat; empty for every other bar.</summary>
        public static IReadOnlyList<(AtBeat Beat, Change Change)> In(AtBar bar)
            => bar != null && Bars.TryGetValue(bar, out var record) ? record.Changes : Array.Empty<(AtBeat, Change)>();

        /// <summary>
        /// The left button held on a mode's letter inside a bar: the mode's accidentals in the
        /// letter's place, or the letter again (D408 tenth amendment). Call on the renderer's
        /// thread; the caller repaints the bar's system. False when there is nothing to change.
        /// </summary>
        public static bool ShowAccidentals(AtBeat beat, bool show)
        {
            try
            {
                if (!Changes.TryGetValue(beat, out var change) || change.Mark == null
                    || change.Glyph == null || change.BarRenderer == null) return false;
                if (Children(change.Glyph) is not { } children) return false;
                return show
                    ? EngravedModeLetters.FillWithAccidentals(change.BarRenderer, change.Glyph, children, change.KeyFifths, beat.Voice.Bar)
                    : EngravedModeLetters.FillWithMark(change.BarRenderer, change.Glyph, children, change.Mark);
            }
            catch { return false; }
        }

        // ------------------------------------------------------------------ the hooks (engine thread)

        /// <summary>Asked by the extended factory: whether the bar needs the extended class.</summary>
        public static bool IsTouched(AtBar bar) => bar != null && Bars.TryGetValue(bar, out _);

        /// <summary>Before the bar is laid out: the key at its start is remembered.</summary>
        public static void BeforeLayout(object barRenderer)
        {
            if (BarOf(barRenderer) is { } bar && Bars.TryGetValue(bar, out var record)) record.KeyAtStart = bar.KeySignature;
        }

        /// <summary>After the bar is laid out: the key at its start stands again.</summary>
        public static void AfterLayout(object barRenderer)
        {
            if (BarOf(barRenderer) is { } bar && Bars.TryGetValue(bar, out var record) && record.KeyAtStart is { } key)
            {
                bar.KeySignature = key;
                record.KeyAtStart = null;
            }
        }

        /// <summary>Before the bar's clef, key and time are made: the bar before it reads as
        /// standing in this bar's key already, where the change was drawn inside it.</summary>
        public static void BeforeLineGlyphs(object barRenderer)
        {
            if (BarOf(barRenderer) is not { } bar || !Bars.TryGetValue(bar, out var record)
                || !record.ShownAlready || bar.PreviousBar is not { } previous) return;
            record.PreviousKey = previous.KeySignature;
            previous.KeySignature = bar.KeySignature;
        }

        /// <summary>After them: the bar before it stands in its own key again.</summary>
        public static void AfterLineGlyphs(object barRenderer)
        {
            if (BarOf(barRenderer) is not { } bar || !Bars.TryGetValue(bar, out var record)
                || record.PreviousKey is not { } key || bar.PreviousBar is not { } previous) return;
            previous.KeySignature = key;
            record.PreviousKey = null;
        }

        /// <summary>After a voice's beats are made and before they are laid out: the beat a change
        /// stands before takes the extended group in place of the engine's.</summary>
        public static void AfterVoiceGlyphs(object barRenderer, AtVoice voice)
        {
            try
            {
                if (_preNotesCtor == null || BarOf(barRenderer) is not { } bar || !Bars.TryGetValue(bar, out var record)) return;
                foreach (var (beat, _) in record.Changes)
                {
                    if (!ReferenceEquals(beat.Voice, voice)) continue;
                    var container = barRenderer.GetType().GetMethod("GetBeatContainer", Any)?.Invoke(barRenderer, new object[] { beat });
                    container?.GetType().GetProperty("PreNotes", Any)?.SetValue(container, _preNotesCtor.Invoke(null));
                }
            }
            catch (Exception ex) { Report("placing", ex); }
        }

        /// <summary>
        /// Before the group in front of the changed beat is laid out: the new key is in force for
        /// the accidentals from here on, none drawn yet, and its signature stands first in the group.
        /// </summary>
        public static void BeforePreNotes(object preNotes)
        {
            try
            {
                var container = preNotes.GetType().GetProperty("Container", Any)?.GetValue(preNotes);
                var barRenderer = preNotes.GetType().GetProperty("Renderer", Any)?.GetValue(preNotes);
                if (container?.GetType().GetProperty("Beat", Any)?.GetValue(container) is not AtBeat beat || barRenderer == null
                    || !Changes.TryGetValue(beat, out var change) || BarOf(barRenderer) is not { } bar) return;

                bar.KeySignature = (AtKeySignature)Math.Clamp(change.Fifths, -7, 7);
                var helper = barRenderer.GetType().GetProperty("AccidentalHelper", Any)?.GetValue(barRenderer);
                var drawn = helper?.GetType().GetField("_registeredAccidentals", Any)?.GetValue(helper);
                drawn?.GetType().GetMethod("Clear", Type.EmptyTypes)?.Invoke(drawn, null);

                change.Width = 0;
                change.Lead = 0;
                change.Glyph = null;
                change.BarRenderer = barRenderer;
                double space = (barRenderer.GetType().GetProperty("SmuflMetrics", Any)?.GetValue(barRenderer)
                    as AlphaTab.EngravingSettings)?.OneStaffSpace ?? 0;
                if (space <= 0 || Signature(barRenderer, bar, change, space) is not { } signature) return;

                var add = preNotes.GetType().GetMethod("AddNormal", Any);
                if (add == null) return;
                double size = EngravedModeLetters.SizeOf(barRenderer), lead = LeadStaffSpaces * space;
                change.Lead = lead * size;
                change.Width = Width(signature) * size;
                change.Glyph = signature;
                add.Invoke(preNotes, new[] { Spacing(lead) });
                add.Invoke(preNotes, new[] { signature });
                add.Invoke(preNotes, new[] { Spacing(TrailStaffSpaces * space) });
            }
            catch (Exception ex) { Report("drawing", ex); }
        }

        // ------------------------------------------------------------------ the signature

        // The engine's own key-signature glyph filled with the change, its width set; null where
        // the change draws nothing (from a mode's letter to C).
        private static object? Signature(object barRenderer, AtBar bar, Change change, double space)
        {
            var group = Activator.CreateInstance(EngineType("AlphaTab.Rendering.Glyphs.KeySignatureGlyph"), nonPublic: true)!;
            var type = group.GetType();
            type.GetProperty("Renderer", Any)?.SetValue(group, barRenderer);
            double gap = 0.1 * space;
            if (barRenderer.GetType().GetProperty("SmuflMetrics", Any)?.GetValue(barRenderer) is AlphaTab.EngravingSettings metrics)
                gap = Convert.ToDouble(metrics.GetType().GetProperty("AccidentalPadding", Any)?.GetValue(metrics) ?? gap);
            type.GetProperty("Gap", Any)?.SetValue(group, gap);

            if (change.Mark is { } mark)
            {
                if (!EngravedModeLetters.EnsureFont() || Children(group) is not { } children) return null;
                SetWidth(group, ChantModeLetter.WidthStaffSpaces(mark) * space + gap);
                return EngravedModeLetters.FillWithMark(barRenderer, group, children, mark) ? group : null;
            }

            var add = type.GetMethod("AddGlyph", Any);
            if (add == null) return null;
            foreach (var glyph in EngravedModeLetters.AccidentalGlyphs(barRenderer, bar, change.NaturalsOf, AlphaTab.Model.AccidentalType.Natural)
                         .Concat(EngravedModeLetters.AccidentalGlyphs(barRenderer, bar, change.Fifths,
                             change.Fifths > 0 ? AlphaTab.Model.AccidentalType.Sharp : AlphaTab.Model.AccidentalType.Flat)))
                add.Invoke(group, new[] { glyph });
            return Width(group) > 0 ? group : null;
        }

        private static object Spacing(double width)
            => Activator.CreateInstance(EngineType("AlphaTab.Rendering.Glyphs.SpacingGlyph"), Any, null, new object[] { 0.0, 0.0, width }, null)!;

        private static double Width(object glyph)
            => Convert.ToDouble(glyph.GetType().GetProperty("Width", Any)?.GetValue(glyph) ?? 0.0);

        private static void SetWidth(object glyph, double width)
            => glyph.GetType().GetProperty("Width", Any)?.SetValue(glyph, width);

        private static IList? Children(object glyph) => glyph.GetType().GetProperty("Glyphs", Any)?.GetValue(glyph) as IList;

        private static AtBar? BarOf(object barRenderer) => barRenderer.GetType().GetProperty("Bar", Any)?.GetValue(barRenderer) as AtBar;

        private static Type EngineType(string name)
            => typeof(AtBar).Assembly.GetType(name) ?? throw new TypeLoadException("alphaTab has no " + name);

        private static bool _reported;
        private static void Report(string what, Exception ex)
        {
            if (_reported) return;   // once: a layout calls this for every change
            _reported = true;
            TraceLogger.LogInspectorEvent("Notation", $"A key change inside a measure: {what} it failed: {(ex.InnerException ?? ex).Message}");
        }

        // ------------------------------------------------------------------ the extended classes

        /// <summary>
        /// Puts the extended factory in the place of the engine's for the standard staff, once.
        /// Call before any score is laid out (the engine reads its factories while it lays out).
        /// </summary>
        public static bool Install()
        {
            lock (InstallLock)
            {
                if (_installTried) return IsInstalled;
                _installTried = true;
                try
                {
                    var factories = typeof(AlphaTab.Environment)
                        .GetProperty("DefaultRenderers", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                        ?.GetValue(null) as IList;
                    var factoryBase = EngineType("AlphaTab.Rendering.ScoreBarRendererFactory");
                    if (factories == null) return false;
                    int at = -1;
                    for (int i = 0; i < factories.Count; i++) if (factories[i]?.GetType() == factoryBase) at = i;
                    if (at < 0) return false;
                    var old = factories[at]!;

                    var module = AssemblyBuilder
                        .DefineDynamicAssembly(new AssemblyName("Zylafaun.EngravedKeyChanges"), AssemblyBuilderAccess.Run,
                            new[] { new CustomAttributeBuilder(
                                typeof(IgnoresAccessChecksToAttribute).GetConstructor(new[] { typeof(string) })!,
                                new object[] { typeof(AtBar).Assembly.GetName().Name! }) })
                        .DefineDynamicModule("Zylafaun.EngravedKeyChanges");

                    var preNotes = ExtendPreNotes(module);
                    var barRenderer = ExtendBarRenderer(module);
                    var factory = ExtendFactory(module, factoryBase, barRenderer.GetConstructors()[0]);

                    var bands = factoryBase.GetProperty("EffectBands", Any)!.GetValue(old);
                    var made = factory.GetConstructors()[0].Invoke(new[] { bands });
                    foreach (string name in new[] { "HideOnMultiTrack", "HideOnPercussionTrack" })
                        if (factoryBase.GetProperty(name, Any) is { CanWrite: true } p) p.SetValue(made, p.GetValue(old));

                    _preNotesCtor = preNotes.GetConstructor(Type.EmptyTypes);
                    factories[at] = made;
                    IsInstalled = _preNotesCtor != null;
                }
                catch (Exception ex)
                {
                    InstallError = ex;
                    TraceLogger.LogInspectorEvent("Notation",
                        "A key change inside a measure will show from the next one: the engraving engine could not be extended: " + ex.Message);
                }
                return IsInstalled;
            }
        }

        /// <summary>Why <see cref="Install"/> failed, if it did (tests).</summary>
        internal static Exception? InstallError { get; private set; }

        private static MethodInfo Hook(string name) => typeof(EngravedKeyChanges).GetMethod(name, BindingFlags.Public | BindingFlags.Static)!;

        private static MethodInfo EngineMethod(Type type, string name, params Type[] parameters)
            => type.GetMethod(name, Any, null, parameters, null) ?? throw new MissingMethodException(type.Name, name);

        // A constructor passing every argument on to the base class's.
        private static void PassOnConstructor(TypeBuilder type, ConstructorInfo toBase)
        {
            var parameters = toBase.GetParameters().Select(p => p.ParameterType).ToArray();
            var il = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, parameters).GetILGenerator();
            for (int i = 0; i <= parameters.Length; i++) il.Emit(OpCodes.Ldarg, (short)i);
            il.Emit(OpCodes.Call, toBase);
            il.Emit(OpCodes.Ret);
        }

        // An override: the hook before (given this object), the base class's method, the hook
        // after (given this object and, where asked, the method's own argument).
        private static void Override(TypeBuilder type, MethodInfo method, string? before, string? after, bool afterTakesArgument = false)
        {
            var parameters = method.GetParameters().Select(p => p.ParameterType).ToArray();
            var access = method.Attributes & MethodAttributes.MemberAccessMask;
            var made = type.DefineMethod(method.Name, access | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                method.ReturnType, parameters);
            var il = made.GetILGenerator();
            if (before != null) { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, Hook(before)); }
            for (int i = 0; i <= parameters.Length; i++) il.Emit(OpCodes.Ldarg, (short)i);
            il.Emit(OpCodes.Call, method);
            if (after != null)
            {
                il.Emit(OpCodes.Ldarg_0);
                if (afterTakesArgument) il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Call, Hook(after));
            }
            il.Emit(OpCodes.Ret);
        }

        private static Type ExtendPreNotes(ModuleBuilder module)
        {
            var parent = EngineType("AlphaTab.Rendering.Glyphs.ScoreBeatPreNotesGlyph");
            var type = module.DefineType("KeyChangePreNotesGlyph", TypeAttributes.Public | TypeAttributes.Class, parent);
            PassOnConstructor(type, parent.GetConstructors()[0]);
            Override(type, EngineMethod(parent, "DoLayout"), nameof(BeforePreNotes), null);
            return type.CreateType();
        }

        private static Type ExtendBarRenderer(ModuleBuilder module)
        {
            var parent = EngineType("AlphaTab.Rendering.ScoreBarRenderer");
            var type = module.DefineType("KeyChangeScoreBarRenderer", TypeAttributes.Public | TypeAttributes.Class, parent);
            PassOnConstructor(type, parent.GetConstructors()[0]);
            Override(type, EngineMethod(parent, "DoLayout"), nameof(BeforeLayout), nameof(AfterLayout));
            Override(type, EngineMethod(parent, "CreateLinePreBeatGlyphs"), nameof(BeforeLineGlyphs), nameof(AfterLineGlyphs));
            Override(type, EngineMethod(parent, "CreateVoiceGlyphs", typeof(AtVoice)), null, nameof(AfterVoiceGlyphs), afterTakesArgument: true);
            return type.CreateType();
        }

        private static Type ExtendFactory(ModuleBuilder module, Type parent, ConstructorInfo barRenderer)
        {
            var type = module.DefineType("KeyChangeScoreBarRendererFactory", TypeAttributes.Public | TypeAttributes.Class, parent);
            PassOnConstructor(type, parent.GetConstructors()[0]);
            var create = EngineMethod(parent, "Create", typeof(AlphaTab.Rendering.ScoreRenderer), typeof(AtBar));
            var made = type.DefineMethod("Create", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                create.ReturnType, create.GetParameters().Select(p => p.ParameterType).ToArray());
            var il = made.GetILGenerator();
            var engines = il.DefineLabel();
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, Hook(nameof(IsTouched)));
            il.Emit(OpCodes.Brfalse, engines);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Newobj, barRenderer);
            il.Emit(OpCodes.Ret);
            il.MarkLabel(engines);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, create);
            il.Emit(OpCodes.Ret);
            return type.CreateType();
        }
    }
}
