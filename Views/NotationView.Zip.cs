using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views
{
    /// <summary>
    /// D564 (his order 2026-12-04, "yes, build the zip page turn"; ISS-231, D299's second
    /// behaviour): the zip advance during playback. The whole score stands in the view, which
    /// shows whole lines of the score from a top line down; the cursor reads them while they
    /// stand still, and when it goes on from the last whole line to the next, the view slides
    /// down by one line in <see cref="ZipSlideDuration"/>: the top line leaves, the line just
    /// read stands above, and the next line comes in at the bottom, where the cursor then
    /// reads. The part of the next line that would show below the last whole line is covered
    /// with the ground while the piece plays. The arithmetic is <see cref="NotationZipMap"/>.
    /// Chosen in the Advance list of the control lane; the page turn (D299) is the other entry.
    /// </summary>
    public partial class NotationView
    {
        // The Advance list's entries: what the screen says, mapped to NotationAdvance.
        private const string PageTurnEntry = "Page turn";
        private const string ZipEntry = "Zip";
        private static readonly string[] AdvanceEntries = { PageTurnEntry, ZipEntry };

        /// <summary>How long the slide from one line to the next takes (my choice, D564 (b)).</summary>
        internal static readonly TimeSpan ZipSlideDuration = TimeSpan.FromMilliseconds(300);

        /// <summary>The gap kept above the top line, so the cursor's grab standing on a line of
        /// the top line is not cut off by the top of the view: the grab's height.</summary>
        internal const double ZipTopGap = CursorGrabHeight;

        private NotationAdvance _advance = NotationAdvance.PageTurn;
        private bool _seedingAdvance;

        // True while the piece plays the shown content with the zip chosen: the zip then
        // places the view and the cover.
        private bool _zipPlaying;

        // The scroll offset the zip last set, read in place of the scroll viewer's own (which
        // follows at the next layout); dropped when the view is scrolled by anything else.
        private double? _zipOffset;

        // The room added below the score so that any line can be brought to the bottom of the
        // view, the last ones included.
        private bool _zipRoomAdded;

        private ZipSlide? _zipSlide;

        private sealed class ZipSlide
        {
            public double FromOffset, ToOffset, FromDepth, ToDepth;
            public long StartTimestamp;
            public int ReadingSystem;
        }

        /// <summary>The advance in force (D564).</summary>
        internal NotationAdvance Advance => _advance;

        /// <summary>True while a slide from one line to the next is under way.</summary>
        internal bool IsZipSliding => _zipSlide != null;

        /// <summary>True while the cover hides the part of a line below the last whole line.</summary>
        internal bool IsZipCoverShown => ZipCover.Visibility == Visibility.Visible;

        // Called once from the constructor with the saved choice.
        private void SeedAdvance(NotationAdvance saved)
        {
            _advance = saved == NotationAdvance.Zip ? NotationAdvance.Zip : NotationAdvance.PageTurn;
            _seedingAdvance = true;
            AdvanceList.ItemsSource = AdvanceEntries;
            AdvanceList.SelectedItem = EntryOf(_advance);
            _seedingAdvance = false;
            AdvanceList.SelectedItemChanged += (_, _) => OnAdvanceChosen();
        }

        private static string EntryOf(NotationAdvance advance) => advance == NotationAdvance.Zip ? ZipEntry : PageTurnEntry;

        // A choice made in the list: applied at once and kept in the shared settings
        // (load-modify-save, as the Gray slider does).
        internal void OnAdvanceChosen()
        {
            if (_seedingAdvance) return;
            var chosen = AdvanceList.SelectedItem as string == ZipEntry ? NotationAdvance.Zip : NotationAdvance.PageTurn;
            if (chosen == _advance) return;
            SetAdvance(chosen);
            if (ShownAs != null) return;   // another window's staff: the score's own choice stays as it is saved
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                s.NotationAdvance = chosen;
                store.Save(s);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Saving the Advance setting failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Puts the advance in force, the list showing it. Chosen during playback, the zip
        /// takes the view at once (a page standing gives way to the whole score), and the page
        /// turn takes it at the next playing frame (D299). Nothing is saved here.
        /// </summary>
        internal void SetAdvance(NotationAdvance advance)
        {
            if (AdvanceList.SelectedItem as string != EntryOf(advance))
            {
                _seedingAdvance = true;
                AdvanceList.SelectedItem = EntryOf(advance);
                _seedingAdvance = false;
            }
            if (advance == _advance) return;
            _advance = advance;
            if (advance == NotationAdvance.Zip)
            {
                LeavePageForZip();
                var feed = _positions;
                if (feed.IsPlaying && _renderedSource != null && feed.Source == _renderedSource)
                {
                    _zipPlaying = true;
                    PushPosition(feed.PositionChronons);
                    FollowZip();
                }
            }
            else
            {
                EndZip(keepRoom: false);
            }
        }

        // The page of the page turn, if one stands, gives way to the whole score.
        private void LeavePageForZip()
        {
            if (!_pageMode && !_renderIsPage) return;
            _pageMode = false;
            InvalidatePagination();
            if (_measuresSnapshot != null) RenderWholeScore();
        }

        /// <summary>
        /// One playing frame under the zip: the line placed, then the view. Returns having
        /// done everything the frame needs.
        /// </summary>
        private void OnZipPlaybackFrame(double positionChronons)
        {
            LeavePageForZip();
            _zipPlaying = true;
            long now = Environment.TickCount64;
            if (_cursorShown && now - _lastPushStamp < 33) return;
            _lastPushStamp = now;
            PushPosition(positionChronons);
            FollowZip();
        }

        /// <summary>
        /// Places the view for the line the cursor reads (after each placement of the cursor
        /// during zip playback, and after each layout): unchanged while that line is shown
        /// whole; slid one line on when the cursor has gone on from the last whole line to the
        /// next; otherwise moved at once (the first frame, a jump back or a jump forward). The
        /// cover then hides what shows below the last whole line.
        /// </summary>
        private void FollowZip()
        {
            if (!_zipPlaying || _renderIsPage || _cursorDragging) return;
            if (_cursorChronon is not double abs || _map == null || !NotationHost.IsLayoutCurrent) return;
            double viewport = NotationScroll.ViewportHeight;
            if (viewport <= 0) return;
            double usable = Math.Max(1, viewport - ZipTopGap);   // the lines stand below the gap at the view's top
            var systems = NotationZipMap.WithTitle(NotationHost.Systems, ZipTopGap - ContentMargin, usable);
            if (systems.Count == 0) return;
            if (!_map.TryLocateChronon(abs, out int bar, out _, out _)) return;
            int reading = NotationZipMap.SystemOfBar(systems, bar);
            if (reading < 0) return;

            if (_zipSlide is { } slide)
            {
                // The slide under way serves this line until its time is up; the playing
                // frames land it when no drawn frame has (nothing is drawn off screen).
                if (slide.ReadingSystem == reading && SlideProgress(slide) < 1.0) return;
                FinishZipSlide();
            }

            // A score shown whole never moves, and room below it would bring in the scroll bar,
            // narrow the view and fold the lines anew.
            if (NotationZipMap.LastWholeSystem(systems, 0, usable) < systems.Count - 1) EnsureZipRoom(viewport);
            double offset = _zipOffset ?? NotationScroll.VerticalOffset;
            int currentTop = NotationZipMap.TopSystemAt(systems, offset - ContentMargin + ZipTopGap);
            bool aligned = Math.Abs(offset - OffsetWithTop(systems[currentTop])) < 1.0;
            int top = NotationZipMap.TopFor(systems, reading, currentTop, usable);
            double targetOffset = OffsetWithTop(systems[top]);
            double depth = ZipTopGap + NotationZipMap.WholeSystemsDepth(systems, top, usable);
            ShowZipBars(systems, top, usable);

            if (Math.Abs(targetOffset - offset) < 0.5)
            {
                if (_zipOffset == null) _zipOffset = offset;
                PlaceZipCover(depth);
                return;
            }
            if (aligned && NotationZipMap.IsZipStep(systems, reading, currentTop, usable))
            {
                double fromDepth = ZipCover.Visibility == Visibility.Visible
                    ? CoverTop()
                    : ZipTopGap + NotationZipMap.WholeSystemsDepth(systems, currentTop, usable);
                StartZipSlide(offset, targetOffset, fromDepth, depth, reading);
                return;
            }
            SetZipOffset(targetOffset);
            PlaceZipCover(depth);
        }

        /// <summary>The scroll offset that puts the line at the top of the view, below the gap; for
        /// the first line with its title (<see cref="NotationZipMap.WithTitle"/>), the score's very
        /// top.</summary>
        internal static double OffsetWithTop(SystemBand line) => Math.Max(0, line.Top + ContentMargin - ZipTopGap);

        // Where the cover's top edge stands now, from the top of the view.
        private double CoverTop()
        {
            double top = System.Windows.Controls.Canvas.GetTop(ZipCover);
            return double.IsNaN(top) ? 0 : top;
        }

        // The readout names the bars in view, as the page turn names the page's.
        private void ShowZipBars(System.Collections.Generic.IReadOnlyList<SystemBand> systems, int top, double viewport)
        {
            int count = _measuresSnapshot?.Count ?? 0;
            if (count <= 0) return;
            int last = NotationZipMap.LastWholeSystem(systems, top, viewport);
            int first = Math.Min(systems[top].FirstBar, count - 1) + 1;
            int end = Math.Min(systems[last].LastBar, count - 1) + 1;
            SetStatus(StatusFor($"bars {first}–{end} of {count}"));
        }

        private void SetZipOffset(double offset)
        {
            _zipOffset = offset;
            NotationScroll.ScrollToVerticalOffset(offset);
        }

        // ---- the slide

        private void StartZipSlide(double fromOffset, double toOffset, double fromDepth, double toDepth, int reading)
        {
            _zipSlide = new ZipSlide
            {
                FromOffset = fromOffset,
                ToOffset = toOffset,
                FromDepth = fromDepth,
                ToDepth = toDepth,
                StartTimestamp = Stopwatch.GetTimestamp(),
                ReadingSystem = reading
            };
            CompositionTarget.Rendering -= OnZipFrame;
            CompositionTarget.Rendering += OnZipFrame;
        }

        private static double SlideProgress(ZipSlide s)
            => Stopwatch.GetElapsedTime(s.StartTimestamp).TotalMilliseconds / ZipSlideDuration.TotalMilliseconds;

        // Each drawn frame of the slide: the view and the cover's edge go on together, gently
        // starting and gently stopping.
        private void OnZipFrame(object? sender, EventArgs e)
        {
            if (_zipSlide is not { } s)
            {
                CompositionTarget.Rendering -= OnZipFrame;
                return;
            }
            double t = SlideProgress(s);
            if (t >= 1.0)
            {
                FinishZipSlide();
                return;
            }
            double k = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            SetZipOffset(s.FromOffset + (s.ToOffset - s.FromOffset) * k);
            PlaceZipCover(s.FromDepth + (s.ToDepth - s.FromDepth) * k);
        }

        private void FinishZipSlide()
        {
            CompositionTarget.Rendering -= OnZipFrame;
            if (_zipSlide is not { } s) return;
            _zipSlide = null;
            SetZipOffset(s.ToOffset);
            PlaceZipCover(s.ToDepth);
        }

        // ---- the cover and the room below the score

        // The cover over the view below the last whole line: the ground's own brush, across
        // the view (not its scroll bar).
        private void PlaceZipCover(double depth)
        {
            double vh = NotationScroll.ViewportHeight, vw = NotationScroll.ViewportWidth;
            if (!_zipPlaying || depth >= vh - 0.5 || vw <= 0)
            {
                ZipCover.Visibility = Visibility.Collapsed;
                return;
            }
            depth = Math.Max(0, depth);
            System.Windows.Controls.Canvas.SetLeft(ZipCover, 0);
            System.Windows.Controls.Canvas.SetTop(ZipCover, depth);
            ZipCover.Width = vw;
            ZipCover.Height = vh - depth;
            ZipCover.Fill = NotationGround.Background;
            ZipCover.Visibility = Visibility.Visible;
        }

        // Room of a view's height below the score, so the last lines too can stand at the
        // bottom of the view; the score's width is not touched, so nothing re-folds.
        private void EnsureZipRoom(double viewport)
        {
            var m = NotationContent.Margin;
            double want = ContentMargin + viewport;
            if (m.Bottom >= want - 0.5) return;
            NotationContent.Margin = new Thickness(m.Left, m.Top, m.Right, want);
            _zipRoomAdded = true;
        }

        private void RemoveZipRoom()
        {
            if (!_zipRoomAdded) return;
            _zipRoomAdded = false;
            var m = NotationContent.Margin;
            NotationContent.Margin = new Thickness(m.Left, m.Top, m.Right, ContentMargin);
        }

        /// <summary>
        /// The zip lets go of the view: the slide lands, the cover goes, the view stays where it
        /// stands. At a stop the room below the score is kept, so the view does not move; it
        /// goes with the next change made while stopped, a change of advance, or another piece.
        /// </summary>
        private void EndZip(bool keepRoom)
        {
            FinishZipSlide();
            _zipPlaying = false;
            _zipOffset = null;
            ZipCover.Visibility = Visibility.Collapsed;
            if (!keepRoom) RemoveZipRoom();
        }

        // Called from the scroll viewer's ScrollChanged: a scroll the zip did not make (the
        // wheel, the scroll bar, a re-fold keeping its place) drops the zip's own offset, so
        // the next frame places the view from where it now stands.
        private void NoteScrollForZip(double verticalOffset)
        {
            if (_zipOffset is double want && Math.Abs(verticalOffset - want) > 1.0) _zipOffset = null;
        }
    }
}
