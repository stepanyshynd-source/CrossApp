using System;
using System.Linq;
using Core.Abstractions;

namespace Core.Storage;

public static class StoreFactory
{
    public static IBookStore Create(string[] args, string? dataFilePath = null)
    {
        bool useFile = args.Contains("--file");
        var path = string.IsNullOrWhiteSpace(dataFilePath)
            ? Path.Combine(AppContext.BaseDirectory, "data", "library.json")
            : dataFilePath;

        IBookStore baseStore = useFile
            ? new FileBookStore(path)
            : new InMemoryBookStore();

        return new CachingBookStore(baseStore);
    }
}
