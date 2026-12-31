// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Program.cs
// ║║║║╬║╔╣║ Shell for Nori console scratch applications
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using System.Diagnostics;
using System.Text;
using Nori;
namespace ConShell;

class Program {
   // MAIN used for NURB-PLANE process cycle
   static void Main () {
      Lib.Init ();
      Lib.Tracer = Console.WriteLine;
      Lib.Tessellate = Tess2D.Process;
      var names = Directory.GetFiles ("W:\\STEP", "*.stp")
                           .Select (a => new FileInfo (a))
                           .OrderBy (a => a.Length)
                           .Select (a => Path.GetFileNameWithoutExtension (a.FullName))
                           .ToArray ();
      Console.Title = $"Processing {names.Length} files";
      for (int i = 0; i < names.Length; i++) {
         string name = names[i];
         Console.Write ($"{i + 1}. {name} ");
         CheckCylinders (name);
         Console.WriteLine ();
      }
   }
   static List<Point3> mTmp = [];

   static void CheckCylinders (string name) {
      var file = $"W:\\STEP\\{name}.stp";
      var sr = new STEPReader (file) { ImportSpaceCurves = false };
      try {
         var model = sr.Load ();
         var cylinders = model.DeepEnumEnts ().OfType<E3Cylinder> ().ToList ();
         if (cylinders.Count == 0) { Move (name, "NO-CYLINDERS"); return; }
         bool same = true;
         foreach (var cyl in cylinders) {
            mTmp.Clear ();
            foreach (var c in cyl.Contours) c.Discretize (mTmp, Ent3.MeshQuality);
            Bound3 b0 = new (mTmp);
            
            var mesh = cyl.Mesh;
            if (cyl.IsFastTess) Console.Write ('.'); else Console.Write ('*');
            if (!cyl.IsFastTess) { Move (name, "SLOW-TESS"); return; }
            Bound3 b1 = mesh.Bound;

            if (!EQ3 (b0, b1)) { Console.Write ($" {cyl.Id} "); same = false; }
         }
         if (same) Move (name, "PERFECT");

         static bool EQ3 (Bound3 a, Bound3 b)
            => EQ1 (a.X, b.X) && EQ1 (a.Y, b.Y) && EQ1 (a.Z, b.Z);

         static bool EQ1 (Bound1 a, Bound1 b) {
            if (!a.Min.EQ (b.Min, 0.1)) return false;
            if (!a.Max.EQ (b.Max, 0.1)) return false;
            return true; 
         }

      } catch (Exception e) {
         Console.ForegroundColor = ConsoleColor.Yellow;
         Console.Write ($" {e.Message}");
         Console.ResetColor ();
         Environment.Exit (-1);
      }
   }

   static void ProcessSheetMetal (string name) {
      LoadSMDict ();

      try {
         if (!mDict.TryGetValue (name, out var info)) throw new Exception ("SM-NOT");
         if (info.Forms > 0) throw new Exception ("SM-FORM");

         var file = $"W:\\STEP\\{name}.stp";
         var sr = new STEPReader (file);
         var model = sr.Load ();
         var res1 = new SheetMetalizer (model).Process ();
         if (res1.IsErr) throw new Exception ("SM-THICKEN");
         var shmodel = res1.Value;
         if (shmodel.Ents.OfType<E3Flat> ().Count () != info.Planes) throw new Exception ("SM-ENTS");
         if (shmodel.Ents.OfType<E3Flex> ().Count () != info.Flexes) throw new Exception ("SM-ENTS");

         var res2 = new Unfolder (shmodel).Process ();
         if (res2.IsErr) throw new Exception ("SM-UNFOLD");
         var dwg = res2.Value;
         if (dwg.Polys.Any (a => a.IsOpen)) throw new Exception ("SM-UNFOLD");
         if (!dwg.MarkInOut ()) throw new Exception ("SM-UNFOLD");

         int cPolys = dwg.Polys.Count (), cBends = dwg.Ents.OfType<E2Bendline> ().Count ();
         var poly = dwg.Ents.OfType<E2Poly> ().Single (a => a.IsOuter);
         double peri = poly.Poly.GetPerimeter ();
         if (info.Polys != cPolys || info.Bends != cBends) throw new Exception ("SM-ENTS");

         double err = info.Perimeter * 0.01;
         if (peri.EQ (info.Perimeter, err)) Move (name, "SM-PERFECT");
         else Console.WriteLine ($"Perimeter: expected {info.Perimeter}, found {peri}");
      } catch (Exception e) {
         WriteY (e.Message);
         if (e.Message.StartsWith ("SM-")) Move (name, e.Message);
         else Move (name, "SM-CRASH");
      }
   }

   static void LoadSMDict () {
      if (mDict.Count == 0) {
         var lines = File.ReadAllLines ("W:\\STEP\\NOTES\\sheet-metal.csv");
         for (int i = 1; i < lines.Length; i++) {
            string[] word = lines[i].Split (',');
            string root = word[0];
            int size = word[1].ToInt (), poly = word[2].ToInt (), bend = word[3].ToInt (),
               plane = word[4].ToInt (), flex = word[5].ToInt (), form = word[6].ToInt (); 
            double peri = word[7].ToDouble ();
            var info = new SMInfo (root, size, plane, flex, form, poly, bend, peri);
            mDict[root] = info;
         }
      }
   }
   readonly record struct SMInfo (string Name, int Size, int Planes, int Flexes, int Forms, int Polys, int Bends, double Perimeter);
   static Dictionary<string, SMInfo> mDict = [];

   // Checks each file for crashing and moves the rest into 'GOOD'
   static void LoadAndCrash (string name) {
      var file = $"W:\\STEP\\{name}.stp";
      var sr = new STEPReader (file);
      try {
         var model = sr.Load ();
      } catch (Exception e) {
         Console.ForegroundColor = ConsoleColor.Yellow;
         Console.Write ($" {e.Message}");
         Console.ResetColor ();
         Move (name, "NEW-CRASH");
      }
   }

   static void RegressionTest (string name) {
      var file = $"W:\\STEP\\{name}.stp";
      var model = new STEPReader (file).Load ();
      var file0 = $"W:\\STEP\\CURL\\{name}.curl";
      var text1 = Encoding.UTF8.GetString (CurlWriter.SaveToByteArray (model));
      if (!File.Exists (file0)) { File.WriteAllText (file0, text1); Console.Write (" *NEW* "); }
      string text0 = File.ReadAllText (file0);
      if (text0 != text1) {
         string file1 = "c:\\etc\\test.curl";
         File.WriteAllText (file1, text1);
         Process.Start ("winmergeu.exe", $"{file0} {file1}").WaitForExit ();
      } else
         Move (name, "PERFECT");
   }

   static void WriteY (string s) {
      Console.ForegroundColor = ConsoleColor.Yellow;
      Console.Write (s);
      Console.ResetColor ();
   }

   static void Move (string name, string dir) {
      Directory.CreateDirectory ($"W:\\STEP\\{dir}");
      File.Move ($"W:\\STEP\\{name}.stp", $"W:\\STEP\\{dir}\\{name}.stp");
      Console.Write ($" {name} -> {dir}");
   }
}
