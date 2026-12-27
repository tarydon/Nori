// ────── ╔╗
// ╔═╦╦═╦╦╬╣ TStepIO.cs
// ║║║║╬║╔╣║ Tests for STEP reader
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori.Testing;

[Fixture (28, "STEP reader tests", "STEP")]
class StepTests {
   [Test (135, "Basic STEP file import test")]
   void Test1 () {
      var sr = new STEPReader (NT.File ("STEP/S00178.stp"));
      var model = sr.Load ();
      model.Bound.IsEmpty.IsFalse ();
      CurlWriter.Save (model, NT.TmpCurl, "S00178.stp");
      Assert.TextFilesEqual (NT.File ("STEP/S00178.curl"), NT.TmpCurl);

      var sb = new StringBuilder ();
      foreach (var e3s in model.Ents.OfType<E3Surface> ()) {
         var mesh = e3s.Mesh;
         sb.AppendNL ($"Entity: {e3s.GetType ().Name} #{e3s.Id}");
         mesh.SaveTMesh (NT.TmpTxt); sb.Append (File.ReadAllText (NT.TmpTxt));
         sb.AppendNL ("----------------");
      }
      File.WriteAllText (NT.TmpTxt, sb.ToString ());
      Assert.TextFilesEqual (NT.File ("STEP/S00178.txt"), NT.TmpTxt);
   }

   [Test (184, "Import free curve from STEP file", Skip = true)]
   void Test2 () {
      var sr = new STEPReader (NT.File ("STEP/5X-039.stp"));
      var model = sr.Load ();

      var sb = new StringBuilder (); List<Point3> pts = [];
      foreach (var cp in model.Ents.OfType<E3Contour> ()) {
         sb.AppendNL ("-----------------");
         foreach (var curve in cp.Curves) {
            sb.AppendNL (curve.GetType ().Name);
            curve.Discretize (pts, ETess.Coarse);
            foreach (var pt in pts)
               sb.AppendNL (pt.ToString ());
            pts.Clear ();
         }
      }
      
      File.WriteAllText (NT.TmpTxt, sb.ToString ());
      Assert.TextFilesEqual (NT.File ("STEP/5X-039Curve.txt"), NT.TmpTxt);
   }
}
