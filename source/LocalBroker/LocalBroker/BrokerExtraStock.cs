using System;
using System.Collections.Generic;
using System.Linq;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

internal static class BrokerExtraStock
{
	private sealed record Offer(string Id, string Tpl, int Level, int Price, int? Hp, bool Key, string Name);

	private const string Broker = "66bb000000000000000000b1";

	private const string Rub = "5449016a4bdc2d6f028b456f";

	private static readonly Offer[] Offers = new Offer[2]
	{
		new Offer("66bb00000000000000000401", "5d02778e86f774203e7dedbe", 3, 50000, 3, Key: false, "CMS"),
		new Offer("66bb00000000000000000402", "590c657e86f77412b013051d", 3, 75000, 1800, Key: false, "Grizzly")
	};

	private static readonly Offer[] LabOffers = new Offer[25]
	{
		new Offer("66bb00000000000000000427", "5c94bbff86f7747ee735c08f", 1, 200000, null, Key: true, "Labs access keycard"),
		new Offer("66bb00000000000000000417", "5780cf7f2459777de4559322", 4, 8600000, null, Key: true, "Dorm room 314 marked key"),
		new Offer("66bb00000000000000000422", "64ccc25f95763a1ae376e447", 4, 4600000, null, Key: true, "Mysterious room marked key"),
		new Offer("66bb00000000000000000418", "5d80c60f86f77440373c4ece", 4, 4500000, null, Key: true, "RB-BK marked key"),
		new Offer("66bb00000000000000000421", "63a3a93f8a56922e82001f5d", 4, 3800000, null, Key: true, "Abandoned factory marked key"),
		new Offer("66bb00000000000000000420", "5d80c62a86f7744036212b3f", 4, 2800000, null, Key: true, "RB-VO marked key"),
		new Offer("66bb00000000000000000419", "5ede7a8229445733cb4c18e2", 4, 2200000, null, Key: true, "RB-PKPM marked key"),
		new Offer("66bb00000000000000000424", "64d4b23dc1b37504b41ac2b6", 4, 666666, null, Key: true, "Rusted bloody key"),
		new Offer("66bb00000000000000000423", "62987dfc402c7f69bf010923", 4, 600000, null, Key: true, "Shared bedroom marked key"),
		new Offer("66bb00000000000000000406", "664d3de85f2355673b09aed5", 4, 2000000, null, Key: true, "Leon"),
		new Offer("66bb00000000000000000405", "664d3ddfdda2e85aca370d75", 4, 2000000, null, Key: true, "Voron"),
		new Offer("66bb00000000000000000404", "664d3dd590294949fe2d81b7", 4, 2000000, null, Key: true, "Grumpy"),
		new Offer("66bb00000000000000000403", "664d3db6db5dea2bad286955", 4, 2000000, null, Key: true, "Shatun"),
		new Offer("66bb00000000000000000410", "5c1d0dc586f7744baf2e7b79", 4, 10600000, null, Key: true, "Labs Green"),
		new Offer("66bb00000000000000000411", "5c1d0efb86f7744baf2e7b7b", 4, 9600000, null, Key: true, "Labs Red"),
		new Offer("66bb00000000000000000408", "5c1d0f4986f7744bb01837fa", 4, 4300000, null, Key: true, "Labs Black"),
		new Offer("66bb00000000000000000412", "5c1e495a86f7743109743dfb", 4, 4000000, null, Key: true, "Labs Violet"),
		new Offer("66bb00000000000000000409", "5c1d0c5f86f7744bb2683cf0", 4, 3500000, null, Key: true, "Labs Blue"),
		new Offer("66bb00000000000000000425", "6711039f9e648049e50b3307", 4, 600000, null, Key: true, "Labs Residential unit"),
		new Offer("66bb00000000000000000426", "5efde6b4f5448336730dbd61", 4, 350000, null, Key: true, "Labs Blue marking"),
		new Offer("66bb00000000000000000413", "5c1d0d6d86f7744bb2683e1f", 4, 1600000, null, Key: true, "Labs Yellow"),
		new Offer("66bb00000000000000000414", "5c1f79a086f7746ed066fb8f", 4, 600000, null, Key: true, "Labs Arsenal storage"),
		new Offer("66bb00000000000000000416", "5c1e2d1f86f77431e9280bee", 4, 220000, null, Key: true, "Labs Weapon testing"),
		new Offer("66bb00000000000000000415", "5c1e2a1e86f77431ea0ea84c", 4, 200000, null, Key: true, "Labs Manager office"),
		new Offer("66bb00000000000000000407", "59fafd4b86f7745ca07e1232", 4, 2000000, null, Key: false, "Key tool")
	};

	private static bool installed;

	private static bool labInstalled;

