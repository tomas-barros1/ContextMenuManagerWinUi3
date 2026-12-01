using System;
using System.Collections.Generic;
using System.Linq;
using ContextMenuManager.Services;

namespace ContextMenuManager.Tests.Helpers;

/// <summary>
/// In-memory <see cref="IRegistryStore"/> for unit tests without touching the Windows Registry.
/// </summary>
internal sealed class InMemoryRegistryStore : IRegistryStore
{
    private readonly Dictionary<string, Dictionary<string, object>> _keys = new(StringComparer.OrdinalIgnoreCase);

    private static string Normalize(string path) => path.TrimEnd('\\');

    public bool KeyExists(string regPath) => _keys.ContainsKey(Normalize(regPath));

    public void CreateKey(string regPath)
    {
        string normalized = Normalize(regPath);
        if (!_keys.ContainsKey(normalized))
        {
            _keys[normalized] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        int idx = normalized.LastIndexOf('\\');
        if (idx > 0)
        {
            string parent = normalized[..idx];
            if (parent.Contains('\\') || parent.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase))
            {
                if (!_keys.ContainsKey(parent)) CreateKey(parent);
            }
        }
    }

    public string[] GetSubKeyNames(string regPath)
    {
        string prefix = Normalize(regPath) + "\\";
        return _keys.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(k => k[prefix.Length..])
            .Where(rest => !rest.Contains('\\'))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public object? GetValue(string regPath, string valueName)
    {
        string normalized = Normalize(regPath);
        if (!_keys.TryGetValue(normalized, out var values)) return null;
        return values.TryGetValue(valueName ?? string.Empty, out object? val) ? val : null;
    }

    public void SetValue(string regPath, string valueName, object value)
    {
        string normalized = Normalize(regPath);
        CreateKey(normalized);
        _keys[normalized][valueName ?? string.Empty] = value;
    }

    public void DeleteValue(string regPath, string valueName)
    {
        string normalized = Normalize(regPath);
        if (_keys.TryGetValue(normalized, out var values))
        {
            values.Remove(valueName ?? string.Empty);
        }
    }

    public void DeleteKeyTree(string regPath)
    {
        string normalized = Normalize(regPath);
        string prefix = normalized + "\\";
        List<string> toRemove = _keys.Keys
            .Where(k => k.Equals(normalized, StringComparison.OrdinalIgnoreCase)
                     || k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (string key in toRemove)
        {
            _keys.Remove(key);
        }
    }

    public void CopyTo(string srcPath, string dstPath)
    {
        string srcNorm = Normalize(srcPath);
        string dstNorm = Normalize(dstPath);
        if (!_keys.ContainsKey(srcNorm))
        {
            throw new InvalidOperationException($"Key not found: {srcPath}");
        }

        string srcPrefix = srcNorm + "\\";
        List<string> matching = _keys.Keys
            .Where(k => k.Equals(srcNorm, StringComparison.OrdinalIgnoreCase)
                     || k.StartsWith(srcPrefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (string key in matching)
        {
            string suffix = key.Length == srcNorm.Length ? string.Empty : key[srcNorm.Length..];
            string target = dstNorm + suffix;
            CreateKey(target);
            foreach (var kv in _keys[key])
            {
                _keys[target][kv.Key] = kv.Value;
            }
        }
    }

    public void MoveTo(string srcPath, string dstPath)
    {
        CopyTo(srcPath, dstPath);
        DeleteKeyTree(srcPath);
    }
}
