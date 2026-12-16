using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Zylafaun.Services.Notation;
using AtBoundsLookup = AlphaTab.Rendering.Utils.BoundsLookup;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtNoteStyle = AlphaTab.Model.NoteStyle;
using AtNoteSubElement = AlphaTab.Model.NoteSubElement;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtScore = AlphaTab.Model.Score;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;
using AtSkiaImage = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Hosts alphaTab's rendering engine directly on a WPF element of our own — the
    /// engine-host plan (Design, etc/ALPHATAB_ENGINE_HOST_PLAN.md), built at his order of
    /// 2026-10-23 (D395). Nothing of the stock <c>AlphaTab.Wpf.AlphaTab</c> control is used:
    /// this element owns a <c>ScoreRenderer</c> on a thread of its own, hands it a Score and
    /// a width, receives the laid-out systems as separate tiles (one per system), rasterizes
    /// the tiles that are in view, and draws them at their page positions. Scrolling belongs
    /// to whatever ScrollViewer the element is placed in; the element's own coordinate
    /// space IS the engine's page space, so the bounds tables (<see cref="Bounds"/>) and any
    /// overlay drawn beside this element in the same cell line up with no offset arithmetic.
    ///
    /// <para>What the engine proved offscreen (AlphaTabEngineHostSpikeTests, 2026-10-23):
    /// the Skia backend boots itself with its embedded Bravura font on first use; a render
    /// runs synchronously on the calling thread, which is why this element gives it a
    /// thread; a partial update from a changed bar re-lays out only that bar's system and
    /// those after it and re-registers the earlier tiles unchanged; a note's engraved color
    /// is fixed while laying out, so <see cref="RecolorNotes"/> sets the retained glyph's
    /// override and repaints that one system (about 2 ms) instead of re-laying out.</para>
    ///
    /// <para>Ownership: a Score handed to <see cref="Render"/> belongs to the engine thread
    /// from then on; the caller does not change it afterwards except through this element's
    /// own operations. The <see cref="Bounds"/> snapshot and the tiles always describe the
    /// same layout.</para>
    /// </summary>
    public sealed class AlphaTabEngineHost : FrameworkElement, IDisposable
    {
        // ------------------------------------------------------------ tiles (UI thread)

        private sealed class Tile
        {
            public string Id = "";
            public double X, Y, Width, Height;
            public int FirstBar = -1, LastBar = -1;
            public BitmapSource? Image;
            public bool Requested;
            public bool Stale;
        }

        private readonly List<Tile> _tiles = new();
        private readonly Dictionary<string, Tile> _tilesById = new();
        private AtBoundsLookup? _bounds;
        private double _contentWidth;
        private double _contentHeight;
        private bool _hasScore;
        private int _generation;              // the latest Render request (UI thread)
        private int _shownGeneration = -1;    // the layout the tiles belong to
        private double _requestedWidth;       // width the engine was last told
        private double? _viewportTop, _viewportHeight;
        private readonly DispatcherTimer _resizeDebounce;
        private bool _resizeAwaited;          // a resize posted to the engine, its layout not yet landed
        private bool _disposed;

        // The drawing as it stood when a layout began — each painted tile's image and place —
        // drawn INSTEAD of the tiles until every system in view of the new layout is painted
        // (HoldPicture). Null when nothing is held.
        private List<(BitmapSource Image, Rect Place)>? _heldPicture;
        private readonly DispatcherTimer _heldPictureLimit;

        /// <summary>Raised on the UI thread each time a layout has landed — a full render,
        /// a partial update, or a resize — with <see cref="Bounds"/> already updated.</summary>
        public event EventHandler? RenderFinished;

        /// <summary>Raised on the UI thread when the element's width changes while a score is
        /// shown, before the score re-folds to it (the re-fold follows 60 ms after the last
        /// change). The Notation notes the bar it must keep in place (D415 eighth amendment).</summary>
        public event EventHandler? WidthChanging;

        /// <summary>True from a change of width until the score re-folded to it has landed.</summary>
        public bool IsResizePending => _resizeDebounce.IsEnabled || _resizeAwaited;

        /// <summary>Raised on the UI thread when the engine reports an error.</summary>
        public event EventHandler<Exception>? Error;

        /// <summary>The bounds tables of the layout now shown (page space = this element's
        /// coordinate space). Null until the first layout lands or after <see cref="Clear"/>.</summary>
        public AtBoundsLookup? Bounds => _bounds;

        /// <summary>Whether a score is set (laid out or on its way).</summary>
        public bool HasScore => _hasScore;

        /// <summary>The laid-out height, in page pixels, excluding the engine's own footer line.</summary>
        public double ContentHeight => _contentHeight;

        /// <summary>
        /// True when the tiles and <see cref="Bounds"/> are those of the latest request: no
        /// layout asked for and not yet landed, no change of width waiting. Painting may still
        /// be under way.
        /// </summary>
        public bool IsLayoutCurrent =>
            _hasScore && _shownGeneration == _generation && !_resizeAwaited && !_resizeDebounce.IsEnabled;

        /// <summary>
        /// The systems of the layout shown, top to bottom: the bars each holds and the top and
        /// bottom of its tile, in page pixels (the title block, which holds no bar, is left
        /// out). The zip advance (D564) moves the view by these bands.
        /// </summary>
        public IReadOnlyList<SystemBand> Systems
        {
            get
            {
                var list = new List<SystemBand>();
                foreach (var t in _tiles)
                {
                    if (t.FirstBar < 0 || t.Stale) continue;
                    list.Add(new SystemBand(t.FirstBar, t.LastBar, t.Y, t.Y + t.Height));
                }
                list.Sort((p, q) => p.Top.CompareTo(q.Top));
                return list;
            }
        }

        /// <summary>
        /// True when what this element shows is complete: no layout requested and not yet
        /// landed, no width change waiting, and every system in the viewport painted. A caller
        /// about to reveal the element waits for this — the change between the Notation window
        /// and the docking Notation (D415 fifth amendment) keeps its still picture up until then.
        /// </summary>
        public bool IsSettled
        {
            get
            {
                if (!_hasScore) return true;
                if (_resizeDebounce.IsEnabled || _resizeAwaited || _shownGeneration != _generation) return false;
                return InViewPainted();
            }
        }

        // Whether every tile in the viewport has its image (every tile when no viewport is set).
        private bool InViewPainted()
        {
            foreach (var t in _tiles)
            {
                if (t.Image != null) continue;
                if (_viewportTop is double top && _viewportHeight is double h && h > 0
                    && (t.Y + t.Height < top || t.Y > top + h)) continue;
                return false;
            }
            return true;
        }

        public AlphaTabEngineHost()
        {
            SnapsToDevicePixels = true;
            _engine = new EngineThread(this);
            _resizeDebounce = new DispatcherTimer(DispatcherPriority.Render, Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(60)
            };
            _resizeDebounce.Tick += (_, _) => { _resizeDebounce.Stop(); PostResize(); };
            _heldPictureLimit = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _heldPictureLimit.Tick += (_, _) =>
            {
                if (_heldPicture != null)
                    Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Notation",
                        "The score's previous drawing was let go after three seconds, before the new layout's systems in view were all painted.");
                ReleaseHeldPicture();
            };
        }

        // ------------------------------------------------------------ public operations (UI thread)

        /// <summary>
        /// Lays out and shows the score's tracks under the settings, at this element's
        /// current width (or as soon as it has one). A newer call supersedes an older one
        /// still queued. The settings object is used as given, with lazy loading turned on
        /// (the per-system tiles and the partial update depend on it).
        /// </summary>
        public void Render(AtScore score, IReadOnlyList<int> trackIndexes, AtSettings settings)
        {
            if (score == null) throw new ArgumentNullException(nameof(score));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            _hasScore = true;
            int gen = ++_generation;
            var tracks = (trackIndexes == null || trackIndexes.Count == 0 ? new[] { 0 } : trackIndexes)
                .Select(i => (double)i).ToList();
            double width = _requestedWidth;
            double dpi = CurrentDpi();
            // Marked latest HERE, before the job is queued, so every older request still
            // waiting in the queue skips itself when its turn comes (a slider drag posts
            // dozens; only the last one is worth a layout — his 2026-10-23 report).
            _engine.MarkLatest(gen);
            _engine.Post(e => e.FullRender(gen, score, tracks, settings, width, dpi));
        }

        /// <summary>Drops the score: no tiles, no bounds, zero height.</summary>
        public void Clear()
        {
            _hasScore = false;
            int gen = ++_generation;
            _engine.MarkLatest(gen);
            ReleaseHeldPicture();
            _tiles.Clear();
            _tilesById.Clear();
            _bounds = null;
            _contentWidth = 0;
            _contentHeight = 0;
            _shownGeneration = gen;
            _engine.Post(e => e.ClearScore(gen));
            InvalidateMeasure();
            InvalidateVisual();
        }

        /// <summary>
        /// Changes the engraved color of notes in the shown score — notehead, accidental,
        /// and the stem and flag of the note's beat — and repaints only the systems holding
        /// them. A null color restores the default.
        /// Works on the laid-out glyphs (no re-layout); if a note's glyph cannot be reached,
        /// the engine's partial update re-lays out from that note's bar to the end instead.
        /// The style is set on the score's own note either way, so a later layout of the
        /// same score draws the same colors (D559).
        /// </summary>
        public void RecolorNotes(IReadOnlyList<KeyValuePair<AtNote, AtColor?>> changes)
        {
            if (changes == null || changes.Count == 0 || !_hasScore) return;
            int gen = _generation;
            var list = changes.ToList();
            _engine.Post(e => e.Recolor(gen, list));
        }

        /// <summary>
        /// D408 tenth amendment: in the bar's key-signature place, shows the sharps or flats of
        /// the mode's own signature in place of the mode's letter (<paramref name="show"/>), or
        /// the letter again, and repaints that bar's system alone. Nothing is laid out again.
        /// A bar that draws no letter is left as it is. With <paramref name="before"/>, the letter
        /// drawn before that beat inside the bar (D399 seventh amendment) is meant.
        /// </summary>
        public void ShowModeAccidentals(AlphaTab.Model.Bar bar, bool show, AlphaTab.Model.Beat? before = null)
        {
            if (bar == null || !_hasScore) return;
            int gen = _generation;
            _engine.Post(e => e.ModeAccidentals(gen, bar, show, before));
        }

        /// <summary>
        /// The part of this element in view (element coordinates), so only the tiles
        /// there and one viewport above and below are rasterized; tiles scrolled into view
        /// later are rasterized then. Never calling it rasterizes everything.
        /// </summary>
        public void SetViewport(double top, double height)
        {
            _viewportTop = top;
            _viewportHeight = Math.Max(0, height);
            RequestVisibleTiles();
            ReleaseHeldPictureIfReady();
        }

        /// <summary>
        /// Lays the score out at the width WITHOUT showing it and reports the systems it
        /// would make (bars held, bottom edge in page pixels) — the pagination scout of the
        /// static-page playback display (D299). Runs on the engine thread beside the shown
        /// score; the callback arrives on the UI thread.
        /// </summary>
        public void MeasureSystems(AtScore score, IReadOnlyList<int> trackIndexes, AtSettings settings, double width,
            Action<IReadOnlyList<ScoutedSystem>> onMeasured)
        {
            if (score == null || onMeasured == null) return;
            var tracks = (trackIndexes == null || trackIndexes.Count == 0 ? new[] { 0 } : trackIndexes)
                .Select(i => (double)i).ToList();
            double dpi = CurrentDpi();
            _engine.Post(e => e.Scout(score, tracks, settings, width, dpi, onMeasured));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _resizeDebounce.Stop();
            _heldPictureLimit.Stop();
            _engine.Shutdown();
        }

        // ------------------------------------------------------------ layout and drawing

        protected override Size MeasureOverride(Size availableSize)
        {
            double w = double.IsInfinity(availableSize.Width) ? Math.Max(_contentWidth, 0) : availableSize.Width;
            return new Size(w, _contentHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double w = Math.Floor(finalSize.Width);
            if (w > 0 && Math.Abs(w - _requestedWidth) >= 1.0)
            {
                bool first = _requestedWidth <= 0;
                _requestedWidth = w;
                if (first) PostResize();          // the first width: render now
                else
                {
                    if (_hasScore) WidthChanging?.Invoke(this, EventArgs.Empty);
                    _resizeDebounce.Stop();
                    _resizeDebounce.Start();
                }
            }
            return finalSize;
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            PostResize();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            // A transparent fill keeps the element hit-testable over its whole area.
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Math.Max(ActualWidth, _contentWidth), Math.Max(ActualHeight, _contentHeight)));
            if (_heldPicture != null)
            {
                foreach (var (image, place) in _heldPicture) DrawTile(dc, image, place);
                return;
            }
            foreach (var t in _tiles)
            {
                if (t.Image == null) continue;
                DrawTile(dc, t.Image, new Rect(t.X, t.Y, t.Width, t.Height));
            }
        }

        private static void DrawTile(DrawingContext dc, BitmapSource image, Rect place)
        {
            var guides = new GuidelineSet(new[] { place.Left, place.Right }, new[] { place.Top, place.Bottom });
            dc.PushGuidelineSet(guides);
            dc.DrawImage(image, place);
            dc.Pop();
        }

        /// <summary>
        /// Keeps the drawing as it stands while a new layout is made and painted, so the new
        /// layout replaces it in one step: no blank between the old systems going and the new
        /// ones being painted, and no new systems appearing one at a time (his 2026-10-30
        /// report, the score docked in a narrower place: it "appears very briefly ... and then
        /// it reappears"). Taken when a layout begins — a full render, a partial update, a
        /// change of width — only where the part in view is known (a viewport is set), and only
        /// when nothing is held already, so what is held is the last picture drawn before the
        /// change began. Let go once every tile in view of the new layout has its image
        /// (<see cref="ReleaseHeldPictureIfReady"/>), and after three seconds whatever happens.
        /// A recolouring repaints its systems in place and holds nothing.
        /// </summary>
        private void HoldPicture()
        {
            if (_heldPicture != null || _viewportHeight is not > 0) return;
            var painted = _tiles.Where(t => t.Image != null)
                .Select(t => (t.Image!, new Rect(t.X, t.Y, t.Width, t.Height)))
                .ToList();
            if (painted.Count == 0) return;
            _heldPicture = painted;
            _heldPictureLimit.Stop();
            _heldPictureLimit.Start();
        }

        private void ReleaseHeldPictureIfReady()
        {
            if (_heldPicture != null && IsSettled) ReleaseHeldPicture();
        }

        private void ReleaseHeldPicture()
        {
            _heldPictureLimit.Stop();
            if (_heldPicture == null) return;
            _heldPicture = null;
            InvalidateVisual();
        }

        private double CurrentDpi()
        {
            try { return VisualTreeHelper.GetDpi(this).DpiScaleX; }
            catch { return 1.0; }
        }

        private void PostResize()
        {
            if (!_hasScore || _requestedWidth <= 0) return;
            int gen = _generation;
            double width = _requestedWidth;
            double dpi = CurrentDpi();
            _resizeAwaited = true;
            _engine.Post(e => e.Resize(gen, width, dpi));
        }

        // Which tiles to rasterize now: those without an image that intersect the
        // viewport widened by one viewport height each way — or all when no viewport is set.
        private void RequestVisibleTiles()
        {
            if (_tiles.Count == 0) return;
            var ids = new List<string>();
            double? lo = null, hi = null;
            if (_viewportTop is double top && _viewportHeight is double h && h > 0)
            {
                lo = top - h;
                hi = top + 2 * h;
            }
            foreach (var t in _tiles)
            {
                if (t.Image != null || t.Requested) continue;
                if (lo is double l && hi is double u && (t.Y + t.Height < l || t.Y > u)) continue;
                t.Requested = true;
                ids.Add(t.Id);
            }
            if (ids.Count == 0) return;
            int gen = _shownGeneration;
            _engine.Post(e => e.Rasterize(gen, ids));
        }

        // ------------------------------------------------------------ results from the engine (UI thread)

        private void OnLayoutStarted(int gen)
        {
            if (gen != _generation) return;
            HoldPicture();
            foreach (var t in _tiles) t.Stale = true;
        }

        private void OnPartialLaidOut(int gen, AtRenderArgs a, bool isFooter)
        {
            if (gen != _generation || isFooter) return;
            if (_tilesById.TryGetValue(a.Id, out var t))
            {
                // Re-registered unchanged (a partial update or a resize kept it): the
                // tile and its image stand.
                t.Stale = false;
                t.X = a.X; t.Y = a.Y; t.Width = a.Width; t.Height = a.Height;
                return;
            }
            t = new Tile
            {
                Id = a.Id, X = a.X, Y = a.Y, Width = a.Width, Height = a.Height,
                FirstBar = (int)a.FirstMasterBarIndex, LastBar = (int)a.LastMasterBarIndex
            };
            _tiles.Add(t);
            _tilesById[t.Id] = t;
        }

        private void OnLayoutLanded(int gen, AtBoundsLookup? bounds, double totalWidth, double totalHeight)
        {
            if (gen != _generation) return;
            _resizeAwaited = false;
            _shownGeneration = gen;
            for (int i = _tiles.Count - 1; i >= 0; i--)
            {
                if (!_tiles[i].Stale) continue;
                _tilesById.Remove(_tiles[i].Id);
                _tiles.RemoveAt(i);
            }
            _tiles.Sort((p, q) => p.Y.CompareTo(q.Y));
            foreach (var t in _tiles) if (t.Image == null) t.Requested = false;
            _bounds = bounds;
            _contentWidth = totalWidth;
            _contentHeight = totalHeight;
            InvalidateMeasure();
            InvalidateVisual();
            RequestVisibleTiles();
            ReleaseHeldPictureIfReady();
            RenderFinished?.Invoke(this, EventArgs.Empty);
        }

        // The bitmap is made HERE, on the UI thread, from the pixels the engine thread
        // handed over. A WPF bitmap is a dispatcher object: one created on the engine
        // thread gave that thread a dispatcher and a composition channel that never pump,
        // and the window hung, pale, when it was brought back after being covered (his
        // 2026-10-23 report; D395 third amendment). Nothing of WPF is created off the UI
        // thread any more — the stock alphaTab control converts its tiles here too.
        private void OnTilePainted(int gen, string id, int width, int height, byte[] premultipliedBgra)
        {
            if (gen != _shownGeneration) return;
            if (!_tilesById.TryGetValue(id, out var t)) return;
            if (width <= 0 || height <= 0 || premultipliedBgra.Length < width * height * 4) return;
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, premultipliedBgra, width * 4);
            image.Freeze();
            t.Image = image;
            t.Requested = false;
            InvalidateVisual();
            ReleaseHeldPictureIfReady();
        }

        /// <summary>A resize the engine found unchanged (same width and DPI as the layout
        /// shown): nothing is coming, and the shown tiles stand.</summary>
        private void OnResizeUnchanged(int gen)
        {
            if (gen == _generation) _resizeAwaited = false;
            ReleaseHeldPictureIfReady();
        }

        private void OnEngineError(Exception ex)
        {
            _resizeAwaited = false;
            ReleaseHeldPicture();
            Error?.Invoke(this, ex);
        }

        // ------------------------------------------------------------ the engine thread

        private readonly EngineThread _engine;

        /// <summary>
        /// One thread per element that owns the renderer(s). Every renderer call happens
        /// here; results are posted to the element's Dispatcher. The engine fires its
        /// events synchronously inside the call that caused them.
        /// </summary>
        private sealed class EngineThread
        {
            private readonly AlphaTabEngineHost _host;
            private readonly BlockingCollection<Action<EngineThread>> _jobs = new();
            private readonly Thread _thread;
            private volatile int _latestGen;      // for coalescing superseded full renders

            // Engine-thread state.
            private AtScoreRenderer? _renderer;
            private AtScoreRenderer? _scout;
            private int _currentGen = -1;
            private AtScore? _score;
            private IList<double>? _tracks;
            private AtSettings? _settings;
            private double _dpi = 1.0;
            private double _footerHeight;        // the "rendered by alphaTab" line, left out
            private readonly Dictionary<int, string> _partialIdBySystemFirstBar = new();
            private readonly Dictionary<string, (int first, int last)> _barsByPartialId = new();

            public EngineThread(AlphaTabEngineHost host)
            {
                _host = host;
                _thread = new Thread(Loop) { IsBackground = true, Name = "alphaTab engine" };
                _thread.Start();
            }

            public void Post(Action<EngineThread> job)
            {
                if (_jobs.IsAddingCompleted) return;
                try { _jobs.Add(job); } catch (InvalidOperationException) { /* shut down */ }
            }

            /// <summary>The newest full-render generation, written by the UI thread as it
            /// posts; a queued render older than this returns at once when it runs.</summary>
            public void MarkLatest(int gen)
            {
                if (gen > _latestGen) _latestGen = gen;
            }

            public void Shutdown()
            {
                Post(e =>
                {
                    e._renderer?.Destroy();
                    e._scout?.Destroy();
                    e._renderer = null;
                    e._scout = null;
                });
                _jobs.CompleteAdding();
            }

            private void Loop()
            {
                foreach (var job in _jobs.GetConsumingEnumerable())
                {
                    try { job(this); }
                    catch (Exception ex) { PostToUi(() => _host.OnEngineError(ex)); }
                }
            }

            private void PostToUi(Action a)
            {
                try { _host.Dispatcher.BeginInvoke(a, DispatcherPriority.Render); }
                catch (TaskCanceledException) { }
            }

            private static readonly PropertyInfo? HighDpiProperty =
                typeof(AlphaTab.Environment).GetProperty("HighDpiFactor", BindingFlags.Static | BindingFlags.NonPublic);

            private static void SetDpi(double dpi)
            {
                try { HighDpiProperty?.SetValue(null, dpi <= 0 ? 1.0 : dpi); } catch { }
            }

            private AtScoreRenderer EnsureRenderer(AtSettings settings)
            {
                if (_renderer != null) return _renderer;
                var r = new AtScoreRenderer(settings);
                r.PreRender.On(_ => { int g = _currentGen; PostToUi(() => _host.OnLayoutStarted(g)); });
                r.PartialLayoutFinished.On(a =>
                {
                    int g = _currentGen;
                    bool footer = IsFooter(a);
                    if (footer) _footerHeight = a.Height;
                    else if (a.FirstMasterBarIndex >= 0)
                    {
                        _partialIdBySystemFirstBar[(int)a.FirstMasterBarIndex] = a.Id;
                        _barsByPartialId[a.Id] = ((int)a.FirstMasterBarIndex, (int)a.LastMasterBarIndex);
                        // D408: the system is laid out and not yet painted — a chant mode's
                        // letter replaces its placeholder signature now.
                        EngravedModeLetters.Apply(r, _score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
                    }
                    var copy = new AtRenderArgs
                    {
                        Id = a.Id, X = a.X, Y = a.Y, Width = a.Width, Height = a.Height,
                        FirstMasterBarIndex = a.FirstMasterBarIndex, LastMasterBarIndex = a.LastMasterBarIndex
                    };
                    PostToUi(() => _host.OnPartialLaidOut(g, copy, footer));
                });
                r.PartialRenderFinished.On(a =>
                {
                    int g = _currentGen;
                    var pixels = ReadPixels(a, out int w, out int h);
                    if (pixels == null) return;
                    string id = a.Id;
                    PostToUi(() => _host.OnTilePainted(g, id, w, h, pixels));
                });
                r.RenderFinished.On(a =>
                {
                    int g = _currentGen;
                    var bounds = r.BoundsLookup;
                    double w = a.TotalWidth;
                    double h = Math.Max(0, a.TotalHeight - _footerHeight);
                    PostToUi(() => _host.OnLayoutLanded(g, bounds, w, h));
                });
                r.Error.On(ex => PostToUi(() => _host.OnEngineError(ex)));
                _renderer = r;
                return r;
            }

            // alphaTab registers its "rendered by alphaTab" line as a barless partial after
            // the last system (ScoreLayout._layoutAndRenderAnnotation, 1.8.3); the title block
            // is barless too but comes first. The footer is the barless partial that is not
            // the first partial of the layout.
            private bool _sawFirstPartial;
            private bool IsFooter(AtRenderArgs a)
            {
                if (a.FirstMasterBarIndex >= 0) { _sawFirstPartial = true; return false; }
                if (!_sawFirstPartial) { _sawFirstPartial = true; return false; }
                return true;
            }

            // The tile's pixels, premultiplied BGRA with a stride of four bytes per pixel
            // (AlphaSkia's byte-array read), for the UI thread to wrap in a bitmap. No WPF
            // object is created here.
            private static byte[]? ReadPixels(AtRenderArgs a, out int width, out int height)
            {
                width = 0; height = 0;
                if (a.RenderResult is not AtSkiaImage bridge) return null;
                try
                {
                    var img = bridge.Image;
                    if (img.Width <= 0 || img.Height <= 0) return null;
                    width = img.Width;
                    height = img.Height;
                    return img.ReadPixels();
                }
                finally { bridge.Dispose(); }
            }

            private void BeginLayout(int gen)
            {
                _currentGen = gen;
                _sawFirstPartial = false;
                _footerHeight = 0;
                _partialIdBySystemFirstBar.Clear();
                _barsByPartialId.Clear();
            }

            // ---- jobs ----

            public void FullRender(int gen, AtScore score, IList<double> tracks, AtSettings settings, double width, double dpi)
            {
                MarkLatest(gen);
                if (gen < _latestGen) return; // superseded while queued
                _score = score; _tracks = tracks; _settings = settings;
                settings.Core.EnableLazyLoading = true;
                var r = EnsureRenderer(settings);
                r.UpdateSettings(settings);
                r.Width = width;
                BeginLayout(gen);
                if (width <= 0) return;      // the first Arrange brings the width and renders
                _dpi = dpi;
                SetDpi(dpi);
                r.RenderScore(score, tracks);
            }

            public void ClearScore(int gen)
            {
                MarkLatest(gen);
                _score = null; _tracks = null;
                _currentGen = gen;
                _partialIdBySystemFirstBar.Clear();
                _barsByPartialId.Clear();
            }

            public void Resize(int gen, double width, double dpi)
            {
                if (gen != _latestGen || _score == null || _settings == null)
                {
                    PostToUi(() => _host.OnResizeUnchanged(gen));
                    return;
                }
                var r = EnsureRenderer(_settings);
                bool laidOutBefore = _currentGen == gen && _barsByPartialId.Count > 0;
                if (laidOutBefore && Math.Abs(r.Width - width) < 1.0 && Math.Abs(_dpi - dpi) < 0.001)
                {
                    PostToUi(() => _host.OnResizeUnchanged(gen)); // nothing changed
                    return;
                }
                r.Width = width;
                _dpi = dpi;
                SetDpi(dpi);
                BeginLayout(gen);
                if (width <= 0) return;
                // A width or DPI change re-lays out along the engine's resize path (new
                // tiles, rasterized at the new DPI); the first width renders from scratch.
                if (laidOutBefore) r.ResizeRender();
                else r.RenderScore(_score, _tracks);
            }

            public void Rasterize(int gen, List<string> ids)
            {
                if (gen != _currentGen || _renderer == null) return;
                foreach (var id in ids) _renderer.RenderResult(id);
            }

            public void Recolor(int gen, List<KeyValuePair<AtNote, AtColor?>> changes)
            {
                if (gen != _currentGen || _renderer == null || _score == null) return;
                var systemsToRepaint = new HashSet<string>();
                int? fallbackFromBar = null;
                foreach (var (note, color) in changes)
                {
                    int barIndex = (int)(note.Beat?.Voice?.Bar?.Index ?? -1);
                    if (barIndex < 0) continue;
                    // The stem and flag are read from the beat's style while painting, so the
                    // model carries them on either path below.
                    EngravedNoteRecolor.ApplyStemAndFlags(note, color);
                    // The model carries the notehead's style on both paths as well (D559):
                    // the next layout of this same score (another size, the ground flipped)
                    // reads each notehead's color from the score's own note, and would
                    // otherwise draw the color the score was built with.
                    note.Style = StyleFor(color);
                    if (EngravedNoteRecolor.TryApply(_renderer, note, color))
                    {
                        if (TryFindPartialForBar(barIndex, out var id)) systemsToRepaint.Add(id);
                    }
                    else
                    {
                        // Not reachable: the engine re-lays out from this bar's system to
                        // the end, from the style the model now carries.
                        fallbackFromBar = fallbackFromBar is int b ? Math.Min(b, barIndex) : barIndex;
                    }
                }
                if (fallbackFromBar is int from)
                {
                    _sawFirstPartial = false;
                    _renderer.Render(new PartialHints { FirstChangedMasterBar = from, ReuseViewport = true });
                    return;
                }
                foreach (var id in systemsToRepaint) _renderer.RenderResult(id);
            }

            // D408 tenth amendment: the letter's place repainted with the mode's accidentals,
            // or with the letter again. A layout made since the press drew the letters afresh,
            // so a request from before it is dropped.
            public void ModeAccidentals(int gen, AlphaTab.Model.Bar bar, bool show, AlphaTab.Model.Beat? before)
            {
                if (gen != _currentGen || _renderer == null || _score == null) return;
                if (!(before != null ? EngravedKeyChanges.ShowAccidentals(before, show)
                                     : EngravedModeLetters.ShowAccidentals(_renderer, bar, show))) return;
                if (TryFindPartialForBar((int)bar.Index, out var id)) _renderer.RenderResult(id);
            }

            private static AtNoteStyle? StyleFor(AtColor? color)
            {
                if (color == null) return null;
                var s = new AtNoteStyle();
                s.Colors.Set(AtNoteSubElement.StandardNotationNoteHead, color);
                s.Colors.Set(AtNoteSubElement.StandardNotationAccidentals, color);
                return s;
            }

            private bool TryFindPartialForBar(int barIndex, out string id)
            {
                foreach (var (pid, range) in _barsByPartialId)
                {
                    if (barIndex >= range.first && barIndex <= range.last) { id = pid; return true; }
                }
                id = "";
                return false;
            }

            public void Scout(AtScore score, IList<double> tracks, AtSettings settings, double width, double dpi,
                Action<IReadOnlyList<ScoutedSystem>> onMeasured)
            {
                settings.Core.EnableLazyLoading = true;
                if (_scout == null) _scout = new AtScoreRenderer(settings);
                else _scout.UpdateSettings(settings);
                _scout.Width = Math.Max(1, width);
                SetDpi(dpi);
                _scout.RenderScore(score, tracks);
                var result = new List<ScoutedSystem>();
                var bl = _scout.BoundsLookup;
                if (bl != null)
                {
                    foreach (var sys in bl.StaffSystems)
                    {
                        if (sys.Bars == null || sys.Bars.Count == 0) continue;
                        int first = (int)sys.Bars[0].Index;
                        int last = (int)sys.Bars[sys.Bars.Count - 1].Index;
                        result.Add(new ScoutedSystem(first, last, sys.RealBounds.Y + sys.RealBounds.H));
                    }
                }
                PostToUi(() => onMeasured(result));
            }

            /// <summary>alphaTab's render hints are an interface; this is the record handed
            /// to <c>ScoreRenderer.Render</c> for a partial update from a changed bar.</summary>
            private sealed class PartialHints : AlphaTab.Rendering.RenderHints
            {
                public bool? ReuseViewport { get; set; }
                public double? FirstChangedMasterBar { get; set; }
            }
        }
    }
}
