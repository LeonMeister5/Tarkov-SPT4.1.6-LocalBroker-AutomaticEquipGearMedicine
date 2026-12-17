# Requires PowerShell 7.4 or newer for C# compilation.
& {
$ErrorActionPreference='Stop'
$code=Get-Content "$PSScriptRoot/server/PocketPlan.cs" -Raw
$code+=@'
public static class Checks {
 public static void Run(string[] supplies) {
  var g=Enumerable.Range(1,4).ToDictionary(i=>"pocket"+i,i=>(2,3));
  var c=PocketPlan.Select(g,supplies,x=>true);
  if(c.Length!=13 || c.Select(x=>(x.Slot,x.X,x.Y)).Distinct().Count()!=13 || c[0].Slot!="pocket2" || c[0].X!=1) throw new Exception();
  foreach(var x in c) Console.WriteLine($"{x.Slot} {x.X},{x.Y} {x.Tpl}");
  if(PocketPlan.Select(g,supplies,x=>x.Slot!="pocket3").Single().Slot!="pocket4") throw new Exception();
  if(PocketPlan.Select(g,supplies,x=>x.Slot!="pocket4").Length!=0) throw new Exception();
  g["pocket1"]=(1,1);
  var f=PocketPlan.Select(g,supplies,x=>true).Single();
  if(f.Slot!="pocket4"||f.X!=0||f.Y!=0||f.Tpl!=PocketPlan.Stim) throw new Exception();
  g.Clear();
  if(PocketPlan.Select(g,supplies,x=>true).Length!=0) throw new Exception();
  Console.WriteLine("PASS");
 }
}
'@
Add-Type -TypeDefinition $code
[LocalBrokerQuickEquip.Checks]::Run([string[]](Get-Content "$PSScriptRoot/equipment-layout.json" -Raw|ConvertFrom-Json).tpl)
}
