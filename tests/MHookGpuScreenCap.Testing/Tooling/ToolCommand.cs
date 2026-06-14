namespace MHookGpuScreenCap.Testing.Tooling;

public enum ToolCommandKind { Help, Validate, Generate }

public sealed record ToolCommand(
    ToolCommandKind Kind,
    string? SettingsPath,
    string? SpecPath,
    string? OutputDirectory,
    IReadOnlyList<string> CheckpointIds)
{
    public static ToolCommand Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args[0] is "help" or "--help" or "-h") return new(ToolCommandKind.Help, null, null, null, []);
        var kind = args[0] switch
        {
            "validate" => ToolCommandKind.Validate,
            "generate" => ToolCommandKind.Generate,
            _ => throw new ToolUsageException($"Unknown command '{args[0]}'.")
        };

        string? settings = null;
        string? spec = null;
        string? output = null;
        var checkpoints = new List<string>();
        for (var index = 1; index < args.Count; index++)
        {
            var option = args[index];
            string Value()
            {
                if (++index >= args.Count) throw new ToolUsageException($"Option '{option}' requires a value.");
                return args[index];
            }

            switch (option)
            {
                case "--settings": settings = Single(settings, option, Value()); break;
                case "--spec": spec = Single(spec, option, Value()); break;
                case "--output": output = Single(output, option, Value()); break;
                case "--checkpoint": checkpoints.Add(Value()); break;
                default: throw new ToolUsageException($"Unknown option '{option}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(spec)) throw new ToolUsageException($"The {args[0]} command requires --spec <path>.");
        if (kind == ToolCommandKind.Validate && checkpoints.Count > 0) throw new ToolUsageException("--checkpoint is only valid with generate.");
        return new(kind, settings, spec, output, checkpoints.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private static string Single(string? current, string option, string value) =>
        current is null ? value : throw new ToolUsageException($"Option '{option}' may only be supplied once.");
}

public sealed class ToolUsageException(string message) : Exception(message);
