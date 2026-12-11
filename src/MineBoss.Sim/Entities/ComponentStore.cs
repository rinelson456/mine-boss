namespace MineBoss.Sim;

/// <summary>
/// All components of one type, kept sorted by entity id. Sorted arrays (not a Dictionary) mean
/// iteration is always in ascending id order, which keeps systems deterministic, and lookups
/// are a binary search. Entity ids only grow, so adding to a new entity is an append.
/// Add and remove go through <see cref="EntityRegistry"/> so they can check the entity is alive.
/// </summary>
public sealed class ComponentStore<T> : IComponentStore where T : struct, IComponent
{
    private int[] _ids = new int[16];
    private T[] _values = new T[16];
    private int _count;

    internal ComponentStore(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public int Count => _count;

    /// <summary>Bumped by every add or remove; enumerators use it to refuse changes mid-iteration.</summary>
    internal int Version { get; private set; }

    public bool Has(EntityId entity) => IndexOf(entity) >= 0;

    /// <summary>
    /// The component by reference, for editing in place. Don't hold the reference across an add or
    /// remove on this store: the arrays can move.
    /// </summary>
    public ref T Get(EntityId entity)
    {
        int index = IndexOf(entity);
        if (index < 0)
        {
            throw new KeyNotFoundException($"Entity {entity} has no {Name} component.");
        }

        return ref _values[index];
    }

    public bool TryGet(EntityId entity, out T value)
    {
        int index = IndexOf(entity);
        if (index < 0)
        {
            value = default;
            return false;
        }

        value = _values[index];
        return true;
    }

    /// <summary>Entities with this component, in ascending id order.</summary>
    public Enumerator GetEnumerator() => new(this);

    internal void Add(EntityId entity, T value)
    {
        int index = IndexOf(entity);
        if (index >= 0)
        {
            throw new InvalidOperationException($"Entity {entity} already has a {Name} component.");
        }

        index = ~index;
        if (_count == _ids.Length)
        {
            Array.Resize(ref _ids, _count * 2);
            Array.Resize(ref _values, _count * 2);
        }

        Array.Copy(_ids, index, _ids, index + 1, _count - index);
        Array.Copy(_values, index, _values, index + 1, _count - index);
        _ids[index] = entity.Value;
        _values[index] = value;
        _count++;
        Version++;
    }

    public bool Remove(EntityId entity)
    {
        int index = IndexOf(entity);
        if (index < 0)
        {
            return false;
        }

        Array.Copy(_ids, index + 1, _ids, index, _count - index - 1);
        Array.Copy(_values, index + 1, _values, index, _count - index - 1);
        _count--;
        _values[_count] = default;
        Version++;
        return true;
    }

    internal EntityId IdAt(int index) => new(_ids[index]);

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(Name);
        hasher.Add(_count);
        for (int i = 0; i < _count; i++)
        {
            hasher.Add(_ids[i]);
            _values[i].AppendHash(hasher);
        }
    }

    void IComponentStore.WriteState(SaveWriter writer)
    {
        writer.Write(Name);
        writer.Write(_count);
        for (int i = 0; i < _count; i++)
        {
            writer.Write(_ids[i]);
            _values[i].Write(writer);
        }
    }

    void IComponentStore.ReadState(SaveReader reader, Func<int, bool> isAlive)
    {
        int count = reader.ReadCount(4);
        var ids = new int[Math.Max(16, count)];
        var values = new T[ids.Length];
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadInt();
            if ((i > 0 && id <= ids[i - 1]) || !isAlive(id))
            {
                throw SaveReader.Corrupt($"{Name} component on entity {id} is out of order or on a dead entity");
            }

            ids[i] = id;
            T value = default;
            value.Read(reader);
            values[i] = value;
        }

        _ids = ids;
        _values = values;
        _count = count;
        Version++;
    }

    private int IndexOf(EntityId entity) => Array.BinarySearch(_ids, 0, _count, entity.Value);

    public struct Enumerator
    {
        private readonly ComponentStore<T> _store;
        private readonly int _version;
        private int _index;

        internal Enumerator(ComponentStore<T> store)
        {
            _store = store;
            _version = store.Version;
            _index = -1;
        }

        public EntityId Current => _store.IdAt(_index);

        public bool MoveNext()
        {
            if (_store.Version != _version)
            {
                throw new InvalidOperationException(
                    $"The {_store.Name} store changed while it was being iterated. Collect ids first, then change them.");
            }

            return ++_index < _store._count;
        }
    }
}
