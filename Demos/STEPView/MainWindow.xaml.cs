using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using Nori;
namespace STEPView;

/// <summary>Interaction logic for MainWindow.xaml</summary>
public partial class MainWindow : Window {
   public MainWindow () {
      Lib.Init ();
      Lib.Tessellate = Tess2D.Process;
      InitializeComponent ();
      mContent.Child = WPFHost.Init (this, OnLuxReady);
      mOpen.Click += (s, e) => DoFileOpen ();
      mOpenFlux.Click += (s, e) => DoOpenInFlux ();
      mExit.Click += (s, e) => Close ();
      mList.ItemsSource = Directory.GetFiles (mRoot, "*.stp")
                                   .Select (a => new FileInfo (a))
                                   .OrderBy (a => a.Length)
                                   .Select (a => a.Name)
                                   .ToList ();
      mList.SelectionChanged += (s, e) => OnFileSelected ();
      mLegend.Text = """
         G : GOOD
         B : BAD
         N : SM-NOT
         U : SM-THICKEN
         
         F : Open in Flux
         2 : Drawing
         3 : Sheet-Metalize
         A : Toggle selection
         W : Toggle wireframe
         Del : Delete surface
         Esc : Exit
         """;
      Title = "STEP-Viewer: " + mList.Items.Count + " files";
      Focus ();
   }
   string mRoot = "W:\\STEP";

   protected override void OnKeyDown (KeyEventArgs e) {
      switch (e.Key) {
         case Key.G: MoveTo ("GOOD"); break;
         case Key.B: MoveTo ("BAD"); break;
         case Key.U: MoveTo ("SM-THICKEN"); break;
         case Key.N: MoveTo ("SM-NOT"); break;
         case Key.F: DoOpenInFlux (); break;

         case Key.A: (Lux.UIScene as STEPScene)?.ToggleSelection (); break;
         case Key.D3:
            var res1 = new SheetMetalizer (mModel).Process ();
            if (res1.IsOk) {
               var shmodel0 = res1.Value;
               Lux.UIScene = new STEPScene (shmodel0, false);
               Lib.Trace ("Sheet-metalized");
            } else
               Lib.Trace (res1.Error);
            break;
         case Key.D2:
            var res2 = new SheetMetalizer (mModel).Process ();
            if (res2.IsOk) {
               var shmodel = res2.Value;
               var res3 = new Unfolder (shmodel).Process ();
               if (res3.IsOk) {
                  var dwg = res3.Value;
                  Lux.UIScene = new DwgScene (dwg);
                  mStatus.Text = dwg.Bound.ToString ();
               } else {
                  Lib.Trace (res3.Error);
                  break;
               }
            } else {
               Lib.Trace (res2.Error);
               break;
            }
            break;
         case Key.Escape: Close (); break;
         case Key.Delete: (Lux.UIScene as STEPScene)?.DeleteSelected ();
            break;
         case Key.W: mWireframe = !mWireframe; Load (mFile, true);  break;
      }

      void MoveTo (string dir) {
         Directory.CreateDirectory ($"W:\\STEP\\{dir}");
         File.Move (mFile, $"W:\\STEP\\{dir}\\{Path.GetFileName (mFile)}");
         Lib.Trace ($"Moved {Path.GetFileName (mFile)} to {dir}");
         if (mList.SelectedIndex == mList.Items.Count - 1) Close ();
         mList.SelectedIndex += 1;
         mList.ScrollIntoView (mList.SelectedItem);
      }
   }
   bool mWireframe = false;

   void OnFileSelected () {
      try {
         Load ($"{mRoot}\\{mList.SelectedItem}");
      } catch (Exception e) {
         Lux.UIScene = new Scene3 (Color4.Gray (208), new Bound3 (Point3.Zero, new Point3 (1, 1, 1)), TraceVN.It);
         Lib.Trace (e);
      }
   }

   void DoFileOpen () {
      var ofd = new OpenFileDialog { Filter = "All Files|*.*" };
      if (ofd.ShowDialog () == true) Load (ofd.FileName);
   }