	public static void Apply(TradersTable traders, TemplateTable templates)
	{
		ApplyLabOffers(traders, templates);
		if (installed)
		{
			return;
		}
		try
		{
			TraderAssort assort = (traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker missing")).Assort;
			List<(Offer, Item)> list = new List<(Offer, Item)>();
			Offer[] offers = Offers;
			foreach (Offer offer in offers)
			{
				MongoId id = offer.Id;
				MongoId tpl = offer.Tpl;
				if (!templates.Items.TryGetValue(tpl, out TemplateItem value) || value.Properties == null)
				{
					throw new InvalidOperationException("Missing extra retail template: " + offer.Name);
				}
				if (assort.Items.Any((Item item2) => item2.Id == id || (item2.Template == tpl && assort.BarterScheme.ContainsKey(item2.Id))) || assort.BarterScheme.ContainsKey(id) || assort.LoyalLevelItems.ContainsKey(id))
				{
					throw new InvalidOperationException("Duplicate extra retail offer: " + offer.Name);
				}
				Upd upd = new Upd
				{
					StackObjectsCount = 99999.0,
					UnlimitedCount = true,
					SpawnedInSession = false
				};
				if (offer.Hp.HasValue)
				{
					int valueOrDefault = value.Properties.MaxHpResource.GetValueOrDefault();
					if (valueOrDefault < offer.Hp.Value)
					{
						throw new InvalidOperationException($"{offer.Name}: template resource {valueOrDefault} is below requested {offer.Hp.Value}");
					}
					if (valueOrDefault != offer.Hp.Value)
					{
						Console.WriteLine($"[Broker] {offer.Name}: offering {offer.Hp.Value}/{valueOrDefault}; template unchanged.");
					}
					upd.MedKit = new UpdMedKit
					{
						HpResource = offer.Hp.Value
					};
				}
				if (offer.Key)
				{
					upd.Key = new UpdKey
					{
						NumberOfUsages = 0
					};
				}
				list.Add((offer, new Item
				{
					Id = id,
					Template = tpl,
					ParentId = "hideout",
					SlotId = "hideout",
					Upd = upd
				}));
			}
			foreach (var item2 in list)
			{
				Offer item = item2.Item1;
				MongoId id2 = item2.Item2.Id;
				assort.Items.Add(item2.Item2);
				assort.BarterScheme.Add(id2, new List<List<BarterScheme>>
				{
					new List<BarterScheme>
					{
						new BarterScheme
						{
							Template = "5449016a4bdc2d6f028b456f",
							Count = item.Price
						}
					}
				});
				assort.LoyalLevelItems.Add(id2, item.Level);
				Console.WriteLine($"[Broker] LL{item.Level} retail: {item.Name}, {item.Price} RUB, unlimited stock.");
			}
			installed = true;
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Extra medical/key retail NOT enabled: " + ex);
		}
	}

	private static void ApplyLabOffers(TradersTable traders, TemplateTable templates)
	{
		if (labInstalled)
		{
			return;
		}
		try
		{
			TraderAssort assort = (traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker missing")).Assort;
			Offer[] labOffers = LabOffers;
			foreach (Offer offer in labOffers)
			{
				try
				{
					MongoId id = offer.Id;
					MongoId tpl = offer.Tpl;
					if (!templates.Items.TryGetValue(tpl, out TemplateItem value) || value.Properties == null)
					{
						throw new InvalidOperationException("Missing item template");
					}
					if (assort.Items.Any((Item item) => item.Id == id || (item.Template == tpl && assort.BarterScheme.ContainsKey(item.Id))) || assort.BarterScheme.ContainsKey(id) || assort.LoyalLevelItems.ContainsKey(id))
					{
						throw new InvalidOperationException("Duplicate retail offer");
					}
					int valueOrDefault = Sale.Prices.GetValueOrDefault(offer.Tpl);
					int price = offer.Price;
					if (price <= 0)
					{
						throw new InvalidOperationException("Invalid fixed retail price");
					}
					if (valueOrDefault >= price)
					{
						throw new InvalidOperationException("Fixed price would permit Broker buyback arbitrage");
					}
					Upd upd = new Upd
					{
						StackObjectsCount = 99999.0,
						UnlimitedCount = true,
						SpawnedInSession = false
					};
					if (offer.Key)
					{
						upd.Key = new UpdKey
						{
							NumberOfUsages = 0
						};
					}
					assort.Items.Add(new Item
					{
						Id = id,
						Template = tpl,
						ParentId = "hideout",
						SlotId = "hideout",
						Upd = upd
					});
					assort.BarterScheme.Add(id, new List<List<BarterScheme>>
					{
						new List<BarterScheme>
						{
							new BarterScheme
							{
								Template = "5449016a4bdc2d6f028b456f",
								Count = price
							}
						}
					});
					assort.LoyalLevelItems.Add(id, offer.Level);
					Console.WriteLine($"[Broker] LL{offer.Level} key retail: {offer.Name}, fixed {price} RUB, unlimited stock.");
				}
				catch (Exception ex)
				{
					Console.WriteLine($"[Broker] LL{offer.Level} key retail skipped {offer.Name}: {ex.Message}");
				}
			}
			labInstalled = true;
		}
		catch (Exception ex2)
		{
			Console.WriteLine("[Broker] Key retail NOT enabled: " + ex2);
		}
	}
}
