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
      Assert.TextFilesEqual (NT.File ("STEP/DUMP/S00178.curl"), NT.TmpCurl);

      var sb = new StringBuilder ();
      foreach (var e3s in model.Ents.OfType<E3Surface> ()) {
         var mesh = e3s.Mesh;
         sb.AppendNL ($"Entity: {e3s.GetType ().Name} #{e3s.Id}");
         mesh.SaveTMesh (NT.TmpTxt); sb.Append (File.ReadAllText (NT.TmpTxt));
         sb.AppendNL ("----------------");
      }
      File.WriteAllText (NT.TmpTxt, sb.ToString ());
      Assert.TextFilesEqual (NT.File ("STEP/DUMP/S00178.txt"), NT.TmpTxt);
   }

   [Test (184, "Import free curve from STEP file", Skip = true)]
   void Test2 () {
      var sr = new STEPReader (NT.File ("STEP/5X-039.stp"));
      var model = sr.Load ();

      var sb = new StringBuilder (); List<Point3> pts = [];
      foreach (var cp in model.Ents.OfType<E3Contour> ()) {
         sb.AppendNL ("-----------------");
         foreach (var curve in cp.Contour.Curves) {
            sb.AppendNL (curve.GetType ().Name);
            curve.Discretize (pts, ETess.Coarse);
            foreach (var pt in pts)
               sb.AppendNL (pt.ToString ());
            pts.Clear ();
         }
      }
      
      File.WriteAllText (NT.TmpTxt, sb.ToString ());
      Assert.TextFilesEqual (NT.File ("STEP/DUMP/5X-039Curve.txt"), NT.TmpTxt);
   }

   [Test (269, "S00575 - Extract XY plane etching from sheet-metal model")]
   void Test3 () {
      var sr = new STEPReader (NT.File ("STEP/S00575.stp"));
      var model = sr.Load ();

      var contours = model.DeepEnumEnts ().OfType<E3Contour> ().ToList ();
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try {
         Dwg2 dwg = new ();
         foreach (var e3Con in contours) {
            Contour3 con = e3Con.Contour;
            pts.Clear (); con.Discretize (pts, ETess.Coarse);
            var bound = new Bound1 (pts.Select (a => a.Z));
            if (bound.Length.IsZero (0.001)) {
               var poly = con.Flatten (Matrix3.Identity, true);
               if (poly.Count > 2) dwg.Add (poly);
            }
         }
         CurlWriter.Save (dwg, NT.TmpCurl);
         Assert.TextFilesEqual ("STEP/DUMP/S00575.curl", NT.TmpCurl);
      } finally {
         ListPool<Point3>.Return (pts);
      }
   }
}
