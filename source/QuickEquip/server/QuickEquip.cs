using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Inventory;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils.Cloners;

namespace LocalBrokerQuickEquip;

public sealed record ModMetadata : IModMetadata
{
 public string ModGuid { get; init; } = "local.blackmarket.broker.quickequip";
 public string Name { get; init; } = "LocalBroker Quick Equip";
 public string Author { get; init; } = "Local";
 public List<string>? Contributors { get; init; }
 public SemanticVersioning.Version Version { get; init; } = new("0.2.5");
 public SemanticVersioning.Range SptVersion { get; init; } = new("4.1.6");
 public bool HasPrepatcher { get; init; }
 public List<string>? Incompatibilities { get; init; }
 public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = new() { ["local.blackmarket.broker"] = new("1.6.2") };
 public string? Url { get; init; }
 public string License { get; init; } = "MIT";
}

[Injectable(InjectionType.Transient, int.MaxValue, TypePriority = 899998)]
public sealed class Startup(TemplateTable templates, JsonUtil json, ICloner cloner, EventOutputHolder holder) : IOnLoad
{
 public Task OnLoadAsync(CancellationToken ct)
 {
  ct.ThrowIfCancellationRequested();
  QuickEquip.Install(templates, json, cloner, holder);
  return Task.CompletedTask;
 }
}

