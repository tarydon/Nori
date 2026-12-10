using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Nori;
namespace STEPFlat;

public partial class MainWindow : Window {
   public MainWindow () {
      Lib.Init ();
      Lib.Tessellate = Tess2D.Process;
      InitializeComponent ();
      mContent.Child = WPFHost.Init (this, OnLuxReady);

      mOpen.Click += (s, e) => DoFileOpen ();
      mOpenFlux.Click += (s, e) => DoOpenInFlux ();
      mExit.Click += (s, e) => Close ();
      mTree.SelectedItemChanged += (s, e) => OnBlockSelected ();
   }

   // Implementation -----------------------------------------------------------
   void DoFileOpen () {
      var ofd = new OpenFileDialog { Filter = "All Files|*.*" };
      if (ofd.ShowDialog () == true) LoadFile (ofd.FileName);
   }

   void DoOpenInFlux () {
      Process.Start ("flux.exe", mFile);
   }

   void LoadBlocks () {
      Queue<(IReadOnlyList<Ent3> Ents, TreeViewItem TV)> todo = []; 
      var root = new TreeViewItem { Header = "ROOT", IsExpanded = true };
      mTree.Items.Clear (); mTree.Items.Add (root);
      todo.Enqueue ((mModel.Ents, root));

      while (todo.TryDequeue (out var tup)) {
         HashSet<Block3> done = [];
         foreach (var ent in tup.Ents.OfType<E3Insert> ()) {
            var block = ent.Block;
            if (done.Add (block)) {
               var item = new TreeViewItem { Header = block.Name, IsExpanded = true };
               tup.TV.Items.Add (item); todo.Enqueue ((block.Ents, item));
            }
         }
      }
   }

   void LoadFile (string file) {
      var sr = new STEPReader (mFile = file);
      // sr.ColorBlocksRandom = true;
      mModel = sr.Load ();
      Lux.UIScene = new ModelScene (mModel);
      Lib.Trace ($"Loaded {System.IO.Path.GetFileName (file)}");
      LoadBlocks (); 
   }
   string mFile = "";
   Model3 mModel = new ();

   void OnBlockSelected () {
      var tvi = (TreeViewItem)mTree.SelectedItem;
      if (mTree.Items[0] == tvi) {
         Lux.UIScene = new ModelScene (mModel);
      } else {
         Block3 block = mModel.Blocks.First (a => a.Name == (string)tvi.Header);
         mModel.DeepEnumEnts ().ForEach (a => a.IsSelected = false);
         if (block.Ents.Any (a => a is E3Insert)) {
            // If this has some sub-elements, it is not a leaf - we simply highlight
            // this in the model
            Lux.UIScene = new ModelScene (mModel);
            mModel.DeepEnumEnts ().OfType<E3Insert> ()
                  .Where (a => a.Block == block)
                  .ForEach (a => a.IsSelected = true);
         } else {
            if (!mModelDict.TryGetValue (block, out var model)) {
               model = new Model3 ();
               model.Ents.AddRange (block.Ents);
               mModelDict[block] = model;
               var res1 = new SheetMetalizer (model).Process ();
               if (res1.IsErr) Lib.Trace (res1.Error);
               else {
                  var shmodel = res1.Value;
                  var res2 = new Unfolder (shmodel).Process ();
                  if (res2.IsErr) Lib.Trace (res2.Error);
                  else mDwgDict[block] = res2.Value;
                  DXFWriter.Save (res2.Value, "c:/etc/test.dxf");
               }
            }
            if (mDwgDict.GetValueOrDefault (block) is { } dwg)
               Lux.UIScene = new DwgScene (dwg);
            else 
               Lux.UIScene = new ModelScene (model);
         }
      }
   }
   Dictionary<Block3, Model3> mModelDict = [];
   Dictionary<Block3, Dwg2> mDwgDict = [];

   void OnLuxReady () {
      new SceneManipulator ();
      Lib.Tracer = TraceVN.Print;
      TraceVN.TextColor = Color4.DarkBlue;
      Lux.UIScene = new Scene2 (Bgrd, new Bound2 (0, 0, 100, 100), null);
      LoadFile ("c:\\etc\\STEPFLAT\\S00765.stp");
   }

   public static Color4 Bgrd = Color4.Gray (208);
}