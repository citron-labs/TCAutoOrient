using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
namespace TCAutoOrient {
 public static class Engine {
  public static bool Automatic(FamilyInstance f) {
   if(!FamilySetup.Prepared(f)||f.GroupId!=ElementId.InvalidElementId)return false;
   var auto=f.LookupParameter(FamilySetup.Auto);
   return auto!=null && auto.AsInteger()==1;
  }
  // Run only from the writable idle callback, never from the dynamic updater.
  public static List<ElementId> NormalizeMirrors(Document d) {
   var failures=new List<ElementId>();
   var instances=new FilteredElementCollector(d).OfClass(typeof(FamilyInstance)).OfCategory(BuiltInCategory.OST_DataDevices).Cast<FamilyInstance>().Where(Automatic).Where(f=>f.Mirrored).ToArray();
   foreach(var f in instances) {
    if(f.Pinned){failures.Add(f.Id);d.Application.WriteJournalComment("TC Auto Orient mirror correction skipped pinned device "+f.Id,false);continue;}
    string failure=null;
    // Hand flipping and geometric reflection are not equivalent in every
    // family. Roll back an unsuccessful hand flip before trying reflection.
    bool corrected=f.CanFlipHand && TryUnmirror(d,f,true,out failure);
    if(!corrected)corrected=TryUnmirror(d,f,false,out failure);
    if(!corrected){failures.Add(f.Id);d.Application.WriteJournalComment("TC Auto Orient mirror correction skipped device "+f.Id+": "+failure,false);}
   }
   return failures;
  }
  static bool TryUnmirror(Document d,FamilyInstance f,bool handFlip,out string failure) {
   failure=null;
   try {
    using(var t=new SubTransaction(d)) {
     t.Start();
     var origin=f.GetTransform().Origin;
     var facing=f.FacingOrientation;
     if(handFlip) {
      if(!f.flipHand())throw new InvalidOperationException("Revit could not flip the device hand.");
     } else {
      if(!ElementTransformUtils.CanMirrorElement(d,f.Id))throw new InvalidOperationException("Revit does not allow this device to be mirrored.");
      var plane=Plane.CreateByNormalAndOrigin(f.HandOrientation,origin);
      ElementTransformUtils.MirrorElements(d,new List<ElementId>{f.Id},plane,false);
     }
     d.Regenerate();
     if(f.Mirrored || !f.GetTransform().Origin.IsAlmostEqualTo(origin) || !f.FacingOrientation.IsAlmostEqualTo(facing))
      throw new InvalidOperationException("Mirror correction could not preserve the device position and facing.");
     t.Commit();return true;
    }
   } catch(Exception ex) {failure=ex.Message;return false;}
  }
  public static int Sync(Document d) {
   if(d.IsFamilyDocument)return 0;
   int count=0;
   foreach(var f in new FilteredElementCollector(d).OfClass(typeof(FamilyInstance)).OfCategory(BuiltInCategory.OST_DataDevices).Cast<FamilyInstance>())if(Update(f))count++;
   return count;
  }
  public static bool Update(FamilyInstance f) {
   if(!Automatic(f))return false;
   // Face-hosted orientation is more reliable than LocationPoint.Rotation.
   var facing=f.FacingOrientation;
   var transform=f.GetTransform();
   var normal=transform.BasisZ;
   int q=Orientation.FaceLabelQuadrant(facing.X,facing.Y,f.Mirrored,f.HostFace!=null,
    normal.X,normal.Y,normal.Z);
   if(q<0)return false;
   var p=f.LookupParameter(FamilySetup.Quadrant);
   if(p.IsReadOnly||p.AsInteger()==q)return false;
   p.Set(q);return true;
  }
 }
 public class RotationUpdater:IUpdater {
  readonly UpdaterId id;
  public RotationUpdater(AddInId appId){id=new UpdaterId(appId,new Guid("DB71913A-9667-43EA-AD5F-B85386A934A2"));}
  public UpdaterId GetUpdaterId() { return id; }
  public ChangePriority GetChangePriority() { return ChangePriority.Annotations; }
  public string GetUpdaterName() { return "TC Wall Drop automatic labels"; }
  public string GetAdditionalInformation() { return "Keeps TC wall drop labels in their selected cardinal layout."; }
  public void Execute(UpdaterData data) {
   var d=data.GetDocument();if(d.IsFamilyDocument)return;
   var changed=data.GetAddedElementIds().Concat(data.GetModifiedElementIds()).Select(d.GetElement).ToArray();
   if(changed.OfType<FamilySymbol>().Any(s=>FamilySetup.Matches(s.Family))){Engine.Sync(d);return;}
   foreach(var f in changed.OfType<FamilyInstance>())Engine.Update(f);
  }
 }
}
