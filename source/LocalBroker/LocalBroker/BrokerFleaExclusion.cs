using System;
using System.Threading;
using System.Threading.Tasks;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalBroker;

[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 899999)]
public sealed class BrokerFleaExclusion(RagfairConfig ragfair, TradersTable traders) : IOnLoad
{
	public Task OnLoadAsync(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		Trader trader = traders.GetTrader("66bb000000000000000000b1");
		if ((object)trader != null && trader.Assort.BarterScheme.Count > 0)
		{
			ragfair.Traders["66bb000000000000000000b1"] = true;
			Console.WriteLine("[Broker] Retail stock enabled on flea for assembly.");
		}
		else
		{
			ragfair.Traders.Remove("66bb000000000000000000b1");
			Console.WriteLine("[Broker] Empty trader excluded from flea offer generation.");
		}
		return Task.CompletedTask;
	}
}
