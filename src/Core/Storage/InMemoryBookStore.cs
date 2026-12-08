using System;
using System.Collections.Generic;
using System.Linq;
using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

public sealed class InMemoryBookStore(IEnumerable<BookCopy>? seed = null) : IBookStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, BookCopy> _items =
        (seed ?? []).ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<BookCopy> List()
    {
        lock (_gate) return _items.Values.ToList();
    }

    public BookCopy? GetById(string id)
    {
        lock (_gate) return _items.GetValueOrDefault(id);
    }

    public void Add(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            if (_items.ContainsKey(item.Id))
                throw new InvalidOperationException($"Запис з id={item.Id} уже існує.");
            _items.Add(item.Id, item);
        }
    }

    public void Update(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate) _items[item.Id] = item;
    }

    public bool Remove(string id)
    {
        lock (_gate) return _items.Remove(id);
    }

    public IEnumerable<BookCopy> Find(Func<BookCopy, bool> predicate)
    {
        lock (_gate) return _items.Values.Where(predicate).ToList();
    }
}
