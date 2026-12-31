using Nori;
namespace STEPView;

class DwgScene : Scene2 {
   public DwgScene (Dwg2 dwg) : base (Color4.Gray (208), dwg.Bound.InflatedF (1.1), null) {
      DXFWriter.Save (dwg, "c:/etc/test.dxf");
      var gvn = new GroupVN ([new Dwg2VN (dwg), new DwgFillVN (dwg), TraceVN.It, new OpenNodeVN (dwg)]);     
      Root = gvn;
   }
}

class OpenNodeVN : VNode {
   public OpenNodeVN (Dwg2 dwg) {
      dwg.Polys.Where (a => a.IsOpen).ForEach (p => {
         mPt.Add (p.A); mPt.Add (p.B);
         Lib.Trace ($"Open dist: {p.A.DistTo (p.B)}");
      });
   }
   List<Vec2F> mPt = [];

   public override void SetAttributes () {
      Lux.Color = Color4.Blue;
   }

   public override void Draw () => Lux.Points (mPt.AsSpan ());
}