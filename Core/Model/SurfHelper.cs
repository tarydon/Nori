// ────── ╔╗
// ╔═╦╦═╦╦╬╣ SurfHelper.cs
// ║║║║╬║╔╣║ Implements SurfaceMesher
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori;

#region class SurfaceMesher ------------------------------------------------------------------------
/// <summary>This computes a Mesh3 for a surface</summary>
/// NOTE: This is a placeholder. Since it generates a 2D tessellation and subdivides that to 
/// create a 3D tessellation, it does not generate high quality meshes in general. We keep this
/// here for now until we implement this better
class SurfaceMesher (E3Surface surf) {
   // Methods ------------------------------------------------------------------
   public Mesh3 Build (ETess eTess) {
      // First, we flatten each trimming curve into the UV space, and compute a
      // 2D triangular tessellation in the UV space. At this point, we compute the
      // following set of data:
      mTolerance = Lib.TessChord[(int)eTess];
      List<Point3> pts = [];  // Discretization of all the trimming curves of the surface
      List<int> splits = [0]; // Split points that divide pts into individual contours
      foreach (var contour in mSurf.Contours) {
         int a = pts.Count;
         contour.Discretize (pts, eTess);
         int b = pts.Count; splits.Add (b);
      }
      // Now we can use the 2D tessellator to compute the following:
      var uvs = pts.Select (mSurf.GetUV).ToList (); // Same as the set of pts, flattened to UV space
      var tris = GetUVTessellation (uvs, splits);
      pts.Clear ();
      for (int i = 0; i < uvs.Count; i++) {
         var uv = uvs[i];
         pts.Add (mSurf.GetPoint (uv.X, uv.Y));
      }

      // The UV tessellation will have some triangles, but not all of them can directly be lofted
      // and used in the 3D. Some of them will need to be further subdivided into smaller triangles
      // (to cope with the curvature)
      for (int i = 0; i < uvs.Count; i++) {
         Point2 uv = uvs[i];
         mNodes.Add (new (uv, (Point3f)pts[i], mSurf.GetNormal (uv.X, uv.Y)));
      }
      for (int i = 0; i < tris.Count; i += 3)
         AddTriangle (tris[i], tris[i + 1], tris[i + 2], 0);

      // Add the wires
      mWires.Clear ();
      for (int i = 1; i < splits.Count; i++) {
         (int a, int b) = (splits[i - 1], splits[i]);
         mWires.Add (a);
         for (int j = a + 1; j < b; j++) mWires.AddM (j, j);
         mWires.Add (a);
      }

      // The AddTriangle calls above are all potentially recursive, subdividing the input
      // fed in into smaller and smaller triangles until each one is sufficiently flat
      // (to within the tessellation error we specify). As additional nodes are added in,
      // the nodes array gets expanded and the final set of triangles is stored in 'triangles'.
      // Note that the wires[] array is still valid into this expanded set of nodes, since
      // that is made up of the original boundary edges only (and not one of the interior
      // nodes we added as a part of curvature subdivision).
      var mnodes = mNodes.Select (a => new Mesh3.Node (a.Pos, a.Normal)).ToImmutableArray ();
      return new Mesh3 (mnodes, [.. mTris], [.. mWires]);
   }

   // Implementation -----------------------------------------------------------
   void AddTriangle (int a, int b, int c, int level) {
      if (level >= MAXLEVEL) {
         mTris.Add (a); mTris.Add (b); mTris.Add (c);
         return;
      }

      // Take each of the midpoints and see which one has the worst deviation,
      // that will be where we split
      Node na = mNodes[a], nb = mNodes[b], nc = mNodes[c];
      Point2 p2ab = na.UV.Midpoint (nb.UV), p2bc = nb.UV.Midpoint (nc.UV), p2ca = nc.UV.Midpoint (na.UV);
      if (level == 0) {
         Vector3 va = (Vector3)(nb.UV - na.UV), vb = (Vector3)(nc.UV - nb.UV);
         double area = (va * vb).LengthSq;
         if (area < Lib.Epsilon) return;
      }
      Point3 p3ab = mSurf.GetPoint (p2ab.X, p2ab.Y), p3bc = mSurf.GetPoint (p2bc.X, p2bc.Y), p3ca = mSurf.GetPoint (p2ca.X, p2ca.Y);
      double dab = Dist (p3ab, na.Pos, nb.Pos), dbc = Dist (p3bc, nb.Pos, nc.Pos), dca = Dist (p3ca, nc.Pos, na.Pos);

      if (dab > mTolerance && dbc > mTolerance && dca > mTolerance) {   // Split into 4 triangles
         int ab = AddNode (p2ab, p3ab), bc = AddNode (p2bc, p3bc), ca = AddNode (p2ca, p3ca);
         AddTriangle (a, ab, ca, level + 1); AddTriangle (b, bc, ab, level + 1);
         AddTriangle (c, ca, bc, level + 1); AddTriangle (ab, bc, ca, level + 1);
      } else if (dab >= dbc && dab >= dca && dab > mTolerance) {   // Try splitting ab
         int n = AddNode (p2ab, p3ab);
         AddTriangle (a, n, c, level + 1); AddTriangle (n, b, c, level + 1);
      } else if (dbc >= dab && dbc >= dca && dbc > mTolerance) {    // Try splitting bc
         int n = AddNode (p2bc, p3bc);
         AddTriangle (a, b, n, level + 1); AddTriangle (n, c, a, level + 1);
      } else if (dca >= dab && dca >= dbc && dca > mTolerance) {    // Try splitting ca
         int n = AddNode (p2ca, p3ca);
         AddTriangle (a, b, n, level + 1); AddTriangle (n, b, c, level + 1);
      } else {       // No splitting required, triangle is flat enough to add
         mTris.Add (a); mTris.Add (b); mTris.Add (c);
      }

      static double Dist (Point3 pt, Point3f a, Point3f b)
         => pt.DistToLine ((Point3)a, (Point3)b);
   }

