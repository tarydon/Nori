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

   [Test (269, "S00575 - Extract XY plane etching from sheet-metal model")]
   void Test3 () => TestXYEtch ("S00575", 2);

   [Test (270, "S06359 - Extract XY plane etching from sheet-metal model")]
   void Test4 () => TestXYEtch ("S06539", 0);

   [Test (271, "5X-039 - Extract XY plane etching from sheet-metal model")]
   void Test5 () {
      var mesh = Ent3.MeshQuality;
      try {
         Ent3.MeshQuality = ETess.Fine;
         TestXYEtch ("5X-039", 0, false);
      } finally {
         Ent3.MeshQuality = mesh;
      }
   }

   [Test (272, "S05403 - Import of SweptSurface")]
   void Test6 () {
      var model = new STEPReader (NT.File ("STEP/S05403.stp")).Load ();
      CurlWriter.Save (model, NT.TmpCurl, "S05403.stp");
      Assert.TextFilesEqual (NT.File ("STEP/DUMP/S05403.curl"), NT.TmpCurl);
   }

   [Test (277, "5X-039: Importing only SpunSurface")]
   void Test7 () {
      var sr = new STEPReader (NT.File ("STEP/5X-039.stp")) { ImportSpaceCurves = false };
      var model = sr.Load ();
      model.Ents.RemoveIf (a => a is not E3SpunSurface);
      CurlWriter.Save (model, NT.TmpCurl, "5X-039 : SpunSurfaces");
      Assert.TextFilesEqual (NT.File ("STEP/DUMP/5X-039.Spun.curl"), NT.TmpCurl);
   }

   void TestXYEtch (string file, int minSegs, bool checkPlanar = true) {
      var sr = new STEPReader (NT.File ($"STEP/{file}.stp"));
      var model = sr.Load ();

      var contours = model.DeepEnumEnts ().OfType<E3Contour> ().ToList ();
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try {
         Dwg2 dwg = new ();
         foreach (var e3Con in contours) {
            Contour3 con = e3Con.Contour;
            pts.Clear (); con.Discretize (pts, ETess.Coarse);
            var bound = new Bound1 (pts.Select (a => a.Z));
            if (!checkPlanar || bound.Length.IsZero (1)) {
               var poly = con.Flatten (Matrix3.Identity, true);
               if (poly.Count > minSegs) dwg.Add (poly);
            }
         }
         DXFWriter.Save (dwg, NT.TmpDXF);
         Assert.TextFilesEqual ($"STEP/DUMP/{file}.dxf", NT.TmpDXF);
      } finally {
         ListPool<Point3>.Return (pts);
      }
   }
}
