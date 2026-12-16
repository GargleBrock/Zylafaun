using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// Audit trail entry with replay support
    /// </summary>
    public class AuditEntry : INotifyPropertyChanged
    {
        private bool _isReplayHighlight;

        public string Message { get; set; } = string.Empty;
        public string OperationType { get; set; } = string.Empty; // "Push", "Completed", "Dropped", "Deferred", "Failed"
        public Goal? Goal { get; set; } // The goal being operated on
        public string? Reason { get; set; } // Why deferred/failed/dropped

        public bool IsReplayHighlight
        {
            get => _isReplayHighlight;
            set
            {
                if (_isReplayHighlight != value)
                {
                    _isReplayHighlight = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsReplayHighlight)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public partial class BlackboardInspector : UserControl
    {
        private readonly DispatcherTimer _timer;
        private readonly DispatcherTimer _replayTimer;
        private InMemoryBlackboard? _board;
        private GoalScheduler? _scheduler;
        private Composition? _composition; // Store composition reference
        private TextBlock? _activeGoalBlock; // resolved from XAML
        private readonly ObservableCollection<AuditEntry> _auditTrail = new(); // Full history
        private readonly ObservableCollection<AuditEntry> _auditTrailDisplay = new(); // What's shown in UI
        private readonly ObservableCollection<Goal> _replayPendingGoals = new(); // Virtual stack state during replay (observable for smooth UI)
        private int _replayPosition = 0;
        private bool _isReplaying = false;
        private bool _showProgressOnly = true; // Filter out Deferred/Failed by default

        public BlackboardInspector()
        {
            InitializeComponent();
            _activeGoalBlock = FindName("txtActiveGoal") as TextBlock;
            lstAuditTrail.ItemsSource = _auditTrailDisplay; // Bind to display collection, not storage

            // Add keyboard handler for copying selected audit entries
            lstAuditTrail.PreviewKeyDown += AuditTrail_PreviewKeyDown;

            _timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = System.TimeSpan.FromMilliseconds(500)
            };
            _timer.Tick += OnTimerTick;

            _replayTimer = new DispatcherTimer(DispatcherPriority.Normal)
            {
                Interval = System.TimeSpan.FromMilliseconds(500)
            };
            _replayTimer.Tick += OnReplayTick;

            // Auto-pause when inspector is hidden/docked but not visible
            IsVisibleChanged += UserControl_IsVisibleChanged;
        }

        private void AuditTrail_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // Handle Ctrl+C to copy selected audit entries
            if (e.Key == System.Windows.Input.Key.C &&
            (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == System.Windows.Input.ModifierKeys.Control)
            {
                var selectedItems = lstAuditTrail.SelectedItems.Cast<AuditEntry>().ToList();
                if (selectedItems.Count > 0)
                {
                    var text = string.Join(Environment.NewLine, selectedItems.Select(e => e.Message));
                    System.Windows.Clipboard.SetText(text);
                    e.Handled = true;
                }
            }
        }

        private void OnTimerTick(object? sender, EventArgs e) => Refresh();

        public InMemoryBlackboard? BlkBoard
        {
            get => _board;
            set
            {
                if (_board != null)
                {
                    _board.GoalEnqueued -= OnGoalEnqueued;
                    _board.GoalLifecycleEvent -= OnGoalLifecycleEvent;
                }
                _board = value;
                if (_board != null)
                {
                    _board.GoalEnqueued += OnGoalEnqueued;
                    _board.GoalLifecycleEvent += OnGoalLifecycleEvent;
                }
                if (IsLoaded) Refresh();
            }
        }

        public GoalScheduler? Scheduler
        {
            get => _scheduler;
            set
            {
                if (_scheduler != null)
                {
                    _scheduler.ActiveGoalChanged -= OnActiveGoalChanged;
                    _scheduler.GoalLifecycleEvent -= OnGoalLifecycleEvent;
                }
                _scheduler = value;
                if (_scheduler != null)
                {
                    _scheduler.ActiveGoalChanged += OnActiveGoalChanged;
                    _scheduler.GoalLifecycleEvent += OnGoalLifecycleEvent;
                }
                UpdateState();
            }
        }

        // Add property to pass composition to inspector
        public Composition? Composition
        {
            get => _composition;
            set => _composition = value;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            Refresh();
            // Live Update unticked stays unticked: the view outlives its window (D482), so a
            // window opened again must not restart what the box stopped.
            if (chkLiveUpdate.IsChecked != false) _timer.Start();
            UpdateState();

            // Initialize display to show full audit trail
            SyncDisplayToFullHistory();
        }

        private void SyncDisplayToFullHistory()
        {
            _auditTrailDisplay.Clear();
            foreach (var entry in _auditTrail)
            {
                _auditTrailDisplay.Add(entry);
            }
        }

        /// <summary>
        /// Stops the refresh while no window shows the view. The timer's tick and the
        /// visibility handler stay attached: the view lives for the whole run and is shown
        /// again each time View ▸ Blackboard opens its window (D482), and with them taken off
        /// at the first close, a window opened again never refreshed.
        /// </summary>
        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _timer.Stop();        }

        private void UserControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            // Only auto-start/stop if "Live Update" checkbox is checked
            // Manual override (unchecked) takes precedence
            var liveUpdateCheckbox = FindName("chkLiveUpdate") as System.Windows.Controls.CheckBox;
            bool liveUpdateEnabled = liveUpdateCheckbox?.IsChecked ?? true;

            if (!liveUpdateEnabled)
            {
                // User manually disabled live updates - respect that choice
                return;
            }

            // Auto-pause/resume based on visibility
            if (IsVisible)
            {
                _timer.Start();
                Refresh(); // Immediate refresh when becoming visible
            }
            else
            {
                _timer.Stop();
            }
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            _scheduler?.Pause();
            _board?.ClearAll();
            _auditTrail.Clear();
            _auditTrailDisplay.Clear();
            Refresh();
            UpdateState();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();

        private void ClearAudit_Click(object sender, RoutedEventArgs e)
        {
            StopReplay();
            _auditTrail.Clear();
            _auditTrailDisplay.Clear();
        }

        private void ReplayPlay_Click(object sender, RoutedEventArgs e)
        {
            if (_auditTrail.Count == 0) return;

            // Start from beginning if not already in progress
            if (_replayPosition == 0 || !_isReplaying)
            {
                _replayPosition = 0;
                _replayPendingGoals.Clear(); // Start with empty virtual stack

                // Bind to the observable collection once (not on every tick)
                if (lstGoals.ItemsSource != _replayPendingGoals)
                {
                    lstGoals.ItemsSource = _replayPendingGoals;
                }

                // Clear display and show first entry immediately
                _auditTrailDisplay.Clear();
                if (_auditTrail.Count > 0)
                {
                    var firstEntry = _auditTrail[0];
                    _auditTrailDisplay.Add(firstEntry);

                    // Apply first operation
                    ApplyOperation(firstEntry);

                    // No need to reassign ItemsSource - ObservableCollection will notify

                    if (txtReplayEvent != null)
                    {
                        txtReplayEvent.Text = $"? {firstEntry.OperationType}";
                        txtReplayEvent.Visibility = Visibility.Visible;
                    }

                    _replayPosition = 1; // Next tick will show entry at index 1
                }
            }

            _isReplaying = true;
            _replayTimer.Start();

            btnReplayPlay.IsEnabled = false;
            btnReplayPause.IsEnabled = true;
            btnReplayStop.IsEnabled = true;
        }

        private void ReplayPause_Click(object sender, RoutedEventArgs e)
        {
            _replayTimer.Stop();
            _isReplaying = false;

            btnReplayPlay.IsEnabled = true;
            btnReplayPause.IsEnabled = false;
        }

        private void ReplayStop_Click(object sender, RoutedEventArgs e)
        {
            StopReplay();
        }

        private void ReplayRewind_Click(object sender, RoutedEventArgs e)
        {
            StopReplay();
            _replayPosition = 0;
        }

        private void ReplayStep_Click(object sender, RoutedEventArgs e)
        {
            if (_auditTrail.Count == 0) return;

            // If not in replay mode, start from beginning
            if (_replayPosition == 0 && !_isReplaying)
            {
                _replayPendingGoals.Clear();
                _isReplaying = true;

                // Bind to observable collection once
                if (lstGoals.ItemsSource != _replayPendingGoals)
                {
                    lstGoals.ItemsSource = _replayPendingGoals;
                }
            }

            // If we've reached the end, do nothing
            if (_replayPosition >= _auditTrail.Count)
            {
                return;
            }

            // Show current entry
            var currentEntry = _auditTrail[_replayPosition];

            _auditTrailDisplay.Clear();
            _auditTrailDisplay.Add(currentEntry);

            // Apply operation to virtual stack (ObservableCollection will update UI)
            ApplyOperation(currentEntry);

            // No need to reassign ItemsSource

            if (txtReplayEvent != null)
            {
                txtReplayEvent.Text = $"? {currentEntry.OperationType}";
                txtReplayEvent.Visibility = Visibility.Visible;
            }

            // Advance position
            _replayPosition++;

            // Enable/disable buttons based on position
            btnReplayPlay.IsEnabled = _replayPosition < _auditTrail.Count;
            btnReplayPause.IsEnabled = false;
            btnReplayStop.IsEnabled = true;
        }

        private void StopReplay()
        {
            _replayTimer.Stop();
            _isReplaying = false;
            _replayPosition = 0;

            // Restore full audit trail display
            SyncDisplayToFullHistory();

            // Restore live view
            RestoreLiveView();

            btnReplayPlay.IsEnabled = true;
            btnReplayPause.IsEnabled = false;
            btnReplayStop.IsEnabled = false;
        }

        private void RestoreLiveView()
        {
            // Restore to current actual state
            if (_board != null)
            {
                lstGoals.ItemsSource = _board.PendingGoalsSnapshot();
            }

            // Restore active goal display
            if (_activeGoalBlock != null && _scheduler != null)
            {
                var activeGoal = _scheduler.CurrentGoal;
                _activeGoalBlock.Text = activeGoal == null
                ? "(none)"
                : $"{activeGoal.Action} -> {activeGoal.TargetAbstractionId} [{activeGoal.DomainSpan.Start},{activeGoal.DomainSpan.End})";
            }

            // Hide replay event indicator
            if (txtReplayEvent != null)
            {
                txtReplayEvent.Visibility = Visibility.Collapsed;
            }
        }

        private void OnReplayTick(object? sender, EventArgs e)
        {
            if (_replayPosition >= _auditTrail.Count)
            {
                // Reached the end
                StopReplay();
                return;
            }

            var currentEntry = _auditTrail[_replayPosition];

            // Clear display and show ONLY current entry (slideshow mode)
            _auditTrailDisplay.Clear();
            _auditTrailDisplay.Add(currentEntry);

            // Apply operation to replay stack (ObservableCollection will notify UI automatically)
            ApplyOperation(currentEntry);

            // No need to reassign ItemsSource - ObservableCollection handles updates

            // Show event indicator
            if (txtReplayEvent != null)
            {
                txtReplayEvent.Text = $"? {currentEntry.OperationType}";
                txtReplayEvent.Visibility = Visibility.Visible;
            }

            // Advance to next position
            _replayPosition++;
        }

        private void ApplyOperation(AuditEntry entry)
        {
            if (entry.Goal == null) return;

            switch (entry.OperationType)
            {
                case "Push":
                    // Add goal to virtual stack
                    _replayPendingGoals.Add(entry.Goal);
                    break;

                case "Completed":
                case "Dropped":
                    // Remove goal from virtual stack by matching identity (not reference)
                    var goalToRemove = _replayPendingGoals.FirstOrDefault(g =>
                    g.TargetAbstractionId == entry.Goal.TargetAbstractionId &&
                    g.Action == entry.Goal.Action &&
                    g.DomainSpan.Start == entry.Goal.DomainSpan.Start &&
                    g.DomainSpan.End == entry.Goal.DomainSpan.End);

                    if (goalToRemove != null)
                    {
                        _replayPendingGoals.Remove(goalToRemove);
                    }
                    break;

                case "Deferred":
                case "Failed":
                    // Goal stays in stack (will be retried)
                    // No change needed
                    break;
            }
        }

        private void LiveUpdate_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // Guard against being called during XAML initialization before constructor completes
            if (_timer == null) return;

            var checkbox = sender as System.Windows.Controls.CheckBox;
            if (checkbox?.IsChecked == true)
            {
                _timer.Start();
                Refresh(); // Immediate refresh when enabled
            }
            else
            {
                _timer.Stop();
            }
        }

        private void ShowProgressOnly_CheckedChanged(object sender, RoutedEventArgs e)
        {
            var checkbox = sender as System.Windows.Controls.CheckBox;
            _showProgressOnly = checkbox?.IsChecked ?? true;

            // Rebuild display based on new filter setting
            RebuildAuditDisplay();
        }

        private void RebuildAuditDisplay()
        {
            if (_isReplaying) return; // Don't rebuild during replay

            _auditTrailDisplay.Clear();

            foreach (var entry in _auditTrail)
            {
                if (ShouldShowEntry(entry))
                {
                    _auditTrailDisplay.Add(entry);
                }
            }
        }

        private bool ShouldShowEntry(AuditEntry entry)
        {
            if (!_showProgressOnly) return true; // Show all in debug mode

            // In progress mode, hide Deferred and Failed events
            return entry.OperationType != "Deferred" && entry.OperationType != "Failed";
        }

        // Button4: Step -> single step the scheduler
        private async void Step_Click(object sender, RoutedEventArgs e)
        {
            if (_scheduler == null) return;
            _scheduler.Pause();
            await _scheduler.StepAsync(); // request one iteration
            await Task.Delay(50); // give run loop a moment to execute one step
            Refresh();
            UpdateState();
            e.Handled = true;
        }

        private void Pause_Click(object sender, RoutedEventArgs e)
        {
            _scheduler?.Pause();
            UpdateState();
        }
        private void Resume_Click(object sender, RoutedEventArgs e)
        {
            _scheduler?.Resume();
            UpdateState();
        }

        private void Refresh()
        {
            if (!IsLoaded || _board == null) return;
            lstResources.ItemsSource = _board.ResourcesSnapshot();
            lstConstraints.ItemsSource = _board.ConstraintsSnapshot();

            // Only update goals if not in replay mode
            if (!_isReplaying)
            {
                lstGoals.ItemsSource = _board.PendingGoalsSnapshot();
            }

            lstCompletions.ItemsSource = _board.CompletionsSnapshot(); // Use new CompletionMarker snapshot
        }

        private void UpdateState()
        {
            if (_scheduler == null)
            {
                if (_activeGoalBlock != null) _activeGoalBlock.Text = "(none)";
                txtState.Text = "";
                return;
            }
            txtState.Text = _scheduler.IsPaused ? "Paused" : "Running";
        }

        private void LaunchFunctionEditorTest()
        {
            // Build a simple hosted window containing the FunctionEditorControl
            var owner = Window.GetWindow(this);
            var ctrl = new FunctionEditorControl("Test Function", "Time (s)", "Value")
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };

            // Add a couple of example right-side buttons
            var resetBtn = new Button { Content = "Reset", Padding = new Thickness(6, 2, 6, 2), MinWidth = 60 };
            resetBtn.Click += (_, __) => ctrl.ResetToFlat(0.5);

            var randomBtn = new Button { Content = "Random", Padding = new Thickness(6, 2, 6, 2), MinWidth = 60 };
            randomBtn.Click += (_, __) =>
            {
                var rnd = new Random();
                var pts = new System.Windows.Point[]
     {
 new(0, rnd.NextDouble()),
 new(0.25, rnd.NextDouble()),
 new(0.5, rnd.NextDouble()),
 new(0.75, rnd.NextDouble()),
 new(1, rnd.NextDouble()),
            };
                ctrl.SetNormalizedPoints(pts);
            };
            ctrl.RightButtons.Add(resetBtn);
            ctrl.RightButtons.Add(randomBtn);

            // Seed a simple curve
            ctrl.SetNormalizedPoints(new System.Windows.Point[]
            {
 new(0,0.2), new(0.25,0.35), new(0.5,0.5), new(0.75,0.65), new(1,0.8)
            });

            // CRITICAL: Set window size to maintain1:24 aspect ratio
            // Control has30px header +28px footer =58px overhead
            // For1:24 ratio:1200px wide,50px for canvas, ~108px total height
            double canvasWidth = 1200;
            double canvasHeight = 50; //1:24 ratio
            double windowHeight = canvasHeight + 58; //30px header +28px footer

            var win = new Window
            {
                Title = "Function Editor Test (1:24 aspect ratio)",
                Content = ctrl,
                Width = canvasWidth + 24, // +24px for left margin with range label
                Height = windowHeight,
                SizeToContent = SizeToContent.Manual,
                ResizeMode = ResizeMode.CanResizeWithGrip, // Allow vertical resizing
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = owner
            };
            win.Show();
        }

        private void OnActiveGoalChanged(Goal? goal)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_activeGoalBlock != null)
                    _activeGoalBlock.Text = goal == null ? "(none)" : $"{goal.Action} -> {goal.TargetAbstractionId} [{goal.DomainSpan.Start},{goal.DomainSpan.End})";
            }, DispatcherPriority.Normal);
        }

        private void OnGoalLifecycleEvent(string eventType, Goal goal, string? reason)
        {
            Dispatcher.BeginInvoke(() =>
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var message = $"[{timestamp}] {eventType}: {goal.Action} -> {goal.TargetAbstractionId} {goal.DomainSpan}";
                if (!string.IsNullOrWhiteSpace(reason))
                {
                    message += $"\n            Reason: {reason}";
                }

                // Map event type to operation type
                string operationType = eventType; // "Completed", "Dropped", "Deferred", "Failed"

                var entry = new AuditEntry
                {
                    Message = message,
                    OperationType = operationType,
                    Goal = goal,
                    Reason = reason
                };

                _auditTrail.Add(entry);

                // Also add to display if not replaying AND passes filter
                if (!_isReplaying && ShouldShowEntry(entry))
                {
                    _auditTrailDisplay.Add(entry);

                    // Auto-scroll to bottom
                    if (lstAuditTrail.Items.Count > 0)
                    {
                        lstAuditTrail.ScrollIntoView(lstAuditTrail.Items[lstAuditTrail.Items.Count - 1]);
                    }
                }

                // Limit audit trail to last 1000 entries to prevent memory issues
                while (_auditTrail.Count > 1000)
                {
                    _auditTrail.RemoveAt(0);
                    if (!_isReplaying && _auditTrailDisplay.Count > 0)
                    {
                        _auditTrailDisplay.RemoveAt(0);
                    }
                    if (_replayPosition > 0) _replayPosition--;
                }
            }, DispatcherPriority.Background);
        }

        private void OnGoalEnqueued(Goal goal)
        {
            Dispatcher.BeginInvoke(() =>
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var message = $"[{timestamp}] Pushed: {goal.Action} -> {goal.TargetAbstractionId} {goal.DomainSpan}";

                var entry = new AuditEntry
                {
                    Message = message,
                    OperationType = "Push",
                    Goal = goal
                };

                _auditTrail.Add(entry);

                // Also add to display if not replaying AND passes filter
                if (!_isReplaying && ShouldShowEntry(entry))
                {
                    _auditTrailDisplay.Add(entry);

                    // Auto-scroll to bottom
                    if (lstAuditTrail.Items.Count > 0)
                    {
                        lstAuditTrail.ScrollIntoView(lstAuditTrail.Items[lstAuditTrail.Items.Count - 1]);
                    }
                }

                // Limit audit trail to last 1000 entries to prevent memory issues
                while (_auditTrail.Count > 1000)
                {
                    _auditTrail.RemoveAt(0);
                    if (!_isReplaying && _auditTrailDisplay.Count > 0)
                    {
                        _auditTrailDisplay.RemoveAt(0);
                    }
                    if (_replayPosition > 0) _replayPosition--;
                }
            }, DispatcherPriority.Background);
        }
    }
}
