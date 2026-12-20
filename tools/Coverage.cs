using System.Text;
using System.Text.Json;

internal static class Coverage
{
    private sealed record Group(string First, string Last, string Section, string WorkItem);
    private sealed record Plan(Group[] Ranges, Dictionary<string, string> Usage);

    public static string Build(Api api, string directory)
    {
        var plan = JsonSerializer.Deserialize<Plan>(
            File.ReadAllBytes(Path.Combine(directory, "coverage.json")), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing coverage plan.");
        var lines = File.ReadLines(Path.Combine(directory, "raylib.h"))
            .Select((line, index) => (Text: line, Number: index + 1))
            .Where(line => line.Text.StartsWith("RLAPI ", StringComparison.Ordinal))
            .ToArray();

        var csv = new StringBuilder("function,header_section,header_line,work_item,usage_at_e4ce4cd\n");
        int index = 0;
        foreach (var group in plan.Ranges)
        {
            if (index >= api.Functions.Length || api.Functions[index].Name != group.First)
            {
                throw new InvalidDataException($"Unexpected start of coverage range: {group.First}");
            }

            while (true)
            {
                if (index >= api.Functions.Length)
                {
                    throw new InvalidDataException($"Missing end of coverage range: {group.Last}");
                }

                var name = api.Functions[index].Name;
                plan.Usage.Remove(name, out var usage);
                csv.AppendLine($"{name},{group.Section},{lines[index].Number},{group.WorkItem},{usage}");
                index++;
                if (name == group.Last)
                {
                    break;
                }
            }
        }
        if (index != api.Functions.Length || plan.Usage.Count != 0)
        {
            throw new InvalidDataException("Coverage ranges or baseline uses do not match the pinned functions.");
        }

        return csv.ToString();
    }
}
