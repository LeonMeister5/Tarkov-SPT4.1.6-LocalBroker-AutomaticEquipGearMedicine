using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

public static class BrokerStock
{
	private static readonly HashSet<string> PartClasses = new HashSet<string> { "55818a594bdc2db9688b456a", "55818a684bdc2ddd698b456d", "55818af64bdc2d5b648b4570" };

	private static readonly HashSet<string> KnownArena = new HashSet<string>
	{
		"6981f8ca1d2e2070560b7275", "6984b7bf0baed1fc0a0594f6", "6981ee9cf819a414310292fb", "6981f3e2f819a41431029302", "6984b82c5aab442620032fe8", "6985ec9fc848f05f4600f6b9", "6985eca7de77dd8dd50025ba", "698b337c49b46ae2d0092e7f", "698b338649b46ae2d0092e82", "698b358b49b46ae2d0092e86",
		"698b3592e700c6d632003753", "6984b7d56be2752c150e6895", "6985eb089edef67ade080b72", "698dac21772d6f3dc00e4284", "6984b690b457c5047e0c01fa", "6984b74a5aab442620032fe6", "6a6720479d7f57e84800faed", "6a671d320578b5a41000c298", "6a6720592ff856278106eb3e", "6a6724bddfb2de5e320d451d",
		"6a6721edecf09d43410cba5a", "6a67250406a5419b2508f23e", "68a6f3b27279296357007cd7", "68a6fbb07279296357007ce2", "68a6fbfdd31595bb360c73bd", "68a5dc4eed35a7eac1048ff6", "68a5dc0c2cd64a8b58023b87", "68a7000d7708ac5120060527", "68a6fff085a17dc1cb008066", "68a6e8fd4ac5b037cb0e9b86",
		"68a6ff952885e0bbd30bb6fd", "68a6ff732885e0bbd30bb6f9", "6a6759a5ca1e7d40a007a56f", "6985bebd812f88c79b0eed3b", "6985bed26be2752c150e6898", "6985bee16be2752c150e689b", "6a6877f566f77e6757083db5", "6a69d239d038171e800696b0", "6a687e38e1ad1bac01015418", "6a688026daa5d47171082d6b",
		"6981f97f1d2e2070560b7277", "6981f9c5f819a41431029304", "6985beb1812f88c79b0eed39", "6a675e25dfb2de5e320d454e"
	};

	private static readonly string[][] Colors = new string[3][]
	{
		new string[3] { "6984b82c5aab442620032fe8", "6985ec9fc848f05f4600f6b9", "6985eca7de77dd8dd50025ba" },
		new string[3] { "698b338649b46ae2d0092e82", "698b358b49b46ae2d0092e86", "698b3592e700c6d632003753" },
		new string[3] { "6984b7d56be2752c150e6895", "6985eb089edef67ade080b72", "698dac21772d6f3dc00e4284" }
	};

	private static readonly string[] Weapons = new string[2] { "6871284e9a353bb50606f3ed", "6895bb82c4519957df062f82" };

	private const string Rub = "5449016a4bdc2d6f028b456f";

	private const string Gp = "5d235b4d86f7742e017bc88a";

	private static bool IsPart(string tpl, Dictionary<string, TemplateItem> db)
	{
		HashSet<string> hashSet = new HashSet<string>();
		TemplateItem value;
		while (hashSet.Add(tpl) && db.TryGetValue(tpl, out value))
		{
			tpl = value.Parent.ToString();
		}
		if (!hashSet.Overlaps(PartClasses))
		{
			if (hashSet.Contains("5448fe124bdc2da5018b4567"))
			{
				return !hashSet.Overlaps(new HashSet<string> { "644120aa86ffbe10ee032b6f", "65649eb40bf0ed77b8044453", "57bef4c42459772e8d35a53b", "5a341c4086f77401f2541505", "5448e54d4bdc2dcc718b4568", "5422acb9af1c889c16000029", "5485a8684bdc2da71d8b4567", "543be5cb4bdc2deb348b4568" });
			}
			return false;
		}
		return true;
	}

	private static List<Item> Tree(IEnumerable<Item> source, Item root)
	{
		List<Item> list = source.ToList();
		HashSet<string> ids = new HashSet<string> { root.Id.ToString() };
		bool flag;
		do
		{
			flag = false;
			foreach (Item item in list)
			{
				if (item.ParentId != null && ids.Contains(item.ParentId.ToString()))
				{
					flag |= ids.Add(item.Id.ToString());
				}
			}
		}
		while (flag);
		return new Item[1] { root }.Concat(list.Where((Item i) => i.Id != root.Id && ids.Contains(i.Id.ToString()))).ToList();
	}

