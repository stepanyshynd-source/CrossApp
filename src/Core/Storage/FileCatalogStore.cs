using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public sealed class FileCatalogStore : ICatalogStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly Dictionary<string, Book> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path;
    private bool _loaded;

    public FileCatalogStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public string FilePath => _path;

    public IReadOnlyList<Book> List()
    {
        EnsureLoaded();
        return _cache.Values.ToList();
    }

    public void ReplaceAll(IEnumerable<Book> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        EnsureLoaded();
        _cache.Clear();
        foreach (var book in items)
        {
            ArgumentNullException.ThrowIfNull(book);
            _cache[book.Isbn] = book;
        }
        Flush();
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        if (!File.Exists(_path))
        {
            _loaded = true;
            return;
        }

        List<BookDto>? dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<BookDto>>(File.ReadAllText(_path), Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new DomainException(
                $"Файл каталогу пошкоджено ({Path.GetFileName(_path)}): {ex.Message}", ex);
        }

        _cache.Clear();
        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i];
            if (dto is null)
                throw new DomainException($"Запис {i + 1}: порожній елемент.");

            try
            {
                var book = Book.FromDto(dto);
                _cache[book.Isbn] = book;
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Запис {i + 1}: {ex.Message}", ex);
            }
        }

        _loaded = true;
    }

    private void Flush()
    {
        var dtos = _cache.Values.Select(book => book.ToDto()).ToList();
        var tmp = _path + ".tmp";
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(tmp, JsonSerializer.Serialize(dtos, Options));
        File.Move(tmp, _path, overwrite: true);
    }
}
