using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

internal static class BrokerKits
{
	private sealed record Kit(string Tpl, string Offer, string Marker, string Name, string Short, string Cn, string CnShort, string Description, string CnDescription, string Base, int Price, int Level, string Preset);

	private sealed record Attachment(string Tpl, string Slot, int ArmorClass);

	private sealed record EquipmentEntry(string Tpl, int Count, Attachment[] Attachments, bool IncludeSoftArmor);

	private static Kit[] Kits = Array.Empty<Kit>();

	private const string Broker = "66bb000000000000000000b1";

	private const string SoftClass = "65649eb40bf0ed77b8044453";

	private static readonly Dictionary<string, List<AlphaPreset.Part[]>> Rewards = new Dictionary<string, List<AlphaPreset.Part[]>>();

	private static TemplateTable? Db;

	private static bool registered;

	private static bool installed;

	private static T Load<T>(string name) where T : class
	{
		return JsonSerializer.Deserialize<T>(File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BrokerKits).Assembly.Location), name)), new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		}) ?? throw new InvalidOperationException("Missing kit config: " + name);
	}

	public static void Register(TemplateTable templates, CustomItemService customItems)
	{
		if (registered)
		{
			return;
		}
		try
		{
			Kits = Load<Kit[]>("kits.json");
			string handbookParentId = ((object)templates.Handbook.Items.First((HandbookItem i) => i.Id == (MongoId)"60098ad7c2240c0fe85c570a").ParentId).ToString();
			Kit[] kits = Kits;
			foreach (Kit kit in kits)
			{
				TemplateItem templateItem = templates.Items[kit.Base];
				MongoId mongoId = kit.Tpl;
				if (templates.Items.ContainsKey(mongoId))
				{
					throw new InvalidOperationException("Kit template collision " + kit.Tpl);
				}
				LocaleDetails value = new LocaleDetails
				{
					Name = kit.Name,
					ShortName = kit.Short,
					Description = kit.Description
				};
				LocaleDetails value2 = new LocaleDetails
				{
					Name = kit.Cn,
					ShortName = kit.CnShort,
					Description = kit.CnDescription
				};
				CreateItemResult createItemResult = customItems.CreateItemFromClone(new NewItemFromCloneDetails
				{
					ItemTplToClone = kit.Base,
					ParentId = templateItem.Parent,
					NewId = mongoId,
					NewItemName = kit.Marker,
					HandbookParentId = handbookParentId,
					HandbookPriceRoubles = kit.Price,
					AddToHandbook = true,
					AddToFleaPriceDb = false,
					AddToWeaponShelf = false,
					Locales = new Dictionary<string, LocaleDetails>
					{
						["en"] = value,
						["ch"] = value2,
						["zh-cn"] = value2,
						["zh"] = value2
					}
				});
				if (!createItemResult.Success)
				{
					throw new InvalidOperationException(kit.Name + " clone failed: " + string.Join("; ", createItemResult.Errors));
				}
				TemplateItemProperties? properties = templates.Items[mongoId].Properties;
				properties.CanSellOnRagfair = false;
				properties.CanRequireOnRagfair = false;
				properties.IsUnsaleable = true;
				properties.IsUnbuyable = false;
				properties.ExaminedByDefault = true;
				properties.StackMaxSize = 1;
				properties.QuestItem = false;
				properties.Name = kit.Name;
				properties.ShortName = kit.Short;
				properties.Description = kit.Description;
			}
			registered = true;
			Console.WriteLine("[Broker] Configured kit templates registered at preload.");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] ALPHA preload failed: " + ex);
		}
	}

	private static object? Read(object? obj, string name)
	{
		if (obj == null)
		{
			return null;
		}
		BindingFlags bindingAttr = BindingFlags.IgnoreCase | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		object obj2 = obj.GetType().GetProperty(name, bindingAttr)?.GetValue(obj);
		if (obj2 == null)
		{
			FieldInfo field = obj.GetType().GetField(name, bindingAttr);
			if ((object)field == null)
			{
				return null;
			}
			obj2 = field.GetValue(obj);
		}
		return obj2;
	}

	private static IEnumerable<object> Seq(object? obj)
	{
		if (!(obj is IEnumerable source) || obj is string)
		{
			return Enumerable.Empty<object>();
		}
		return source.Cast<object>();
	}

	private static double Num(object? obj)
	{
		try
		{
			return (obj == null) ? 0.0 : Convert.ToDouble(obj, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0.0;
		}
	}

	private static string SlotName(object slot)
	{
		return (Read(slot, "Name") ?? Read(slot, "_name"))?.ToString() ?? "";
	}

	private static string[] Allowed(object slot)
	{
		return (from x in Seq(Read(Read(slot, "Properties") ?? Read(slot, "_props"), "Filters")).SelectMany((object f) => Seq(Read(f, "Filter")))
			select x.ToString() into x
			where !string.IsNullOrWhiteSpace(x)
			select x).Distinct().ToArray();
	}

	private static object Props(TemplateTable db, string tpl)
	{
		if (!db.Items.TryGetValue(tpl, out TemplateItem value) || !(value.Properties != null))
		{
			throw new InvalidOperationException("Missing template " + tpl);
		}
		return value.Properties;
	}

	private static bool IsClass(TemplateTable db, string tpl, string parent)
	{
		if (db.Items.TryGetValue(tpl, out TemplateItem value))
		{
			return ((object)value.Parent).ToString() == parent;
		}
		return false;
	}

	private static AlphaPreset.Part[] EquipmentTree(TemplateTable db, EquipmentEntry entry)
	{
		List<AlphaPreset.Part> list = new List<AlphaPreset.Part>
		{
			new AlphaPreset.Part(entry.Tpl, -1, "")
		};
		object[] array = Seq(Read(Props(db, entry.Tpl), "Slots")).ToArray();
		HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		Attachment[] attachments = entry.Attachments;
		foreach (Attachment attachment in attachments)
		{
			object[] array2 = array.Where((object slot) => (attachment.Slot == "auto" || SlotName(slot).Equals(attachment.Slot, StringComparison.OrdinalIgnoreCase)) && Allowed(slot).Contains(attachment.Tpl) && !used.Contains(SlotName(slot))).ToArray();
			if (array2.Length != 1)
			{
				throw new InvalidOperationException($"Incompatible or ambiguous equipment slot: {entry.Tpl} / {attachment.Tpl} / {attachment.Slot}");
			}
			string text = SlotName(array2[0]);
			object obj = Props(db, attachment.Tpl);
			if (attachment.ArmorClass > 0 && Num(Read(obj, "ArmorClass")) != (double)attachment.ArmorClass)
			{
				throw new InvalidOperationException($"Unexpected armor class: {attachment.Tpl}, requested {attachment.ArmorClass}, actual {Read(obj, "ArmorClass")}");
			}
			list.Add(new AlphaPreset.Part(attachment.Tpl, 0, text));
			used.Add(text);
			Console.WriteLine($"[Broker] Equipment slot {text}: {attachment.Tpl} class {attachment.ArmorClass}");
		}
		if (entry.IncludeSoftArmor)
		{
			object[] array3 = array;
			bool flag = default;
			foreach (object obj2 in array3)
			{
				string text2 = SlotName(obj2);
				if (used.Contains(text2))
				{
					continue;
				}
				string[] array4 = (from t in Allowed(obj2)
					where IsClass(db, t, "65649eb40bf0ed77b8044453")
					select t).ToArray();
				if (array4.Length == 1)
				{
					list.Add(new AlphaPreset.Part(array4[0], 0, text2));
					used.Add(text2);
					continue;
				}
				object obj3 = Read(obj2, "Required");
				int num;
				if (obj3 is bool)
				{
					flag = (bool)obj3;
					num = 1;
				}
				else
				{
					num = 0;
				}
				if (((uint)num & (flag ? 1u : 0u)) != 0)
				{
					throw new InvalidOperationException("Required equipment slot not configured: " + entry.Tpl + " / " + text2);
				}
			}
		}
		return list.ToArray();
	}

	private static AlphaPreset.Part[] Single(string tpl)
	{
		return new AlphaPreset.Part[1]
		{
			new AlphaPreset.Part(tpl, -1, "")
		};
	}

	private static void SetUpdComponent(Upd upd, string component, params (string Name, object Value)[] fields)
	{
		PropertyInfo propertyInfo = typeof(Upd).GetProperty(component) ?? throw new InvalidOperationException("Missing Upd component " + component);
		Type type = Nullable.GetUnderlyingType(propertyInfo.PropertyType) ?? propertyInfo.PropertyType;
		object obj = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Cannot create Upd component " + component);
		for (int i = 0; i < fields.Length; i++)
		{
			(string, object) tuple = fields[i];
			PropertyInfo propertyInfo2 = type.GetProperty(tuple.Item1) ?? throw new InvalidOperationException("Missing Upd field " + tuple.Item1);
			Type type2 = Nullable.GetUnderlyingType(propertyInfo2.PropertyType) ?? propertyInfo2.PropertyType;
			object value;
			if (type2.IsInstanceOfType(tuple.Item2))
			{
				value = tuple.Item2;
			}
			else
			{
				value = (type2.IsEnum ? Enum.Parse(type2, tuple.Item2.ToString(), ignoreCase: true) : Convert.ChangeType(tuple.Item2, type2, CultureInfo.InvariantCulture));
			}
			propertyInfo2.SetValue(obj, value);
		}
		propertyInfo.SetValue(upd, obj);
	}

	private static void SetWeaponMode(Upd upd, object props, bool doubleShot)
	{
		string[] array = (from x in Seq(Read(props, "WeapFireType"))
			select x.ToString() ?? "").ToArray();
		string[] array2 = array.Where((string m) => doubleShot ? m.StartsWith("double", StringComparison.OrdinalIgnoreCase) : m.Equals("fullauto", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
		if (array2.Length != 1)
		{
			throw new InvalidOperationException("Cannot select requested ALPHA fire mode: " + string.Join(",", array));
		}
		SetUpdComponent(upd, "FireMode", ("FireMode", array2[0]));
	}

	private static List<Item> Build(AlphaPreset.Part[] parts, TemplateTable db)
	{
		MongoId[] array = new MongoId[parts.Length];
		List<Item> list = new List<Item>();
		int num = 0;
		while (num < parts.Length)
		{
			AlphaPreset.Part part = parts[num];
			object obj = Props(db, part.Tpl);
			array[num] = new MongoId();
			bool flag;
			if (num != 0)
			{
				if (part.Parent < 0)
				{
					goto IL_03ee;
				}
				flag = part.Parent >= num;
			}
			else
			{
				flag = part.Parent != -1;
			}
			if (!flag)
			{
				Upd upd = new Upd
				{
					StackObjectsCount = 1.0,
					SpawnedInSession = false
				};
				double num2 = Num(Read(obj, "MaxDurability"));
				if (num2 <= 0.0)
				{
					num2 = Num(Read(obj, "Durability"));
				}
				if (num2 > 0.0)
				{
					upd.Repairable = new UpdRepairable
					{
						Durability = (int)num2,
						MaxDurability = (int)num2
					};
				}
				double num3 = Num(Read(obj, "MaxHpResource"));
				if (num3 > 0.0)
				{
					upd.MedKit = new UpdMedKit
					{
						HpResource = (int)num3
					};
				}
				if (part.FullAuto)
				{
					SetWeaponMode(upd, obj, doubleShot: false);
				}
				if (part.LaserMode.HasValue)
				{
					SetUpdComponent(upd, "Light", ("IsActive", true), ("SelectedMode", part.LaserMode.Value));
				}
				if (part.Folded.HasValue)
				{
					SetUpdComponent(upd, "Foldable", ("Folded", part.Folded.Value));
				}
				if (part.Sight)
				{
					try
					{
						PropertyInfo propertyInfo = typeof(Upd).GetProperty("Sight") ?? throw new InvalidOperationException("Sight unavailable");
						object obj2 = Activator.CreateInstance(Nullable.GetUnderlyingType(propertyInfo.PropertyType) ?? propertyInfo.PropertyType) ?? throw new InvalidOperationException("Sight unavailable");
						string[] array2 = new string[2] { "ScopesCurrentCalibPointIndexes", "ScopesSelectedModes" };
						foreach (string text in array2)
						{
							PropertyInfo? propertyInfo2 = obj2.GetType().GetProperty(text) ?? throw new InvalidOperationException("Missing " + text);
							object value = (propertyInfo2.PropertyType.IsAssignableFrom(typeof(int[])) ? ((object)new int[1]) : ((object)new List<int> { 0 }));
							propertyInfo2.SetValue(obj2, value);
						}
						array2 = new string[2] { "SelectedScope", "ScopeZoomValue" };
						foreach (string text2 in array2)
						{
							PropertyInfo propertyInfo3 = obj2.GetType().GetProperty(text2) ?? throw new InvalidOperationException("Missing " + text2);
							propertyInfo3.SetValue(obj2, Convert.ChangeType(0, Nullable.GetUnderlyingType(propertyInfo3.PropertyType) ?? propertyInfo3.PropertyType, CultureInfo.InvariantCulture));
						}
						propertyInfo.SetValue(upd, obj2);
					}
					catch (Exception ex)
					{
						Console.WriteLine("[Broker] ALPHA sight state not applied: " + ex.Message);
					}
				}
				Item item = new Item
				{
					Id = array[num],
					Template = part.Tpl,
					Upd = upd
				};
				if (num > 0)
				{
					item.ParentId = ((object)array[part.Parent]).ToString();
					item.SlotId = part.Slot;
				}
				list.Add(item);
				num++;
				continue;
			}
			goto IL_03ee;
			IL_03ee:
			throw new InvalidOperationException("Invalid kit parent index");
		}
		return list;
	}

	public static void Apply(TradersTable traders, TemplateTable templates, InventoryConfig inventoryConfig)
	{
		if (installed)
		{
			return;
		}
		try
		{
			if (!registered)
			{
				throw new InvalidOperationException("Kit templates were not registered");
			}
			Dictionary<string, AlphaPreset.Part[][]> dictionary = Load<Dictionary<string, AlphaPreset.Part[][]>>("weapon-presets.json");
			List<AlphaPreset.Part[]> list = Load<EquipmentEntry[]>("alpha-equipment.json").SelectMany((EquipmentEntry e) => Enumerable.Repeat(EquipmentTree(templates, e), e.Count)).ToList();
			Dictionary<string, List<AlphaPreset.Part[]>> dictionary2 = new Dictionary<string, List<AlphaPreset.Part[]>>();
			Kit[] kits = Kits;
			foreach (Kit kit in kits)
			{
				List<AlphaPreset.Part[]> list2 = ((kit.Preset == "EQUIPMENT") ? list : dictionary[kit.Preset].ToList());
				foreach (AlphaPreset.Part[] item in list2)
				{
					Build(item, templates);
				}
				dictionary2.Add(kit.Marker, list2);
			}
			TraderAssort assort = (traders.GetTrader("66bb000000000000000000b1") ?? throw new InvalidOperationException("Broker missing")).Assort;
			kits = Kits;
			foreach (Kit k in kits)
			{
				if (inventoryConfig.RandomLootContainers.ContainsKey(k.Tpl) || assort.Items.Any((Item i) => i.Id == (MongoId)k.Offer) || assort.BarterScheme.ContainsKey(k.Offer) || assort.LoyalLevelItems.ContainsKey(k.Offer))
				{
					throw new InvalidOperationException("ALPHA offer collision");
				}
			}
			MethodInfo methodInfo = AccessTools.Method(typeof(LootGenerator), "GetRandomLootContainerLoot", new Type[1] { typeof(RewardDetails) }) ?? throw new InvalidOperationException("Loot generator signature mismatch");
			if (methodInfo.ReturnType != typeof(List<List<Item>>))
			{
				throw new InvalidOperationException("Loot return type mismatch");
			}
			Db = templates;
			foreach (KeyValuePair<string, List<AlphaPreset.Part[]>> item2 in dictionary2)
			{
				Rewards.Add(item2.Key, item2.Value);
			}
			new Harmony("local.blackmarket.broker.alpha.kits").Patch(methodInfo, new HarmonyMethod(typeof(BrokerKits), "FixedLoot"));
			kits = Kits;
			foreach (Kit kit2 in kits)
			{
				MongoId mongoId = kit2.Tpl;
				MongoId mongoId2 = kit2.Offer;
				List<AlphaPreset.Part[]> list3 = Rewards[kit2.Marker];
				inventoryConfig.RandomLootContainers.Add(mongoId, new RewardDetails
				{
					Type = kit2.Marker,
					RewardCount = list3.Count,
					FoundInRaid = false,
					RewardTplPool = new Dictionary<MongoId, double> { [list3[0][0].Tpl] = 1.0 }
				});
				assort.Items.Add(new Item
				{
					Id = mongoId2,
					Template = mongoId,
					ParentId = "hideout",
					SlotId = "hideout",
					Upd = new Upd
					{
						StackObjectsCount = 99999.0,
						UnlimitedCount = true
					}
				});
				assort.BarterScheme.Add(mongoId2, new List<List<BarterScheme>>
				{
					new List<BarterScheme>
					{
						new BarterScheme
						{
							Template = "5449016a4bdc2d6f028b456f",
							Count = kit2.Price
						}
					}
				});
				assort.LoyalLevelItems.Add(mongoId2, kit2.Level);
			}
			installed = true;
			Console.WriteLine("[Broker] Configured ALPHA/BETA kits registered.");
		}
		catch (Exception ex)
		{
			Console.WriteLine("[Broker] Configured kits NOT enabled: " + ex);
		}
	}

	public static void OrderOffers(TradersTable traders)
	{
		TraderAssort traderAssort = traders.GetTrader("66bb000000000000000000b1")?.Assort;
		if (traderAssort == null)
		{
			return;
		}
		HashSet<string> kitIds = Kits.Select((Kit k) => k.Offer).ToHashSet();
		HashSet<string> ammoIds = (from r in Load<List<BrokerBarters.Recipe>>("barters.json")
			where r.Level == 1 || r.Level == 2
			select r.Id).ToHashSet();
		List<Item> list = (from i in traderAssort.Items
			orderby (!kitIds.Contains(i.Id.ToString())) ? ((!ammoIds.Contains(i.Id.ToString())) ? 1 : 2) : 0, kitIds.Contains(i.Id.ToString()) ? Array.FindIndex(Kits, (Kit k) => k.Offer == i.Id.ToString()) : 0
			select i).ToList();
		traderAssort.Items.Clear();
		foreach (Item item in list)
		{
			traderAssort.Items.Add(item);
		}
	}

	private static bool FixedLoot(RewardDetails __0, ref List<List<Item>> __result)
	{
		if (__0.Type == null || !Rewards.TryGetValue(__0.Type, out var value) || Db == null)
		{
			return true;
		}
		__result = value.Select((AlphaPreset.Part[] tree) => Build(tree, Db)).ToList();
		return false;
	}
}
