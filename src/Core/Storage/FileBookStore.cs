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

public sealed class FileBookStore : IBookStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly Dictionary<string, BookCopy> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path;
    private bool _loaded;

    public FileBookStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public string FilePath => _path;

    private void EnsureLoaded()
    {
        if (_loaded) return;
        if (!File.Exists(_path))
        {
            _loaded = true;
            return;
        }

        List<BookCopyDto>? dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<BookCopyDto>>(File.ReadAllText(_path), Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new DomainException(
                $"Файл примірників пошкоджено ({Path.GetFileName(_path)}): {ex.Message}", ex);
        }

        _cache.Clear();
        foreach (var dto in dtos)
        {
            var copy = BookCopy.FromDto(dto);
            _cache[copy.Id] = copy;
        }
        _loaded = true;
    }

    private void Flush()
    {
        var dtos = _cache.Values.Select(copy => copy.ToDto()).ToList();
        var tmp = _path + ".tmp";
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(tmp, JsonSerializer.Serialize(dtos, Options));
        File.Move(tmp, _path, overwrite: true);
    }

    public IReadOnlyList<BookCopy> List() { EnsureLoaded(); return _cache.Values.ToList(); }

    public BookCopy? GetById(string id) { EnsureLoaded(); return _cache.GetValueOrDefault(id); }

    public void Add(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();
        if (_cache.ContainsKey(item.Id)) throw new InvalidOperationException($"Запис з id={item.Id} уже існує.");
        _cache.Add(item.Id, item);
        Flush();
    }

    public void Update(BookCopy item) { EnsureLoaded(); _cache[item.Id] = item; Flush(); }

    public bool Remove(string id) { EnsureLoaded(); if (!_cache.Remove(id)) return false; Flush(); return true; }

    public IEnumerable<BookCopy> Find(Func<BookCopy, bool> predicate)
    {
        EnsureLoaded();
        return _cache.Values.Where(predicate);
    }
}
