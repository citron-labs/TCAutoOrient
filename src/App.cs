using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI.Events;
namespace TCAutoOrient {
 public class App:IExternalApplication {
  RotationUpdater updater;
  readonly HashSet<Document> pending=new HashSet<Document>();
  readonly HashSet<Document> familyLoaded=new HashSet<Document>();
  readonly Dictionary<Document,HashSet<ElementId>> knownPrepared=new Dictionary<Document,HashSet<ElementId>>();
  readonly Dictionary<Document,HashSet<ElementId>> replacements=new Dictionary<Document,HashSet<ElementId>>();
  readonly Dictionary<Document,Dictionary<ElementId,XYZ>> sourcePositions=new Dictionary<Document,Dictionary<ElementId,XYZ>>();
  readonly Dictionary<Document,Dictionary<ElementId,XYZ>> replacementPositions=new Dictionary<Document,Dictionary<ElementId,XYZ>>();
  bool initialScan=true;
  bool upgrading;
  public Result OnStartup(UIControlledApplication a) {
   updater=new RotationUpdater(a.ActiveAddInId);
   UpdaterRegistry.RegisterUpdater(updater,true);
   var filter=new LogicalAndFilter(new ElementCategoryFilter(BuiltInCategory.OST_DataDevices),new LogicalOrFilter(new ElementClassFilter(typeof(FamilyInstance)),new ElementClassFilter(typeof(FamilySymbol))));
   UpdaterRegistry.AddTrigger(updater.GetUpdaterId(),filter,Element.GetChangeTypeAny());
   UpdaterRegistry.AddTrigger(updater.GetUpdaterId(),filter,Element.GetChangeTypeElementAddition());
   a.ControlledApplication.DocumentOpened+=DocumentOpened;
   a.ControlledApplication.DocumentCreated+=DocumentCreated;
   a.ControlledApplication.DocumentChanged+=DocumentChanged;
   a.Idling+=UpgradePendingProjects;
   return Result.Succeeded;
  }
  void Remember(Document d) {
   if(d.IsFamilyDocument || knownPrepared.ContainsKey(d))return;
   var instances=new FilteredElementCollector(d).OfClass(typeof(FamilyInstance)).OfCategory(BuiltInCategory.OST_DataDevices).Cast<FamilyInstance>().ToArray();
   knownPrepared[d]=new HashSet<ElementId>(instances.Where(FamilySetup.Prepared).Select(f=>f.Id));
   var positions=new Dictionary<ElementId,XYZ>();
   foreach(var f in instances)if(!FamilySetup.Prepared(f) && f.Location is LocationPoint)positions[f.Id]=((LocationPoint)f.Location).Point;
   sourcePositions[d]=positions;
  }
  void DocumentOpened(object sender,DocumentOpenedEventArgs e){Remember(e.Document);pending.Add(e.Document);}
  void DocumentCreated(object sender,DocumentCreatedEventArgs e){Remember(e.Document);pending.Add(e.Document);}
  void DocumentChanged(object sender,DocumentChangedEventArgs e) {
   if(upgrading)return;
   var d=e.GetDocument();
   if(d.IsFamilyDocument)return;
   Remember(d);
   var known=knownPrepared[d];
   var positions=sourcePositions[d];
   foreach(var id in e.GetDeletedElementIds()){known.Remove(id);positions.Remove(id);}
   foreach(var id in e.GetAddedElementIds().Concat(e.GetModifiedElementIds()).Distinct()) {
    var f=d.GetElement(id) as FamilyInstance;
    bool prepared=f!=null && FamilySetup.Prepared(f);
    if(prepared && !known.Contains(id)) {
     HashSet<ElementId> ids;
     if(!replacements.TryGetValue(d,out ids))replacements[d]=ids=new HashSet<ElementId>();
     ids.Add(id);
     XYZ point;
     if(positions.TryGetValue(id,out point)) {
      Dictionary<ElementId,XYZ> targets;
      if(!replacementPositions.TryGetValue(d,out targets))replacementPositions[d]=targets=new Dictionary<ElementId,XYZ>();
      targets[id]=point;
     }
    }
    if(prepared)known.Add(id);else known.Remove(id);
    if(f!=null && !prepared && f.Category!=null && f.Category.Id.Value==(int)BuiltInCategory.OST_DataDevices && f.Location is LocationPoint)positions[id]=((LocationPoint)f.Location).Point;
    else positions.Remove(id);
   }
   // A prepared family may be loaded into a project after it was opened.
   if(e.GetAddedElementIds().Concat(e.GetModifiedElementIds()).Select(d.GetElement).Any(x=>
    x is Family && FamilySetup.Matches((Family)x) ||
    x is FamilySymbol && FamilySetup.Matches(((FamilySymbol)x).Family) ||
    x is FamilyInstance && FamilySetup.Prepared((FamilyInstance)x)))pending.Add(d);
  }
  void UpgradePendingProjects(object sender,IdlingEventArgs e) {
   if(upgrading)return;
   var ui=sender as UIApplication;
   if(ui==null)return;
   familyLoaded.RemoveWhere(d=>!d.IsValidObject);
   if(initialScan){foreach(Document d in ui.Application.Documents){Remember(d);pending.Add(d);}initialScan=false;}
   foreach(var closed in knownPrepared.Keys.Where(x=>!x.IsValidObject).ToArray()){knownPrepared.Remove(closed);replacements.Remove(closed);sourcePositions.Remove(closed);replacementPositions.Remove(closed);}
   foreach(var d in pending.ToArray()) {
    if(!d.IsValidObject || d.IsFamilyDocument){pending.Remove(d);continue;}
    if(d.IsReadOnly || d.IsModifiable)continue;
    // Family editing/reloading must run in a writable API context, outside
    // DocumentOpened, DocumentChanged and the dynamic model updater.
    pending.Remove(d);
    upgrading=true;
    try {
     var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TC Auto Orient",ui.Application.VersionNumber);
     if(!familyLoaded.Contains(d))FamilySetup.LoadBundledFamily(d);
     FamilySetup.UpgradeNumberVisibility(d,folder);
     var problems=new List<string>();
     using(var t=new Transaction(d,"TC automatic label update")){
      t.Start();
      HashSet<ElementId> ids;
      if(replacements.TryGetValue(d,out ids))foreach(var id in ids) {
       var f=d.GetElement(id) as FamilyInstance;
       if(f==null || !FamilySetup.Prepared(f))continue;
       if(f.GroupId!=ElementId.InvalidElementId){problems.Add(id+" is grouped");continue;}
       Dictionary<ElementId,XYZ> targets; XYZ point;
       if(replacementPositions.TryGetValue(d,out targets) && targets.TryGetValue(id,out point) && f.Location is LocationPoint) {
        var current=((LocationPoint)f.Location).Point;
        if(!current.IsAlmostEqualTo(point)) {
         try {
          using(var move=new SubTransaction(d)) {
           move.Start();ElementTransformUtils.MoveElement(d,id,point-current);d.Regenerate();
           if(!((LocationPoint)f.Location).Point.IsAlmostEqualTo(point))throw new InvalidOperationException("Revit constrained the replacement position.");
           move.Commit();
          }
         } catch(Exception ex) {problems.Add(id+" position: "+ex.Message);d.Application.WriteJournalComment("TC Auto Orient could not restore replacement position "+id+": "+ex.Message,false);}
        }
       }
       var auto=f.LookupParameter(FamilySetup.Auto);
       if(auto!=null && !auto.IsReadOnly && auto.AsInteger()!=1)auto.Set(1);
      }
      d.Regenerate();
      var mirrorFailures=Engine.NormalizeMirrors(d);
      if(ids!=null)foreach(var id in mirrorFailures)if(ids.Contains(id))problems.Add(id+" mirror could not be cleared (check pin and host constraints)");
      Engine.Sync(d);t.Commit();
     }
     replacements.Remove(d);
     replacementPositions.Remove(d);
     familyLoaded.Add(d);
     if(problems.Count>0)TaskDialog.Show("TC Auto Orient","Some replacement devices could not be fully corrected:\n"+string.Join("\n",problems));
    } catch(Exception ex) {
     ui.Application.WriteJournalComment("TC Auto Orient automatic upgrade failed: "+ex.ToString(),false);
     TaskDialog.Show("TC Auto Orient","Automatic family setup could not finish in "+d.Title+".\n"+ex.Message+"\nResolve the issue and reopen the project to retry.");
    } finally {upgrading=false;}
   }
  }
  public Result OnShutdown(UIControlledApplication a){
   a.Idling-=UpgradePendingProjects;
   a.ControlledApplication.DocumentOpened-=DocumentOpened;
   a.ControlledApplication.DocumentCreated-=DocumentCreated;
   a.ControlledApplication.DocumentChanged-=DocumentChanged;
   pending.Clear();
   familyLoaded.Clear();
   knownPrepared.Clear();replacements.Clear();sourcePositions.Clear();replacementPositions.Clear();
   if(updater!=null)UpdaterRegistry.UnregisterUpdater(updater.GetUpdaterId());return Result.Succeeded;
  }
 }
}
