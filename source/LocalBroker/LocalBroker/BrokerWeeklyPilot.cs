using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using HarmonyLib;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Quests;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils;

namespace LocalBroker;

internal static class BrokerWeeklyPilot
{
	private const string PilotId = "66bb00000000000000000901";

	private const string Broker = "66bb000000000000000000b1";

	private const string Source = "626bdcc3a371ee3a7a3514c5";

	private const string Rub = "5449016a4bdc2d6f028b456f";

	private const int LegacyMoney = 2000000;

	private static readonly Dictionary<string, (string cn, string en)> MapNames = new Dictionary<string, (string, string)>
	{
		["laboratory"] = ("实验室", "Labs"),
		["interchange"] = ("立交桥", "Interchange"),
		["tarkovstreets"] = ("街区", "Streets"),
		["rezervbase"] = ("储备站", "Reserve")
	};

	private const string PatchId = "local.blackmarket.broker.omega.pilot";

	private static readonly object Gate = new object();

	private static EventOutputHolder? Output;

	private static HttpResponseUtil? Response;

	private static bool active;

	private static JsonUtil? Json;

	private static readonly HashSet<string> RewardIds = new HashSet<string>();

	private static TemplateTable? Templates;

	private static LocaleService? Locale;

	private static LocaleTable? Locales;

	private static ProfileHelper? Profiles;

	private static JsonObject? Config;

	private static readonly Dictionary<string, JsonObject> Missions = new Dictionary<string, JsonObject>();

	private static readonly Dictionary<int, string[]> Cycles = new Dictionary<int, string[]>();

	private static readonly Dictionary<int, string> Weeks = new Dictionary<int, string>();

	private static readonly Dictionary<string, (string id, int count)[]> Objectives = new Dictionary<string, (string, int)[]>();

	private static readonly DateTime Epoch = new DateTime(2026, 12, 7);

	private static readonly string[] Weapons = new string[6] { "OMEGA I", "OMEGA II", "OMEGA III", "OMEGA IV", "OMEGA V", "OMEGA VI" };

	private static readonly Dictionary<string, List<(string target, string role)>> NativeMaps = new Dictionary<string, List<(string, string)>>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<(Dictionary<string, string> dict, string key)> AllLocaleWrites = new List<(Dictionary<string, string>, string)>();

	private static int Week()
	{
		return Math.Max(0, (DateTime.UtcNow.AddHours(8.0).Date - Epoch).Days / 7);
	}

	private static string WeekId(int w)
	{
		if (w >= 0)
		{
			return Hash("66bb00000000000000000901", "week:" + w);
		}
		return "66bb00000000000000000901";
	}

	private static bool Ours(string id)
	{
		if (!(id == "66bb00000000000000000901"))
		{
			return Objectives.ContainsKey(id);
		}
		return true;
	}

	private static string SortKey(string key)
	{
		return Hash("66bb00000000000000000901", S(Config["seed"]) + ":" + key);
	}

	private static string[] Cycle(int n)
	{
		if (Cycles.TryGetValue(n, out var value))
		{
			return value;
		}
		string[] array = Weapons.OrderBy((string w) => SortKey("cycle:" + n + ":" + w), StringComparer.Ordinal).ToArray();
		string text = ((n == 0) ? "OMEGA VI" : Cycle(n - 1)[5]);
		if (n == 0)
		{
			int num = Array.IndexOf(array, text);
			ref string reference = ref array[0];
			ref string reference2 = ref array[num];
			string text2 = array[num];
			string text3 = array[0];
			reference = text2;
			reference2 = text3;
		}
		else if (array[0] == text)
		{
			ref string reference3 = ref array[0];
			ref string reference4 = ref array[1];
			string text4 = array[1];
			string text5 = array[0];
			reference3 = text4;
			reference4 = text5;
		}
		return Cycles[n] = array;
	}

	private static JsonObject Mission(int w)
	{
		if (w < 0)
		{
			return Obj(Config["legacyPilot"]);
		}
		if (w == 0)
		{
			return Missions["6-3"];
		}
		string weapon = Cycle(w / 6)[w % 6];
		return Missions.Values.Where((JsonObject m) => S(m["weapon"]) == weapon).OrderBy((JsonObject m) => SortKey("mission:" + w + ":" + S(m["id"])), StringComparer.Ordinal).First();
	}

