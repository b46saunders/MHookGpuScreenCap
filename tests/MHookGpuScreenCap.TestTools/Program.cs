using MHookGpuScreenCap.Testing.Tooling;
using MHookGpuScreenCap.Testing.Validation;
using Serilog;

const string usage = """
MHookGpuScreenCap.TestTools

Usage:
  MHookGpuScreenCap.TestTools validate --spec <generation.json> [--settings <appsettings.json>] [--output <directory>]
  MHookGpuScreenCap.TestTools generate --spec <generation.json> [--settings <appsettings.json>] [--output <directory>]
                                      [--checkpoint <id> ...]

Full generation requires an empty output directory. Targeted generation merges selected checkpoints
into an existing draft.expected.json when present and never writes the approved manifest directly.
""";

ToolCommand command;
try
{
    command = ToolCommand.Parse(args);
}
catch (ToolUsageException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine(usage);
    return 2;
}

if (command.Kind == ToolCommandKind.Help)
{
    Console.WriteLine(usage);
    return 0;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; cancellation.Cancel(); };

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var result = await new FixtureToolRunner().RunAsync(command, cancellation.Token);
    Console.WriteLine($"Settings: {result.SettingsPath}");
    Console.WriteLine($"Generation spec: {result.SpecPath}");
    Console.WriteLine($"Video: {result.VideoPath}");
    Console.WriteLine($"Output: {result.OutputDirectory}");
    if (result.DraftManifestPath is not null) Console.WriteLine($"Draft manifest: {result.DraftManifestPath}");
    Console.WriteLine($"Processed checkpoints: {result.CheckpointCount}");
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Operation cancelled.");
    return 130;
}
catch (FileNotFoundException exception)
{
    Console.Error.WriteLine(exception.Message);
    if (!string.IsNullOrWhiteSpace(exception.FileName)) Console.Error.WriteLine(exception.FileName);
    return 3;
}
catch (HarnessValidationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 4;
}
catch (IOException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 5;
}
catch (Exception exception)
{
    Log.Error(exception, "Fixture tool failed.");
    Console.Error.WriteLine(exception.Message);
    return 6;
}
finally
{
    await Log.CloseAndFlushAsync();
}
