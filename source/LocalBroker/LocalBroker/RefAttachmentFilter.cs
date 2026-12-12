using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 899998)]
public sealed class RefAttachmentFilter(TradersTable traders, TemplateTable templates, GlobalTable globals, InventoryConfig inventoryConfig) : IOnLoad
{
	private const string RefId = "6617beeaa9cfa777ca915b7c";

	private const string ModClass = "5448fe124bdc2da5018b4567";

	private static readonly HashSet<string> KeepClasses = new HashSet<string> { "644120aa86ffbe10ee032b6f", "65649eb40bf0ed77b8044453", "57bef4c42459772e8d35a53b", "5a341c4086f77401f2541505", "5448e54d4bdc2dcc718b4568", "5422acb9af1c889c16000029", "5485a8684bdc2da71d8b4567", "543be5cb4bdc2deb348b4568" };

	public Task OnLoadAsync(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		Trader trader = traders.GetTrader("6617beeaa9cfa777ca915b7c");
		BrokerStock.Populate(traders, templates, globals, trader);
		BrokerBarters.Apply(traders, templates);
		BrokerMedical.Apply(traders, templates, inventoryConfig);
		BrokerKits.Apply(traders, templates, inventoryConfig);
		BrokerExtraStock.Apply(traders, templates);
		BrokerKits.OrderOffers(traders);
		if ((object)trader == null)
		{
			Console.WriteLine("[Broker] Ref filter: trader not found; skipped");
			return Task.CompletedTask;
		}
		TraderAssort assort = trader.Assort;
		Dictionary<string, TemplateItem> db = templates.Items.ToDictionary((KeyValuePair<MongoId, TemplateItem> k) => k.Key.ToString(), (KeyValuePair<MongoId, TemplateItem> k) => k.Value);
		HashSet<string> hashSet = (from i in assort.Items
			where assort.BarterScheme.ContainsKey(i.Id) && IsMod(i.Template.ToString())
			select i.Id.ToString()).ToHashSet();
		HashSet<string> removed = new HashSet<string>(hashSet);
		bool flag;
		do
		{
			flag = false;
			foreach (Item item in assort.Items)
			{
				if (item.ParentId != null && removed.Contains(item.ParentId.ToString()))
				{
					flag |= removed.Add(item.Id.ToString());
				}
			}
		}
		while (flag);
		List<Item> list = assort.Items.Where((Item i) => removed.Contains(i.Id.ToString())).ToList();
		assort.Items.RemoveAll((Item i) => removed.Contains(i.Id.ToString()));
		foreach (string item2 in removed)
		{
			assort.BarterScheme.Remove(item2);
			assort.LoyalLevelItems.Remove(item2);
			foreach (Dictionary<MongoId, MongoId> value2 in trader.QuestAssort.Values)
			{
				value2.Remove(item2);
			}
		}
		Console.WriteLine($"[Broker] Ref attachment filter: removed {hashSet.Count} standalone offers ({list.Count} records). Other trader offers unchanged.");
		return Task.CompletedTask;
		bool IsMod(string tpl)
		{
			HashSet<string> hashSet2 = new HashSet<string>();
			TemplateItem value;
			while (hashSet2.Add(tpl) && db.TryGetValue(tpl, out value))
			{
				tpl = value.Parent.ToString();
			}
			if (hashSet2.Contains("5448fe124bdc2da5018b4567"))
			{
				return !hashSet2.Overlaps(KeepClasses);
			}
			return false;
		}
	}
}