   int AddNode (Point2 uv, Point3 pt) {
      if (mCache.TryGetValue (uv, out int n)) return n;
      mNodes.Add (new (uv, (Point3f)pt, mSurf.GetNormal (uv.X, uv.Y)));
      mCache.Add (uv, n = mNodes.Count - 1);
      return n;
   }
   readonly Dictionary<Point2, int> mCache = new (new PointComparer (1e-6));

   List<int> GetUVTessellation (List<Point2> pts, List<int> splits) {
      // First, adjust the list of UV points so we wrap around correctly in U or V, 
      // depending on the type of surface
      if (mSurf.IsUCyclic) AdjustCyclic (pts, splits, true);
      if (mSurf.IsVCyclic) AdjustCyclic (pts, splits, false);
      if (splits.Count > 2) goto Fallback;

      if (!mSurf.IsULinear && !mSurf.IsVLinear) {
         List<int>? tris = new QuiltTessellator (mSurf, pts).Process ();
         if (tris != null) { mSurf.IsFastTess = true; MAXLEVEL = -1; return tris; }
      }

      if (mSurf is E3Cylinder or E3SweptSurface or E3SpunSurface or E3Torus or E3Cone) {
         // We want to try and do a 'vertical bias' tessellation
         List<int> tris = [];
         bool flipped = mSurf is E3Cylinder cyl && cyl.IsNormalFlipped;

         if (VertTessellate (pts.AsSpan (), tris)) {
            // If we're doing this simplified tessellation of a cylinder, we don't need any further
            // subdivision of the output triangles, so set MAXLEVEL to -1 to disable any 
            // subdivisions
            if (mSurf is E3Cylinder or E3SweptSurface or E3Cone) MAXLEVEL = -1; 
            mSurf.IsFastTess = true; 
            return tris;
         }
      }

   Fallback:
      return Lib.Tessellate (pts, splits);  // The indices (taken 3 at a time) forming the tessellation in UV space
   }

   static void AdjustCyclic (List<Point2> pts, List<int> splits, bool uValue) {
      // If the surface is cyclic in U or V, we ensure that no two successive points
      // in the contour are more than PI apart (correct wrap-around, locality of phase)
      double mid = 0, min = 1e9, max = -min;
      for (int i = 0; i < splits.Count - 1; i++) {
         int a = splits[i], b = splits[i + 1];
         for (int j = a; j < b; j++) {
            double d = uValue ? pts[j].X : pts[j].Y;
            if (d < mid - Lib.PI) d += Lib.TwoPI;
            else if (d > mid + Lib.PI) d -= Lib.TwoPI;
            if (uValue) pts[j] = new (d, pts[j].Y);
            else pts[j] = new (pts[j].X, d);
            min = Math.Min (min, d); max = Math.Max (max, d);
            mid = d;
         }
         mid = (min + max) / 2;
      }
   }

