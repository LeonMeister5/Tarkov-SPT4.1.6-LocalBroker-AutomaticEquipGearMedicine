using System;
using System.Linq;
using System.Threading.Tasks;
using EFT;
using LocalBrokerQuickEquip;
using System.Reflection;
using EFT.InventoryLogic;
using BepInEx;
using HarmonyLib;
using EFT.UI;
using EFT.InventoryLogic.Operations;

[BepInPlugin("local.blackmarket.broker.quickequip.client", "LocalBroker Quick Equip", "0.2.6")]
public sealed class QuickEquipClient : BaseUnityPlugin
{
    internal static BepInEx.Logging.ManualLogSource Log;
    private void Awake()
    {
        Log=Logger;
        var harmony=new Harmony("local.blackmarket.broker.quickequip.client");
        try { harmony.PatchAll(typeof(QuickEquipClient).Assembly); Logger.LogInfo("Quick Equip menu loaded"); }
        catch(Exception e) { harmony.UnpatchSelf(); Logger.LogError(e); }
    }
}
[HarmonyPatch]
internal static class MenuPatch
{
    private static MethodBase TargetMethod()
    {
        var target = AccessTools.Constructor(typeof(InventoryItemContextInteractions), new Type[] { typeof(ItemContext), typeof(ItemUiContext), typeof(CompoundItem[]), typeof(Action) });
        if (target == null) throw new MissingMethodException(typeof(InventoryItemContextInteractions).FullName, ".ctor(ItemContext, ItemUiContext, CompoundItem[], Action)");
        QuickEquipClient.Log.LogInfo("Menu target: " + target);
        return target;
    }
    private static void Postfix(InventoryItemContextInteractions __instance)
    {
        try {
            var item=__instance.Item;
            var ui=__instance.ItemUiContext;
            if(item==null || ui==null || item.StringTemplateId!="66bb00000000000000000313" || ui.ContextType!=EItemUiContextType.InventoryScreen || ui.ClientSession==null) return;
            QuickEquipClient.Log.LogInfo("Adding Quick Equip menu for ALPHA kit");
            __instance.method_2("localbroker_quickequip", "Quick Equip / 一键装配", () => {
                try {
                    var session=ui.ClientSession;
                    if(session==null) return;
                    if (busy) return;
                    var controller=AccessTools.Field(typeof(ItemUiContext), "_inventoryController")?.GetValue(ui) as InventoryController;
                    if (controller==null) {
                        var fields=typeof(ItemUiContext).GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
                        controller=fields.Where(f=>typeof(InventoryController).IsAssignableFrom(f.FieldType))
                            .Select(f=>f.GetValue(ui)).OfType<InventoryController>().Distinct().SingleOrDefault();
                    }
                    if (controller==null || controller.Inventory.Equipment.GetSlot(EquipmentSlot.TacticalVest).ContainedItem!=null) {
                        QuickEquipClient.Log.LogWarning("Quick Equip needs an inventory controller and empty vest slot");
                        return;
                    }
                    __instance._onCloseAction?.Invoke();
                    busy=true;
                    session.SendOperationRightNow(new TagOperation.TagCommand {Item=item.Id,TagName="__LBQE_V020__",TagColor=0}, result => {
                        if(result.Succeed) Finish(controller);
                        else { busy=false; QuickEquipClient.Log.LogWarning("Quick Equip request rejected"); }
                    });
                } catch(Exception ex) { busy=false; QuickEquipClient.Log.LogError(ex); }
            });
        } catch(Exception ex) { QuickEquipClient.Log.LogError(ex); }
    }
    private static bool busy;
    private static async void Finish(InventoryController controller)
    {
        try {
            var equipment=controller.Inventory.Equipment;
            var pockets=equipment.GetSlot(EquipmentSlot.Pockets).ContainedItem as CompoundItem;
            if(pockets==null) return;
            // The callback can precede application of the new item tree.
            for(int attempt=0;attempt<40;attempt++) {
                await Task.Delay(50);
                if(InGameStatus.InRaid || controller.Inventory.Equipment!=equipment ||
                   equipment.GetSlot(EquipmentSlot.Pockets).ContainedItem!=pockets) return;
                var rig=equipment.GetSlot(EquipmentSlot.TacticalVest).ContainedItem as CompoundItem;
                if(rig==null || rig.StringTemplateId!="60a3c68c37ea821725773ef5") continue;
                var items=rig.Grids.SelectMany(g=>g.Items).ToList();
                if(items.Count!=13 || items.Count(i=>i.StringTemplateId==PocketPlan.Stim)!=1) continue;
                QuickEquipClient.Log.LogInfo("MK4A received with 13 supplies");
                var grids=pockets.Grids.ToDictionary(g=>g.ID);
                var sizes=grids.ToDictionary(p=>p.Key,p=>((int)p.Value.GridWidth,(int)p.Value.GridHeight));
                var cells=PocketPlan.Select(sizes,items.Select(i=>i.StringTemplateId).Where(t=>t!=PocketPlan.Stim),cell=>{
                    var candidate=items.First(i=>i.StringTemplateId==cell.Tpl);
                    var address=grids[cell.Slot].CreateItemAddress(new LocationInGrid(cell.X,cell.Y,ItemRotation.Horizontal));
                    return ItemManipulator.Move(candidate,address,controller,true).Succeeded;
                });
                int moved=0;
                foreach(var cell in cells) {
                    if(InGameStatus.InRaid || controller.Inventory.Equipment!=equipment ||
                       equipment.GetSlot(EquipmentSlot.TacticalVest).ContainedItem!=rig ||
                       equipment.GetSlot(EquipmentSlot.Pockets).ContainedItem!=pockets) break;
                    var item=items.First(i=>i.StringTemplateId==cell.Tpl);
                    if(!rig.Grids.Any(g=>g.Items.Contains(item))) break;
                    var grid=grids[cell.Slot];
                    var destination=grid.CreateItemAddress(new LocationInGrid(cell.X,cell.Y,ItemRotation.Horizontal));
                    var op=ItemManipulator.Move(item,destination,controller,true);
                    if(!op.Succeeded) { QuickEquipClient.Log.LogWarning("Move blocked: "+op.Error); break; }
                    var result=await controller.TryRunNetworkTransaction(op);
                    if(!result.Succeed || !grid.Items.Contains(item)) {
                        QuickEquipClient.Log.LogWarning("Pocket move not confirmed. Stopping.");
                        break;
                    }
                    items.Remove(item);
                    moved++;
                }
                QuickEquipClient.Log.LogInfo($"Pocket moves confirmed: {moved}/{cells.Length}");
                return;
            }
            QuickEquipClient.Log.LogWarning("New MK4A with 13 supplies not observed. Skipping pocket moves.");
        } catch(Exception ex) { QuickEquipClient.Log.LogError(ex); }
        finally { busy=false; }
    }
}