	private static List<Item>? FindWeapon(string tpl, TradersTable traders, GlobalTable globals, Dictionary<string, TemplateItem> db)
	{
		List<(bool, List<Item>)> list = new List<(bool, List<Item>)>();
		foreach (Preset p in globals.ItemPresets.Values)
		{
			if (!(p.GetType().GetProperties().FirstOrDefault((PropertyInfo x) => typeof(IEnumerable<Item>).IsAssignableFrom(x.PropertyType))?.GetValue(p) is IEnumerable<Item> source))
			{
				continue;
			}
			List<Item> a = source.ToList();
			Item item = a.FirstOrDefault((Item i) => i.Template.ToString() == tpl && !a.Any((Item j) => j.Id.ToString() == i.ParentId?.ToString()));
			if ((object)item == null)
			{
				continue;
			}
			List<Item> list2 = Tree(a, item);
			if (list2.Count <= 1 || list2.Any((Item i) => !db.ContainsKey(i.Template.ToString())))
			{
				continue;
			}
			bool item2 = p.GetType().GetProperties().Any((PropertyInfo x) =>
			{
				if (x.Name.Contains("Default", StringComparison.OrdinalIgnoreCase))
				{
					object value = x.GetValue(p);
					if (value is bool)
					{
						return (bool)value;
					}
					return false;
				}
				return false;
			});
			list.Add((item2, list2));
		}
		if (list.Count > 0)
		{
			return list.OrderByDescending(((bool Default, List<Item> Tree) x) => x.Default).ThenBy(((bool Default, List<Item> Tree) x) => x.Tree.Count).First()
				.Item2;
		}
		foreach (Trader trader in traders.Values)
		{
			if ((object)trader.Assort == null)
			{
				continue;
			}
			foreach (Item item3 in trader.Assort.Items.Where((Item i) => i.Template.ToString() == tpl && trader.Assort.BarterScheme.ContainsKey(i.Id)))
			{
				List<Item> list3 = Tree(trader.Assort.Items, item3);
				if (list3.Count > 1 && list3.All((Item x) => db.ContainsKey(x.Template.ToString())))
				{
					return list3;
				}
			}
		}
		return null;
	}

	private static void Add(TraderAssort a, List<Item> tree, int price)
	{
		Dictionary<string, MongoId> dictionary = tree.ToDictionary((Item x) => x.Id.ToString(), (Item x) => new MongoId());
		Item item = tree[0];
		MongoId key = dictionary[item.Id.ToString()];
		foreach (Item item3 in tree)
		{
			bool flag = item3.Id == item.Id;
			Item item2 = item3 with
			{
				Id = dictionary[item3.Id.ToString()],
				ParentId = (flag ? "hideout" : dictionary[item3.ParentId.ToString()].ToString()),
				SlotId = (flag ? "hideout" : item3.SlotId)
			};
			if (flag)
			{
				Upd upd = item3.Upd ?? new Upd();
				item2.Upd = upd with
				{
					UnlimitedCount = true,
					StackObjectsCount = 999999.0,
					BuyRestrictionMax = null,
					BuyRestrictionCurrent = null,
					SpawnedInSession = false
				};
			}
			a.Items.Add(item2);
		}
		Dictionary<MongoId, List<List<BarterScheme>>> barterScheme = a.BarterScheme;
		int num = 1;
		List<List<BarterScheme>> list = new List<List<BarterScheme>>(num);
		CollectionsMarshal.SetCount(list, num);
		ref List<BarterScheme> reference = ref CollectionsMarshal.AsSpan(list)[0];
		int num2 = 1;
		List<BarterScheme> list2 = new List<BarterScheme>(num2);
		CollectionsMarshal.SetCount(list2, num2);
		CollectionsMarshal.AsSpan(list2)[0] = new BarterScheme
		{
			Template = "5449016a4bdc2d6f028b456f",
			Count = price
		};
		reference = list2;
		barterScheme[key] = list;
		a.LoyalLevelItems[key] = 1;
	}

