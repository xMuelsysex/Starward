using System;
using System.Collections.Generic;
using System.IO;

namespace Starward.Features.Shade;

// Preserves unowned ReShade settings and comments while updating the managed paths.
internal sealed class ShadeIniFile(string text)
{
    private readonly List<string> _lines = new(text.Replace("\r\n", "\n").Split('\n'));

    public string? Get(string section, string key)
    {
        int start = _lines.FindIndex(line => line.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (start < 0) return null;
        for (int index = start + 1; index < _lines.Count && !_lines[index].TrimStart().StartsWith('['); index++)
        {
            string line = _lines[index].Trim();
            int separator = line.IndexOf('=');
            if (separator > 0 && line[..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return line[(separator + 1)..].Trim();
        }
        return null;
    }

    public void Set(string section, string key, string value)
    {
        int start = _lines.FindIndex(line => line.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (start < 0)
        {
            _lines.Add($"[{section}]");
            _lines.Add($"{key}={value}");
            return;
        }
        int end = start + 1;
        while (end < _lines.Count && !_lines[end].TrimStart().StartsWith('['))
        {
            string line = _lines[end].Trim();
            int separator = line.IndexOf('=');
            if (separator > 0 && line[..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                _lines[end] = $"{key}={value}";
                return;
            }
            end++;
        }
        _lines.Insert(end, $"{key}={value}");
    }

    public void Save(string path) => File.WriteAllText(path, string.Join(Environment.NewLine, _lines));
}
