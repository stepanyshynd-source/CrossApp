using System.Collections.Generic;
using Core.Domain;

namespace Core.Abstractions;

public interface ICatalogStore
{
    IReadOnlyList<Book> List();
    void ReplaceAll(IEnumerable<Book> items);
}
