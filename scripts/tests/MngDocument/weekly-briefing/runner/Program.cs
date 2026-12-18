using System.Text.Json;

if (args.Length < 2)
{
    Console.Error.WriteLine("Kullanim: template <cikti.pptx> | fill <model.json> <cikti.pptx>");
    return 1;
}

if (args[0] == "template")
{
    var bytes = WeeklyDeck.CreateTemplate();
    File.WriteAllBytes(args[1], bytes);
    Console.WriteLine($"template {bytes.Length}");
    return 0;
}

if (args[0] == "fill")
{
    var json = await File.ReadAllTextAsync(args[1]);
    var model = JsonSerializer.Deserialize<WeeklyDeckModel>(json, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
    }) ?? throw new InvalidOperationException("Model okunamadi.");
    var bytes = WeeklyDeck.Create(model);
    File.WriteAllBytes(args[2], bytes);
    Console.WriteLine($"fill {bytes.Length}");
    return 0;
}

Console.Error.WriteLine($"Bilinmeyen komut: {args[0]}");
return 1;