   // This does a 'vertically biased' triangulation of a simple CCW polygon
   // without holes, sweeping from left to right. 
   static bool VertTessellate (ReadOnlySpan<Point2> pts, List<int> tris) {
      // Find the leftmost vertex, preferring the upper one
      int left = 0, n = pts.Length;
      if (pts[0].EQ (pts[n - 1])) n--;
      for (int i = 1; i < n; i++) {
         Point2 p = pts[i], q = pts[left];
         if (p.X < q.X || (p.X == q.X && p.Y > q.Y)) left = i;
      }

      // Initialize the front
      int t = left, b = left;
      if (pts[Prev (left)].X < pts[Next (left)].X) t = Prev (left);
      else b = Next (left);
      int sign = (pts[t].Y < pts[b].Y) ? -1 : 1;

      // Sweep rightwards, preferring the leftmost candidate
      for (int i = 0; i < n - 2; i++) {
         int t0 = Prev (t), b1 = Next (b);
         Point2 a = pts[t], c = pts[b];
         bool top = pts[t0].X <= pts[b1].X;
         int k = top ? t0 : b1;

         // If obstructed, try advancing the opposite chain
         if (!Valid (a, c, pts[k])) {
            top = !top;
            k = top ? t0 : b1;
            if (!Valid (a, c, pts[k])) return false; 
         }

         tris.Add (t); tris.Add (b); tris.Add (k);
         if (top) t = k; else b = k;
      }
      return true;

      // Helpers ....................................................
      int Prev (int i) => i == 0 ? n - 1 : i - 1;
      int Next (int i) => i == n - 1 ? 0 : i + 1;

      [MethodImpl (MethodImplOptions.AggressiveInlining)]
      bool Valid (Point2 a, Point2 b, Point2 c) 
         => sign * ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X)) > 0;
   }

   // Nested types -------------------------------------------------------------
   public readonly struct Node (Point2 uv, Point3f pos, Vec3H normal) {
      public readonly Point2 UV = uv;
      public readonly Point3f Pos = pos;
      public readonly Vec3H Normal = normal;
   }

   // Private data -------------------------------------------------------------
   readonly List<Node> mNodes = [];
   readonly List<int> mTris = [];
   readonly List<int> mWires = [];
   int MAXLEVEL = 10;
   readonly E3Surface mSurf = surf;
   double mTolerance;
}
#endregion

class QuiltTessellator {
   public QuiltTessellator (E3Surface surf, List<Point2> pts) { 
      mSurf = surf; mBound = new (mPts = pts); mBoundary = new Node[mPts.Count];
   }
   readonly E3Surface mSurf;
   readonly List<Point2> mPts;
   Node[] mBoundary;
   readonly Bound2 mBound;

   public List<int>? Process () {
      if (!Prepare ()) return null;
      MakeGrid ();
      MakeTriangles ();
      return mTris;
   }

   bool Prepare () {
      // First, check if the set of points lies on a rectangular boundary
      int anchor = -1;
      double xm = mBound.Width / mPts.Count, ym = mBound.Height / mPts.Count;
      double left = mBound.X.Min + xm, right = mBound.X.Max - xm, bottom = mBound.Y.Min + ym, top = mBound.Y.Max - ym;
      for (int i = 0; i < mPts.Count; i++) {
         Point2 pt = mPts[i];
         int mask = 0;  // Bits 0..3 used for L R B T
         if (pt.X < left) mask |= 1; else if (pt.X > right) mask |= 2;
         if (pt.Y < bottom) mask |= 4; else if (pt.Y > top) mask |= 8;
         if (mask == 0) return false;
         if (mask == 5) {
            if (anchor != -1) return false;
            anchor = i;
         }
      }

      // Now, anchor is the bottom left corner point. Check if the points are
      // rotated the wrong way around by checking the next point
      int n = mPts.Count;
      Point2 p0 = mPts[anchor], p1 = mPts[(anchor + 1) % n], p2;
      if (p1.Y - p0.Y > p1.X - p0.X) { mPts.Reverse (); anchor = mPts.Count - anchor - 1; }
      var tmpPts = mPts.Roll (anchor).ToList (); mPts.Clear (); mPts.AddRange (tmpPts);

      // Evaluate the boundary nodes
      for (int i = 0; i < n; i++) mBoundary[i] = new Node (mSurf, mPts[i], i);

      // Compute the 4 legs (bottom, right, top, left)
      int tmp = 1;
      p0 = mPts[0]; p1 = mPts[1]; p2 = mPts[2];
      for (int i = 1; i < mPts.Count; i++) {
         double cos = (p1 - p0).CosineTo (p2 - p1);
         if (cos < 0.5) {
            if (tmp == 4) return false;
            mCorners[tmp++] = i; 
         }
         p0 = p1; p1 = p2; p2 = tmpPts[(i + 2) % n];
      }
      return true;
   }

