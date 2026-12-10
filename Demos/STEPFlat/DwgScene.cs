using Nori;
namespace STEPFlat;

class DwgScene : Scene2 {
   public DwgScene (Dwg2 dwg) : base (MainWindow.Bgrd, dwg.Bound.InflatedF (1.1), null) {
      var gvn = new GroupVN ([new Dwg2VN (dwg), new DwgFillVN (dwg), TraceVN.It]);
      Root = gvn;
      double dx = dwg.Bound.Width.R3 (), dy = dwg.Bound.Height.R3 ();
      Lib.Trace ($"Size: {dx} x {dy}  Thick: {dwg.Props["THICKNESS"]}");
      foreach (var e2p in dwg.Ents.OfType<E2Poly> ()) {
         if (e2p.Poly.IsOpen) {
            Lib.Trace (e2p.Poly); e2p.IsSelected = true;
            Lib.Trace (e2p.Poly.A); Lib.Trace (e2p.Poly.B);
         }
      }
   }
}
