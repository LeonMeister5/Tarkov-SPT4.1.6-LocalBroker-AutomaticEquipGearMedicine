using System.Collections.Generic;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SemanticVersioning;

namespace LocalBroker;

public sealed record ModMetadata : IModMetadata
{
	public string ModGuid { get; init; } = "local.blackmarket.broker";

	public string Name { get; init; } = "Black Market Broker";

	public string Author { get; init; } = "Local";

	public List<string>? Contributors { get; init; }

	public Version Version { get; init; } = new Version("1.6.2");

	public Range SptVersion { get; init; } = new Range("4.1.6");

	public bool HasPrepatcher { get; init; }

	public List<string>? Incompatibilities { get; init; }

	public Dictionary<string, Range>? ModDependencies { get; init; }

	public string? Url { get; init; }

	public string License { get; init; } = "MIT";
}