internal static class QuickEquip
{
 const string Box = "66bb00000000000000000313";
 const string Rig = "60a3c68c37ea821725773ef5";
 static TemplateTable Db = null!;
 static JsonUtil Json = null!;
 static readonly (string tpl, string slot)[] Wear = {
  ("5ea17ca01412a1425304d1c0", "Headwear"),
  ("69c1632ca078dbb51e0e31b5", "Earpiece"),
  ("6570aead4d84f81fd002a033", "FaceCover"),
  (Rig, "TacticalVest")
 };
 static readonly string[] SupplyTemplates = {
  "60098ad7c2240c0fe85c570a",
  "5e8488fa988a8701445df1e4",
  "5af0454c86f7746bf20992e8",
  "5751a25924597722c463c472",
  "5755383e24597772cb798966",
  "67b49e7335dec48e3e05e057",
  "58d3db5386f77426186285a0",
 };
 const string Marker = "__LBQE_V020__";
 static ICloner Cloner = null!;
 static EventOutputHolder Holder = null!;
 static readonly object Gate = new();
 public static void Install(TemplateTable db, JsonUtil json, ICloner cloner, EventOutputHolder holder)
 {
  Db=db; Json=json; Cloner=cloner; Holder=holder;
  var target=AccessTools.Method(typeof(InventoryController), "TagItem", new[]{typeof(PmcData),typeof(InventoryTagRequestData),typeof(MongoId)});
  if(target==null) { Console.WriteLine("[QuickEquip] TagItem unavailable; disabled."); return; }
  new Harmony("local.blackmarket.broker.quickequip").Patch(target,new HarmonyMethod(typeof(QuickEquip),nameof(Tagged)));
  Console.WriteLine("[QuickEquip] Transactional equip 0.2.5 loaded; normal unpack untouched.");
 }
 static bool Tagged(InventoryController __instance,PmcData pmcData,InventoryTagRequestData request,MongoId sessionId,ref ItemEventRouterResponse __result)
 {
  if(request.TagName!=Marker) return true;
  __result=Holder.GetOutput(sessionId);
  lock(Gate) {
   string stage="precheck";
   try {
    var live=pmcData.Inventory ?? throw new InvalidOperationException("Missing inventory");
    var items=live.Items ?? throw new InvalidOperationException("Missing items");
    if(!items.Any(i=>i.Id==request.Item && IdText(i.Template)==Box)) return false;
    if(__result.Warnings?.Count>0) return false;
    var equipment=IdText(live.Equipment);
    var occupied=Wear.Select(w=>w.slot).Append("ArmorVest").ToHashSet(StringComparer.OrdinalIgnoreCase);
    if(items.Any(i=>IdText(i.ParentId)==equipment && occupied.Contains(i.SlotId??""))) throw new InvalidOperationException("Equipment occupied");
    stage="clone";
    var trial=Cloner.Clone(pmcData) ?? throw new InvalidOperationException("Profile clone failed");
    var trialOut=Cloner.Clone(__result) ?? throw new InvalidOperationException("Response clone failed");
    if(ReferenceEquals(trial,pmcData)||ReferenceEquals(trial.Inventory,live)||ReferenceEquals(trial.Inventory?.Items,items)||ReferenceEquals(trialOut,__result)||ReferenceEquals(trialOut.ProfileChanges,__result.ProfileChanges)) throw new InvalidOperationException("Clone is not isolated");
    var oldIds=items.Select(i=>IdText(i.Id)).ToHashSet();
    var req=Json.Deserialize<OpenRandomLootContainerRequestData>(new JsonObject{["Action"]="OpenRandomLootContainer",["item"]=IdText(request.Item),["to"]=new JsonArray(new JsonObject{["id"]=IdText(sessionId)})}.ToJsonString()) ?? throw new InvalidOperationException("Unpack request creation failed");
    if(req.Item!=request.Item) throw new InvalidOperationException("Request item mismatch");
    stage="trial unpack";
    __instance.OpenRandomLootContainer(trial,req,sessionId,trialOut);
    stage="trial equip";
    Equip(trial,req,sessionId,trialOut,oldIds);
    stage="commit";
    var changes=__result.ProfileChanges;
    var previous=changes[sessionId];
    try { changes[sessionId]=trialOut.ProfileChanges[sessionId]; pmcData.Inventory=trial.Inventory; }
    catch { changes[sessionId]=previous; pmcData.Inventory=live; throw; }
    Console.WriteLine("[QuickEquip] Transaction committed.");
   } catch(Exception ex) { Console.WriteLine("[QuickEquip] Transaction cancelled at "+stage+": "+ex); }
  }
  return false;
 }
 static string IdText(object? value) => value?.ToString() ?? "";
 static object? Read(object? o,string name)=>o?.GetType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance|BindingFlags.IgnoreCase)?.GetValue(o);
 static int Num(object? o)=>Convert.ToInt32(o);
 static object Props(string tpl)=>Db.Items.TryGetValue(tpl,out var t)&&t.Properties!=null?t.Properties:throw new InvalidOperationException("Missing template "+tpl);
 sealed class Grid(string name,int w,int h)
 {
  public string Name=name; public int W=w,H=h; public bool[,] Used=new bool[w,h];
 }
 sealed class LayoutEntry
 {
  public string Tpl {get;set;}="";
  public string Grid {get;set;}="";
  public int GridWidth {get;set;}
  public int GridHeight {get;set;}
  public int Ordinal {get;set;}
  public int X {get;set;}
  public int Y {get;set;}
  public bool Rotated {get;set;}
 }
 static List<LayoutEntry> LoadLayout()
 {
  var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(QuickEquip).Assembly.Location)!,"equipment-layout.json");
  return JsonSerializer.Deserialize<List<LayoutEntry>>(File.ReadAllText(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true}) ?? throw new InvalidOperationException("Missing layout");
 }
 static Grid Reserve(List<Grid> grids,LayoutEntry e,int w,int h)
 {
  var g=string.IsNullOrEmpty(e.Grid)?grids.Where(v=>v.W==e.GridWidth&&v.H==e.GridHeight).ElementAtOrDefault(e.Ordinal):grids.SingleOrDefault(v=>v.Name==e.Grid);
  if(g==null) throw new InvalidOperationException("Layout grid not found for "+e.Tpl+"; available: "+string.Join(", ",grids.Select(v=>$"{v.Name}={v.W}x{v.H}")));
  int a=e.Rotated?h:w,b=e.Rotated?w:h;
  if(e.X<0||e.Y<0||e.X+a>g.W||e.Y+b>g.H) throw new InvalidOperationException("Layout outside grid: "+e.Tpl);
  for(int y=e.Y;y<e.Y+b;y++) for(int x=e.X;x<e.X+a;x++) if(g.Used[x,y]) throw new InvalidOperationException("Layout overlap: "+e.Tpl);
  for(int y=e.Y;y<e.Y+b;y++) for(int x=e.X;x<e.X+a;x++) g.Used[x,y]=true;
  return g;
 }
 static Item Relocate(Item original,string parent,string slot,JsonNode? loc)
 {
  var serialized=Json.Serialize(original) ?? throw new InvalidOperationException("Item serialization returned null");
  var node=JsonNode.Parse(serialized)?.AsObject() ?? throw new InvalidOperationException("Item JSON returned null");
  node["parentId"]=parent; node["slotId"]=slot;
  if(loc==null) node.Remove("location"); else node["location"]=loc;
  return Json.Deserialize<Item>(node.ToJsonString())??throw new InvalidOperationException("Cannot create item location");
 }
 static PocketPlan.Cell[] PocketTargets(Item pockets, IEnumerable<Item> contents, IEnumerable<string> supplies)
 {
  var grids = new Dictionary<string,(int W,int H)>();
  if(Read(Props(pockets.Template.ToString()),"Grids") is System.Collections.IEnumerable raw)
   foreach(var grid in raw) {
    var props = Read(grid,"Properties") ?? Read(grid,"Props");
    var name = Read(grid,"Name")?.ToString();
    int w=Num(Read(props,"CellsH")), h=Num(Read(props,"CellsV"));
    if(!string.IsNullOrEmpty(name) && w>0 && h>0) grids.Add(name,(w,h));
   }

  bool Free(PocketPlan.Cell cell)
  {
   var props=Props(cell.Tpl);
   if(Num(Read(props,"Width"))!=1 || Num(Read(props,"Height"))!=1) return false;
   foreach(var item in contents.Where(i=>IdText(i.ParentId)==IdText(pockets.Id) && i.SlotId==cell.Slot)) {
    // Both supply grids must be empty. In the stim grid only the top row matters.
    if(cell.Tpl!=PocketPlan.Stim) return false;
    var location=JsonNode.Parse(Json.Serialize(item) ?? "{}")?["location"] as JsonObject;
    if(location?["y"] is not JsonValue y || !y.TryGetValue<int>(out var row) || row<0) return false;
    if(row>0) continue;
    if(location["x"] is not JsonValue x || !x.TryGetValue<int>(out var col) || col<0) return false;
    if(col>cell.X) continue;
    if(col==cell.X || contents.Any(child=>IdText(child.ParentId)==IdText(item.Id))) return false;
    var existing=Props(item.Template.ToString());
    if(Num(Read(existing,"Width"))!=1 || Num(Read(existing,"Height"))!=1) return false;
   }
   return true;
  }
  return PocketPlan.Select(grids,supplies,Free);
 }
 static void Equip(PmcData pmcData,OpenRandomLootContainerRequestData request,MongoId sessionId,ItemEventRouterResponse output,HashSet<string> __state)
 {
  string stage="inventory";
  try {
   var inv=pmcData.Inventory ?? throw new InvalidOperationException("Missing inventory");
   var items=inv.Items ?? throw new InvalidOperationException("Missing inventory items");
   if(output.Warnings?.Count>0 || items.Any(i=>i.Id==request.Item)) { throw new InvalidOperationException("Trial unpack did not complete"); }
   var equipment=IdText(inv.Equipment);
   if(string.IsNullOrEmpty(equipment)) throw new InvalidOperationException("Missing equipment root");
   stage="new items";
   var fresh=items.Where(i=>!__state.Contains(i.Id.ToString())).ToList();
   var freshIds=fresh.Select(i=>i.Id.ToString()).ToHashSet();
   var roots=fresh.Where(i=>!freshIds.Contains(IdText(i.ParentId))).ToList();
   var slots=Wear.Select(w=>w.slot).Append("ArmorVest").ToHashSet(StringComparer.OrdinalIgnoreCase);
   stage="equipment occupancy";
   if(items.Any(i=>IdText(i.ParentId)==equipment && slots.Contains(i.SlotId??""))) throw new InvalidOperationException("Equipment occupied; normal unpack retained");
   var plan=new List<(Item source,Item destination)>();
   stage="equipment relocation";
   var rig=roots.Single(i=>i.Template.ToString()==Rig);
   foreach(var w in Wear) { var item=roots.Single(i=>i.Template.ToString()==w.tpl); plan.Add((item,Relocate(item,equipment,w.slot,null))); }
   stage="rig grids";
   var grids=new List<Grid>();
   if(Read(Props(Rig),"Grids") is not System.Collections.IEnumerable raw) throw new InvalidOperationException("Missing rig grids");
   foreach(var g in raw) { var props=Read(g,"Properties")??Read(g,"Props")??throw new InvalidOperationException("Missing grid properties"); var name=Read(g,"Name")?.ToString(); int w=Num(Read(props,"CellsH")),h=Num(Read(props,"CellsV")); if(string.IsNullOrEmpty(name)||w<1||h<1||w>50||h>50) throw new InvalidOperationException("Invalid grid"); grids.Add(new Grid(name,w,h)); }

   stage="supply matching";
   var supply=new List<(Item item,int w,int h)>();
   var layout=LoadLayout();
   foreach(var tpl in SupplyTemplates) {
    var matches=roots.Where(i=>i.Template.ToString()==tpl).ToList();
    int expected=layout.Count(e=>e.Tpl==tpl);
    if(expected==0 || matches.Count!=expected)
     throw new InvalidOperationException($"Supply {tpl}: layout expects {expected}, kit contains {matches.Count}");
    for(int k=0;k<matches.Count;k++){var p=Props(tpl);int w=Num(Read(p,"Width")),h=Num(Read(p,"Height"));if(w<1||h<1)throw new InvalidOperationException("Missing item dimensions");supply.Add((matches[k],w,h));}
   }
   stage="supply relocation";
   if(layout.Count!=supply.Count) throw new InvalidOperationException("Layout supply count mismatch");
   stage="pocket planning";
   var pockets=items.SingleOrDefault(i=>IdText(i.ParentId)==equipment && i.SlotId=="Pockets");
   var targets=Array.Empty<PocketPlan.Cell>();
   // Keep direct writes to existing pocket containers off until client readback is verified.
   var pocketFlag=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(QuickEquip).Assembly.Location)!,"experimental-pockets.enabled");
   if(pockets!=null && File.Exists(pocketFlag)) {
    targets=PocketTargets(pockets,items,supply.Select(s=>s.item.Template.ToString()));
   }
   var remaining=supply.ToList();
   foreach(var cell in targets) {
    Item source;
    if(cell.Tpl==PocketPlan.Stim) source=roots.Single(i=>i.Template.ToString()==PocketPlan.Stim);
    else {
     int index=remaining.FindIndex(s=>s.item.Template.ToString()==cell.Tpl);
     source=remaining[index].item;
     remaining.RemoveAt(index);
    }
    plan.Add((source,Relocate(source,IdText(pockets!.Id),cell.Slot,
     new JsonObject{["x"]=cell.X,["y"]=cell.Y,["r"]="Horizontal"})));
   }
   Console.WriteLine($"[QuickEquip] Planned pockets={targets.Length}, MK4A={remaining.Count}");
   if(remaining.Count>0) {
    stage="rig relocation";
    foreach(var e in layout){
     var index=remaining.FindIndex(s=>s.item.Template.ToString()==e.Tpl);
     if(index<0) throw new InvalidOperationException("Unexpected layout template "+e.Tpl);
     var s=remaining[index]; remaining.RemoveAt(index);
     var g=Reserve(grids,e,s.w,s.h);
     plan.Add((s.item,Relocate(s.item,rig.Id.ToString(),g.Name,new JsonObject{["x"]=e.X,["y"]=e.Y,["r"]=e.Rotated?"Vertical":"Horizontal"})));
    }
   }
   stage="response items";
   var response=output.ProfileChanges[sessionId].Items?.NewItems ?? throw new InvalidOperationException("Missing response new items");
   var pairs=plan.Select(p=>(p.source,p.destination,client:response.Single(i=>i.Id==p.source.Id))).ToList();
   // Snapshot all affected objects and bindings before committing.
   var objects=pairs.SelectMany(p=>new[]{p.source,p.client}).Distinct(ReferenceEqualityComparer.Instance).Cast<Item>().ToList();
   var previous=objects.Select(i=>(item:i,parent:i.ParentId,slot:i.SlotId,loc:i.Location)).ToList();
   stage="commit";
   try {
    foreach(var p in pairs) foreach(var item in new[]{p.source,p.client}) {item.ParentId=p.destination.ParentId;item.SlotId=p.destination.SlotId;item.Location=p.destination.Location;}
   } catch {
    foreach(var p in previous){p.item.ParentId=p.parent;p.item.SlotId=p.slot;p.item.Location=p.loc;}
    throw;
   }
   stage="verify supply delivery";
   var delivered=supply.Select(s=>s.item).Append(roots.Single(i=>i.Template.ToString()==PocketPlan.Stim)).ToList();
   var destinations=new HashSet<string>();
   int inRig=0, inPocket=0, inStash=0;
   foreach(var item in delivered) {
    var saved=items.Single(i=>i.Id==item.Id);
    var sent=response.Single(i=>i.Id==item.Id);
    var parent=IdText(saved.ParentId);
    var expected=plan.SingleOrDefault(p=>p.source.Id==item.Id).destination;
    if(expected==null && (item.Template.ToString()!=PocketPlan.Stim || parent!=IdText(inv.Stash)))
     throw new InvalidOperationException("Unplanned supply destination");
    var target=expected??saved;
    if(parent==IdText(rig.Id)) inRig++;
    else if(pockets!=null && parent==IdText(pockets.Id)) inPocket++;
    else if(parent==IdText(inv.Stash)) inStash++;
    else throw new InvalidOperationException("Unknown supply parent");
    if(target.Location==null || string.IsNullOrEmpty(target.SlotId))
     throw new InvalidOperationException("Missing supply coordinates");
    var position=Json.Serialize(target.Location);
    if(!destinations.Add($"{parent}/{target.SlotId}/{position}"))
     throw new InvalidOperationException("Duplicate supply coordinates");
    foreach(var copy in new[]{saved,sent})
     if(IdText(copy.ParentId)!=IdText(target.ParentId) || copy.SlotId!=target.SlotId ||
        copy.Template.ToString()!=target.Template.ToString() || copy.Location==null || Json.Serialize(copy.Location)!=position)
      throw new InvalidOperationException("Supply inventory/response mismatch");
   }
   Console.WriteLine($"[QuickEquip] Trial inventory and response checked: MK4A={inRig}, pockets={inPocket}, stash={inStash}");
  } catch(Exception ex) { throw new InvalidOperationException("Equip stage: "+stage,ex); }
 }
}
