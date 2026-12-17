using System;
using System.Collections.Generic;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

internal static class BrokerRareBuyback
{
	private static readonly Dictionary<string, int> FixedPrices = new Dictionary<string, int>
	{
		["59faff1d86f7746c51718c9c"] = 2500000,
		["67bdf04d66ca1d79a2024637"] = 1500000,
		["67bdea8667098e658f064695"] = 1500000,
		["67c033fd0610e91bea056998"] = 1500000,
		["67c04a6f9152fbdfa306cc66"] = 1500000,
		["67c04dac9320f644db06f45c"] = 1500000,
		["68cc09872bdcc15c010c2668"] = 400000
	};

	internal static void Merge(Dictionary<string, int> manual, TemplateTable templates)
	{
		foreach (KeyValuePair<string, int> fixedPrice in FixedPrices)
		{
			if (!templates.Items.TryGetValue(fixedPrice.Key, out TemplateItem value) || value.Properties == null || value.Type != "Item" || value.Properties.QuestItem == true)
			{
				Console.WriteLine("[Broker] Rare buyback skipped missing/quest template " + fixedPrice.Key);
			}
			else if (manual.TryAdd(fixedPrice.Key, fixedPrice.Value))
			{
				Console.WriteLine($"[Broker] Rare buyback override: {fixedPrice.Key} = {fixedPrice.Value} RUB");
			}
			else
			{
				Console.WriteLine("[Broker] Rare buyback retained existing manual price: " + fixedPrice.Key);
			}
		}
	}
}