	public static void Populate(TradersTable traders, TemplateTable templates, GlobalTable globals, Trader? reference)
	{
		TraderAssort assort = (traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker retail: trader registration did not run before stock population")).Assort;
		if (assort.BarterScheme.Count > 0)
		{
			Console.WriteLine("[Broker] Retail already populated; skipped duplicate population.");
			return;
		}
		Dictionary<string, TemplateItem> db = templates.Items.ToDictionary((KeyValuePair<MongoId, TemplateItem> x) => x.Key.ToString(), (KeyValuePair<MongoId, TemplateItem> x) => x.Value);
		Dictionary<string, double> hp = (from x in templates.Handbook.Items
			group x by x.Id.ToString()).ToDictionary((IGrouping<string, HandbookItem> g) => g.Key, (IGrouping<string, HandbookItem> g) => g.First().Price.GetValueOrDefault());
		HashSet<string> hashSet = new HashSet<string>(KnownArena);
		Dictionary<string, int> refCost = new Dictionary<string, int>();
		if ((object)reference != null)
		{
			TraderAssort ra = reference.Assort;
			foreach (Item item in ra.Items.Where((Item i) => ra.BarterScheme.ContainsKey(i.Id) && IsPart(i.Template.ToString(), db)))
			{
				string text = item.Template.ToString();
				hashSet.Add(text);
				double[] array = (from s in ra.BarterScheme[item.Id]
					where s.Any() && s.All((BarterScheme x) => x.Template.ToString() == "5d235b4d86f7742e017bc88a" || x.Template.ToString() == "5449016a4bdc2d6f028b456f")
					select s.Sum((BarterScheme x) => x.Count.Value * (double)((!(x.Template.ToString() == "5d235b4d86f7742e017bc88a")) ? 1 : 7500)) into x
					where x > 0.0 && double.IsFinite(x)
					select x).ToArray();
				if (array.Length != 0)
				{
					refCost[text] = (int)Math.Min(536870911.0, array.Min());
				}
			}
		}
		Dictionary<string, int> prices = hashSet.Where((string id) => db.TryGetValue(id, out var value3) && value3.Type == "Item" && (object)value3.Properties != null && value3.Properties.QuestItem != true && IsPart(id, db)).ToDictionary((string id) => id, Price);
		string[][] colors = Colors;
		int value;
		string[] array3;
		for (value = 0; value < colors.Length; value++)
		{
			string[] array2 = colors[value].Where(prices.ContainsKey).ToArray();
			if (array2.Length != 0)
			{
				int value2 = array2.Max((string id) => prices[id]);
				array3 = array2;
				foreach (string key in array3)
				{
					prices[key] = value2;
				}
			}
		}
		foreach (KeyValuePair<string, int> item2 in prices.OrderBy((KeyValuePair<string, int> x) => x.Key))
		{
			item2.Deconstruct(out var key2, out value);
			string text2 = key2;
			int price = value;
			value = 1;
			List<Item> list = new List<Item>(value);
			CollectionsMarshal.SetCount(list, value);
			CollectionsMarshal.AsSpan(list)[0] = new Item
			{
				Id = new MongoId(),
				Template = text2
			};
			Add(assort, list, price);
		}
		array3 = Weapons;
		foreach (string text3 in array3)
		{
			if (!db.ContainsKey(text3))
			{
				Console.WriteLine("[Broker] Missing retail weapon template: " + text3);
				continue;
			}
			List<Item> list2 = FindWeapon(text3, traders, globals, db);
			if (list2 == null)
			{
				Console.WriteLine("[Broker] Missing complete preset; retail weapon skipped: " + text3);
				continue;
			}
			int num2 = Math.Max(500000, 2 * Sale.Prices.GetValueOrDefault(text3));
			Add(assort, list2, num2);
			Console.WriteLine($"[Broker] Retail weapon {text3}: {num2} RUB, {list2.Count} items");
		}
		Console.WriteLine($"[Broker] Retail stock: {assort.BarterScheme.Count} offers; {prices.Count} Arena stocks/grips. Missing known parts: {string.Join(",", KnownArena.Where((string id) => !prices.ContainsKey(id)))}");
		int Price(string id)
		{
			double num3 = hp.GetValueOrDefault(id);
			if (num3 <= 0.0 && templates.Prices.TryGetValue(id, out var value3))
			{
				num3 = value3;
			}
			return (int)(Math.Ceiling(Math.Max(5000.0, Math.Max(refCost.GetValueOrDefault(id), Math.Max(2.0 * num3, 2.0 * (double)Sale.Prices.GetValueOrDefault(id)))) / 1000.0) * 1000.0);
		}
	}
}
