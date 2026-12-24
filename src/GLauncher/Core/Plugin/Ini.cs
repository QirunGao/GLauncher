/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

namespace GLauncher.Core.Plugin;

internal sealed record IniSection(string Name, Dictionary<string, string> Values);

internal static class Ini
{
    public static List<IniSection> Parse(string text)
    {
        var sections = new List<IniSection>();
        var number = 0;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                var name = line[1..^1].Trim();
                if (sections.Any(s => s.Name == name)) throw new LauncherException($"第 {number} 行：重复的节 [{name}]");
                sections.Add(new IniSection(name, []));
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0 || sections.Count == 0) throw new LauncherException($"第 {number} 行无法识别：{line}");
            var key = line[..separator].Trim();
            if (!sections[^1].Values.TryAdd(key, line[(separator + 1)..].Trim()))
                throw new LauncherException($"第 {number} 行：[{sections[^1].Name}] 中重复的 {key}");
        }
        return sections;
    }
}
