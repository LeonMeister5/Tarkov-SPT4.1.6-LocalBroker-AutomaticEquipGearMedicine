using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Locales;

namespace LocalBroker;

public static class RuntimeScan
{
	private sealed record ScanRow(string Id, string Name, string Cn, string Category, string Family, string Parent, double Value, bool? Flea, bool BotBan, bool? Quest, bool? Unsaleable, string Reason, int FixedPrice, bool Eligible);

	private static readonly HashSet<string> KnownPmcDogtags = new HashSet<string>
	{
		"59f32bb586f774757e1e8442", "59f32c3b86f77472a31742f0", "5b9b9020e7ef6f5716480215", "6662e9aca7e0b43baa3d5f74", "6662e9cda7e0b43baa3d5f76", "6662e9f37fa79a6d83730fa0", "6662ea05f6259762c56f3189", "675dc9d37ae1a8792107ca96", "675dcb0545b1a2d108011b2b", "6764202ae307804338014c1a",
		"6764207f2fa5e32733055c4a", "68418091b5b0c9e4c60f0e7a", "684180bc51bf8645f7067bc8", "684180ee9b6d80d840042e8a", "684181208d035f60230f63f9", "68df9908972cf1e1ec07256a", "68df991142e96f583d042b8a", "68df991dbeba86572e097ceb", "68df9927a38a5e37d80df6c9", "68df99975d4e135b130392ca",
		"68df99a614ca2428b2017cd8", "68df99b2f716906506098308", "68df99c05d4e135b130392cc", "68f0f60a121d878a2303eedb", "68f0f63c645c14a02104142a", "68f0f64f183146ea530330aa", "68f0f662859ebec8d501b76a", "68f153aa7da590b6df0515da", "68f15cf222c8979ee308f495", "68f15dbab2b53abd200b9378",
		"68f15e26f1aa7e100a0ca208", "68f15e53103c5d9d4f022c78", "68fb41120760c7891606613c", "68fb412b0760c7891606613e", "68fb4143a854bc7ae80fad3e", "68fb4157b280c103230e3b3c", "6a3548e72a963bcdd8098649", "6a3549435288a3fe6e085224", "6a354a077e4ccdbe95005266", "6a354a30652075cf460944c6",
		"6a354a6240e6797a930312e5", "6a354a6f8d465a55c70065c8", "6a354a7e6632508bd10476d8", "6a354a9a9cd7a91b45027a89", "6a354aa56632508bd10476dc", "6a354abe73339990030ca469", "6aa2d537cfc9b36b300da067", "6aa2d55e0b4e81daf20cd212", "6aa2d585cfc9b36b300da06a", "6aa2d5af0b4e81daf20cd215",
		"6aa2d5d3667ebebca605d8f6", "6aa2d5ee11d6c6361804dd57", "6ab2d6031c7d617b290dd2b0", "6ab2d68819b981e6870f35d3", "6ab60a252bc101093f05029f", "6ab60a57615ae75bdd0e39ce", "6ab60a62d60e0dec3e04ff2c"
	};

	private static readonly HashSet<string> Excluded = new HashSet<string> { "644120aa86ffbe10ee032b6f", "65649eb40bf0ed77b8044453", "5485a8684bdc2da71d8b4567", "543be5cb4bdc2deb348b4568", "677ae5df4be46b83620bf055", "543be5dd4bdc2deb348b4569" };

	private static readonly Dictionary<string, int> HighPlatePrices = new Dictionary<string, int>
	{
		["656fa8d700d62bcd2e024084"] = 100000,
		["656fa99800d62bcd2e024088"] = 175000,
		["64afdcb83efdfea28601d041"] = 100000,
		["656fae5f7c2d57afe200c0d7"] = 125000,
		["656faf0ca0dce000a2020f77"] = 250000,
		["656efaf54772930db4031ff5"] = 35000,
		["656f63c027aed95beb08f62c"] = 85000,
		["654a4a964b446df1ad03f192"] = 75000,
		["65573fa5655447403702a816"] = 45000,
		["64afc71497cf3a403c01ff38"] = 100000,
		["656fa76500d62bcd2e024080"] = 125000,
		["656fafe3498d1b7e3e071da4"] = 225000,
		["657b2797c3dbcb01d60c35ea"] = 50000,
		["657b28d25f444d6dff0c6c77"] = 75000,
		["656f66b5c6baea13cd07e108"] = 85000,
		["656fa61e94b480b8a500c0e8"] = 150000,
		["655746010177119f4a097ff7"] = 50000,
		["656fa53d94b480b8a500c0e4"] = 75000
	};