   void MakeGrid () {
      int n = mPts.Count, cBot = mCorners[1], cTop = mCorners[3] - mCorners[2],
          cLeft = mCorners[0] + n - mCorners[3], cRight = mCorners[2] - mCorners[1];
      mXDivs = Math.Max (cBot, cTop); mYDivs = Math.Max (cLeft, cRight);
      mXDivs = (1 - 1.0 / (mYDivs + 1)).Along (Math.Min (cBot, cTop), mXDivs).RoundN ();
      mYDivs = (1 - 1.0 / (mXDivs + 1)).Along (Math.Min (cLeft, cRight), mYDivs).RoundN ();
      mGrid = new Node[(mXDivs + 1) * (mYDivs + 1)];

      int idx = 0; 
      double dx = mBound.X.Length / mXDivs, dy = mBound.Y.Length / mYDivs;
      for (int y = 0; y <= mYDivs; y++) {
         for (int x = 0; x <= mXDivs; x++) {
            Point2 uv = new (mBound.X.Min + dx * x, mBound.Y.Min + dy * y);
            if (y == 0) AddSnap (uv, 0, mCorners[1]);
            else if (y == mYDivs) AddSnap (uv, mCorners[2], mCorners[3]);
            else if (x == 0) AddSnap (uv, mCorners[3], n - 1);
            else if (x == mXDivs) AddSnap (uv, mCorners[1], mCorners[2]);
            else mGrid[idx] = new Node (mSurf, uv, -1);
            idx++;
         }
      }

      // Helpers ...........................................
      void AddSnap (Point2 uv, int a, int b) {
         double min = double.MaxValue; int iBest = 0;
         Point3f pos = (Point3f)mSurf.GetPoint (uv);
         for (int i = a; i <= b; i++) {
            double dist = pos.DistToSq (mBoundary[i].Pos);
            if (dist < min) { min = dist; iBest = i; if (min.IsZero ()) break; }
         }
         mGrid[idx] = mBoundary[iBest];
      }
   }

   List<int> mTris = [];

   void MakeTriangles () {
      int dy = mXDivs + 1;
      Dwg2 dwg = new ();
      for (int y = 0; y < mYDivs; y++) {
         int x0 = y * dy;
         for (int x = 0; x < mXDivs; x++) {
            int a = x0 + x, b = a + 1, c = a + dy + 1, d = a + dy;
            if (x == mXDivs - 1) DoQuad (b, c, d, a);
            else if (y == mYDivs - 1) DoQuad (c, d, a, b, true);
            else if (y == 0) DoQuad (a, b, c, d);
            else if (x == 0) DoQuad (d, a, b, c);
            else DoQuad (a, b, c, d);
         }
      }
      for (int i = 0; i < mTris.Count; i += 3) {
         Point2 a = mPts[mTris[i]], b = mPts[mTris[i + 1]], c = mPts[mTris[i + 2]];
         dwg.Add (Poly.Lines ([a, b, c], true));
      }

      void DoQuad (int a, int b, int c, int d, bool dump = false) {
         ref Node n0 = ref mGrid[a], n1 = ref mGrid[b], n2 = ref mGrid[c], n3 = ref mGrid[d];
         if (n0.N != -1 && n1.N > n0.N + 1) {
            Lib.Check (n1.N == n0.N + 2);
            int p = AddNode (ref n0); n0 = ref mBoundary[n0.N + 1]; 
            int q = AddNode (ref n0); int r = AddNode (ref n3);
            AddTri (p, q, r);
         }
         double d1 = n0.Pos.DistToSq (n2.Pos), d2 = n1.Pos.DistToSq (n3.Pos);
         if (d1 < d2 * 1.05) {
            AddTri (AddNode (ref n0), AddNode (ref n1), AddNode (ref n2));
            AddTri (AddNode (ref n0), AddNode (ref n2), AddNode (ref n3));
         } else {
            AddTri (AddNode (ref n1), AddNode (ref n3), AddNode (ref n0));
            AddTri (AddNode (ref n1), AddNode (ref n2), AddNode (ref n3));
         }
      }

      int AddNode (ref Node node) {
         if (node.N == -1) { node.N = mPts.Count; mPts.Add (node.UV); }
         return node.N;
      }

      void AddTri (int a, int b, int c) {
         if (a == b || b == c || a == c) return;
         mTris.Add (a); mTris.Add (b); mTris.Add (c);
      }

      var ents = dwg.Ents.Select (a => a * Matrix2.Scaling (10)).ToList ();
      dwg.Ents.Clear (); dwg.Ents.AddRange (ents);
      DXFWriter.Save (dwg, "c:/etc/test.dxf");
      // System.Diagnostics.Process.Start ("flux.exe", "c:/etc/test.dxf");
   }

   [InlineArray (4)] struct Int4 { int _elem0; }
   Node[] mGrid = [];

   struct Node {
      public Node (E3Surface surf, Point2 uv, int n) {
         UV = uv; N = n;
         Pos = (Point3f)surf.GetPoint (uv); Vec = (Vec3H)surf.GetNormal (uv);
      }

      public override string ToString () => $"{N} {UV}";

      public readonly Point2 UV;
      public readonly Point3f Pos;
      public readonly Vec3H Vec;
      public int N;
   }

   Int4 mCorners;
   int mXDivs, mYDivs;
}
