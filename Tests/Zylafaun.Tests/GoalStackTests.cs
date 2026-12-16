using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for goal stack implementation aligned with BLACKBOARD_SYSTEM.md
    /// Verifies:
    /// - Goal stack stores system state (active construction tasks)
    /// - Stack semantics (LIFO)
    /// - Goal-Sheaf bidirectional linkage
    /// - Audit trail records stack operations
    /// </summary>
    public class GoalStackTests
    {
        [Fact]
        public void GoalStack_StartsEmpty()
        {
            // Arrange
            var board = new InMemoryBlackboard();

            // Act
            var goals = board.PendingGoalsSnapshot();

            // Assert
            Assert.Empty(goals);
        }

        [Fact]
        public void EnqueueGoal_PushesToStack()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act
            board.EnqueueGoal(goal);
            var goals = board.PendingGoalsSnapshot();

            // Assert
            Assert.Single(goals);
            Assert.Equal("TestAbstraction", goals[0].TargetAbstractionId);
        }

        [Fact]
        public void TryDequeueGoal_PopsFromStack_LIFO()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal1 = new Goal(
                TargetAbstractionId: "First",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            var goal2 = new Goal(
                TargetAbstractionId: "Second",
                Action: "Construct",
                DomainSpan: new Span(1000, 2000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act - push goal1 then goal2
            board.EnqueueGoal(goal1);
            board.EnqueueGoal(goal2);

            // Pop should return goal2 first (LIFO - last in, first out)
            bool popped = board.TryDequeueGoal(out var dequeuedGoal);

            // Assert
            Assert.True(popped);
            Assert.NotNull(dequeuedGoal);
            Assert.Equal("Second", dequeuedGoal.TargetAbstractionId);

            // Stack should now contain only goal1
            var remaining = board.PendingGoalsSnapshot();
            Assert.Single(remaining);
            Assert.Equal("First", remaining[0].TargetAbstractionId);
        }

        [Fact]
        public void Goal_CanLinkToSheaf()
        {
            // Arrange
            var sheaf = new Sheaf
            {
                Name = "TestSheaf",
                Offset = 0,
                Length = 1000
            };

            // Act - create goal with sheaf linkage
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "ConstructSheaf",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.High,
                Args: ImmutableDictionary<string, object?>.Empty,
                SheafId: sheaf.Id); // Link to sheaf

            // Assert
            Assert.NotNull(goal.SheafId);
            Assert.Equal(sheaf.Id, goal.SheafId);
        }

        [Fact]
        public void Composition_GoalStack_PersistsWithComposition()
        {
            // Arrange
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);

            // Act - access goal stack (should be empty initially)
            var goalStack = composition.GoalStack;

            // Assert
            Assert.NotNull(goalStack);
            Assert.Empty(goalStack);
        }

        [Fact]
        public void AuditTrail_RecordsPushOperation()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act
            board.EnqueueGoal(goal);
            var auditTrail = board.AuditTrailSnapshot();

            // Assert
            Assert.Single(auditTrail);
            Assert.Equal("Push", auditTrail[0].EventType);
            Assert.Equal("TestAbstraction", auditTrail[0].Goal.TargetAbstractionId);
        }

        [Fact]
        public void AuditTrail_RecordsPopOperation()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act
            board.EnqueueGoal(goal);
            board.TryDequeueGoal(out _);
            var auditTrail = board.AuditTrailSnapshot();

            // Assert
            Assert.Equal(2, auditTrail.Count);
            Assert.Equal("Push", auditTrail[0].EventType);
            Assert.Equal("Pop", auditTrail[1].EventType);
        }

        [Fact]
        public void AuditTrail_RecordsDeferOperation()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act
            board.FireGoalLifecycleEvent("Deferred", goal, "Dependencies not met");
            var auditTrail = board.AuditTrailSnapshot();

            // Assert
            Assert.Single(auditTrail);
            Assert.Equal("Defer", auditTrail[0].EventType);
            Assert.Equal("Dependencies not met", auditTrail[0].Reason);
        }

        [Fact]
        public void AuditTrail_RecordsFailOperation()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act
            board.FireGoalLifecycleEvent("Failed", goal, "Construction error");
            var auditTrail = board.AuditTrailSnapshot();

            // Assert
            Assert.Single(auditTrail);
            Assert.Equal("Fail", auditTrail[0].EventType);
            Assert.Equal("Construction error", auditTrail[0].Reason);
        }

        [Fact]
        public void DeepStructureNode_HasUniqueId()
        {
            // Arrange & Act
            var sheaf1 = new Sheaf { Name = "Sheaf1" };
            var sheaf2 = new Sheaf { Name = "Sheaf2" };

            // Assert
            Assert.NotEqual(sheaf1.Id, sheaf2.Id);
            Assert.False(string.IsNullOrEmpty(sheaf1.Id));
            Assert.False(string.IsNullOrEmpty(sheaf2.Id));
        }

        [Fact]
        public void GoalStack_Idempotency_PreventsDuplicates()
        {
            // Arrange
            var board = new InMemoryBlackboard();
            var goal = new Goal(
                TargetAbstractionId: "TestAbstraction",
                Action: "Construct",
                DomainSpan: new Span(0, 1000),
                Priority: GoalPriority.Normal,
                Args: ImmutableDictionary<string, object?>.Empty);

            // Act - enqueue same goal twice
            board.EnqueueGoal(goal);
            board.EnqueueGoal(goal);

            var goals = board.PendingGoalsSnapshot();

            // Assert - should only have one goal (idempotency)
            Assert.Single(goals);
        }
    }
}