   void DoOpenInFlux () {
      Process.Start ("flux.exe", mFile);
   }

   void Load (string file, bool preserve = false) {
      if (!File.Exists (file)) {
         Lib.Trace ($"File missing: {file}");
         return;
      }
      E3Surface.MeshQuality = ETess.Medium;
      TraceVN.It.Clear ();
      Lib.Whiteboard["FILENAME"] = Path.GetFileNameWithoutExtension (file);
      var sw = new Stopwatch ();
      var sr = new STEPReader (mFile = file);
      // sr.OnlyTheseFaces.AddM (15973);
      sr.ImportSpaceCurves = false;
      var model = sr.Load ();
      var loadTime = sw.ElapsedMilliseconds;
      mModel = model;

      int tris = 0;
      foreach (var es in model.Ents.OfType<E3Surface> ())
         tris += es.Mesh.Triangle.Length / 3;
      mModel.Ents.Where (a => a is E3SweptSurface).ForEach (a => a.IsSelected = true);

      Vector2 pan = Vector2.Zero;
      double xr = 0, zr = 0, zoom = 0;
      if (preserve) {
         Scene3 sc = (Scene3)Lux.UIScene!;
         (xr, zr) = sc.Viewpoint; zoom = sc.ZoomFactor; pan = sc.PanVector;
      }
      Lux.UIScene = new STEPScene (model, mWireframe);
      if (preserve) {
         Scene3 sc = (Scene3)Lux.UIScene!;
         sc.Viewpoint = (xr, zr); sc.ZoomFactor = zoom; sc.PanVector = pan;
      }

      var dv = model.Bound.DiagVector;
      mStatus.Text = $"{dv.X.RoundN ()} x {dv.Y.RoundN ()} x {dv.Z.RoundN ()}";
      // sr.PrintAssembly ();

      foreach (var block in model.Blocks) 
         Lib.Trace ($" BLOCK '{block.Name}', {block.Ents.Count} ents");
      if (mModel.Props.GetValueOrDefault ("NAME") is { } s)
         Lib.Trace ($"Name: {s}");
   }
   Model3 mModel = new ();
   string mFile = "";

   static bool Same (string d1, string d2) {
      if (d1 == d2) return true;
      var w1 = d1.Split ('\n'); var w2 = d2.Split ('\n');
      if (w1.Length != w2.Length) return false;
      for (int i = 0; i < w1.Length; i++) {
         if (w1[i] == w2[i]) continue;
         string s1 = w1[i].Trim (), s2 = w2[i].Trim ();
         if (s1.StartsWith ("BOUND:") && s2.StartsWith ("BOUND:")) {
            int[] a = [.. s1[6..].Split ('x').Select (int.Parse)];
            int[] b = [.. s2[6..].Split ('x').Select (int.Parse)];
            bool same = true;
            for (int j = 0; j < 3; j++)
               if (Math.Abs (a[j] - b[j]) > 1) same = false;
            if (same) continue;
         }
         return false;
      }
      return true;
   }

   void OnLuxReady () {
      new SceneManipulator ();
      TraceVN.TextColor = Color4.Black;
      TraceVN.HoldTime = 20;
      Lib.Tracer = TraceVN.Print;
      mList.SelectedIndex = 0;
      //Load ("W:\\STEP\\S00654.stp");
   }
}

// -------------------------------------------------------------------------------------------------
class STEPScene : Scene3 {
   public STEPScene (Model3 model, bool wireframe) {
      BgrdColor = new Color4 (200, 170, 140);
      Bound = (mModel = model).Bound;
      mTessView = new (model);
      List<VNode> set = [new Model3VN (model), TraceVN.It, mTessView];
      if (wireframe) set.Add (new TessViewer (model));
      Root = new GroupVN (set);
   }

   public void ToggleSelection () {
      mSelected.Clear ();
      foreach (var ent in mModel.Ents) {
         if (ent.IsSelected) ent.IsSelected = false;
         else { ent.IsSelected = true; mSelected.Add (ent); }
      }
   }

