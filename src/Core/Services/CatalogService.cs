using System;
using System.Collections.Generic;
using System.Linq;
using Core.Abstractions;
using Core.Domain;

namespace Core.Services;

public sealed class CatalogService(ICatalogStore store)
{
    private readonly ICatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public IReadOnlyList<Book> List() => _store.List();

    public int Import(IEnumerable<Book> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var list = items.ToList();
        _store.ReplaceAll(list);
        return list.Count;
    }

    public int Export(IEnumerable<Book>? seedIfEmpty = null)
    {
        var current = _store.List();
        if (current.Count == 0 && seedIfEmpty is not null)
        {
            var seed = seedIfEmpty.ToList();
            _store.ReplaceAll(seed);
            return seed.Count;
        }

        _store.ReplaceAll(current);
        return current.Count;
    }
}
