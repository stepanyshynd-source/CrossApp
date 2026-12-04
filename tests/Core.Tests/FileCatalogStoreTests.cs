using System;
using System.IO;
using System.Linq;
using Core;
using Core.Domain;
using Core.Services;
using Core.Storage;
using Xunit;

namespace Core.Tests;

public class FileCatalogStoreTests
{
    [Fact]
    public void ReplaceAll_WritesAtomicJson_WithCyrillicUnescaped()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            var store = new FileCatalogStore(path);
            var service = new CatalogService(store);
            var books = SampleData.Books().Take(3).ToList();

            var count = service.Import(books);
            var json = File.ReadAllText(path);
            var loaded = service.List();

            Assert.Equal(3, count);
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Contains("1984", json);
            Assert.DoesNotContain("\\u", json);
            Assert.Equal(books.Select(b => b.Isbn), loaded.Select(b => b.Isbn));
            Assert.Equal("Джордж Орвелл", loaded.First(b => b.Isbn == books[0].Isbn).Author);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".tmp");
        }
    }

    [Fact]
    public void List_WhenJsonIsCorrupt_ThrowsDomainException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ not-json");
            var store = new FileCatalogStore(path);

            var ex = Assert.Throws<DomainException>(() => store.List());

            Assert.Contains("пошкоджено", ex.Message);
            Assert.IsType<System.Text.Json.JsonException>(ex.InnerException);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Export_WhenMissingDirectory_CreatesIt()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "items.json");
        try
        {
            var service = new CatalogService(new FileCatalogStore(path));
            var count = service.Export(SampleData.Books().Take(1));

            Assert.Equal(1, count);
            Assert.True(File.Exists(path));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }
}
