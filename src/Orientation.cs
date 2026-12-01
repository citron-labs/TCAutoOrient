using System;
namespace TCAutoOrient {
 public static class Orientation {
  // Clockwise from north: N=0, E=1, S=2, W=3. Tiny errors at cardinal angles are ignored.
  public static int Quadrant(double x,double y) {
   if(double.IsNaN(x)||double.IsNaN(y)||double.IsInfinity(x)||double.IsInfinity(y)||x*x+y*y<1e-12) return -1;
   double angle=Math.Atan2(x,y);
   int q=(int)Math.Floor(angle/(Math.PI/2)+0.5+1e-10);
   return (q%4+4)%4;
  }
  public static int LabelQuadrant(double x,double y,bool mirrored) {
   int q=Quadrant(x,y);
   // Exchange the number and cable-ID positions for every direction.
   // Reflection compensation is needed until the idle callback unmirrors it.
   return q<0?q:(q+(mirrored?0:2))%4;
  }
  // On a vertical work plane, local Y can be a face tangent or vertical.
  // In plan the hosted symbol follows the plane, even when Space cycles
  // the family's local axes. Use the plane's projected normal instead.
  public static int FaceLabelQuadrant(double facingX,double facingY,bool mirrored,
    bool hasFace,double normalX,double normalY,double normalZ) {
   double n2=normalX*normalX+normalY*normalY;
   if(!hasFace || double.IsNaN(n2) || double.IsInfinity(n2) || double.IsNaN(normalZ) || double.IsInfinity(normalZ) || n2<1e-12 || Math.Abs(normalZ)>=Math.Sqrt(n2))
    return LabelQuadrant(facingX,facingY,mirrored);
   return LabelQuadrant(normalX,normalY,mirrored);
  }
  public static string NumberFlag(int q) { return new[]{"# of Ports Tag","# of Ports Tag - Rotate","# of Ports Tag - Left","# of Ports Tag - Left Rotate"}[q]; }
  public static string CableFlag(int q) { return new[]{"Cable ID Tag","Cable ID Tag - Rotate","Cable ID Tag - Right","Cable ID Tag - Right Rotate"}[q]; }
 }
}
