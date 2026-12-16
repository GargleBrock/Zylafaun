using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The row keypad — D388 third amendment and D390 (2026-10-21): the staff carries no
    /// controls of its own; the keypad is the one way to give a note its length or place a
    /// rest, and it works as the piano roll's does. The house layout's two palettes, NOTES
    /// and RESTS (D115), on a <see cref="KeypadControl"/> driving an
    /// <see cref="EngravedStaffControl"/>:
    /// <list type="bullet">
    /// <item>on NOTES a duration key either INSERTS a note of that length at the selected
    /// note's pitch before it (Insert, Insert all — D390 fourth and fifth amendments) or
    /// gives the selected note — its whole tied chain — that length (Resize, Resize all,
    /// Overwrite — D388 first amendment), by the lane list's entry;</item>
    /// <item>on RESTS/ARTIFACTS it places a rest of that length before the selected note —
    /// before the first note with nothing selected — the stream moving or not by the entry
    /// (D390 fifth amendment, overriding D388 second amendment's "after"); the purple keys
    /// the rests leave free do the same with an ARTIFACT (twenty-third amendment, the piano
    /// roll's layout);</item>
    /// <item>the dots are on both, with the piano roll's rule (D166): with a note selected a
    /// dot key SETS its dot count — and TAKES IT OFF when the note already carries that many
    /// (D390 fourteenth amendment), and a selected rest or artifact likewise (twenty-fifth
    /// amendment); with nothing selected, or a note under Decompose, it waits for the next
    /// duration key, LIT while it waits (twenty-fifth), and pressing it again takes it back;</item>
    /// <item>the articulation keys stand on Notes as glyphs, grayed, until the accents are
    /// built (build order slice 4);</item>
    /// <item>the small-button lane holds a DROP LIST of the five stream terms in place of
    /// the piano roll's three buttons (D390 fifth amendment, his order: "We'll put them all
    /// on a drop list at the bottom of the keypad buttons rather than the three buttons we
    /// have now"): Insert, Insert all, Resize, Resize all, Overwrite, Decompose — see
    /// <see cref="RowStreamMode"/>. The choice is the row pad's own saved setting. Under
    /// Overwrite nothing moves: a quarter given an eighth becomes an eighth and an eighth
    /// artifact (D390 twenty-first amendment). Under Decompose (D390 tenth amendment) a
    /// shorter length key splits the selected note into as many notes of that length as
    /// fit, of its pitch, a note of the remainder after them; the dots wait for the length
    /// key;</item>
    /// <item>the DELETE key on the keyboard deletes the selected note by the same entry:
    /// what follows closes up, or under Overwrite an artifact of its length stays;</item>
    /// <item>with a REST or ARTIFACT selected (D390 twenty-second amendment) a rest key
    /// makes it a rest of that length, an artifact key an artifact of that length
    /// (twenty-third), a Notes key a NOTE of that length repeating the pitch before it
    /// (twenty-fourth), and Delete takes it away by the same entry.</item>
    /// </list>
    /// No Chords or Record pages. The host window supplies the popup, the toggle
    /// and the <see cref="IKeypadHost"/> answers; this class supplies what the keys do.
    /// </summary>
    public sealed class RowKeypad
    {
        private readonly EngravedStaffControl _staff;
        private readonly KeypadControl _pad;
        private bool _rests;
        private int _pendingDots;

        public RowKeypad(EngravedStaffControl staff, KeypadControl pad)
        {
            _staff = staff;
            _pad = pad;
            _pad.CurrentMode = Build(rests: false);
        }

        /// <summary>True while the Rests palette is showing.</summary>
        public bool IsRests => _rests;

        /// <summary>The dots waiting for the next duration key, 0 when none.</summary>
        public int PendingDots => _pendingDots;

        /// <summary>Shows the Notes or the Rests palette.</summary>
        public void SwitchPalette(bool rests)
        {
            _rests = rests;
            _pad.CurrentMode = Build(rests);
            ShowPendingDots();
        }

        // A dot waiting for the next length key is shown LIT, the pad's held look (D390
        // twenty-fifth amendment: a waiting dot was invisible, so the press looked ignored).
        private void SetPendingDots(int dots)
        {
            _pendingDots = dots;
            ShowPendingDots();
        }

        private void ShowPendingDots()
            => _pad.SetLitKeys(_pendingDots switch
            {
                1 => new[] { KeypadKey.Decimal },
                2 => new[] { KeypadKey.Num0 },
                _ => null
            });

        /// <summary>
        /// Presses a key of the palette showing, as the on-screen key would be. False for a
        /// key the palette does not carry, so the host can leave it to whatever else wants it.
        /// </summary>
        public bool TryExecute(KeypadKey key)
        {
            var mode = _pad.CurrentMode;
            if (mode?.KeyDefinitions.ContainsKey(key) != true) return false;
            _pad.ExecuteKey(key);
            return true;
        }

        // ------------------------------------------------------------------ the keys

        private KeypadModeDefinition Build(bool rests)
        {
            var mode = new KeypadModeDefinition { Name = rests ? "ROW · " + RestsPaletteMode : "ROW · NOTES" };
            var stream = RowStreamModeSetting.Read();
            bool inserts = RowStreamModeSetting.Inserts(stream);
            bool decomposes = RowStreamModeSetting.Decomposes(stream);
            bool overwrite = stream == RowStreamMode.Overwrite || decomposes;

            // The lane list (D390 fifth amendment): the five stream terms, the saved one
            // shown chosen. A pick is saved and the palette rebuilt, so the keys' tooltips
            // say what a press now does.
            mode.LaneList = new KeypadLaneList
            {
                Entries = Array.ConvertAll(RowStreamModeSetting.Entries, e => e.Name),
                Selected = RowStreamModeSetting.NameOf(stream),
                ToolTip = "What a length key or a rest key does to the row's stream.",
                Picked = entry =>
                {
                    if (!RowStreamModeSetting.TryParseName(entry, out var picked)) return;
                    if (picked == RowStreamModeSetting.Read()) return;
                    if (!RowStreamModeSetting.Write(picked))
                    {
                        _pad.ShowLaneListEntry(RowStreamModeSetting.NameOf(RowStreamModeSetting.Read()));
                        return;
                    }
                    SwitchPalette(_rests);
                }
            };

            // The two palettes, as entries of the pad's drop list (D115): the Content is the
            // word shown there, matched against the end of the mode name.
            mode.KeyDefinitions[KeypadKey.FuncN] = new KeypadButtonDefinition
            {
                Content = "Notes",
                Command = new RelayCommand(_ => SwitchPalette(rests: false))
            };
            mode.KeyDefinitions[KeypadKey.FuncR] = new KeypadButtonDefinition
            {
                Content = RestsPaletteName,
                Command = new RelayCommand(_ => SwitchPalette(rests: true))
            };

            if (rests)
            {
                // D390 twenty-third amendment (his order 2026-11-04: "we need artifacts on the
                // rest page also"): the artifacts on the keys the rests leave free, drawn in the
                // artifact purple — the piano roll's own Rests/Artifacts layout (D380 first
                // amendment).
                foreach (var entry in KeypadDurationLayout.Artifacts)
                {
                    int baseNote = entry.BaseNote;
                    var glyph = Glyph(entry.Glyph, 24);
                    glyph.Foreground = ArtifactGlyphBrush;
                    mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                    {
                        Content = glyph,
                        ToolTip = overwrite
                            ? $"Places a {DurationName(baseNote)} artifact over the selected note's start, or makes the selected rest or artifact a {DurationName(baseNote)} artifact; nothing moves."
                            : $"Places a {DurationName(baseNote)} artifact before the selected note, or makes the selected rest or artifact a {DurationName(baseNote)} artifact; what follows moves.",
                        Command = new RelayCommand(_ => PlaceRest(baseNote, artifact: true), _ => _staff.MeasureCount > 0)
                    };
                }
            }

            foreach (var entry in rests ? KeypadDurationLayout.Rests : KeypadDurationLayout.Notes)
            {
                int baseNote = entry.BaseNote;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = Glyph(entry.Glyph, rests ? 24 : 28),
                    ToolTip = rests
                        ? (overwrite
                            ? $"Places a {DurationName(baseNote)} rest over the selected note's start, or makes the selected rest or artifact a {DurationName(baseNote)} rest; nothing moves."
                            : $"Places a {DurationName(baseNote)} rest before the selected note, or makes the selected rest or artifact a {DurationName(baseNote)} rest; what follows moves.")
                        : (inserts
                            ? $"Inserts a {DurationName(baseNote)} note, same pitch, before the selected note."
                            : decomposes
                            ? $"Splits the selected note into {DurationName(baseNote)} notes of its pitch; nothing moves."
                            : overwrite
                                ? $"The selected note takes a {DurationName(baseNote)} note's length; nothing moves."
                                : $"The selected note takes a {DurationName(baseNote)} note's length; what follows moves.")
                          + $" A selected rest or artifact becomes a {DurationName(baseNote)} note repeating the pitch before it.",
                    Command = rests
                        ? new RelayCommand(_ => PlaceRest(baseNote), _ => _staff.MeasureCount > 0)
                        : new RelayCommand(_ => SetLength(baseNote), _ => _staff.SelectedNote != null || _staff.SelectedRest != null)
                };
            }

            mode.KeyDefinitions[KeypadKey.Decimal] = new KeypadButtonDefinition
            {
                Content = Glyph("·", 28),
                ToolTip = "One dot on the selected note, rest or artifact; again takes it off. Under Decompose, or with nothing selected, it waits lit for the next length key.",
                Command = new RelayCommand(_ => Dots(1))
            };
            mode.KeyDefinitions[KeypadKey.Num0] = new KeypadButtonDefinition
            {
                Content = Glyph("··", 28),
                ToolTip = "Two dots on the selected note, rest or artifact; again takes them off. Under Decompose, or with nothing selected, they wait lit for the next length key.",
                Command = new RelayCommand(_ => Dots(2))
            };

            if (!rests)
            {
                // The accents: glyphs on the keys he named (D115 second amendment), grayed
                // until slice 4 wires them to the note model and the engraver.
                foreach (var entry in KeypadDurationLayout.Articulations)
                {
                    mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                    {
                        Content = entry.Shape == KeypadDurationLayout.ArticulationShape.FontGlyph
                            ? Glyph(entry.Glyph, 28)
                            : PianoRollViewModel.DrawArticulation(entry.Shape),
                        ToolTip = $"{entry.Name}: not built yet, so it cannot be applied from here.",
                        Command = new RelayCommand(_ => { }, _ => false)
                    };
                }
            }

            return mode;
        }

        private void SetLength(int baseNote)
        {
            var length = new MetricLength(baseNote, _pendingDots);
            SetPendingDots(0);
            var stream = ReadLane();
            // D390 twenty-fourth amendment: a rest or artifact selected becomes a note of the
            // length, whatever the entry; the entry decides only whether what follows moves.
            if (_staff.SelectedRest != null) _staff.SetSelectedRestToNote(length);
            else if (RowStreamModeSetting.Inserts(stream)) _staff.InsertNote(length);
            else if (RowStreamModeSetting.Decomposes(stream)) _staff.DecomposeSelected(length);
            else _staff.SetSelectedLength(length);
        }

        /// <summary>
        /// The keyboard's Delete key: the selected note goes by the lane list's entry
        /// (D390 fifth amendment), or the selected rest or artifact (twenty-second
        /// amendment). False with nothing selected.
        /// </summary>
        public bool DeleteSelected()
        {
            ReadLane();
            return _staff.SelectedRest != null ? _staff.DeleteSelectedRest() : _staff.DeleteSelected();
        }

        // A rest key: with a rest or artifact selected it takes the length as a rest (D390
        // twenty-second amendment); otherwise a rest is placed before the selected note. An
        // artifact key does the same with an artifact (twenty-third amendment).
        private void PlaceRest(int baseNote, bool artifact = false)
        {
            var length = new MetricLength(baseNote, _pendingDots);
            SetPendingDots(0);
            ReadLane();
            if (_staff.SelectedRest != null) _staff.SetSelectedRestLength(length, artifact);
            else _staff.PlaceRest(length, artifact);
        }

        /// <summary>
        /// The rests palette's name, which carries the artifacts and is named for both, as
        /// the piano roll's is (D390 twenty-third amendment, after D380 first amendment).
        /// </summary>
        public const string RestsPaletteName = "Rests/Artifacts";
        private const string RestsPaletteMode = "RESTS/ARTIFACTS";

        // The artifact purple, the piano roll's (PianoRollViewModel.ArtifactGlyphBrush) and the
        // staff's (EngravedStaffControl.ArtifactColor): #CC4DFF.
        private static readonly Brush ArtifactGlyphBrush = Frozen(Color.FromRgb(0xCC, 0x4D, 0xFF));

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void Dots(int dots)
        {
            // D390 twenty-fifth amendment: a selected rest or artifact takes the dots at
            // once, under every entry, staying what it is.
            if (_staff.SelectedRest != null)
            {
                ReadLane();
                SetPendingDots(0);
                _staff.ToggleSelectedRestDots(dots);
                return;
            }
            // Under Decompose the dots wait for the length key, so a half may be
            // decomposed into dotted eighths; resizing is not that entry's business.
            if (_staff.SelectedNote != null && !RowStreamModeSetting.Decomposes(RowStreamModeSetting.Read()))
            {
                ReadLane();
                _staff.ToggleSelectedDots(dots);
                return;
            }
            // Waiting, and lit while it waits; pressed again it is taken back.
            SetPendingDots(_pendingDots == dots ? 0 : dots);
        }

        // The list's entry at the moment of the press, and the stream rule it means for
        // the staff: Insert all and Resize all move every staff, Insert and Resize this one
        // alone, Overwrite nothing.
        private RowStreamMode ReadLane()
        {
            var stream = RowStreamModeSetting.Read();
            _staff.Mode = RowStreamModeSetting.ScopeOf(stream);
            return stream;
        }

        private static TextBlock Glyph(string text, double fontSize) => new()
        {
            Text = text,
            FontSize = fontSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static string DurationName(int baseNote) => baseNote switch
        {
            1 => "whole",
            2 => "half",
            4 => "quarter",
            8 => "eighth",
            16 => "sixteenth",
            32 => "thirty-second",
            64 => "sixty-fourth",
            _ => $"1/{baseNote}"
        };
    }
}
