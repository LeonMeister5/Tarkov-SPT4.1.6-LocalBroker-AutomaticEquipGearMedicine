using System.Threading;
using System.Threading.Tasks;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace LocalBroker;

[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 100001)]
public sealed class BrokerMedicalPreload(TemplateTable templates, CustomItemService customItems) : IOnLoad
{
	public Task OnLoadAsync(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		BrokerMedical.RegisterTemplate(templates, customItems);
		return Task.CompletedTask;
	}
}
