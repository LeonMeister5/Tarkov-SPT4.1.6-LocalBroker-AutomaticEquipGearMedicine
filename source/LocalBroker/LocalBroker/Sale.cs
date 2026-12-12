using System;
using System.Collections.Generic;
using System.Linq;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Utils;

namespace LocalBroker;

public static class Sale
{
	public const string Id = "66bb000000000000000000b1";

	public static readonly Dictionary<string, int> Prices = new Dictionary<string, int>();

	public const int DogtagPerLevel = 1000;

	public static readonly HashSet<string> DogtagTemplates = new HashSet<string>();

	public static readonly HashSet<string> ComponentOnly = new HashSet<string>();

	public static HttpResponseUtil? Response;

	public static void AfterQuote(MongoId __1, GetItemPricesResponse __result)
	{
		if (__1.ToString() != "66bb000000000000000000b1" || __result?.Prices == null)
		{
			return;
		}
		Dictionary<MongoId, double> dictionary = new Dictionary<MongoId, double>(__result.Prices);
		foreach (KeyValuePair<string, int> price in Prices)
		{
			dictionary[price.Key] = price.Value;
		}
		foreach (string item in ComponentOnly)
		{
			dictionary[item] = 1.0;
		}
		__result.Prices = dictionary;
		Console.WriteLine($"[Broker] Quote response: {Prices.Count} custom prices");
	}

	public static bool BeforeSell(PmcData profileWithItemsToSell, ProcessSellTradeRequestData sellRequest, ItemEventRouterResponse output)
	{
		if (sellRequest.TransactionId != (MongoId)"66bb000000000000000000b1")
		{
			return true;
		}
		List<Item> list = profileWithItemsToSell.Inventory?.Items;
		if (list == null || sellRequest.Items == null || sellRequest.Items.Count == 0)
		{
			return Reject("empty transaction");
		}
		Dictionary<string, Item> dictionary = list.ToDictionary((Item x) => x.Id.ToString());
		HashSet<string> hashSet = new HashSet<string>();
		long num = 0L;
		foreach (SoldItem item in sellRequest.Items)
		{
			string id = item.Id.ToString();
			if (!hashSet.Add(id) || !dictionary.TryGetValue(id, out var value))
			{
				return Reject("item not found or duplicate");
			}
			if (!Prices.TryGetValue(value.Template.ToString(), out var value2))
			{
				return Reject("item not accepted as standalone: " + value.Template);
			}
			double num2 = value.Upd?.StackObjectsCount ?? 1.0;
			if (num2 < 1.0 || (double)(item.Count ?? 1) != num2)
			{
				return Reject("sell the whole stack or split it first");
			}
			PinLockState? pinLockState = value.Upd?.PinLockState;
			if ((pinLockState.HasValue && (uint)(pinLockState.GetValueOrDefault() - 1) <= 1u) ? true : false)
			{
				return Reject("locked item");
			}
			if (list.Where((Item x) => x.ParentId == id).ToList().Any((Item x) => x.Location != null && !(x.SlotId ?? "").StartsWith("mod_")))
			{
				return Reject("empty containers / unload ammunition first");
			}
			if (DogtagTemplates.Contains(value.Template.ToString()))
			{
				double num3 = value.Upd?.Dogtag?.Level ?? 1.0;
				if (!double.IsFinite(num3) || num3 < 1.0)
				{
					num3 = 1.0;
				}
				if (num3 > 429496.0)
				{
					return Reject("invalid dogtag level");
				}
				value2 = checked((int)Math.Floor(num3) * 1000);
				Console.WriteLine($"[Broker] Dogtag: level {Math.Floor(num3)}, {value2} RUB");
			}
			num += value2 * (long)num2;
		}
		foreach (string item2 in hashSet)
		{
			string parentId = dictionary[item2].ParentId;
			HashSet<string> hashSet2 = new HashSet<string>();
			Item value3;
			while (parentId != null && hashSet2.Add(parentId) && dictionary.TryGetValue(parentId, out value3))
			{
				if (hashSet.Contains(parentId))
				{
					return Reject("do not sell a container and its child together");
				}
				parentId = value3.ParentId;
			}
		}
		if (num <= 0 || num > int.MaxValue)
		{
			return Reject("invalid total; split batch");
		}
		Console.WriteLine($"[Broker] Settlement: {num} RUB (client quote {sellRequest.Price}); {hashSet.Count} items");
		sellRequest.Price = num;
		return true;
		bool Reject(string s)
		{
			Response.AppendErrorToOutput(output, "Broker: " + s);
			return false;
		}
	}
}
