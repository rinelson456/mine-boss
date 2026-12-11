using System.Text.RegularExpressions;

namespace MineBoss.Sim;

/// <summary>
/// Creates and destroys entities and owns one store per component type (ARC-05).
/// Component types are registered up front under stable names; stores are hashed (and will be
/// saved, ARC-07) in registration order, so that order is part of the deterministic contract.
/// </summary>
public sealed partial class EntityRegistry
{
    private readonly List<IComponentStore> _stores = new();
    // Lookup only, never iterated, so Dictionary order can't leak into results.
    private readonly Dictionary<Type, IComponentStore> _storesByType = new();
    private readonly List<int> _alive = new();
    private int _nextId = 1;
    private int _aliveVersion;

    public int Count => _alive.Count;

    /// <summary>Registers a component type. Must happen before the first entity is created.</summary>
    public ComponentStore<T> Register<T>(string name) where T : struct, IComponent
    {
        if (_nextId != 1)
        {
            throw new InvalidOperationException("Register component types before creating entities.");
        }

        if (!StoreName().IsMatch(name))
        {
            throw new ArgumentException($"Component name '{name}' must be lowercase letters, digits and underscores.", nameof(name));
        }

        if (_storesByType.ContainsKey(typeof(T)))
        {
            throw new ArgumentException($"{typeof(T).Name} is already registered.", nameof(name));
        }

        foreach (IComponentStore existing in _stores)
        {
            if (existing.Name == name)
            {
                throw new ArgumentException($"A component named '{name}' is already registered.", nameof(name));
            }
        }

        var store = new ComponentStore<T>(name);
        _stores.Add(store);
        _storesByType.Add(typeof(T), store);
        return store;
    }

    public ComponentStore<T> Store<T>() where T : struct, IComponent
    {
        if (_storesByType.TryGetValue(typeof(T), out IComponentStore? store))
        {
            return (ComponentStore<T>)store;
        }

        throw new InvalidOperationException($"Component type {typeof(T).Name} has not been registered.");
    }

    public EntityId Create()
    {
        var entity = new EntityId(_nextId);
        _nextId = checked(_nextId + 1);
        _alive.Add(entity.Value);
        _aliveVersion++;
        return entity;
    }

    public bool Exists(EntityId entity) => _alive.BinarySearch(entity.Value) >= 0;

    /// <summary>Destroys the entity and every component it has.</summary>
    public void Destroy(EntityId entity)
    {
        int index = _alive.BinarySearch(entity.Value);
        if (index < 0)
        {
            throw new InvalidOperationException($"Entity {entity} does not exist.");
        }

        foreach (IComponentStore store in _stores)
        {
            store.Remove(entity);
        }

        _alive.RemoveAt(index);
        _aliveVersion++;
    }

    public void Add<T>(EntityId entity, T component) where T : struct, IComponent
    {
        ComponentStore<T> store = Store<T>();
        if (!Exists(entity))
        {
            throw new InvalidOperationException($"Can't add {store.Name} to {entity}: it does not exist.");
        }

        store.Add(entity, component);
    }

    public bool Remove<T>(EntityId entity) where T : struct, IComponent => Store<T>().Remove(entity);

    public bool Has<T>(EntityId entity) where T : struct, IComponent => Store<T>().Has(entity);

    public ref T Get<T>(EntityId entity) where T : struct, IComponent => ref Store<T>().Get(entity);

    public bool TryGet<T>(EntityId entity, out T component) where T : struct, IComponent =>
        Store<T>().TryGet(entity, out component);

    /// <summary>Every live entity, in ascending id order.</summary>
    public IEnumerable<EntityId> All()
    {
        int version = _aliveVersion;
        for (int i = 0; i < _alive.Count; i++)
        {
            if (_aliveVersion != version)
            {
                throw new InvalidOperationException("Entities were created or destroyed during iteration.");
            }

            yield return new EntityId(_alive[i]);
        }
    }

    /// <summary>Entities that have both components, in ascending id order.</summary>
    public IEnumerable<EntityId> With<T1, T2>()
        where T1 : struct, IComponent
        where T2 : struct, IComponent
    {
        ComponentStore<T1> first = Store<T1>();
        ComponentStore<T2> second = Store<T2>();
        foreach (EntityId entity in first)
        {
            int secondVersion = second.Version;
            if (second.Has(entity))
            {
                yield return entity;
            }

            if (second.Version != secondVersion)
            {
                throw new InvalidOperationException($"The {second.Name} store changed while it was being iterated.");
            }
        }
    }

    internal void AppendHash(StateHasher hasher)
    {
        hasher.Add(_nextId);
        hasher.Add(_alive.Count);
        foreach (int id in _alive)
        {
            hasher.Add(id);
        }

        hasher.Add(_stores.Count);
        foreach (IComponentStore store in _stores)
        {
            store.AppendHash(hasher);
        }
    }

    internal void WriteState(SaveWriter writer)
    {
        writer.Write(_nextId);
        writer.Write(_alive.Count);
        foreach (int id in _alive)
        {
            writer.Write(id);
        }

        writer.Write(_stores.Count);
        foreach (IComponentStore store in _stores)
        {
            store.WriteState(writer);
        }
    }

    /// <summary>
    /// Replaces every entity and component with the saved ones. Only on a fresh registry with its
    /// component types registered (in the same order and under the same names as when it was saved).
    /// </summary>
    internal void ReadState(SaveReader reader)
    {
        if (_nextId != 1 || _alive.Count != 0)
        {
            throw new InvalidOperationException("Load entities into a fresh registry only.");
        }

        int nextId = reader.ReadInt();
        int aliveCount = reader.ReadCount(4);
        var alive = new List<int>(aliveCount);
        for (int i = 0; i < aliveCount; i++)
        {
            int id = reader.ReadInt();
            if (id < 1 || id >= nextId || (i > 0 && id <= alive[^1]))
            {
                throw SaveReader.Corrupt($"entity id {id} is out of order or out of range");
            }

            alive.Add(id);
        }

        int storeCount = reader.ReadCount();
        if (storeCount != _stores.Count)
        {
            throw new SaveLoadException($"The save has {storeCount} component types; this version of the game has {_stores.Count}.");
        }

        _nextId = nextId;
        _alive.AddRange(alive);
        _aliveVersion++;
        foreach (IComponentStore store in _stores)
        {
            string name = reader.ReadString();
            if (name != store.Name)
            {
                throw new SaveLoadException($"The save has '{name}' components where this version of the game has '{store.Name}'.");
            }

            store.ReadState(reader, id => _alive.BinarySearch(id) >= 0);
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex StoreName();
}
