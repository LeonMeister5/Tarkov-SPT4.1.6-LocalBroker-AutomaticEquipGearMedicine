using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

internal static class BrokerBarters
{
	public sealed class Recipe
	{
		public string Id { get; set; } = "";

		public int Level { get; set; }

		public string Output { get; set; } = "";

		public int Count { get; set; }

		public int? MinDogtagLevel { get; set; }

		public int? MaxDogtagLevel { get; set; }

		public bool ScaleFromM62 { get; set; }

		public List<Input> Inputs { get; set; } = new List<Input>();
	}

	public sealed class Input
	{
		public string Template { get; set; } = "";

		public int Count { get; set; }
	}

	private sealed record Batch(Recipe Recipe, int StackSize);

	private sealed record Scope(Batch Batch, int Lots);

	private const string BrokerId = "66bb000000000000000000b1";

	private const int Stock = 99999;

	private static Dictionary<string, Batch> batches = new Dictionary<string, Batch>();

	private static Dictionary<string, Recipe> dogtagTrades = new Dictionary<string, Recipe>();

	private const string Dogtag = "59f32c3b86f77472a31742f0";

	private const string Plate = "656faf0ca0dce000a2020f77";

	private const string RGN = "617fd91e5539a84ec44ce155";

	private const string RGO = "618a431df1eb8e24b8741deb";

	private static HashSet<string> dogtagTemplates = new HashSet<string>();

	[ThreadStatic]
	private static Scope? active;

	private static bool installed;

