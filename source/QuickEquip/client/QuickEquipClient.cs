using System;
using System.Reflection;
using EFT.InventoryLogic;
using BepInEx;
using HarmonyLib;
using EFT.UI;
using EFT.InventoryLogic.Operations;

[BepInPlugin("local.blackmarket.broker.quickequip.client", "LocalBroker Quick Equip", "0.2.3")]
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
                    __instance._onCloseAction?.Invoke();
                    session.SendOperationRightNow(new TagOperation.TagCommand {Item=item.Id,TagName="__LBQE_V020__",TagColor=0}, result => { if(!result.Succeed) QuickEquipClient.Log.LogWarning("Quick Equip request rejected"); });
                } catch(Exception ex) { QuickEquipClient.Log.LogError(ex); }
            });
        } catch(Exception ex) { QuickEquipClient.Log.LogError(ex); }
    }
}
