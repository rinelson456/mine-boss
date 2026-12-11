using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class CommandQueueTests
{
    [Fact]
    public void CommandAppliesAtStartOfNextTickBeforeSystemsRun()
    {
        var events = new List<string>();
        var sim = new Simulation(1, TestContent.Real);
        sim.AddSystem(new ProbeSystem("probe", events));
        sim.Step();

        sim.Enqueue(new SetProbeCommand("probe", 5, events));
        Assert.Equal(1, sim.PendingCommandCount);
        Assert.Empty(sim.CommandLog);

        sim.Step();
        Assert.Equal(new[] { "probe@0 value=0", "set probe=5@1", "probe@1 value=5" }, events);
        Assert.Equal(0, sim.PendingCommandCount);
    }

    [Fact]
    public void SameTickCommandsApplyInArrivalOrder()
    {
        var events = new List<string>();
        var sim = new Simulation(1, TestContent.Real);
        sim.AddSystem(new ProbeSystem("probe", events));
        sim.Enqueue(new SetProbeCommand("probe", 1, events));
        sim.Enqueue(new SetProbeCommand("probe", 2, events));
        sim.Enqueue(new SetProbeCommand("probe", 3, events));
        sim.Step();

        Assert.Equal(new[] { "set probe=1@0", "set probe=2@0", "set probe=3@0", "probe@0 value=3" }, events);
        Assert.Equal(new long[] { 0, 1, 2 }, sim.CommandLog.Select(r => r.Sequence));
    }

    [Fact]
    public void CommandEnqueuedDuringATickWaitsForTheNextTick()
    {
        var events = new List<string>();
        var sim = new Simulation(1, TestContent.Real);
        var probe = new ProbeSystem("probe", events);
        bool sent = false;
        probe.OnStep = _ =>
        {
            if (!sent)
            {
                sent = true;
                sim.Enqueue(new SetProbeCommand("probe", 9, events));
            }
        };
        sim.AddSystem(probe);

        sim.Step();
        Assert.Equal(new[] { "probe@0 value=0" }, events);

        sim.Step();
        Assert.Equal(new[] { "probe@0 value=0", "set probe=9@1", "probe@1 value=9" }, events);
    }

    [Fact]
    public void RejectedCommandIsLoggedAndChangesNothing()
    {
        var events = new List<string>();
        var sim = new Simulation(1, TestContent.Real);
        var probe = new ProbeSystem("probe", events) { Value = 4 };
        sim.AddSystem(probe);
        ulong before = sim.StateHash();

        sim.Enqueue(new SetProbeCommand("probe", -1, events));
        sim.Step();

        Assert.Equal(4, probe.Value);
        CommandRecord record = Assert.Single(sim.CommandLog);
        Assert.False(record.Result.Applied);
        Assert.Equal("Negative value.", record.Result.RejectionReason);
        Assert.Equal(0, record.Tick);

        // Only the tick counter moved.
        var reference = new Simulation(1, TestContent.Real);
        reference.AddSystem(new ProbeSystem("probe", new List<string>()) { Value = 4 });
        reference.Step();
        Assert.NotEqual(before, sim.StateHash());
        Assert.Equal(reference.StateHash(), sim.StateHash());
    }

    [Fact]
    public void LogRecordsTickSequenceAndResult()
    {
        Simulation sim = TestWorlds.Create(1);
        sim.Enqueue(new SetWalkerTargetCommand(new EntityId(1), 10, 10));
        sim.Step();
        sim.Step();
        sim.Enqueue(new SetWalkerTargetCommand(new EntityId(99), 10, 10));
        sim.Enqueue(new SetWalkerTargetCommand(new EntityId(2), 5, 5));
        sim.Step();

        Assert.Collection(
            sim.CommandLog,
            r => Assert.Equal((0L, 0L, true), (r.Tick, r.Sequence, r.Result.Applied)),
            r => Assert.Equal((2L, 1L, false), (r.Tick, r.Sequence, r.Result.Applied)),
            r => Assert.Equal((2L, 2L, true), (r.Tick, r.Sequence, r.Result.Applied)));
    }

    [Fact]
    public void QueueKeepsTickThenSequenceOrder()
    {
        var queue = new CommandQueue();
        var command = new SetWalkerTargetCommand(new EntityId(1), 0, 0);
        queue.Enqueue(command, 5);
        queue.Enqueue(command, 3);
        queue.Enqueue(command, 5);
        queue.Enqueue(command, 4);

        var due = new List<ScheduledCommand>();
        queue.TakeDue(4, due);
        Assert.Equal(new[] { (3L, 1L), (4L, 3L) }, due.Select(c => (c.Tick, c.Sequence)));
        Assert.Equal(2, queue.PendingCount);

        due.Clear();
        queue.TakeDue(5, due);
        Assert.Equal(new[] { (5L, 0L), (5L, 2L) }, due.Select(c => (c.Tick, c.Sequence)));
    }

    [Fact]
    public void QueueRejectsBadInput()
    {
        var queue = new CommandQueue();
        Assert.Throws<ArgumentNullException>(() => queue.Enqueue(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(new SetWalkerTargetCommand(new EntityId(1), 0, 0), -1));
    }
}
