using System.Diagnostics;
using System.Windows;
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
   }

   // Implementation -----------------------------------------------------------
   void DoFileOpen () {
      var ofd = new OpenFileDialog { Filter = "All Files|*.*" };
      if (ofd.ShowDialog () == true) LoadFile (ofd.FileName);
   }

   void DoOpenInFlux () {
      Process.Start ("flux.exe", mFile);
   }

   void LoadTree () {
      mTree.Items.Clear ();
   }

   void LoadFile (string file) {
      var sr = new STEPReader (mFile = file);
      sr.ColorBlocksRandom = true;
      mModel = sr.Load ();
      sr.PrintAssembly ();
      Lux.UIScene = new SurfScene (mModel);
      Lib.Trace ($"Loaded {System.IO.Path.GetFileName (file)}");
      LoadTree (); 
   }
   string mFile = "";
   Model3 mModel = new ();

   void OnLuxReady () {
      new SceneManipulator ();
      Lib.Tracer = TraceVN.Print;
      TraceVN.TextColor = Color4.DarkBlue;
      Lux.UIScene = new Scene2 (Bgrd, new Bound2 (0, 0, 100, 100), null);
      LoadFile ("c:\\etc\\JAPAN\\X4171006000.stp");
   }

   public static Color4 Bgrd = Color4.Gray (208);
}