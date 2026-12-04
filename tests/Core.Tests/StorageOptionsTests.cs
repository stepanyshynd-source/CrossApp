using System;
using System.IO;
using Core.Configuration;
using Xunit;

namespace Core.Tests;

public class StorageOptionsTests
{
    [Fact]
    public void ResolveFullPath_CombinesRelativeDataPathWithBaseDir()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(baseDir);
        try
        {
            var options = new StorageOptions { DataPath = "data", FileName = "items.json" };
            var full = options.ResolveFullPath(baseDir);

            Assert.Equal(Path.GetFullPath(Path.Combine(baseDir, "data", "items.json")), full);
            Assert.True(Directory.Exists(Path.Combine(baseDir, "data")));
        }
        finally
        {
            Directory.Delete(baseDir, recursive: true);
        }
    }

    [Fact]
    public void ResolveFullPath_KeepsAbsoluteDataPath()
    {
        var abs = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var options = new StorageOptions { DataPath = abs, FileName = "items.json" };
            var full = options.ResolveFullPath("/this/base/is/ignored");

            Assert.Equal(Path.GetFullPath(Path.Combine(abs, "items.json")), full);
            Assert.True(Directory.Exists(abs));
        }
        finally
        {
            if (Directory.Exists(abs))
                Directory.Delete(abs, recursive: true);
        }
    }
}
