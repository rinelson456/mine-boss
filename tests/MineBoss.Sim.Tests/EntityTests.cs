using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class EntityTests
{
    private static EntityRegistry NewRegistry()
    {
        var entities = new EntityRegistry();
        entities.Register<Position>("position");
        entities.Register<WalkTarget>("walk_target");
        entities.Register<GoldPouch>("gold_pouch");
        return entities;
    }

    [Fact]
    public void IdsStartAtOneAndAreNeverReused()
    {
        EntityRegistry entities = NewRegistry();
        EntityId a = entities.Create();
        EntityId b = entities.Create();
        entities.Destroy(b);
        EntityId c = entities.Create();

        Assert.Equal(new[] { 1, 2, 3 }, new[] { a.Value, b.Value, c.Value });
        Assert.False(entities.Exists(b));
        Assert.False(entities.Exists(EntityId.None));
    }

    [Fact]
    public void IterationIsAscendingAfterInterleavedChanges()
    {
        EntityRegistry entities = NewRegistry();
        var ids = new List<EntityId>();
        for (int i = 0; i < 10; i++)
        {
            ids.Add(entities.Create());
        }

        // Add components newest-first and out of order, then destroy some in the middle.
        foreach (int i in new[] { 9, 2, 7, 0, 5, 3, 8 })
        {
            entities.Add(ids[i], new Position(i, i));
        }

        entities.Destroy(ids[7]);
        entities.Destroy(ids[0]);
        EntityId late = entities.Create();
        entities.Add(late, new Position(99, 99));
        entities.Add(ids[1], new Position(1, 1));

        Assert.Equal(new[] { 2, 3, 4, 6, 9, 10, 11 }, entities.Store<Position>().Ids().Select(e => e.Value));
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 9, 10, 11 }, entities.All().Select(e => e.Value));
    }

    [Fact]
    public void IterationStaysOrderedPastInitialCapacity()
    {
        EntityRegistry entities = NewRegistry();
        var created = new List<EntityId>();
        for (int i = 0; i < 100; i++)
        {
            created.Add(entities.Create());
        }

        // Even ids first, then odd: every odd add is an insert in the middle of the store.
        foreach (EntityId id in created.Where(e => e.Value % 2 == 0).Concat(created.Where(e => e.Value % 2 == 1)))
        {
            entities.Add(id, new Position(id.Value, 0));
        }

        List<EntityId> ids = entities.Store<Position>().Ids();
        Assert.Equal(created, ids);
        Assert.All(ids, id => Assert.Equal(id.Value, entities.Get<Position>(id).X));
    }

    [Fact]
    public void WithYieldsOnlyEntitiesHavingBothInAscendingOrder()
    {
        EntityRegistry entities = NewRegistry();
        EntityId a = entities.Create();
        EntityId b = entities.Create();
        EntityId c = entities.Create();
        EntityId d = entities.Create();
        entities.Add(d, new Position());
        entities.Add(d, new GoldPouch());
        entities.Add(b, new Position());
        entities.Add(b, new GoldPouch());
        entities.Add(a, new Position());
        entities.Add(c, new GoldPouch());

        Assert.Equal(new[] { b, d }, entities.With<Position, GoldPouch>());
    }

    [Fact]
    public void ComponentsCanBeEditedInPlace()
    {
        EntityRegistry entities = NewRegistry();
        EntityId walker = entities.Create();
        entities.Add(walker, new GoldPouch());

        entities.Get<GoldPouch>(walker).Grains += 12;
        entities.Get<GoldPouch>(walker).Grains += 30;

        Assert.True(entities.TryGet(walker, out GoldPouch pouch));
        Assert.Equal(42, pouch.Grains);
    }

    [Fact]
    public void DestroyRemovesEveryComponent()
    {
        EntityRegistry entities = NewRegistry();
        EntityId walker = entities.Create();
        entities.Add(walker, new Position(1, 2));
        entities.Add(walker, new WalkTarget(3, 4));
        entities.Add(walker, new GoldPouch());

        entities.Destroy(walker);

        Assert.Equal(0, entities.Count);
        Assert.Equal(0, entities.Store<Position>().Count);
        Assert.Equal(0, entities.Store<WalkTarget>().Count);
        Assert.Equal(0, entities.Store<GoldPouch>().Count);
        Assert.False(entities.TryGet(walker, out Position _));
        Assert.Throws<KeyNotFoundException>(() => entities.Get<Position>(walker));
    }

    [Fact]
    public void StaleAndMissingIdsAreRefused()
    {
        EntityRegistry entities = NewRegistry();
        EntityId walker = entities.Create();
        entities.Destroy(walker);

        Assert.Throws<InvalidOperationException>(() => entities.Destroy(walker));
        Assert.Throws<InvalidOperationException>(() => entities.Add(walker, new Position()));
        Assert.Throws<InvalidOperationException>(() => entities.Add(new EntityId(42), new Position()));
        Assert.False(entities.Remove<Position>(walker));
    }

    [Fact]
    public void AddingTheSameComponentTwiceThrows()
    {
        EntityRegistry entities = NewRegistry();
        EntityId walker = entities.Create();
        entities.Add(walker, new Position());
        Assert.Throws<InvalidOperationException>(() => entities.Add(walker, new Position()));
        Assert.True(entities.Remove<Position>(walker));
        Assert.False(entities.Has<Position>(walker));
    }

    [Fact]
    public void RegistrationRules()
    {
        var entities = new EntityRegistry();
        entities.Register<Position>("position");
        Assert.Throws<ArgumentException>(() => entities.Register<Position>("position_again"));
        Assert.Throws<ArgumentException>(() => entities.Register<GoldPouch>("position"));
        Assert.Throws<ArgumentException>(() => entities.Register<GoldPouch>("Gold Pouch"));
        Assert.Throws<InvalidOperationException>(() => entities.Store<WalkTarget>());

        entities.Create();
        Assert.Throws<InvalidOperationException>(() => entities.Register<GoldPouch>("gold_pouch"));
    }

    [Fact]
    public void ChangingAStoreWhileIteratingItThrows()
    {
        EntityRegistry entities = NewRegistry();
        for (int i = 0; i < 3; i++)
        {
            entities.Add(entities.Create(), new Position());
        }

        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (EntityId id in entities.Store<Position>())
            {
                entities.Destroy(id);
            }
        });
    }

    [Fact]
    public void CreatingWhileIteratingAllThrows()
    {
        EntityRegistry entities = NewRegistry();
        entities.Create();
        entities.Create();
        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (EntityId _ in entities.All())
            {
                entities.Create();
            }
        });
    }

    [Fact]
    public void ChangingTheSecondStoreDuringWithThrows()
    {
        EntityRegistry entities = NewRegistry();
        for (int i = 0; i < 3; i++)
        {
            EntityId id = entities.Create();
            entities.Add(id, new Position());
            entities.Add(id, new GoldPouch());
        }

        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (EntityId id in entities.With<Position, GoldPouch>())
            {
                entities.Remove<GoldPouch>(id);
            }
        });
    }

    [Fact]
    public void ComponentStateIsInTheStateHash()
    {
        Simulation a = TestWorlds.Create(1849);
        Simulation b = TestWorlds.Create(1849);
        Assert.Equal(a.StateHash(), b.StateHash());

        b.World.Entities.Get<GoldPouch>(new EntityId(5)).Grains = 1;
        Assert.NotEqual(a.StateHash(), b.StateHash());

        b.World.Entities.Get<GoldPouch>(new EntityId(5)).Grains = 0;
        Assert.Equal(a.StateHash(), b.StateHash());

        b.World.Entities.Add(new EntityId(5), new WalkTarget(0, 0));
        Assert.NotEqual(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void EntityWithoutComponentsIsInTheStateHash()
    {
        Simulation a = TestWorlds.Create(1849);
        Simulation b = TestWorlds.Create(1849);
        b.World.Entities.Create();
        Assert.NotEqual(a.StateHash(), b.StateHash());
    }
}
