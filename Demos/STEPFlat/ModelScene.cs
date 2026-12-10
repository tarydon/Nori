using Nori;
namespace STEPFlat;

class ModelScene : Scene3 {
   public ModelScene (Model3 model) : base (MainWindow.Bgrd, model.Bound, null) {
      var gvn = new GroupVN ([TraceVN.It, new Model3VN (model)]);
      Root = gvn;
   }

   public override void Picked (VNode node) {
      int n = 0;
      for (; ; ) {
         Lib.Trace ($"{new string (' ', n * 2)}{node.Obj}");
         if (node.EnumParents ().FirstOrDefault () is not { } ntmp) break;
         n++; node = ntmp;
      }
   }
}
