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
         ProcessSheetMetal (name);
         Console.WriteLine ();
      }
   }

   static void ProcessSheetMetal (string name) {
      LoadSMDict ();
      if (!mDict.TryGetValue (name, out var info)) Move (name, "SM-NOT");

      try {
         var file = $"W:\\STEP\\{name}.stp";
         var sr = new STEPReader (file);
         var model = sr.Load ();
         var res1 = new SheetMetalizer (model).Process ();
         if (res1.IsErr) { Move (name, "SM-THICKEN"); return; }
         var shmodel = res1.Value;
         if (shmodel.Ents.OfType<E3Flat> ().Count () != info.Planes) { Move (name, "SM-ENTS"); return; }
         if (shmodel.Ents.OfType<E3Flex> ().Count () != info.Flexes) { Move (name, "SM-ENTS"); return; }

         var res2 = new Unfolder (shmodel).Process ();
         if (res2.IsErr) { Move (name, "SM-UNFOLD"); return; }
         var dwg = res2.Value;
         if (dwg.Polys.Any (a => a.IsOpen)) { Move (name, "SM-UNFOLD"); return; }
         if (!dwg.MarkInOut ()) { Move (name, "SM-UNFOLD"); return; }
         if (info.Forms > 0) { Move (name, "SM-FORM"); return; }

         int cPolys = dwg.Polys.Count (), cBends = dwg.Ents.OfType<E2Bendline> ().Count ();
         var poly = dwg.Ents.OfType<E2Poly> ().Single (a => a.IsOuter);
         double peri = poly.Poly.GetPerimeter ();
         if (info.Polys != cPolys || info.Bends != cBends) { Move (name, "SM-ENTS"); return; }

         double err = info.Perimeter * 0.001;
         if (peri.EQ (info.Perimeter, err)) Move (name, "SM-PERFECT");
         Console.Write ($" {info.Perimeter} {peri.Round (3)}");
      } catch {
         Move (name, "SM-CRASH");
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

   static void GrabAssemblies (string name) {
      try {
         var file = $"W:\\STEP\\{name}.stp";
         var sr = new STEPReader (file);
         var model = sr.Load ();
         if (model.Blocks.Count <= 1) Move (name, "PERFECT");
      } catch {
         Move (name, "CRASH");
      }
   }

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
