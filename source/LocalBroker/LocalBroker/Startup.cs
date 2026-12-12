using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils;

namespace LocalBroker;

[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 899997)]
public sealed class Startup(TradersTable traders, TemplateTable templates, TraderConfig traderConfig, RagfairConfig ragfair, LocaleService locale, LocaleTable localeTable, HideoutTable hideout, HttpResponseUtil response, EventOutputHolder omegaOutput, JsonUtil omegaJson, ProfileHelper omegaProfiles) : IOnLoad
{
	public Task OnLoadAsync(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		string directoryName = System.IO.Path.GetDirectoryName(typeof(Startup).Assembly.Location);
		Dictionary<string, int> original = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(System.IO.Path.Combine(directoryName, "prices.json")));
		RuntimeScan.Run(directoryName, templates, ragfair, locale, localeTable, hideout, original);
		if (Sale.Prices.Count == 0)
		{
			throw new InvalidOperationException("Broker: no valid templates");
		}
		Trader source = traders.GetTrader("5ac3b934156ae10c4430e83c") ?? throw new InvalidOperationException("Broker: Ragman template missing");
		if (traders.ContainsKey("66bb000000000000000000b1"))
		{
			throw new InvalidOperationException("Broker: duplicate ID");
		}
		TraderBase traderBase = source.Base with
		{
			Id = "66bb000000000000000000b1",
			Name = "Black Market Broker",
			Nickname = "Broker",
			Surname = "",
			Location = "Tarkov",
			UnlockedByDefault = true,
			IsAvailableInPVE = true,
			AvailableInRaid = false,
			CustomizationSeller = false,
			Medic = false,
			IsCanTransferItems = false,
			IsCanTransferItemsFromPve = false,
			ItemsBuy = new ItemBuyData
			{
				Category = new HashSet<MongoId>(),
				IdList = Sale.Prices.Keys.Concat(Sale.ComponentOnly).Select((Func<string, MongoId>)((string k) => k)).ToHashSet()
			},
			ItemsBuyProhibited = new ItemBuyData
			{
				Category = new HashSet<MongoId>(),
				IdList = new HashSet<MongoId>()
			},
			ItemsSell = new Dictionary<string, ItemSellData>(),
			SellCategory = new List<string>(),
			RefreshTraderRagfairOffers = true,
			Insurance = (((object)source.Base.Insurance == null) ? null : source.Base.Insurance with
			{
				Availability = false
			}),
			Repair = (((object)source.Base.Repair == null) ? null : source.Base.Repair with
			{
				Availability = false
			})
		};
		int num = 1;
		List<TraderLoyaltyLevel> list = new List<TraderLoyaltyLevel>(num);
		CollectionsMarshal.SetCount(list, num);
		CollectionsMarshal.AsSpan(list)[0] = source.Base.LoyaltyLevels.First() with
		{
			MinLevel = 1,
			MinStanding = 0.0,
			MinSalesSum = 0L,
			BuyPriceCoefficient = 0.0
		};
		traderBase.LoyaltyLevels = list;
		traderBase.BalanceRub = 1000000000;
		traderBase.NextResupply = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 3600;
		TraderBase traderBase2 = traderBase;
		MethodInfo methodInfo = AccessTools.Method(typeof(TradeHelper), "SellItem", new Type[5]
		{
			typeof(PmcData),
			typeof(PmcData),
			typeof(ProcessSellTradeRequestData),
			typeof(MongoId),
			typeof(ItemEventRouterResponse)
		});
		if ((object)methodInfo == null)
		{
			throw new InvalidOperationException("Broker: SellItem signature not found");
		}
		Sale.Response = response;
		Harmony harmony = new Harmony("local.blackmarket.broker");
		harmony.Patch(methodInfo, new HarmonyMethod(typeof(Sale), "BeforeSell")
		{
			priority = 0
		});
		try
		{
			MethodInfo methodInfo2 = AccessTools.Method(typeof(TraderController), "GetItemPrices", new Type[2]
			{
				typeof(MongoId),
				typeof(MongoId)
			});
			if ((object)methodInfo2 == null)
			{
				throw new Exception("GetItemPrices not found");
			}
			harmony.Patch(methodInfo2, null, new HarmonyMethod(typeof(Sale), "AfterQuote")
			{
				priority = 0
			});
			Console.WriteLine("[Broker] Isolated quote hook enabled");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Quote hook unavailable: " + ex.Message);
		}
		try
		{
			MethodInfo methodInfo3 = AccessTools.Method(typeof(LocaleService), "GetLocaleDb", new Type[1] { typeof(string) });
			if ((object)methodInfo3 != null)
			{
				harmony.Patch(methodInfo3, null, new HarmonyMethod(typeof(RuntimeScan), "AfterLocale")
				{
					priority = 0
				});
			}
		}
		catch (Exception ex2)
		{
			Console.WriteLine("[Broker] Locale hook unavailable: " + ex2.Message);
		}
		traders.Add("66bb000000000000000000b1", new Trader
		{
			Base = traderBase2,
			Assort = new TraderAssort
			{
				Items = new List<Item>(),
				BarterScheme = new Dictionary<MongoId, List<List<BarterScheme>>>(),
				LoyalLevelItems = new Dictionary<MongoId, int>()
			},
			Dialogue = new Dictionary<string, List<string>>(),
			QuestAssort = new Dictionary<string, Dictionary<MongoId, MongoId>>
			{
				["Started"] = new Dictionary<MongoId, MongoId>(),
				["Success"] = new Dictionary<MongoId, MongoId>(),
				["Fail"] = new Dictionary<MongoId, MongoId>()
			}
		});
		UpdateTime updateTime = traderConfig.UpdateTime.FirstOrDefault((UpdateTime x) => x.TraderId == source.Base.Id);
		if ((object)updateTime != null)
		{
			traderConfig.UpdateTime.Add(updateTime with
			{
				TraderId = "66bb000000000000000000b1",
				Name = "Broker"
			});
		}
		ragfair.Traders.Remove("66bb000000000000000000b1");
		string[] array = localeTable.Global.Keys.ToArray();
		foreach (string text in array)
		{
			Dictionary<string, string> localeDb = locale.GetLocaleDb(text);
			bool flag = RuntimeScan.IsChinese(text);
			localeDb["66bb000000000000000000b1 FullName"] = (flag ? "黑市经纪人" : "Black Market Broker");
			localeDb["66bb000000000000000000b1 FirstName"] = (flag ? "经纪人" : "Broker");
			localeDb["66bb000000000000000000b1 Nickname"] = (flag ? "黑市经纪人" : "Broker");
			localeDb["66bb000000000000000000b1 Location"] = (flag ? "塔科夫" : "Tarkov");
			localeDb["66bb000000000000000000b1 Description"] = (flag ? "稀缺物资转让；按固定价格结算。" : "Rare goods broker. Fixed prices.");
			localeDb["66bb000000000000000000b1"] = (flag ? "黑市经纪人" : "Broker");
			localeDb["66bb000000000000000000b1 Name"] = (flag ? "黑市经纪人" : "Broker");
		}
		File.WriteAllText(System.IO.Path.Combine(directoryName, "ready.json"), JsonSerializer.Serialize(Sale.Prices));
		Console.WriteLine($"[Broker] Registered {Sale.Prices.Count} fixed prices. Test one sale before removing crafts.");
		BrokerWeeklyPilot.Apply(templates, locale, localeTable, response, omegaOutput, omegaJson, omegaProfiles);
		return Task.CompletedTask;
	}
}
