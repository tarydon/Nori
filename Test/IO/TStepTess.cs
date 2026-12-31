// ────── ╔╗
// ╔═╦╦═╦╦╬╣ TStepTess.cs
// ║║║║╬║╔╣║ Tests for tessellating surfaces imported from STEP
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori.Testing;

[Fixture (44, "STEP Surface Tessellation", "STEP")]
class TStepTess {
   [Test (267, "S00768: Cylinder FastTess")]
   void Test1 () => Test ("S00768", ETess.Coarse, 1237, 1272, 1240, 1262);

   [Test (268, "5X-039: Cylinder, SweptSurface FastTess, SpunSurface")]
   void Test2 () => Test ("5X-039", ETess.Coarse, 16112, 16210, 20249, 19399, 15630, 19206, 19463, 20865);

   [Test (273, "S00604: SweptSurface FastTess")]
   void Test3 () => Test ("S00604", ETess.Medium, 1125, 1721, 400, 1214);

   [Test (274, "S00132: SweptSurface with Ellipse")]
   void Test4 () => Test ("S00132", ETess.Medium, 195, 111, 199);

   [Test (275, "S00647: SweptSurface with rational NURBS curve")]
   void Test5 () => Test ("S00647", ETess.Medium, 21160);

   [Test (276, "S06499: Sphere, some Cylinders")]
   void Test6 () => Test ("S06499", ETess.Coarse, 477, 512);

   void Test (string s, ETess tess, params int[] ids) {
      var oldTess = Ent3.MeshQuality;
      Ent3.MeshQuality = tess;
      try {
         var reader = new STEPReader (NT.File ($"STEP/{s}.stp")) { ImportSpaceCurves = false };
         reader.OnlyTheseFaces.AddRange (ids);
         var model = reader.Load ();
         model.Ents.Count.Is (ids.Length);

         foreach (var e3s in model.Ents.OfType<E3Surface> ()) {
            var mesh = e3s.Mesh;
            var sb = new StringBuilder ();
            sb.AppendLine (e3s.GetType ().Name);
            sb.AppendLine ($"{mesh.Vertex.Length} verts, {mesh.Triangle.Length / 3} tris, {mesh.Wire.Length / 2} wires");
            sb.AppendLine ();
            for (int i = 0; i < mesh.Vertex.Length; i++) {
               var v = mesh.Vertex[i];
               double x = v.Pos.X, y = v.Pos.Y, z = v.Pos.Z;
               sb.Append ($"{i} ({x.R3 ()},{y.R3 ()},{z.R3 ()})");
               x = (double)v.Vec.X; y = (double)v.Vec.Y; z = (double)v.Vec.Z;
               sb.AppendLine ($" <{x.R3 ()},{y.R3 ()},{z.R3 ()}>");
            }
            sb.AppendLine ();
            for (int i = 0; i < mesh.Triangle.Length; i += 3) {
               int a = mesh.Triangle[i], b = mesh.Triangle[i + 1], c = mesh.Triangle[i + 2];
               sb.AppendLine ($"{a} {b} {c}");
            }
            // Console.WriteLine ($"{s}.{e3s.Id} = {mesh.Triangle.Length / 3}");
            sb.AppendLine ();
            for (int i = 0; i < mesh.Wire.Length; i += 2) {
               int a = mesh.Wire[i], b = mesh.Wire[i + 1];
               sb.AppendLine ($"{a} {b}");
            }
            File.WriteAllText (NT.TmpTxt, sb.ToString ());
            var file = NT.File ($"STEP/TESS/{s}.{e3s.Id}.txt");
            Assert.TextFilesEqual (file, NT.TmpTxt);
         }
      } finally {
         Ent3.MeshQuality = oldTess;
      }
   }
}