	private static string Hash(string id, string key)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id + ":" + key))).ToLowerInvariant().Substring(0, 24);
	}

	private static string S(JsonNode? n)
	{
		return n?.ToString() ?? "";
	}

	private static string MapSuffix(JsonObject objective, bool cn)
	{
		string text = S(objective["map"]);
		if (text == "")
		{
			return "";
		}
		(string, string) tuple = MapNames[text];
		if (!cn)
		{
			return " (" + tuple.Item2 + ")";
		}
		return "（" + tuple.Item1 + "）";
	}

	private static int RewardRub(JsonObject mission)
	{
		if (!int.TryParse(S(mission["rewardRub"]), out var result) || result < 1 || result > 45000000)
		{
			throw new InvalidOperationException("Invalid OMEGA reward: " + S(mission["id"]));
		}
		return result;
	}

	private static JsonObject Obj(JsonNode? n)
	{
		return (n as JsonObject) ?? throw new InvalidOperationException("Expected JSON object");
	}

	private static JsonArray Arr(JsonNode? n)
	{
		return (n as JsonArray) ?? throw new InvalidOperationException("Expected JSON array");
	}

	private static bool RoleIn(JsonNode? n, string role)
	{
		if (!(n is JsonArray source))
		{
			return S(n).Equals(role, StringComparison.OrdinalIgnoreCase);
		}
		return source.Any((JsonNode x) => RoleIn(x, role));
	}

	private static object? Read(object? obj, string name)
	{
		return obj?.GetType().GetProperty(name, BindingFlags.IgnoreCase | BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj);
	}

	private static double Number(object? x)
	{
		try
		{
			return (x == null) ? 0.0 : Convert.ToDouble(x, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0.0;
		}
	}

	private static JsonObject Reward(string id, JsonArray items, int index, int count, string phase = "Started")
	{
		return new JsonObject
		{
			["id"] = Hash(id, "reward:" + phase + ":" + index),
			["index"] = index,
			["type"] = "Item",
			["target"] = S(items[0]["_id"]),
			["value"] = count,
			["items"] = items,
			["findInRaid"] = false,
			["isHidden"] = false
		};
	}

	private static void IndexNativeMaps()
	{
		NativeMaps.Clear();
		foreach (Quest value2 in Templates.Quests.Values)
		{
			if (!((JsonNode.Parse(Json.Serialize(value2)) as JsonObject)?["conditions"] is JsonObject jsonObject) || !(jsonObject["AvailableForFinish"] is JsonArray source))
			{
				continue;
			}
			foreach (JsonObject item in source.OfType<JsonObject>())
			{
				if (!(item["counter"] is JsonObject jsonObject2) || !(jsonObject2["conditions"] is JsonArray source2))
				{
					continue;
				}
				JsonObject[] array = (from x in source2.OfType<JsonObject>()
					where S(x["conditionType"]) == "Kills"
					select x).ToArray();
				if (array.Length == 0)
				{
					continue;
				}
				foreach (JsonObject item2 in from x in source2.OfType<JsonObject>()
					where S(x["conditionType"]) == "Location"
					select x)
				{
					if (!(item2["target"] is JsonArray jsonArray))
					{
						continue;
					}
					foreach (JsonNode item3 in jsonArray)
					{
						string text = S(item3);
						if (!MapNames.ContainsKey(text.ToLowerInvariant()))
						{
							continue;
						}
						if (!NativeMaps.TryGetValue(text, out List<(string, string)> value))
						{
							List<(string, string)> list = (NativeMaps[text] = new List<(string, string)>());
							value = list;
						}
						JsonObject[] array2 = array;
						foreach (JsonObject jsonObject3 in array2)
						{
							if (jsonObject3["savageRole"] is JsonArray { Count: >0 } jsonArray2)
							{
								foreach (JsonNode item4 in jsonArray2)
								{
									value.Add((text, S(item4)));
								}
							}
							else
							{
								value.Add((text, (S(jsonObject3["target"]) == "AnyPmc") ? "" : "*"));
							}
						}
					}
				}
			}
		}
	}

	private static string NativeMap(string map, string role)
	{
		if (NativeMaps.TryGetValue(map, out List<(string, string)> value) && value.Count > 0)
		{
			(string, string)[] array = value.Where(((string target, string role) x) => x.role.Equals(role, StringComparison.OrdinalIgnoreCase)).ToArray();
			return ((array.Length != 0) ? array : value.ToArray()).GroupBy(((string target, string role) x) => x.target, StringComparer.Ordinal).OrderByDescending((IGrouping<string, (string target, string role)> g) => g.Count()).ThenBy((IGrouping<string, (string target, string role)> g) => g.Key, StringComparer.Ordinal)
				.First()
				.Key;
		}
		return map switch
		{
			"tarkovstreets" => "TarkovStreets", 
			"laboratory" => "Laboratory", 
			"interchange" => "Interchange", 
			"rezervbase" => "RezervBase", 
			_ => map, 
		};
	}

	private static void Register(int week, JsonObject? validationMission = null)
	{
		string id = ((validationMission == null) ? WeekId(week) : Hash("66bb00000000000000000901", "validate:" + S(validationMission["id"])));
		if (validationMission == null && Weeks.ContainsKey(week))
		{
			return;
		}
		TemplateTable templates = Templates;
		LocaleService locale = Locale;
		LocaleTable locales = Locales;
		JsonUtil json = Json;
		JsonObject config = Config;
		JsonObject mission = validationMission ?? Mission(week);
		if (templates.Quests.ContainsKey(id))
		{
			throw new InvalidOperationException("OMEGA quest collision: " + id);
		}
		Quest obj = templates.Quests["626bdcc3a371ee3a7a3514c5"];
		JsonObject jsonObject = Obj(JsonNode.Parse(json.Serialize(obj)));
		JsonArray source = Arr(Obj(jsonObject["conditions"])["AvailableForFinish"]);
		JsonArray jsonArray = new JsonArray();
		List<(string, int)> list = new List<(string, int)>();
		JsonObject[] array = Arr(mission["objectives"]).OfType<JsonObject>().ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			JsonObject jsonObject2 = array[i];
			string text = S(jsonObject2["role"]);
			int num = int.Parse(S(jsonObject2["count"]));
			string sourceRole = ((id == "66bb00000000000000000901") ? text : "bossKnight");
			JsonObject[] array2 = (from c in source.OfType<JsonObject>()
				where c["counter"] is JsonObject jsonObject9 && jsonObject9["conditions"] is JsonArray source2 && source2.OfType<JsonObject>().Any((JsonObject k) => S(k["conditionType"]) == "Kills" && (RoleIn(k["savageRole"], sourceRole) || RoleIn(k["target"], sourceRole)))
				select c).ToArray();
			if (array2.Length != 1)
			{
				throw new InvalidOperationException("Original Stray Dogs condition missing/ambiguous: " + text);
			}
			JsonObject jsonObject3 = Obj(array2[0].DeepClone());
			JsonObject jsonObject4 = Obj(jsonObject3["counter"]);
			JsonObject jsonObject5 = Obj(Arr(jsonObject4["conditions"]).OfType<JsonObject>().Single((JsonObject k) => S(k["conditionType"]) == "Kills" && (RoleIn(k["savageRole"], sourceRole) || RoleIn(k["target"], sourceRole))).DeepClone());
			string[] array3 = new string[14]
			{
				"weapon", "weaponCaliber", "weaponModsInclusive", "weaponModsExclusive", "equipmentInclusive", "equipmentExclusive", "enemyEquipmentInclusive", "enemyEquipmentExclusive", "zoneIds", "bodyPart",
				"distance", "daytime", "enemyHealthEffects", "bodyPartsWithEffects"
			};
			foreach (string propertyName in array3)
			{
				jsonObject5.Remove(propertyName);
			}
			if (id == "66bb00000000000000000901")
			{
				if (RoleIn(jsonObject5["savageRole"], text))
				{
					jsonObject5["savageRole"] = new JsonArray((JsonNode)JsonValue.Create(text));
				}
				if (RoleIn(jsonObject5["target"], text))
				{
					jsonObject5["target"] = ((jsonObject5["target"] is JsonArray) ? ((JsonNode)new JsonArray((JsonNode)JsonValue.Create(text))) : ((JsonNode)JsonValue.Create(text)));
				}
			}
			else
			{
				jsonObject5["target"] = ((text == "") ? "AnyPmc" : "Savage");
				jsonObject5["savageRole"] = ((text == "") ? new JsonArray() : new JsonArray((JsonNode)JsonValue.Create(text)));
				jsonObject5["value"] = 1;
				jsonObject5["compareMethod"] = ">=";
				array3 = new string[8] { "weapon", "weaponCaliber", "weaponModsInclusive", "weaponModsExclusive", "enemyEquipmentInclusive", "enemyEquipmentExclusive", "bodyPart", "enemyHealthEffects" };
				foreach (string propertyName2 in array3)
				{
					jsonObject5[propertyName2] = new JsonArray();
				}
				jsonObject5["daytime"] = new JsonObject
				{
					["from"] = 0,
					["to"] = 0
				};
				jsonObject5["distance"] = new JsonObject
				{
					["compareMethod"] = ">=",
					["value"] = 0
				};
			}
			jsonObject5["id"] = Hash(id, "kill:" + i);
			jsonObject5["resetOnSessionEnd"] = false;
			jsonObject5["dynamicLocale"] = false;
			jsonObject4["id"] = Hash(id, "counter:" + i);
			jsonObject4["conditions"] = new JsonArray((JsonNode)jsonObject5);
			if (S(jsonObject2["map"]) != "")
			{
				Arr(jsonObject4["conditions"]).Add(new JsonObject
				{
					["conditionType"] = "Location",
					["dynamicLocale"] = false,
					["id"] = Hash(id, "location:" + i),
					["target"] = new JsonArray((JsonNode)JsonValue.Create(NativeMap(S(jsonObject2["map"]), text)))
				});
			}
			string text2 = Hash(id, "condition:" + i);
			list.Add((text2, num));
			jsonObject3["id"] = text2;
			jsonObject3["index"] = i;
			jsonObject3["value"] = num;
			jsonObject3["compareMethod"] = ">=";
			jsonObject3["oneSessionOnly"] = false;
			jsonObject3["isResetOnConditionFailed"] = false;
			jsonObject3["doNotResetIfCounterCompleted"] = true;
			jsonObject3["visibilityConditions"] = new JsonArray();
			jsonObject3["dynamicLocale"] = false;
			jsonObject3["parentId"] = "";
			jsonObject3["globalQuestCounterId"] = "";
			jsonObject3["type"] = "Elimination";
			jsonObject3["isNecessary"] = false;
			jsonObject3["completeInSeconds"] = 0;
			jsonArray.Add(jsonObject3);
		}
		jsonObject["_id"] = id;
		jsonObject["QuestName"] = S(mission["weapon"]) + " - " + S(mission["id"]);
		jsonObject["traderId"] = "66bb000000000000000000b1";
		jsonObject["name"] = id + " name";
		jsonObject["description"] = id + " description";
		jsonObject["startedMessageText"] = id + " startedMessageText";
		jsonObject["successMessageText"] = id + " successMessageText";
		jsonObject["failMessageText"] = id + " failMessageText";
		jsonObject["acceptPlayerMessage"] = id + " acceptPlayerMessage";
		jsonObject["completePlayerMessage"] = id + " completePlayerMessage";
		jsonObject["declinePlayerMessage"] = id + " declinePlayerMessage";
		jsonObject["note"] = id + " note";
		jsonObject["changeQuestMessageText"] = id + " changeQuestMessageText";
		jsonObject["restartable"] = false;
		jsonObject["instantComplete"] = false;
		jsonObject["isKey"] = false;
		jsonObject["KeyQuest"] = false;
		jsonObject["secretQuest"] = false;
		jsonObject["side"] = "Pmc";
		jsonObject.Remove("templateId");
		jsonObject.Remove("dialogueId");
		jsonObject.Remove("sptStatus");
		jsonObject["acceptanceAndFinishingSource"] = "eft";
		jsonObject["progressSource"] = "eft";
		jsonObject["status"] = 1;
		jsonObject["location"] = (array.All((JsonObject x) => S(x["map"]) == "laboratory") ? "5b0fc42d86f7744a585f9105" : "any");
		jsonObject["conditions"] = new JsonObject
		{
			["AvailableForStart"] = new JsonArray((JsonNode)new JsonObject
			{
				["id"] = Hash(id, "unlock:level"),
				["index"] = 0,
				["conditionType"] = "Level",
				["compareMethod"] = ">=",
				["value"] = 1,
				["dynamicLocale"] = false,
				["globalQuestCounterId"] = "",
				["parentId"] = "",
				["visibilityConditions"] = new JsonArray()
			}),
			["AvailableForFinish"] = jsonArray,
			["Fail"] = new JsonArray()
		};
		JsonObject jsonObject6 = Arr(config["kits"]).OfType<JsonObject>().Single((JsonObject k) => S(k["weapon"]) == S(mission["weapon"]));
		JsonArray jsonArray2 = new JsonArray();
		HashSet<string> hashSet = new HashSet<string>();
		foreach (JsonNode item in Arr(jsonObject6["items"]))
		{
			JsonArray jsonArray3 = Arr(item.DeepClone());
			HashSet<string> hashSet2 = new HashSet<string>();
			Dictionary<string, string> dictionary = jsonArray3.OfType<JsonObject>().ToDictionary((JsonObject x) => S(x["_id"]), (JsonObject x) => Hash(id, "item:" + S(x["_id"])));
			foreach (JsonObject item2 in jsonArray3.OfType<JsonObject>())
			{
				item2["_id"] = dictionary[S(item2["_id"])];
				if (item2["parentId"] != null)
				{
					item2["parentId"] = dictionary[S(item2["parentId"])];
				}
			}
			if (jsonArray3.Count == 0 || jsonArray3[0]["parentId"] != null)
			{
				throw new InvalidOperationException("Invalid root");
			}
			for (int num3 = 0; num3 < jsonArray3.Count; num3++)
			{
				JsonObject jsonObject7 = Obj(jsonArray3[num3]);
				string text3 = S(jsonObject7["_tpl"]);
				string text4 = S(jsonObject7["_id"]);
				if (!hashSet.Add(text4) || (num3 > 0 && !hashSet2.Contains(S(jsonObject7["parentId"]))))
				{
					throw new InvalidOperationException("Invalid item tree " + text4);
				}
				hashSet2.Add(text4);
				if (!templates.Items.TryGetValue(text3, out TemplateItem value) || value.Properties == null)
				{
					throw new InvalidOperationException("Missing OMEGA template " + text3);
				}
				JsonObject jsonObject8 = (jsonObject7["upd"] as JsonObject) ?? new JsonObject();
				if (jsonObject7["upd"] == null)
				{
					jsonObject7["upd"] = jsonObject8;
				}
				jsonObject8["SpawnedInSession"] = false;
				jsonObject8.Remove("PinLockState");
				if (jsonObject8["StackObjectsCount"] == null)
				{
					jsonObject8["StackObjectsCount"] = 1;
				}
				double num4 = Number(Read(value.Properties, "StackMaxSize"));
				double num5 = Number(S(jsonObject8["StackObjectsCount"]));
				if (num5 < 1.0 || (num4 > 0.0 && num5 > num4))
				{
					throw new InvalidOperationException("Stack exceeds local template: " + text3);
				}
				if (jsonObject8["Repairable"] == null)
				{
					double num6 = Number(Read(value.Properties, "MaxDurability"));
					if (num6 <= 0.0)
					{
						num6 = Number(Read(value.Properties, "Durability"));
					}
					if (num6 > 0.0)
					{
						jsonObject8["Repairable"] = new JsonObject
						{
							["Durability"] = num6,
							["MaxDurability"] = num6
						};
					}
				}
			}
			jsonArray2.Add(Reward(id, jsonArray3, jsonArray2.Count, 1));
		}
		if (jsonArray2.Count != int.Parse(S(jsonObject6["mainMagazineCount"])) + 11)
		{
			throw new InvalidOperationException("Unexpected reward root count (no backpack): " + S(jsonObject6["weapon"]) + ", actual=" + jsonArray2.Count + ", expected=" + (int.Parse(S(jsonObject6["mainMagazineCount"])) + 11));
		}
		int num7 = RewardRub(mission);
		JsonArray items = new JsonArray((JsonNode)new JsonObject
		{
			["_id"] = Hash(id, "rubles"),
			["_tpl"] = "5449016a4bdc2d6f028b456f",
			["upd"] = new JsonObject
			{
				["StackObjectsCount"] = num7,
				["SpawnedInSession"] = false
			}
		});
		jsonObject["rewards"] = new JsonObject
		{
			["Started"] = jsonArray2,
			["Success"] = new JsonArray((JsonNode)Reward(id, items, 0, num7, "Success")),
			["AvailableForFinish"] = new JsonArray(),
			["Fail"] = new JsonArray()
		};
		Quest value2 = json.Deserialize<Quest>(jsonObject.ToJsonString()) ?? throw new InvalidOperationException("Cannot deserialize native quest");
		if (validationMission != null)
		{
			return;
		}
		List<(Dictionary<string, string>, string)> list2 = new List<(Dictionary<string, string>, string)>();
		try
		{
			HashSet<Dictionary<string, string>> hashSet3 = new HashSet<Dictionary<string, string>>();
			string[] array3 = locales.Global.Keys.ToArray();
			foreach (string text5 in array3)
			{
				Dictionary<string, string> localeDb = locale.GetLocaleDb(text5);
				if (!hashSet3.Add(localeDb))
				{
					continue;
				}
				bool flag = RuntimeScan.IsChinese(text5);
				string value3 = S(mission["weapon"]) + (flag ? ("：" + S(mission["title"])) : (" - " + string.Join(" / ", array.Select((JsonObject o) => S(o["label"])))));
				string value4 = (flag ? S(mission["description"]) : string.Join(" / ", array.Select((JsonObject o) => S(o["label"]) + MapSuffix(o, cn: false))));
				Dictionary<string, string> dictionary2 = new Dictionary<string, string>
				{
					[id + " name"] = value3,
					[id + " description"] = value4,
					[id + " startedMessageText"] = (flag ? "军需已发放。" : "Equipment ready."),
					[id + " successMessageText"] = (flag ? "报酬已付。" : "Payment sent."),
					[id + " failMessageText"] = "",
					[id + " acceptPlayerMessage"] = "",
					[id + " completePlayerMessage"] = "",
					[id + " declinePlayerMessage"] = "",
					[id + " note"] = "",
					[id + " changeQuestMessageText"] = ""
				};
				for (int num8 = 0; num8 < list.Count; num8++)
				{
					dictionary2[list[num8].Item1] = (flag ? "消灭 " : "Eliminate ") + S(array[num8]["label"]) + MapSuffix(array[num8], flag);
				}
				foreach (KeyValuePair<string, string> item3 in dictionary2)
				{
					if (localeDb.ContainsKey(item3.Key))
					{
						throw new InvalidOperationException("Locale collision " + item3.Key);
					}
					localeDb.Add(item3.Key, item3.Value);
					list2.Add((localeDb, item3.Key));
				}
			}
			templates.Quests.Add(id, value2);
			Objectives.Add(id, list.ToArray());
			Weeks.Add(week, id);
			for (int num9 = 0; num9 < jsonArray2.Count; num9++)
			{
				RewardIds.Add(Hash(id, "reward:Started:" + num9));
			}
			RewardIds.Add(Hash(id, "reward:Success:0"));
			AllLocaleWrites.AddRange(list2);
		}
		catch
		{
			foreach (var item4 in list2)
			{
				item4.Item1.Remove(item4.Item2);
			}
			throw;
		}
	}

	private static void Refresh()
	{
		int num = Week();
		if (num > 5200)
		{
			throw new InvalidOperationException("OMEGA calendar out of range");
		}
		Register(-1);
		for (int i = 0; i <= num + 6; i++)
		{
			Register(i);
		}
	}

	public static void Apply(TemplateTable templates, LocaleService locale, LocaleTable locales, HttpResponseUtil response, EventOutputHolder output, JsonUtil json, ProfileHelper profiles)
	{
		if (active)
		{
			return;
		}
		Harmony harmony = new Harmony("local.blackmarket.broker.omega.pilot");
		try
		{
			Config = Obj(JsonNode.Parse(File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(BrokerWeeklyPilot).Assembly.Location), "weekly-missions.json"))));
			if (S(Config["mode"]) != "weekly" || S(Config["pilotId"]) != "66bb00000000000000000901" || S(Config["sourceQuest"]) != "626bdcc3a371ee3a7a3514c5" || S(Config["schemaVersion"]) != "3" || S(Config["epochMonday"]) != "2026-12-07" || S(Config["utcOffsetHours"]) != "8")
			{
				throw new InvalidOperationException("Unexpected weekly configuration");
			}
			foreach (JsonObject item in Arr(Config["missions"]).OfType<JsonObject>())
			{
				Missions.Add(S(item["id"]), item);
			}
			if (Missions.Count != 18 || Weapons.Any((string w) => Enumerable.Count(Missions.Values, (JsonObject m) => S(m["weapon"]) == w) != 3))
			{
				throw new InvalidOperationException("Invalid mission pool");
			}
			Templates = templates;
			Locale = locale;
			Locales = locales;
			Profiles = profiles;
			Output = output;
			Response = response;
			Json = json;
			IndexNativeMaps();
			MethodInfo methodInfo = AccessTools.Method(typeof(QuestController), "AcceptQuest", new Type[3]
			{
				typeof(PmcData),
				typeof(AcceptQuestRequestData),
				typeof(MongoId)
			});
			MethodInfo methodInfo2 = AccessTools.Method(typeof(QuestController), "CompleteQuest", new Type[3]
			{
				typeof(PmcData),
				typeof(CompleteQuestRequestData),
				typeof(MongoId)
			});
			MethodInfo methodInfo3 = AccessTools.Method(typeof(QuestRewardHelper), "ApplyMoneyBoost", new Type[3]
			{
				typeof(Quest),
				typeof(double),
				typeof(QuestStatusEnum)
			});
			MethodInfo methodInfo4 = AccessTools.Method(typeof(RewardHelper), "ProcessReward", new Type[1] { typeof(Reward) });
			MethodInfo methodInfo5 = AccessTools.Method(typeof(QuestHelper), "GetClientQuests", new Type[1] { typeof(MongoId) });
			MethodInfo methodInfo6 = AccessTools.Method(typeof(QuestHelper), "GetQuestsFromDb", Type.EmptyTypes);
			if (methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null || methodInfo5 == null || methodInfo6 == null || methodInfo.ReturnType != typeof(ItemEventRouterResponse) || methodInfo2.ReturnType != typeof(ItemEventRouterResponse) || methodInfo5.ReturnType != typeof(List<Quest>) || methodInfo6.ReturnType != typeof(List<Quest>))
			{
				throw new InvalidOperationException("Quest API differs from expected SPT 4.1 signature");
			}
			JsonObject jsonObject = Obj(Config["legacyPilot"]);
			if (S(jsonObject["weapon"]) != "OMEGA VI" || RewardRub(jsonObject) != 2000000)
			{
				throw new InvalidOperationException("Invalid legacy pilot");
			}
			ValidateMission(jsonObject);
			foreach (JsonObject value in Missions.Values)
			{
				ValidateMission(value);
				Register(0, value);
			}
			Refresh();
			harmony.Patch(methodInfo, new HarmonyMethod(typeof(BrokerWeeklyPilot), "BeforeAccept"), null, null, new HarmonyMethod(typeof(BrokerWeeklyPilot), "Release"), null);
			harmony.Patch(methodInfo2, new HarmonyMethod(typeof(BrokerWeeklyPilot), "BeforeComplete"), null, null, new HarmonyMethod(typeof(BrokerWeeklyPilot), "Release"), null);
			harmony.Patch(methodInfo3, new HarmonyMethod(typeof(BrokerWeeklyPilot), "NoMoneyBonus"));
			harmony.Patch(methodInfo4, new HarmonyMethod(typeof(BrokerWeeklyPilot), "CloneReward"));
			harmony.Patch(methodInfo5, new HarmonyMethod(typeof(BrokerWeeklyPilot), "BeforeList"));
			harmony.Patch(methodInfo6, null, new HarmonyMethod(typeof(BrokerWeeklyPilot), "FilterAll"));
			active = true;
			Console.WriteLine("[Broker] OMEGA weekly registered: V6-QuestFix, 18 missions, Monday 00:00 UTC+8, current=" + S(Mission(Week())["weapon"]) + " / " + S(Mission(Week())["title"]) + ", reward=" + RewardRub(Mission(Week())) + ", id=" + WeekId(Week()));
		}
		catch (Exception ex)
		{
			active = false;
			foreach (string value2 in Weeks.Values)
			{
				templates.Quests.Remove(value2);
			}
			foreach (var allLocaleWrite in AllLocaleWrites)
			{
				allLocaleWrite.dict.Remove(allLocaleWrite.key);
			}
			AllLocaleWrites.Clear();
			Weeks.Clear();
			Objectives.Clear();
			RewardIds.Clear();
			harmony.UnpatchSelf();
			Console.WriteLine("[Broker] OMEGA weekly NOT enabled (regular Broker remains available): " + ex);
		}
	}

	private static void ValidateMission(JsonObject m)
	{
		RewardRub(m);
		JsonObject[] array = Arr(m["objectives"]).OfType<JsonObject>().ToArray();
		if (array.Any((JsonObject o) => S(o["map"]) != "" && !MapNames.ContainsKey(S(o["map"]))))
		{
			throw new InvalidOperationException("Unknown OMEGA location");
		}
		if (array.Length == 0 || array.Any((JsonObject o) => !int.TryParse(S(o["count"]), out var result) || result < 1 || S(o["label"]) == ""))
		{
			throw new InvalidOperationException("Invalid OMEGA objectives");
		}
		if (!Arr(Config["kits"]).OfType<JsonObject>().Any((JsonObject k) => S(k["weapon"]) == S(m["weapon"])))
		{
			throw new InvalidOperationException("Missing OMEGA kit");
		}
	}

	private static void BeforeList(MongoId __0)
	{
		if (!active)
		{
			return;
		}
		lock (Gate)
		{
			try
			{
				if (!Weeks.ContainsKey(Week()))
				{
					Refresh();
				}
			}
			catch (Exception ex)
			{
				Console.WriteLine("[Broker] OMEGA rollover unavailable: " + ex);
			}
			string text = WeekId(Week());
			PmcData pmcProfile = Profiles.GetPmcProfile(__0);
			if (pmcProfile?.Quests == null)
			{
				return;
			}
			foreach (QuestStatus quest in pmcProfile.Quests)
			{
				if (Ours(quest.QId.ToString()) && quest.QId.ToString() != text && (quest.Status.ToString() == "Started" || quest.Status.ToString() == "AvailableForFinish" || quest.Status.ToString() == "AvailableForStart"))
				{
					quest.Status = (Enum.TryParse<QuestStatusEnum>("Expired", out var result) ? result : QuestStatusEnum.Fail);
				}
			}
		}
	}

	private static void FilterAll(ref List<Quest> __result)
	{
		if (!active)
		{
			return;
		}
		lock (Gate)
		{
			string current = WeekId(Week());
			__result.RemoveAll((Quest q) => Ours(q.Id.ToString()) && q.Id.ToString() != current);
		}
	}

	private static bool Reject(MongoId session, string reason, ref ItemEventRouterResponse result)
	{
		Console.WriteLine("[Broker] OMEGA weekly rejected: " + reason);
		result = Output.GetOutput(session);
		Response.AppendErrorToOutput(result, reason);
		return false;
	}

	private static bool BeforeAccept(PmcData __0, AcceptQuestRequestData __1, MongoId __2, ref ItemEventRouterResponse __result, out bool __state)
	{
		__state = false;
		if (!active)
		{
			return true;
		}
		string id = __1.QuestId.ToString();
		Monitor.Enter(Gate);
		__state = true;
		if (!Ours(id))
		{
			Monitor.Exit(Gate);
			__state = false;
			return true;
		}
		if (id != WeekId(Week()))
		{
			return Reject(__2, "OMEGA operation is not active this week.", ref __result);
		}
		QuestStatus questStatus = __0.Quests?.FirstOrDefault((QuestStatus x) => x.QId.ToString() == id);
		if (questStatus != null && questStatus.Status.ToString() != "AvailableForStart")
		{
			return Reject(__2, "OMEGA weekly has already been accepted; no second issue.", ref __result);
		}
		Console.WriteLine("[Broker] OMEGA weekly: native accept requested; previous profile status=" + (questStatus?.Status.ToString() ?? "absent"));
		return true;
	}

	private static bool BeforeComplete(PmcData __0, CompleteQuestRequestData __1, MongoId __2, ref ItemEventRouterResponse __result, out bool __state)
	{
		__state = false;
		if (!active)
		{
			return true;
		}
		string id = __1.QuestId.ToString();
		Monitor.Enter(Gate);
		__state = true;
		if (!Ours(id))
		{
			Monitor.Exit(Gate);
			__state = false;
			return true;
		}
		if (id != WeekId(Week()))
		{
			return Reject(__2, "OMEGA operation is not active this week.", ref __result);
		}
		QuestStatus questStatus = __0.Quests?.FirstOrDefault((QuestStatus x) => x.QId.ToString() == id);
		if (questStatus == null)
		{
			return Reject(__2, "OMEGA weekly has not been accepted.", ref __result);
		}
		string text = questStatus.Status.ToString();
		if (text != "AvailableForFinish" && text != "Started")
		{
			return Reject(__2, "OMEGA weekly cannot be completed from profile status: " + text, ref __result);
		}
		Console.WriteLine("[Broker] OMEGA native complete: id=" + id + ", profile status=" + text);
		return true;
	}

	private static void Release(bool __state)
	{
		if (__state)
		{
			Monitor.Exit(Gate);
		}
	}

	private static void CloneReward(ref Reward __0)
	{
		if (!active)
		{
			return;
		}
		lock (Gate)
		{
			if (RewardIds.Contains(__0.Id.ToString()))
			{
				__0 = Json.Deserialize<Reward>(Json.Serialize(__0)) ?? throw new InvalidOperationException("Cannot clone OMEGA reward");
			}
		}
	}

	private static void NoMoneyBonus(Quest __0, ref double __1)
	{
		if (!active)
		{
			return;
		}
		lock (Gate)
		{
			if (Ours(__0.Id.ToString()))
			{
				__1 = 0.0;
			}
		}
	}
}
