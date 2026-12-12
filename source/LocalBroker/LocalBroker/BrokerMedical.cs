using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace LocalBroker;

internal static class BrokerMedical
{
	public sealed class Contents
	{
		public int Price { get; set; }

		public List<Line> Items { get; set; } = new List<Line>();
	}

	public sealed class Line
	{
		public string Template { get; set; } = "";

		public int Count { get; set; }

		public int? RequiredFullResource { get; set; }
	}

	private const string BrokerId = "66bb000000000000000000b1";

	private const string BoxId = "66bb00000000000000000301";

	private const string OfferId = "66bb00000000000000000302";

	private const string Marker = "localbroker_medical_v1";

	private const string BoxBase = "6658892e6e007c6f33662002";

	private const string Roubles = "5449016a4bdc2d6f028b456f";

	private static List<(MongoId Tpl, int Count, int Hp)> contents = new List<(MongoId, int, int)>();

	private static bool installed;

	private static bool registered;

	public static void RegisterTemplate(TemplateTable templates, CustomItemService customItems)
	{
		if (registered)
		{
			return;
		}
		try
		{
			string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BrokerMedical).Assembly.Location), "medical-kit.json");
			Contents config = JsonSerializer.Deserialize<Contents>(File.ReadAllText(path), new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? throw new InvalidOperationException("Missing medical kit config");
			if (config.Price < 1 || config.Items.Count != 5 || config.Items.Sum((Line x) => x.Count) != 8 || config.Items.Select((Line x) => x.Template).Distinct().Count() != 5 || config.Items.Any((Line x) => x.Count < 1))
			{
				throw new InvalidOperationException("Invalid medical kit config");
			}
			MongoId mongoId = "66bb00000000000000000301";
			if (templates.Items.ContainsKey(mongoId))
			{
				throw new InvalidOperationException("Medical kit template ID collision");
			}
			if (!templates.Items.TryGetValue("6658892e6e007c6f33662002", out TemplateItem value) || value.Properties == null)
			{
				throw new InvalidOperationException("Supply crate template missing");
			}
			string handbookParentId = templates.Handbook.Items.First((HandbookItem i) => i.Id == (MongoId)config.Items[0].Template).ParentId.ToString();
			LocaleDetails localeDetails = new LocaleDetails
			{
				Name = "Broker Medical Supply Kit",
				ShortName = "MED KIT",
				Description = "Fixed contents: 2 Salewa, 2 tourniquets, 2 splints, 1 army bandage, 1 Vaseline. Unpack in stash."
			};
			LocaleDetails value2 = new LocaleDetails
			{
				Name = "黑市医疗补给箱",
				ShortName = "医疗箱",
				Description = "固定内容：2个Salewa、2个止血带、2个骨折环、1个军用绷带、1个凡士林。仓库内右键拆包。"
			};
			CreateItemResult createItemResult = customItems.CreateItemFromClone(new NewItemFromCloneDetails
			{
				ItemTplToClone = "6658892e6e007c6f33662002",
				ParentId = value.Parent,
				NewId = mongoId,
				NewItemName = "localbroker_medical_supply_kit",
				HandbookParentId = handbookParentId,
				HandbookPriceRoubles = config.Price,
				AddToHandbook = true,
				AddToFleaPriceDb = false,
				AddToWeaponShelf = false,
				Locales = new Dictionary<string, LocaleDetails>
				{
					["en"] = localeDetails,
					["ch"] = value2,
					["zh-cn"] = value2,
					["zh"] = value2
				}
			});
			if (!createItemResult.Success)
			{
				throw new InvalidOperationException("Medical kit clone failed: " + string.Join("; ", createItemResult.Errors));
			}
			TemplateItemProperties? properties = templates.Items[mongoId].Properties;
			properties.CanSellOnRagfair = false;
			properties.CanRequireOnRagfair = false;
			properties.IsUnsaleable = true;
			properties.IsUnbuyable = false;
			properties.ExaminedByDefault = true;
			properties.StackMaxSize = 1;
			properties.QuestItem = false;
			properties.Name = localeDetails.Name;
			properties.ShortName = localeDetails.ShortName;
			properties.Description = localeDetails.Description;
			registered = true;
			Console.WriteLine("[Broker] Medical kit template registered during preload.");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Medical kit preload FAILED: " + ex);
		}
	}

	public static void Apply(TradersTable traders, TemplateTable templates, InventoryConfig inventoryConfig)
	{
		if (installed)
		{
			return;
		}
		try
		{
			Contents contents = JsonSerializer.Deserialize<Contents>(File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BrokerMedical).Assembly.Location), "medical-kit.json")), new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? throw new InvalidOperationException("Missing medical kit config");
			if (contents.Price < 1 || contents.Items.Count != 5 || contents.Items.Sum((Line x) => x.Count) != 8 || contents.Items.Select((Line x) => x.Template).Distinct().Count() != 5 || contents.Items.Any((Line x) => x.Count < 1))
			{
				throw new InvalidOperationException("Invalid medical kit config");
			}
			List<(MongoId, int, int)> list = new List<(MongoId, int, int)>();
			foreach (Line item2 in contents.Items)
			{
				MongoId mongoId = item2.Template;
				if (!templates.Items.TryGetValue(mongoId, out TemplateItem value) || value.Properties == null)
				{
					throw new InvalidOperationException("Missing medicine: " + item2.Template);
				}
				int valueOrDefault = value.Properties.MaxHpResource.GetValueOrDefault();
				if (item2.RequiredFullResource.HasValue && valueOrDefault != item2.RequiredFullResource.Value)
				{
					throw new InvalidOperationException($"Medicine {item2.Template} has runtime MaxHpResource={valueOrDefault}, expected {item2.RequiredFullResource}; no medicine properties changed.");
				}
				list.Add((mongoId, item2.Count, valueOrDefault));
			}
			MongoId key = "66bb00000000000000000301";
			MongoId offerId = "66bb00000000000000000302";
			TraderAssort assort = (traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker missing")).Assort;
			if (!registered || !templates.Items.ContainsKey(key))
			{
				throw new InvalidOperationException("Medical kit preload did not register template");
			}
			if (inventoryConfig.RandomLootContainers.ContainsKey(key) || assort.Items.Any((Item i) => i.Id == offerId) || assort.BarterScheme.ContainsKey(offerId) || assort.LoyalLevelItems.ContainsKey(offerId))
			{
				throw new InvalidOperationException("Medical kit ID collision");
			}
			MethodInfo methodInfo = AccessTools.Method(typeof(LootGenerator), "GetRandomLootContainerLoot", new Type[1] { typeof(RewardDetails) }) ?? throw new InvalidOperationException("Loot generator signature mismatch");
			if (methodInfo.ReturnType != typeof(List<List<Item>>))
			{
				throw new InvalidOperationException("Loot generator result mismatch");
			}
			BrokerMedical.contents = list;
			new Harmony("local.blackmarket.broker.medical").Patch(methodInfo, new HarmonyMethod(typeof(BrokerMedical), "FixedLoot"));
			inventoryConfig.RandomLootContainers.Add(key, new RewardDetails
			{
				Type = "localbroker_medical_v1",
				RewardCount = 8,
				FoundInRaid = false,
				RewardTplPool = new Dictionary<MongoId, double> { [list[0].Item1] = 1.0 }
			});
			installed = true;
			Console.WriteLine("[Broker] Legacy medical crate unpack retained; no LL3 offer.");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Medical kit NOT enabled: " + ex);
		}
	}

	private static bool FixedLoot(RewardDetails __0, ref List<List<Item>> __result)
	{
		if (__0.Type != "localbroker_medical_v1")
		{
			return true;
		}
		List<List<Item>> list = new List<List<Item>>();
		foreach (var content in contents)
		{
			for (int i = 0; i < content.Count; i++)
			{
				Upd upd = new Upd
				{
					StackObjectsCount = 1.0,
					SpawnedInSession = false
				};
				if (content.Hp > 0)
				{
					upd.MedKit = new UpdMedKit
					{
						HpResource = content.Hp
					};
				}
				list.Add(new List<Item>
				{
					new Item
					{
						Id = new MongoId(),
						Template = content.Tpl,
						Upd = upd
					}
				});
			}
		}
		__result = list;
		return false;
	}
}