	private static readonly HashSet<string> Textbooks = new HashSet<string> { "6389c92d52123d5dd17f8876", "6389c85357baa773a825b356", "6389c8fb46b54c634724d847" };

	private const string Alpine = "693be003582cc8870b090b41";

	private static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static bool IsPmcDogtag(string id, string name, string raw, string cn)
	{
		if (!KnownPmcDogtags.Contains(id) && !Regex.IsMatch(name.Trim(), "^(?:(?:Double|Marked) )?Dogtag (?:BEAR|USEC)$", RegexOptions.IgnoreCase) && !Regex.IsMatch(raw, "(?:^|[ _-])dogtag[ _-]+(?:bear|usec)(?:$|[ _-])", RegexOptions.IgnoreCase))
		{
			return Regex.IsMatch(cn.Trim(), "^(?:带有标记的\\s*)?(?:BEAR|USEC)\\s*(?:两片式)?狗牌$", RegexOptions.IgnoreCase);
		}
		return true;
	}

	private static string FileAt(string folder, string name)
	{
		return System.IO.Path.Combine(folder, name);
	}

	public static bool IsChinese(string? lang)
	{
		if (lang != null)
		{
			if (!lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) && !lang.Equals("ch", StringComparison.OrdinalIgnoreCase))
			{
				return lang.Equals("cn", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}

	public static void AfterLocale(string? __0, Dictionary<string, string> __result)
	{
		if (__result != null)
		{
			bool flag = IsChinese(__0) || (string.IsNullOrEmpty(__0) && __result.Values.Take(500).Any((string v) => v != null && Regex.IsMatch(v, "[\\u4e00-\\u9fff]")));
			string text = (__result["66bb000000000000000000b1"] = (flag ? "黑市经纪人" : "Broker"));
			string text3 = text;
			text = (__result["66bb000000000000000000b1 Name"] = text3);
			string text5 = text;
			text = (__result["66bb000000000000000000b1 Nickname"] = text5);
			string value = text;
			__result["66bb000000000000000000b1 FullName"] = (flag ? "黑市经纪人" : "Black Market Broker");
			__result["66bb000000000000000000b1 FirstName"] = value;
			__result["66bb000000000000000000b1 Location"] = (flag ? "塔科夫" : "Tarkov");
			__result["66bb000000000000000000b1 Description"] = (flag ? "稀缺物资转让。" : "Rare goods broker.");
		}
	}

	private static HashSet<string> Parents(string id, Dictionary<string, TemplateItem> db)
	{
		HashSet<string> hashSet = new HashSet<string>();
		TemplateItem value;
		while (hashSet.Add(id) && db.TryGetValue(id, out value))
		{
			id = value.Parent.ToString();
		}
		return hashSet;
	}

	private static void FindMaterials(JsonElement e, HashSet<string> mats)
	{
		if (e.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item in e.EnumerateArray())
			{
				FindMaterials(item, mats);
			}
			return;
		}
		if (e.ValueKind != JsonValueKind.Object)
		{
			return;
		}
		JsonProperty jsonProperty = e.EnumerateObject().FirstOrDefault((JsonProperty p) => p.Name.Equals("type", StringComparison.OrdinalIgnoreCase));
		bool flag = jsonProperty.Value.ValueKind == JsonValueKind.String;
		if (flag)
		{
			string text = jsonProperty.Value.GetString()?.ToLowerInvariant();
			flag = ((text == "item" || text == "tool") ? true : false);
		}
		if (flag)
		{
			foreach (JsonProperty item2 in e.EnumerateObject())
			{
				if ((item2.Name.Equals("templateId", StringComparison.OrdinalIgnoreCase) || item2.Name.Equals("tpl", StringComparison.OrdinalIgnoreCase) || item2.Name.Equals("template", StringComparison.OrdinalIgnoreCase)) && item2.Value.ValueKind == JsonValueKind.String)
				{
					string text2 = item2.Value.GetString();
					if (Regex.IsMatch(text2, "^[0-9a-f]{24}$"))
					{
						mats.Add(text2);
					}
				}
			}
		}
		foreach (JsonProperty item3 in e.EnumerateObject())
		{
			FindMaterials(item3.Value, mats);
		}
	}

	private static string? Category(string id, HashSet<string> a, string text, HashSet<string> mats, double val)
	{
		if (a.Overlaps(Excluded) || Regex.IsMatch(text, "armorplate|armor_plate|soft_armor|soft armor insert|防弹插板|软甲插板"))
		{
			return null;
		}
		if (Textbooks.Contains(id))
		{
			return "textbook";
		}
		if (a.Contains("5448e53e4bdc2d60728b4567"))
		{
			return "backpack";
		}
		if (a.Contains("5448e54d4bdc2dcc718b4568"))
		{
			return "armor";
		}
		if (a.Contains("5448e5284bdc2dcb718b4567"))
		{
			return "rig";
		}
		if (a.Contains("5a341c4086f77401f2541505"))
		{
			return "headwear";
		}
		if (a.Contains("5a341c4686f77469e155819e") || a.Contains("5448e5724bdc2ddf718b4568") || a.Contains("5645bcb74bdc2ded0b8b4578") || a.Contains("57bef4c42459772e8d35a53b"))
		{
			return "protective equipment";
		}
		if (a.Contains("5422acb9af1c889c16000029"))
		{
			return "weapon";
		}
		if (Regex.IsMatch(text, "poster|海报|плакат"))
		{
			return "poster";
		}
		if (mats.Contains(id) && val >= 40000.0 && (a.Contains("5448eb774bdc2d0a728b4567") || a.Contains("5448ecbe4bdc2d60728b4568") || a.Contains("57864bb7245977548b3b66c2")))
		{
			return "material";
		}
		return null;
	}

	private static string Family(string id, string parent, string name)
	{
		if (id == "693be003582cc8870b090b41" || id == "68a9b3ca0a9c4f9398032c46" || name.StartsWith("Galvion Caiman Hybrid helmet (", StringComparison.OrdinalIgnoreCase))
		{
			return "caiman-explicit";
		}
		string input = name.Trim().ToLowerInvariant();
		input = Regex.Replace(input, "\\s*\\((?:multi\\s*cam(?:\\s+(?:alpine|black|tropic|arid))?|black|grey|gray|white|green|olive(?: drab)?|tan|coyote(?: brown)?|khaki|sand|desert|woodland|ranger green|flat dark earth|fde|od green|emr(?: arctic)?(?: cover)?|digital flora|flora|aor[12]|atacs(?: fg| au)?|a-tacs(?: fg| au)?|m81|ucp|moss|wolf grey|hellhound grey|mutualist|highlander|snow|arctic|navy|blue|red|brown|urban|partizan|spectre|surpat|realtree|flecktarn)\\)\\s*$", "", RegexOptions.IgnoreCase);
		return parent + "|" + Regex.Replace(input, "\\s+", " ").Trim();
	}

	private static int Price(string k, double v)
	{
		if (k == "textbook")
		{
			return 1000000;
		}
		if (k == "poster")
		{
			return 250000;
		}
		if (v >= 2000000.0)
		{
			return 5000000;
		}
		if (v >= 1000000.0)
		{
			return 2500000;
		}
		if (v >= 500000.0)
		{
			return 1500000;
		}
		if (v >= 300000.0)
		{
			return 1000000;
		}
		if (v >= 150000.0)
		{
			return 500000;
		}
		if (v >= 75000.0)
		{
			return 250000;
		}
		if (v >= 40000.0)
		{
			return 100000;
		}
		if (v >= 20000.0)
		{
			return 50000;
		}
		if (v >= 10000.0)
		{
			return 25000;
		}
		if (v >= 4000.0)
		{
			return 10000;
		}
		if (v >= 1000.0)
		{
			return 5000;
		}
		return 1000;
	}

	public static void Run(string folder, TemplateTable templates, RagfairConfig ragfair, LocaleService locale, LocaleTable localeTable, HideoutTable hideout, Dictionary<string, int> original)
	{
		Dictionary<string, TemplateItem> dictionary = templates.Items.ToDictionary((KeyValuePair<MongoId, TemplateItem> k) => k.Key.ToString(), (KeyValuePair<MongoId, TemplateItem> k) => k.Value);
		Dictionary<string, double> dictionary2 = (from x in templates.Handbook.Items
			group x by x.Id.ToString()).ToDictionary((IGrouping<string, HandbookItem> g) => g.Key, (IGrouping<string, HandbookItem> g) => g.First().Price.GetValueOrDefault());
		Dictionary<string, string> localeDb = locale.GetLocaleDb("en");
		Dictionary<string, string> localeDb2 = locale.GetLocaleDb(localeTable.Global.Keys.FirstOrDefault(IsChinese) ?? "en");
		HashSet<string> hashSet = new HashSet<string>();
		if (File.Exists(FileAt(folder, "materials.json")))
		{
			hashSet.UnionWith(JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(FileAt(folder, "materials.json"))) ?? new HashSet<string>());
		}
		try
		{
			FindMaterials(JsonSerializer.SerializeToElement(hideout.Areas), hashSet);
			FindMaterials(JsonSerializer.SerializeToElement(hideout.Production), hashSet);
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Runtime hideout serialization incomplete, using static material list: " + ex.Message);
		}
		RagfairBlacklist blacklist = ragfair.Dynamic.Blacklist;
		HashSet<string> hashSet2 = blacklist.Custom?.Select((MongoId x) => x.ToString()).ToHashSet() ?? new HashSet<string>();
		HashSet<string> other = blacklist.CustomItemCategoryList?.Select((MongoId x) => x.ToString()).ToHashSet() ?? new HashSet<string>();
		Dictionary<string, int> dictionary3 = new Dictionary<string, int>();
		if (File.Exists(FileAt(folder, "manual-prices.json")))
		{
			dictionary3 = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(FileAt(folder, "manual-prices.json"))) ?? new Dictionary<string, int>();
		}
		List<ScanRow> list = new List<ScanRow>();
		List<string> list2 = new List<string>();
		HashSet<string> hashSet3 = new HashSet<string> { "66aa00000000000000000001", "66aa00000000000000000002", "5449016a4bdc2d6f028b456f", "5696686a4bdc2da3298b456a", "569668774bdc2da2298b4568" };
		BrokerRareBuyback.Merge(dictionary3, templates);
		Sale.Prices.Clear();
		Sale.DogtagTemplates.Clear();
		foreach (string key2 in original.Keys)
		{
			if (!dictionary.ContainsKey(key2))
			{
				list2.Add(key2);
			}
		}
		string key;
		TemplateItem value;
		foreach (KeyValuePair<string, TemplateItem> item2 in dictionary)
		{
			item2.Deconstruct(out key, out value);
			string text = key;
			TemplateItem templateItem = value;
			TemplateItemProperties properties = templateItem.Properties;
			if (templateItem.Type != "Item" || (object)properties == null)
			{
				continue;
			}
			HashSet<string> hashSet4 = Parents(text, dictionary);
			string text2 = localeDb.GetValueOrDefault(text + " Name") ?? properties.Name ?? templateItem.Name ?? text;
			string text3 = localeDb2.GetValueOrDefault(text + " Name") ?? text2;
			string text4 = (text2 + " " + text3 + " " + templateItem.Name + " " + properties.Name).ToLowerInvariant();
			double num = dictionary2.GetValueOrDefault(text);
			if (num <= 0.0 && templates.Prices.TryGetValue(text, out var value2))
			{
				num = value2;
			}
			string category = Category(text, hashSet4, text4, hashSet, num) ?? (hashSet.Contains(text) ? "hideout material" : "other");
			bool flag = hashSet3.Contains(text) || hashSet4.Overlaps(Excluded) || Regex.IsMatch(text4, "armorplate|armor_plate|soft_armor|soft armor insert|防弹插板|软甲插板");
			bool flag2 = text == "693be003582cc8870b090b41" || (text2.Contains("Haley Strategic D3CRX", StringComparison.OrdinalIgnoreCase) && text2.Contains("(MultiCam)", StringComparison.OrdinalIgnoreCase));
			bool flag3 = properties.CanSellOnRagfair == false;
			bool flag4 = hashSet2.Contains(text) || (blacklist.EnableCustomItemCategoryList && hashSet4.Overlaps(other));
			string reason = "flea allowed or unknown";
			int fixedPrice = 0;
			bool eligible = false;
			int value4;
			int value5;
			if (((templateItem.Parent.ToString() == "644120aa86ffbe10ee032b6f") & flag3) && properties.QuestItem != true && properties.IsUnsaleable != true && HighPlatePrices.TryGetValue(text, out var value3))
			{
				category = "hard plate";
				fixedPrice = value3;
				eligible = true;
				reason = "high tier banned hard plate";
			}
			else if (!flag && properties.QuestItem != true && properties.IsUnsaleable != true && IsPmcDogtag(text, text2, templateItem.Name + " " + properties.Name, text3))
			{
				category = "PMC dogtag";
				fixedPrice = 1000;
				eligible = true;
				reason = "PMC dogtag: per level";
				Sale.DogtagTemplates.Add(text);
			}
			else if (text == "67446fdd752be02c220f27b3" && properties.QuestItem != true && properties.IsUnsaleable != true && properties.Unlootable != true && dictionary3.TryGetValue(text, out var rocketPrice) && rocketPrice > 0)
			{
				fixedPrice = rocketPrice;
				eligible = true;
				reason = "explicit rocket buyback";
			}
			else if (flag)
			{
				reason = "excluded ammo/plate/currency";
			}
			else if (original.TryGetValue(text, out value4) && value4 > 0)
			{
				fixedPrice = value4;
				eligible = true;
				reason = "original recipe";
			}
			else if (dictionary3.TryGetValue(text, out value5) && value5 > 0)
			{
				fixedPrice = value5;
				eligible = true;
				reason = "manual override";
			}
			else if (properties.QuestItem == true || (properties.Unlootable == true && !hashSet4.Contains("5447e1d04bdc2dff2f8b4567") && !hashSet4.Contains("5b3f15d486f77432d0509248")))
			{
				reason = "quest or unlootable";
			}
			else if (properties.IsUnsaleable == true)
			{
				reason = "review: cannot sell to traders";
			}
			else if (flag2 | flag3)
			{
				if (num > 0.0 && double.IsFinite(num))
				{
					eligible = true;
					reason = (flag2 ? "player reported restriction" : "runtime flea ban");
				}
				else
				{
					reason = "review: banned but no valid handbook/market price";
				}
			}
			else if (flag4)
			{
				reason = "review: dynamic blacklist only";
			}
			string parent = templateItem.Parent.ToString();
			list.Add(new ScanRow(text, text2, text3, category, Family(text, parent, text2), parent, num, properties.CanSellOnRagfair, flag4, properties.QuestItem, properties.IsUnsaleable, reason, fixedPrice, eligible));
		}
		int valueOrDefault = original.GetValueOrDefault("68a9b3ca0a9c4f9398032c46");
		Dictionary<string, int> dictionary4 = new Dictionary<string, int>();
		List<object> list3 = new List<object>();
		foreach (IGrouping<string, ScanRow> item3 in from r in list
			where r.Eligible
			group r by r.Family)
		{
			int[] array = (from r in item3
				where r.FixedPrice > 0
				select r.FixedPrice).ToArray();
			if (item3.Key == "caiman-explicit" && valueOrDefault > 0)
			{
				dictionary4[item3.Key] = valueOrDefault;
			}
			else if (array.Length != 0)
			{
				dictionary4[item3.Key] = (from x in array
					group x by x into x
					orderby x.Count() descending, x.Key
					select x).First().Key;
				if (array.Distinct().Count() > 1)
				{
					list3.Add(new
					{
						family = item3.Key,
						chosen = dictionary4[item3.Key],
						existing = (from r in item3
							where r.FixedPrice > 0
							select new { r.Id, r.Name, r.FixedPrice }).ToArray()
					});
				}
			}
			else
			{
				ScanRow[] array2 = (from r in item3
					orderby r.Value, r.Id
					select r).ToArray();
				ScanRow scanRow = array2[(array2.Length - 1) / 2];
				dictionary4[item3.Key] = Price(scanRow.Category, scanRow.Value);
			}
		}
		List<object> list4 = new List<object>();
		List<object> list5 = new List<object>();
		List<object> list6 = new List<object>();
		foreach (ScanRow item4 in from r in list
			orderby r.Name, r.Id
			select r)
		{
			int num2 = (item4.Eligible ? ((item4.FixedPrice > 0) ? item4.FixedPrice : dictionary4[item4.Family]) : 0);
			if (num2 > 0)
			{
				Sale.Prices[item4.Id] = num2;
			}
			var item = new
			{
				id = item4.Id,
				name = item4.Name,
				cn = item4.Cn,
				category = item4.Category,
				handbook = item4.Value,
				flea = item4.Flea,
				dynamicBlacklist = item4.BotBan,
				quest = item4.Quest,
				unsaleable = item4.Unsaleable,
				price = num2,
				reason = item4.Reason,
				parent = item4.Parent,
				family = item4.Family
			};
			list4.Add(item);
			if (num2 > 0)
			{
				list5.Add(item);
			}
			else if (item4.Reason.StartsWith("review:"))
			{
				list6.Add(item);
			}
		}
		HashSet<string> other2 = new HashSet<string> { "65649eb40bf0ed77b8044453", "644120aa86ffbe10ee032b6f", "57bef4c42459772e8d35a53b", "55802f3e4bdc2de7118b4584", "5448bc234bdc2d3c308b4569" };
		Sale.ComponentOnly.Clear();
		foreach (KeyValuePair<string, TemplateItem> item5 in dictionary)
		{
			item5.Deconstruct(out key, out value);
			string text5 = key;
			TemplateItem templateItem2 = value;
			if (!(templateItem2.Type != "Item") && (object)templateItem2.Properties != null && !Sale.Prices.ContainsKey(text5) && templateItem2.Properties.QuestItem != true && templateItem2.Properties.IsUnsaleable != true && Parents(text5, dictionary).Overlaps(other2))
			{
				Sale.ComponentOnly.Add(text5);
			}
		}
		File.WriteAllText(FileAt(folder, "runtime-component-only.json"), JsonSerializer.Serialize(Sale.ComponentOnly.OrderBy((string x) => x), Pretty));
		Console.WriteLine($"[Broker] Component compatibility: {Sale.ComponentOnly.Count} supporting templates; standalone sales rejected.");
		File.WriteAllText(FileAt(folder, "runtime-all-items.json"), JsonSerializer.Serialize(list4, Pretty));
		File.WriteAllText(FileAt(folder, "runtime-accepted.json"), JsonSerializer.Serialize(list5, Pretty));
		File.WriteAllText(FileAt(folder, "runtime-review.json"), JsonSerializer.Serialize(list6, Pretty));
		File.WriteAllText(FileAt(folder, "runtime-family-conflicts.json"), JsonSerializer.Serialize(list3, Pretty));
		File.WriteAllText(FileAt(folder, "runtime-missing-original.json"), JsonSerializer.Serialize(list2, Pretty));
		File.WriteAllText(FileAt(folder, "runtime-prices.json"), JsonSerializer.Serialize(Sale.Prices, Pretty));
		Console.WriteLine($"[Broker] Dogtags: {Sale.DogtagTemplates.Count} templates; {1000} RUB/level; missing level = 1");
		Console.WriteLine($"[Broker] Runtime scan: {dictionary.Count} templates; {Sale.Prices.Count} accepted; {list6.Count} review; {list2.Count} missing original; Alpine: {Sale.Prices.GetValueOrDefault("693be003582cc8870b090b41")}; materials: {hashSet.Count}");
	}
}