	public static void Apply(TradersTable traders, TemplateTable templates)
	{
		if (installed)
		{
			return;
		}
		Trader trader = traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker missing");
		TraderAssort assort = trader.Assort;
		List<Recipe> list = JsonSerializer.Deserialize<List<Recipe>>(File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BrokerBarters).Assembly.Location), "barters.json")), new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		}) ?? throw new InvalidOperationException("Missing barter data");
		if (list.Any((Recipe recipe) => recipe.Level < 1 || recipe.Level > 4) || list.Select((Recipe recipe) => recipe.Id).Distinct().Count() != list.Count || list.Any((Recipe recipe) => recipe.ScaleFromM62))
		{
			throw new InvalidOperationException("Invalid barter level, duplicate ID or unsupported dynamic recipe");
		}
		Dictionary<string, Recipe> dictionary = new Dictionary<string, Recipe>();
		dogtagTemplates = templates.Items.Where((KeyValuePair<MongoId, TemplateItem> kv) =>
		{
			KeyValuePair<MongoId, TemplateItem> keyValuePair = kv;
			if (keyValuePair.Value.Parent.ToString() == "590c745b86f7743cc433c5f2")
			{
				keyValuePair = kv;
				if (keyValuePair.Value.Properties != null)
				{
					keyValuePair = kv;
					if (keyValuePair.Value.Properties.QuestItem != true)
					{
						keyValuePair = kv;
						return keyValuePair.Value.Properties.IsUnsaleable != true;
					}
				}
			}
			return false;
		}).Select((KeyValuePair<MongoId, TemplateItem> kv) =>
		{
			KeyValuePair<MongoId, TemplateItem> keyValuePair = kv;
			return keyValuePair.Key.ToString();
		}).ToHashSet();
		Dictionary<string, Batch> dictionary2 = new Dictionary<string, Batch>();
		foreach (Recipe r in list)
		{
			MongoId id = r.Id;
			if (r.Count < 1 || r.Inputs.Count != 1 || r.Inputs.Any((Input i) => i.Count < 1 || !templates.Items.ContainsKey(i.Template)) || assort.BarterScheme.ContainsKey(id) || assort.Items.Any((Item i) => i.Id == id))
			{
				throw new InvalidOperationException("Invalid/colliding Broker recipe: " + r.Id);
			}
			if (!templates.Items.TryGetValue(r.Output, out TemplateItem value) || value.Properties == null)
			{
				throw new InvalidOperationException("Missing output: " + r.Output);
			}
			int valueOrDefault = value.Properties.StackMaxSize.GetValueOrDefault();
			if (valueOrDefault < 1)
			{
				throw new InvalidOperationException("Invalid stack size: " + r.Output);
			}
			if (r.Level == 3)
			{
				if (r.Count != 1 || r.Inputs[0].Template != "59f32c3b86f77472a31742f0" || !r.MinDogtagLevel.HasValue || ((!(r.Output == "618a431df1eb8e24b8741deb") || r.MinDogtagLevel != 40 || r.MaxDogtagLevel != 59 || r.Inputs[0].Count != 1) && (!(r.Output == "617fd91e5539a84ec44ce155") || r.MinDogtagLevel != 60 || r.MaxDogtagLevel.HasValue || r.Inputs[0].Count != 1) && (!(r.Output == "656faf0ca0dce000a2020f77") || r.MinDogtagLevel != 0 || r.MaxDogtagLevel != 39 || r.Inputs[0].Count != 10)) || dictionary.Values.Any((Recipe x) => x.Output == r.Output))
				{
					throw new InvalidOperationException("Invalid dogtag offer: " + r.Id);
				}
				dictionary.Add(r.Id, r);
			}
			else
			{
				if (r.MinDogtagLevel.HasValue || r.MaxDogtagLevel.HasValue)
				{
					throw new InvalidOperationException("Dogtag restriction outside LL3");
				}
				dictionary2.Add(r.Id, new Batch(r, valueOrDefault));
			}
		}
		Harmony harmony = new Harmony("local.blackmarket.broker.barters");
		MethodInfo original = AccessTools.Method(typeof(TradeHelper), "BuyItem", new Type[5]
		{
			typeof(PmcData),
			typeof(ProcessBuyTradeRequestData),
			typeof(MongoId),
			typeof(bool),
			typeof(ItemEventRouterResponse)
		}) ?? throw new InvalidOperationException("BuyItem signature mismatch");
		MethodInfo original2 = AccessTools.Method(typeof(InventoryHelper), "AddItemsToStash", new Type[4]
		{
			typeof(MongoId),
			typeof(AddItemsDirectRequest),
			typeof(PmcData),
			typeof(ItemEventRouterResponse)
		}) ?? throw new InvalidOperationException("AddItemsToStash signature mismatch");
		harmony.Patch(original, new HarmonyMethod(typeof(BrokerBarters), "BeforeBuy"), null, null, new HarmonyMethod(typeof(BrokerBarters), "AfterBuy"), null);
		harmony.Patch(original2, new HarmonyMethod(typeof(BrokerBarters), "BeforeAdd"));
		batches = dictionary2;
		dogtagTrades = dictionary;
		TraderLoyaltyLevel first = trader.Base.LoyaltyLevels.First();
		trader.Base.LoyaltyLevels = (from _ in Enumerable.Range(1, 4)
			select first with
			{
				MinLevel = 1,
				MinStanding = 0.0,
				MinSalesSum = 0L
			}).ToList();
		MongoId[] array = assort.BarterScheme.Keys.ToArray();
		foreach (MongoId key in array)
		{
			assort.LoyalLevelItems[key] = 4;
			Item item2;
			Item item = (item2 = assort.Items.Single((Item i) => i.Id == key));
			if ((object)item2.Upd == null)
			{
				Upd upd = (item2.Upd = new Upd());
			}
			item.Upd.StackObjectsCount = 99999.0;
			item.Upd.UnlimitedCount = true;
			item.Upd.BuyRestrictionMax = null;
			item.Upd.BuyRestrictionCurrent = null;
		}
		foreach (Recipe item3 in list)
		{
			MongoId mongoId = item3.Id;
			Upd upd3 = new Upd
			{
				StackObjectsCount = 99999.0,
				UnlimitedCount = true
			};
			if (item3.Level == 3 && item3.Output == "656faf0ca0dce000a2020f77")
			{
				upd3.Repairable = new UpdRepairable
				{
					Durability = 50.0,
					MaxDurability = 50.0
				};
			}
			assort.Items.Add(new Item
			{
				Id = mongoId,
				Template = item3.Output,
				ParentId = "hideout",
				SlotId = "hideout",
				Upd = upd3
			});
			List<BarterScheme> list2 = item3.Inputs.Select((Input i) => new BarterScheme
			{
				Template = i.Template,
				Count = i.Count
			}).ToList();
			if (item3.Level == 3)
			{
				list2[0].Level = item3.MinDogtagLevel;
				list2[0].Side = DogtagExchangeSide.Any;
			}
			assort.BarterScheme.Add(mongoId, new List<List<BarterScheme>> { list2 });
			assort.LoyalLevelItems.Add(mongoId, item3.Level);
			Console.WriteLine($"[Broker] LL{item3.Level} {item3.Id}: {item3.Inputs[0].Count} x {item3.Inputs[0].Template} -> {item3.Count} x {item3.Output}");
		}
		installed = true;
		Console.WriteLine("[Broker] Dogtag barter ranges: RGN 60+, RGO 40-59, plate 0-39 (10 tags). Missing level = 0 for barters.");
		Console.WriteLine($"[Broker] 24 ALPHA, 15 OMEGA batch trades; {dogtagTrades.Count} LL3 dogtag trades; previous retail LL4. Hideout unchanged.");
	}

	private static bool BeforeBuy(PmcData __0, ProcessBuyTradeRequestData __1, ItemEventRouterResponse __4, out Scope? __state)
	{
		__state = active;
		active = null;
		if (__1.TransactionId.ToString() != "66bb000000000000000000b1")
		{
			return true;
		}
		string key = __1.ItemId.ToString();
		if (dogtagTrades.TryGetValue(key, out var value))
		{
			int valueOrDefault = __1.Count.GetValueOrDefault();
			if (valueOrDefault < 1 || valueOrDefault > 99999 || __1.SchemeItems == null || __1.SchemeId.GetValueOrDefault() != 0)
			{
				return Reject("invalid dogtag trade quantity");
			}
			long num = (long)valueOrDefault * (long)value.Inputs[0].Count;
			if (__1.SchemeItems.Count != num)
			{
				return Reject("incorrect number of dogtags");
			}
			Dictionary<string, Item> dictionary = __0.Inventory.Items.ToDictionary((Item i) => i.Id.ToString());
			HashSet<string> hashSet = new HashSet<string>();
			foreach (IdWithCount schemeItem in __1.SchemeItems)
			{
				string text = schemeItem.Id.ToString();
				if (schemeItem.Count.GetValueOrDefault() != 1.0 || !hashSet.Add(text) || !dictionary.TryGetValue(text, out var value2) || (!dogtagTemplates.Contains(value2.Template.ToString()) && !Sale.DogtagTemplates.Contains(value2.Template.ToString())) || (value2.Upd?.StackObjectsCount ?? 1.0) != 1.0)
				{
					return Reject("payment must contain distinct PMC dogtags");
				}
				double valueOrDefault2 = (value2.Upd?.Dogtag?.Level).GetValueOrDefault();
				if (!double.IsFinite(valueOrDefault2) || valueOrDefault2 != Math.Floor(valueOrDefault2) || valueOrDefault2 < (double)value.MinDogtagLevel.Value || (value.MaxDogtagLevel.HasValue && valueOrDefault2 > (double)value.MaxDogtagLevel.Value))
				{
					return Reject($"dogtag level {valueOrDefault2} outside allowed range {value.MinDogtagLevel}-{value.MaxDogtagLevel?.ToString() ?? "unlimited"}");
				}
			}
			return true;
		}
		if (!batches.TryGetValue(key, out var value3))
		{
			return true;
		}
		int valueOrDefault3 = __1.Count.GetValueOrDefault();
		if (valueOrDefault3 < 1 || valueOrDefault3 > 99999)
		{
			throw new InvalidOperationException("Invalid Broker lot count");
		}
		active = new Scope(value3, valueOrDefault3);
		return true;
		bool Reject(string message)
		{
			Console.WriteLine("[Broker] Dogtag trade rejected: " + message);
			if (Sale.Response == null)
			{
				throw new InvalidOperationException(message);
			}
			Sale.Response.AppendErrorToOutput(__4, "Broker: " + message);
			return false;
		}
	}

	private static Exception? AfterBuy(Exception? __exception, Scope? __state)
	{
		active = __state;
		return __exception;
	}

	private static void BeforeAdd(AddItemsDirectRequest __1)
	{
		Scope scope = active;
		if (scope == null)
		{
			return;
		}
		active = null;
		Batch batch = scope.Batch;
		IEnumerable<List<Item>> itemsWithModsToAdd = __1.ItemsWithModsToAdd;
		List<List<Item>> source = ((itemsWithModsToAdd != null) ? itemsWithModsToAdd.ToList() : null) ?? throw new InvalidOperationException("Broker missing delivery request");
		if (source.Any((List<Item> x) => x.Count != 1 || x[0].Template.ToString() != batch.Recipe.Output) || source.Sum((List<Item> x) => (x[0].Upd?.StackObjectsCount).GetValueOrDefault()) != (double)scope.Lots)
		{
			throw new InvalidOperationException("Broker unexpected delivery request; refusing mismatched trade");
		}
		int num = checked(scope.Lots * batch.Recipe.Count);
		if (((long)num + (long)batch.StackSize - 1) / batch.StackSize > 10000)
		{
			throw new InvalidOperationException("Broker delivery exceeds maximum feasible stash capacity");
		}
		List<List<Item>> list = new List<List<Item>>();
		while (num > 0)
		{
			int num2 = Math.Min(num, batch.StackSize);
			list.Add(new List<Item>
			{
				new Item
				{
					Id = new MongoId(),
					Template = batch.Recipe.Output,
					Upd = new Upd
					{
						StackObjectsCount = num2
					}
				}
			});
			num -= num2;
		}
		Action<int> originalCallback = __1.Callback ?? throw new InvalidOperationException("Broker missing purchase callback");
		bool counted = false;
		__1.Callback = (int _) =>
		{
			if (!counted)
			{
				originalCallback(scope.Lots);
				counted = true;
			}
		};
		__1.ItemsWithModsToAdd = list;
		Console.WriteLine($"[Broker] Batch delivery {batch.Recipe.Id}: {scope.Lots} lot(s), {scope.Lots * batch.Recipe.Count} items, {list.Count} stack(s)");
	}
}