   public void DeleteSelected () {
      foreach (var ent in mSelected) mModel.Ents.Remove (ent);
      mSelected.Clear ();
      Bound = mModel.Bound; ZoomExtents ();
   }

   void DumpFlex (E3Flex flex) {
      Lib.Trace ($"FLEX #{flex.Id}");
      foreach (var seg in flex.Shape[0].Segs)
         Lib.Trace (seg);
   }

   void DumpFlat (E3Flat flat) {
      Lib.Trace ($"FLAT #{flat.Id}");
      foreach (var seg in flat.Shape[0].Segs)
         Lib.Trace (seg);
   }

   public override void Picked (VNode node) {
      base.Picked (node);
      var obj = node.Obj;
      if (obj is E3Flex flex) { DumpFlex (flex); return; }
      if (obj is E3Flat flat) { DumpFlat (flat); return; }
      if (obj is E3Surface ent) {
         var raw = CurlWriter.SaveToByteArray (obj);
         var str = Encoding.UTF8.GetString (raw);

         StringBuilder sb = new ();
         if (ent.IsFastTess) sb.AppendLine ("**FastTess**");
         foreach (var con in ent.Contours) {
            sb.AppendLine ("Contour");
            Point3 pt = con.Curves[^1].End;
            foreach (var edge in con.Curves) {
               sb.Append ($"{edge.Start.DistTo (pt).Round (1)}   ");
               sb.AppendLine ($"  {edge}");
               pt = edge.End;
            }
         }
         if (ent is E3NurbsSurface nurb) {
            int u = nurb.UCtl, v = nurb.VCtl;
            sb.AppendLine ($"Control: {u} x {v}");
         }
         if (ent is E3SweptSurface swept) 
            sb.AppendLine ($"Genetrix: {swept.Generatrix}");
         var str2 = sb.ToString ();
         Lib.Trace (str2);

         mSelected.ForEach (a => a.IsSelected = false); mSelected.Clear ();
         ent.IsSelected = true; mSelected.Add (ent);
         mTessView.Ents = [.. mSelected.OfType<E3Surface> ()];
      }
   }

   readonly Model3 mModel;
   readonly List<Ent3> mSelected = [];
   TessViewer mTessView;
}

// TessViewer --------------------------------------------------------------------------------------
class TessViewer : VNode {
   public TessViewer (Model3 model) : base (model) { Streaming = true; }

   public E3Surface[] Ents { set { mEnts = value; Redraw (); } }
   E3Surface[] mEnts = [];
   List<Vec3F> mWire = [];

   public override void SetAttributes () {
   }

   public override void Draw () {
      mWire.Clear ();
      Lux.Color = Color4.Gray (64);
      Lux.LineWidth = 1f;
      foreach (var ec in mEnts) {
         var mesh = ec.Mesh;
         var nodes = mesh.Vertex;
         var tris = mesh.Triangle;
         for (int i = 0; i < tris.Length; i += 3) {
            for (int j = 0; j < 3; j++) {
               int k = (j + 1) % 3;
               int a = tris[i + j], b = tris[i + k];
               if (a < b) { mWire.Add (nodes[a].Pos); mWire.Add (nodes[b].Pos); }
            }
         }
      }
      Lux.Lines (mWire.AsSpan ());

      Lux.Color = Color4.Yellow;
      Lux.PointSize = 6f;
      foreach (var nurb in mEnts.OfType<E3NurbsSurface> ()) {
         Lux.Points (nurb.Ctrl.Select (a => (Vec3F)a).ToArray ());
         
         List<Point3> pts = [];
         nurb.Contours[0].Discretize (pts, ETess.VeryFine);
         List<Point2> uvs = [.. pts.Select (nurb.GetUV)];
         Dwg2 dwg = new ();
         dwg.Add (Poly.Lines (uvs, true));
         uvs.ForEach (dwg.Add);

         foreach (var pt in nurb.Ctrl) {
            var uv = nurb.GetUV (pt);
            dwg.Add (uv);
         }

         DXFWriter.Save (dwg, "c:/etc/test.dxf");

         
      }
   }
}
