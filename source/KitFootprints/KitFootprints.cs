using System.Globalization;
using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBrokerKitFootprints;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "local.blackmarket.broker.kitfootprints";
    public string Name { get; init; } = "LocalBroker Kit Footprints";
    public string Author { get; init; } = "Local";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("0.2.1");
    public SemanticVersioning.Range SptVersion { get; init; } = new("4.1.6");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = new() { ["local.blackmarket.broker"] = new("1.6.2") };
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}

// The original BrokerKitsPreload callback runs at TypePriority 100001.
// Apply dimensions after that callback, before the late trader registration.
[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 100002)]
public sealed class KitFootprints(TemplateTable templates) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var edits = new List<(object Target, PropertyInfo Property, object? OldValue, object NewValue)>();
        try
        {
            string folder = Path.GetDirectoryName(typeof(KitFootprints).Assembly.Location)!;
            string file = Path.GetFullPath(Path.Combine(folder, "..", "LocalBroker", "kits.json"));
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var sizes = new List<string>();
            foreach (var kit in json.RootElement.EnumerateArray())
            {
                string tpl = kit.GetProperty("tpl").GetString()!;
                string preset = kit.GetProperty("preset").GetString()!;
                string model = preset == "EQUIPMENT" ? "5c093ca986f7740a1867ab12" : preset.StartsWith("ALPHA", StringComparison.OrdinalIgnoreCase) ? "5857a8bc2459772bad15db29" : preset.StartsWith("BETA", StringComparison.OrdinalIgnoreCase) ? "544a11ac4bdc2d470e8b456a" : "";
                if (model == "") continue;
                if (!templates.Items.TryGetValue((MongoId)tpl, out var item) || item.Properties is null)
                    throw new InvalidOperationException("Kit template unavailable: " + tpl);
                if (!templates.Items.TryGetValue((MongoId)model, out var donor) || donor.Properties is null)
                    throw new InvalidOperationException("Secure container model unavailable: " + model);
                object props = item.Properties;
                object original = donor.Properties;
                foreach (string name in new[] { "Width", "Height", "Prefab" })
                {
                    var prop = props.GetType().GetProperty(name) ?? throw new InvalidOperationException("Missing property: " + name);
                    if (!prop.CanWrite) throw new InvalidOperationException("Read-only property: " + name);
                    object value = prop.GetValue(original) ?? throw new InvalidOperationException("Missing donor value: " + name);
                    edits.Add((props, prop, prop.GetValue(props), value));
                }
                // Copy optional icon geometry only if the installed model exposes it.
                foreach (string name in new[] { "Icon", "ExtraSizeLeft", "ExtraSizeRight", "ExtraSizeUp", "ExtraSizeDown", "ExtraSizeForceAdd" })
                {
                    var prop = props.GetType().GetProperty(name);
                    if (prop is null || !prop.CanWrite) continue;
                    object? value = prop.GetValue(original);
                    if (value is not null) edits.Add((props, prop, prop.GetValue(props), value));
                }
                if (preset.StartsWith("BETA", StringComparison.OrdinalIgnoreCase))
                {
                    // Use the original green Arena crate as the color donor only.
                    if (!templates.Items.TryGetValue((MongoId)"665888282c4a1b73af576b77", out var green) || green.Properties is null)
                        throw new InvalidOperationException("Green crate unavailable");
                    var color = props.GetType().GetProperty("BackgroundColor") ?? throw new InvalidOperationException("Missing BackgroundColor");
                    if (!color.CanWrite) throw new InvalidOperationException("Read-only BackgroundColor");
                    var value = color.GetValue(green.Properties) ?? throw new InvalidOperationException("Missing green color");
                    edits.Add((props, color, color.GetValue(props), value));
                }
                sizes.Add($"{kit.GetProperty("short").GetString()}={model} {original.GetType().GetProperty("Width")!.GetValue(original)}x{original.GetType().GetProperty("Height")!.GetValue(original)}");
            }
            if (edits.Count == 0) throw new InvalidOperationException("No kit templates found");
            int applied = 0;
            try
            {
                foreach (var edit in edits)
                {
                    edit.Property.SetValue(edit.Target, edit.NewValue);
                    applied++;
                    if (!Equals(edit.Property.GetValue(edit.Target), edit.NewValue))
                        throw new InvalidOperationException("Property readback failed");
                }
            }
            catch
            {
                for (int i = applied - 1; i >= 0; i--) edits[i].Property.SetValue(edits[i].Target, edits[i].OldValue);
                throw;
            }
            Console.WriteLine("[BrokerKitFootprints] Applied: " + string.Join(", ", sizes));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[BrokerKitFootprints] NOT applied: " + ex);
        }
        return Task.CompletedTask;
    }
}
