// ────── ╔╗
// ╔═╦╦═╦╦╬╣ TStepTess.cs
// ║║║║╬║╔╣║ Tests for tessellating surfaces imported from STEP
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori.Testing;

[Fixture (44, "STEP Surface Tessellation", "STEP")]
class TStepTess : IDisposable {
   TStepTess () {
      mTessQuality = Ent3.MeshQuality;
      Ent3.MeshQuality = ETess.Coarse; 
   }
   ETess mTessQuality;

   public void Dispose () => Ent3.MeshQuality = mTessQuality;

   [Test (267, "Fast Cylinder Tess 1 : S00768")]
   void Test1 () => Test ("S00768", 1237, 1272, 1240, 1262);

   [Test (268, "Fast Cylinder Tess 2 : 5X-039")]
   void Test2 () => Test ("5X-039", 16112, 16210, 20249, 19399);

   [Test (273, "Fast SweptSurface Tess : S00604")]
   void Test3 () {
      try {
         Ent3.MeshQuality = ETess.Medium;
         Test ("S00604", 1125, 1721, 400, 1214);
      } finally {
         Ent3.MeshQuality = ETess.Coarse;
      }
   }

   void Test (string s, params int[] ids) {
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
         sb.AppendLine ();
         for (int i = 0; i < mesh.Wire.Length; i += 2) {
            int a = mesh.Wire[i], b = mesh.Wire[i + 1];
            sb.AppendLine ($"{a} {b}");
         }
         File.WriteAllText (NT.TmpTxt, sb.ToString ());
         var file = NT.File ($"STEP/TESS/{s}.{e3s.Id}.txt");
         Assert.TextFilesEqual (file, NT.TmpTxt);
      }
   }
}
