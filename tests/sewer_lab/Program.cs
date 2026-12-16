using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab;

try
{
    if (args.Length != 1) throw new ArgumentException("Expected one case.json path.");
    var plan = SewerCase.Parse(await File.ReadAllTextAsync(args[0]));
    var result = await SewerLab.ReplayAsync(plan);
    Console.WriteLine($"Depth={result.Snapshot.Depth} Item={result.Item} Target={result.Target} " +
        $"Turns={result.Snapshot.TurnCount} Action={result.Action?.Status.ToString() ?? "None"}");
    Console.WriteLine(result.Directory);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
