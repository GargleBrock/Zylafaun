using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Zylafaun.Models
{
 /// <summary>
 /// Minimal goal scheduler that dequeues goals from a goal queue,
 /// invokes the target abstraction, and handles retry with exponential backoff,
 /// deadline and NotBefore gating, and idempotent requeue.
 /// Supports pause/resume and single-step.
 /// </summary>
 public sealed class GoalScheduler
 {
 private readonly IGoalQueue _queue;
 private readonly IBlackboard _board;
 private readonly IReadOnlyDictionary<string, Abstraction> _abstractions;
 private readonly System.TimeSpan _baseBackoff;
 private readonly Action<string>? _log;
 private volatile bool _paused;
 private volatile bool _stepRequested;
 private Goal? _currentGoal;

 public GoalScheduler(IGoalQueue queue,
 IBlackboard board,
 IEnumerable<Abstraction> abstractions,
 System.TimeSpan? baseBackoff = null,
 Action<string>? log = null)
 {
 _queue = queue ?? throw new ArgumentNullException(nameof(queue));
 _board = board ?? throw new ArgumentNullException(nameof(board));
 _abstractions = abstractions?.ToDictionary(a => a.Id) ?? throw new ArgumentNullException(nameof(abstractions));
 _baseBackoff = baseBackoff ?? System.TimeSpan.FromMilliseconds(200);
 _log = log;
 }

 public void Pause() => _paused = true;
 public void Resume() { _paused = false; _stepRequested = false; }
 public bool IsPaused => _paused;
 public Task<bool> StepAsync(CancellationToken ct = default)
 {
 // Request one iteration. Keep paused so the run loop will execute exactly one step
 // and then remain paused.
 _paused = true;
 _stepRequested = true;
 return Task.FromResult(true);
 }

 public Goal? CurrentGoal => _currentGoal;
 public event Action<Goal?>? ActiveGoalChanged;
 public event Action<string, Goal, string?>? GoalLifecycleEvent; // (eventType, goal, reason) - eventType: "Pushed", "Completed", "Dropped", "Deferred", "Failed"

 /// <summary>
 /// Run continuously until canceled, processing goals one at a time.
 /// </summary>
 public async Task RunLoopAsync(CancellationToken ct)
 {
 while (!ct.IsCancellationRequested)
 {
 if (_paused && !_stepRequested)
 {
 await Task.Delay(25, ct).ConfigureAwait(false);
 continue;
 }

 await RunOnceAsync(ct).ConfigureAwait(false);
 if (_paused)
 {
 // If paused, consume the single-step request after one iteration
 _stepRequested = false;
 }
 }
 }

 /// <summary>
 /// Processes a single goal if available. Returns true if a goal completed successfully.
 /// Returns false otherwise (no goal, deferred, or failed & requeued/dropped).
 /// </summary>
 public async Task<bool> RunOnceAsync(CancellationToken ct)
 {
 if (!_queue.TryDequeueGoal(out var goal))
 {
 await Task.Delay(15, ct).ConfigureAwait(false);
 _currentGoal = null; ActiveGoalChanged?.Invoke(null);
 return false;
 }
 _currentGoal = goal; ActiveGoalChanged?.Invoke(_currentGoal);
 var now = DateTimeOffset.UtcNow;

 if (goal.Deadline is { } dl && now > dl)
 {
                _log?.Invoke($"[Scheduler] Dropped expired goal {goal.Action} for {goal.TargetAbstractionId} span {goal.DomainSpan}");
 GoalLifecycleEvent?.Invoke("Dropped", goal, "Deadline expired");
 _currentGoal = null; ActiveGoalChanged?.Invoke(null);
 return false;
 }

 if (goal.NotBefore is { } nb && now < nb)
 {
 // Not ready yet; re-enqueue and wait until time.
 _queue.EnqueueGoal(goal);
 var waitTime = (int)(nb - now).TotalMilliseconds;
 GoalLifecycleEvent?.Invoke("Deferred", goal, $"Waiting {waitTime}ms (NotBefore backoff)");
 var delay = nb - now;
 var ms = (int)System.Math.Clamp(delay.TotalMilliseconds,1,5_000);
 await Task.Delay(ms, ct).ConfigureAwait(false);
 return false;
 }

 if (!_abstractions.TryGetValue(goal.TargetAbstractionId, out var abstraction))
 {
 _log?.Invoke($"[Scheduler] No abstraction found for {goal.TargetAbstractionId}; dropping goal {goal.Action}");
 GoalLifecycleEvent?.Invoke("Dropped", goal, $"Abstraction '{goal.TargetAbstractionId}' not found");
 return false;
 }

 var nextAttempt = goal.Attempt +1;
 if (nextAttempt > goal.MaxAttempts)
 {
                _log?.Invoke($"[Scheduler] MaxAttempts reached for {goal.Action} {goal.TargetAbstractionId} span {goal.DomainSpan}; dropping");
 GoalLifecycleEvent?.Invoke("Dropped", goal, $"Max attempts ({goal.MaxAttempts}) exceeded");
 return false;
 }

                var result = abstraction.Construct(_board, goal.DomainSpan, ct);

 if (result.Success)
 {
                _log?.Invoke($"[Scheduler] Success {goal.Action} {goal.TargetAbstractionId} span {goal.DomainSpan}");
 GoalLifecycleEvent?.Invoke("Completed", goal, result.Message);

 _currentGoal = null; ActiveGoalChanged?.Invoke(null);
 return true;
 }

 // Retry with exponential backoff on defer/failure
 var backoffMs = System.Math.Min(10_000.0, _baseBackoff.TotalMilliseconds * System.Math.Pow(2, goal.Attempt));
 var retryAt = DateTimeOffset.UtcNow.AddMilliseconds(backoffMs);
 var retry = goal with { Attempt = nextAttempt, NotBefore = retryAt };
 _queue.EnqueueGoal(retry);
 var reason = result.Message ?? (result.Deferred ? "Dependencies not ready" : "Execution failed");
 var fullReason = $"{reason} (retry in {(int)backoffMs}ms, attempt {nextAttempt}/{goal.MaxAttempts})";
 GoalLifecycleEvent?.Invoke(result.Deferred ? "Deferred" : "Failed", goal, fullReason);
                _log?.Invoke($"[Scheduler] {(result.Deferred ? "Deferred" : "Failed")} {goal.Action} {goal.TargetAbstractionId} span {goal.DomainSpan}; requeue in {(int)backoffMs}ms (attempt {nextAttempt}/{goal.MaxAttempts})");
 _currentGoal = null; ActiveGoalChanged?.Invoke(null);
 return false;
 }
 }
}
