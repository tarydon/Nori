// ────── ╔╗
// ╔═╦╦═╦╦╬╣ STEPBuild.cs
// ║║║║╬║╔╣║ Implements the 'Build' routines of STEPReader
// ╚╩═╩═╩╝╚╝ ──────────────────────────────────────────────────────────────────────────────────────-
using Nori.STEP;
namespace Nori;
using static Nori.STEP.EKind;

#region class STEPReader ---------------------------------------------------------------------------
// Continuation of the STEPReader class - build routines are here
public partial class STEPReader {
   // Internal routine used to build the Model3
   void Build () {
      mModel.FromSTEP = true;
      // First tis attempts to build a trivial (non-assembly) model, if that is
      // what it is
      if (BuildTrivial ()) return;
      // If that fails, we build the assembly
      BuildAssembly ();
   }

   // This builds the trivial case where there is only one ADVANCED_BREP_SHAPE_REPRESENTATION. 
   bool BuildTrivial () {
      // From this ABSR, we can get the context that provides us the units to use for this model
      var shapeReps = ShapeRepr.Where (a => a.Kind == ADVANCED_BREP_SHAPE_REPRESENTATION).ToList ();
      if (shapeReps.Count != 1) return false;
      int nContext = shapeReps[0].Context;

      // Let's try to figure out a reasonable name. If there is only one PRODUCT, this is trivial.
      // But if we have ASSEMBLY('CAMEL')->PART('LION'), then should we name the model CAMEL or LION?
      // It's an arbitrary decision, so we just break the tie by picking the shorter name of the two.
      // Before that, we remove some common suffixes / prefixes from the names list to narrow down our
      // choices. 
      var names = Product.Select (a => a.Name).Distinct ().ToList ();
      if (names.Count > 1) names.RemoveIf (a => a.EndsWith (" GEOMETRY", StringComparison.OrdinalIgnoreCase));
      if (names.Count > 1) names.RemoveIf (a => a.EndsWith ("_ASM", StringComparison.OrdinalIgnoreCase));
      if (names.Count > 1) names.RemoveIf (a => a.EqIC ("ROOT"));
      string name = names.MinBy (a => a.Length)!;

      // All these conditions are satisfied, we can make the model. Note that the ABSR may contain
      // multiple manifolds (all of whose entities are added into the model), and may also contain
      // an 'insertion coordinate system' which we ignore for now, since this is not being inserted
      // into any outer assembly. If the model does contain multiple manifolds, we set up the 
      // MultiBody flag for the model.
      var block = LoadShapeRep (name, shapeReps[0].Id);
      mModel.Ents.AddRange (block.Ents);
      if (!name.IsBlank () && name != "PART--DESC") mModel.SetProp ("NAME", name);
      if (mMultiBody) mModel.IsMultiBody = true;
      return true;
   }

   // Build implementation routines --------------------------------------------
   // Loads a free-space curve into the mEnts list
   void BContour (int curve) {
      if (!ImportSpaceCurves) return;
      var tup = Data[curve];
      List<Curve3> curves = [];

      double gap = Contour3.MAGIC_ContourGap / mScale;
      switch (tup.Kind) {
         case CARTESIAN_POINT: break;
         case COMPOSITE_CURVE:
            foreach (var n in Ints2[tup.Index]) {
               var oedge = OEdge[GetIndex (n, COMPOSITE_CURVE_SEGMENT)];
               var c1 = BTrimCurve (oedge.Edge);
               if (!AddCurve (c1)) { MakeContour (); AddCurve (c1); }
            }
            break;
         case TRIMMED_CURVE: curves.Add (BTrimCurve (curve)); break;
         default: throw new BadCaseException (tup.Kind);
      }
      MakeContour ();

      // Helper ............................................
      bool AddCurve (Curve3 c1, bool recurse = false) {
         // If no curves exist yet, we can add this one
         if (curves.Count == 0) { curves.Add (c1); return true; }
         // If this joins up nicely with the previous curve, we can add it in
         Curve3 c0 = curves[^1]; if (c0.End.EQ (c1.Start, gap)) { curves.Add (c1); return true; }
         // If we can get it working by flipping this, we can add it in
         if (c0.End.EQ (c1.End, gap)) { curves.Add (c1.Flipped ()); return true; }
         if (curves.Count > 1 || recurse) return false;

         // We might be able to fix by flipping the first curve
         if (c0.Start.EQ (c1.End) || c0.Start.EQ (c1.Start)) {
            curves[0] = c0.Flipped ();
            return AddCurve (c1, true);
         }
         return false;
      }

      void MakeContour () {
         if (curves.Count == 0) return;
         if (mScale != 1) {
            var xfm = Matrix3.Scaling (mScale);
            for (int i = 0; i < curves.Count; i++) curves[i] *= xfm;
         }
         mEnts.Add (new E3Contour (curve, new ([.. curves])));
         curves.Clear ();
      }
   }

   Curve3 BRawCurve (int curve) {
      var (kind, index) = Data[curve];
      switch (kind) {
         case LINE:
            Line line = Line[index];
            Point3 org = Point3[GetIndex (line.ROrigin, CARTESIAN_POINT)];
            Vector va = Vector[GetIndex (line.RVector, VECTOR)];
            Vector3 vec = Vector3[GetIndex (va.RDir, DIRECTION)] * va.Length;
            return new Line3 (0, org, org + vec);
         case B_SPLINE_CURVE_WITH_KNOTS:
            BSplineCurve spline = SplineCurve[index];
            mTmpPts.Clear (); mTmpDouble.Clear ();
            foreach (var n in spline.Pts) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
            var knots = GetKnots (spline.Multiplicities, spline.Knots);
            return new NurbsCurve3 (0, [.. mTmpPts], knots, []);
         case CIRCLE:
            Circle circle = Circle[index];
            CoordSystem cs0 = MakeCoordSys (circle.CoordSys);
            return new Arc3 (0, cs0, circle.Radius, Lib.TwoPI);
         case ELLIPSE:
            Ellipse ell = Ellipse[index];
            var cs = MakeCoordSys (ell.CoordSys);
            return new Ellipse3 (0, cs, ell.RMajor, ell.RMinor, 0, Lib.TwoPI);
         case COMPOUND: return DoNURBCurve (0, curve);
         case TRIMMED_CURVE: return BTrimCurve (curve);
         default: throw new BadCaseException (kind);
      }
   }

   Curve3 BTrimCurve (int curve) {
      var tcurve = TrimmedCurve[GetIndex (curve, TRIMMED_CURVE)];
      Curve3 untrimmed = BRawCurve (tcurve.Curve);
      var kind = Data[tcurve.Curve].Kind;
      bool flip = tcurve.Reverse;
      double t0 = GetT (untrimmed, tcurve.Start), t1 = GetT (untrimmed, tcurve.End);
      if (t1 < t0) {
         if (kind == CIRCLE) t1 += Lib.TwoPI;
         else { (t0, t1) = (t1, t0); flip = !flip; }
      }
      Curve3 trimmed = untrimmed;
      if (!untrimmed.Domain.EQ (new (t0, t1))) trimmed = untrimmed.Trimmed (t0, t1);
      if (flip) trimmed = trimmed.Flipped ();
      return trimmed;

      // Helpers ...........................................
      double GetT (Curve3 curve, TCNode node) {
         double t = node.Parameter;
         if (curve is Arc3) t *= mAngScale;
         if (!t.IsNan) return t;
         Point3 pt = Point3[GetIndex (node.Cartesian, CARTESIAN_POINT)];
         return curve.GetT (pt);
      }
   }

   Curve3 BCurveSeg (int seg) {
      var oedge = OEdge[GetIndex (seg, COMPOSITE_CURVE_SEGMENT)];
      return BTrimCurve (oedge.Edge);
   }

   void BShell (int nShell) {
      // First, try to get the units from the CONTEXT
      int start = mEnts.Count;
      if (Data[nShell].Kind == ORIENTED_CLOSED_SHELL) 
         nShell = OShell[Data[nShell].Index].Shell;
      var shell = Ints[GetIndex (nShell, CLOSED_SHELL, OPEN_SHELL)];
      foreach (var n in shell.Items) {
         if (OnlyTheseFaces.Count > 0 && !OnlyTheseFaces.Contains (n)) continue;
         if (DoFace (n) is { } ent) {
            if (TypeFilter != null && ent.GetType ().Name != TypeFilter) continue; 
            mEnts.Add (ent);
         }
      }

      if (mScale != 1) {
         var xfm = Matrix3.Scaling (mScale);
         for (int i = start; i < mEnts.Count; i++) mEnts[i] *= xfm;
      }
      if (start > 0 && mEnts.Count > start) mMultiBody = true;
   }
   List<Ent3> mEnts = [];
   double mScale = 1, mAngScale = 1, mFudge = 0.01;
   bool mMultiBody;

   // Builds a face (surface), given a pointer to an ADVANCED_FACE. 
   Ent3 DoFace (int nFace) {
      Face face = Face[GetIndex (nFace, ADVANCED_FACE, FACE_SURFACE)];
      var (kind, index) = Data[face.Surface];
      List<Contour3> atrims = DoContours (face.Contours, out bool outerFound);
      ImmutableArray<Contour3> trims = [.. atrims];
      switch (kind) {
         case PLANE:
            var cs = MakeCoordSys (Int[index], face.Reverse);
            if (!outerFound && atrims.Count > 1) {
               // Sometimes, the outer contour of a plane is not specified as FACE_OUTER_BOUND. 
               // If so, we need to pick the largest contour and shuffle it to index 0 within the
               // set of contours
               var xfm = Matrix3.From (cs);
               int iOuter = atrims.MaxIndexBy (a => a.Flatten (xfm).GetArea (ETess.Coarse));
               if (iOuter != 0) { 
                  Contour3 co = atrims[iOuter]; atrims.RemoveAt (iOuter); atrims.Insert (0, co);
                  trims = [.. atrims];
               }
            }
            return new E3Plane (nFace, trims, cs);
         case CYLINDRICAL_SURFACE:
            Cylinder cyl = Cylinder[index];
            return new E3Cylinder (nFace, trims, MakeCoordSys (cyl.CoordSys), cyl.Radius, face.Reverse);
         case SPHERICAL_SURFACE:
            Sphere sph = Sphere[index];
            return new E3Sphere (nFace, trims, MakeCoordSys (sph.CoordSys), sph.Radius) { IsNormalFlipped = face.Reverse };
         case TOROIDAL_SURFACE or DEGENERATE_TOROIDAL_SURFACE:
            Torus tor = Torus[index];
            bool isMinor = kind == DEGENERATE_TOROIDAL_SURFACE && !tor.Apple;
            return new E3Torus (nFace, trims, MakeCoordSys (tor.CoordSys), tor.RMajor, tor.RMinor) { IsNormalFlipped = face.Reverse, IsMinorTorus = isMinor };
         case CONICAL_SURFACE:
            Cone con = Cone[index];
            double halfAngle = con.HalfAngle * mAngScale;
            var csys = MakeCoordSys (con.CoordSys); csys += csys.VecZ * (-con.Radius / Math.Tan (halfAngle));
            return new E3Cone (nFace, trims, csys, halfAngle);
         case B_SPLINE_SURFACE_WITH_KNOTS:
            BSplineSurface spline = SplineSurface[index];
            mTmpPts.Clear ();
            foreach (var row in spline.Pts)
               foreach (var n in row) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
            var uknots = GetKnots (spline.UMultiplicities, spline.UKnots);
            var vknots = GetKnots (spline.VMultiplicities, spline.VKnots);
            return new E3NurbsSurface (nFace, [.. mTmpPts], [], spline.Pts.Length, uknots, vknots, trims) { IsNormalFlipped = face.Reverse };
         case QUASI_UNIFORM_SURFACE:
            return DoQuasiSurface (nFace, face.Surface, trims, face.Reverse);
         case COMPOUND:
            return DoNURBSurface (nFace, face.Surface, trims, face.Reverse);
         case SURFACE_OF_LINEAR_EXTRUSION:
            var tr = TwoRef[index];
            Curve3 genetrix = BRawCurve (tr.Item1);
            Vector va = Vector[GetIndex (tr.Item2, VECTOR)];
            Vector3 vec = Vector3[GetIndex (va.RDir, DIRECTION)] * va.Length;
            var (vecx, vecy) = Geo.GetXYFromZ (vec);
            var sweepCS = new CoordSystem (genetrix.Start, vecx, vecy);
            genetrix *= Matrix3.From (in sweepCS);
            return new E3SweptSurface (nFace, trims, sweepCS, genetrix);
         case SURFACE_OF_REVOLUTION:
            return DoSpunSurface (nFace, index, trims);
         case OFFSET_SURFACE:
            return null!;  // TO-DO support these
      }
      throw new STEPException (16, kind);
   }

   Ent3 DoSpunSurface (int nFace, int index, ImmutableArray<Contour3> trims) {
      var tr = TwoRef[index];
      var genetrix = BRawCurve (tr.Item1);
      var tr2 = TwoRef[GetIndex (tr.Item2, AXIS1_PLACEMENT)];
      var org = Point3[GetIndex (tr2.Item1, CARTESIAN_POINT)];
      var vecZ = Vector3[GetIndex (tr2.Item2, DIRECTION)];

      double max = 0; Point3 best = org;
      for (double f = 0; f <= 1.01; f += 0.5) {
         Point3 pt = genetrix.GetPoint (f.Along (genetrix.Domain));
         double dist = pt.DistToLine (org, org + vecZ);
         if (dist > max) { max = dist; best = pt; }
      }
      var vecX = (best - best.SnappedToLine (org, org + vecZ)).Normalized ();
      var vecY = vecZ * vecX;
      var spinCS = new CoordSystem (org, vecX, vecY);
      genetrix *= Matrix3.From (spinCS);
      return new E3SpunSurface (nFace, trims, spinCS, genetrix);
   }

   Ent3 DoQuasiSurface (int id, int index, ImmutableArray<Contour3> trims, bool flipped) {
      QuasiSurface qs = QuasiSurface[Data[index].Index];
      mTmpPts.Clear ();
      foreach (var row in qs.Pts)
         foreach (var n in row) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
      var uknots = MakeUniformKnots (qs.Pts.Length, qs.UDegree);
      var vknots = MakeUniformKnots (qs.Pts[0].Length, qs.VDegree);
      return new E3NurbsSurface (id, [.. mTmpPts], [], qs.Pts.Length, uknots, vknots, trims) { IsNormalFlipped = flipped };
   }

   Curve3 DoQuasiCurve (int id, int index, bool reverse) {
      QuasiCurve qc = QuasiCurve[Data[index].Index];
      mTmpPts.Clear (); foreach (var n in qc.Pts) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
      if (qc.Degree == 1) {
         Check (mTmpPts.Count == 2, 25);
         if (reverse) return new Line3 (id, mTmpPts[1], mTmpPts[0]);
         else return new Line3 (id, mTmpPts[0], mTmpPts[1]);
      }
      return new NurbsCurve3 (id, [.. mTmpPts], MakeUniformKnots (mTmpPts.Count, qc.Degree), []);
   }

   ImmutableArray<double> MakeUniformKnots (int N, int p) {
      mTmpDouble.Clear ();
      for (int i = 0; i < p + 1; i++) mTmpDouble.Add (0);
      for (int j = 1; j < N - p - 1; j++) mTmpDouble.Add (j);
      for (int i = 0; i < p + 1; i++) mTmpDouble.Add (N - p);
      return [..mTmpDouble];
   }

   NurbsCurve3 DoNURBCurve (int id, int index) {
      var span = GetCompoundBytes (index);
      Check (Seek (span, "B_SPLINE_CURVE"u8), 24); mR.Match ('(');
      int deg = RInt (); var pts = RRefs (); ImmutableArray<double> knots;
      if (Seek (span, "B_SPLINE_CURVE_WITH_KNOTS"u8)) {
         mR.Match ('(');
         int[] mults = RInts (); knots = GetKnots (mults, RDoubles ());
      } else {
         Check (Seek (span, "QUASI_UNIFORM_CURVE"u8), 24);
         knots = MakeUniformKnots (pts.Length, deg);
      }
      Check (Seek (span, "RATIONAL_B_SPLINE_CURVE"u8), 24); mR.Match ('(');
      double[] weights = RDoubles ();
      mTmpPts.Clear ();
      foreach (var n in pts) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
      return new NurbsCurve3 (id, [.. mTmpPts], knots, [.. weights]); 
   }

   Ent3 DoNURBSurface (int id, int index, ImmutableArray<Contour3> trims, bool flipped) {
      var span = GetCompoundBytes (index);
      Check (Seek (span, "B_SPLINE_SURFACE"u8), 22); mR.Match ('(');
      int uDeg = RInt (), vDeg = RInt (); var pts = RRefsList ();
      ImmutableArray<double> uknots, vknots;
      if (Seek (span, "B_SPLINE_SURFACE_WITH_KNOTS"u8)) {
         mR.Match ('(');
         int[] uMults = RInts (), vMults = RInts ();
         uknots = GetKnots (uMults, RDoubles ());
         vknots = GetKnots (vMults, RDoubles ());
      } else {
         Check (Seek (span, "QUASI_UNIFORM_SURFACE"u8), 24);
         uknots = MakeUniformKnots (pts.Length, uDeg);
         vknots = MakeUniformKnots (pts[0].Length, vDeg);
      }
      Check (Seek (span, "RATIONAL_B_SPLINE_SURFACE"u8), 22); mR.Match ('(');
      var weights = RDoublesList ();
      mTmpPts.Clear (); mTmpDouble.Clear ();
      foreach (var row in pts)
         foreach (var n in row) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
      foreach (var row in weights)
         foreach (var f in row) mTmpDouble.Add (f);
      return new E3NurbsSurface (id, [.. mTmpPts], [.. mTmpDouble], pts.Length, uknots, vknots, trims) { IsNormalFlipped = flipped };
   }

   ImmutableArray<double> GetKnots (int[] multiplicities, double[] knots) {
      mTmpDouble.Clear ();
      for (int i = 0; i < multiplicities.Length; i++) {
         var (mult, knot) = (multiplicities[i], knots[i]);
         for (int j = 0; j < mult; j++) mTmpDouble.Add (knot);
      }
      return [.. mTmpDouble];
   }

   List<Contour3> DoContours (int[] contours, out bool outerFound) {
      mTmpContours.Clear ();
      Check (contours.Length > 0, 17);
      outerFound = false; 
      for (int i = 0; i < contours.Length; i++) {
         mTmpCurves.Clear ();
         FaceBound faceBound = FaceBound[GetIndex (contours[i], FACE_BOUND, FACE_OUTER_BOUND)];
         var tup = Data[faceBound.EdgeLoop]; if (tup.Kind == VERTEX_LOOP) continue; 
         var oedges = Ints2[GetIndex (faceBound.EdgeLoop, EDGE_LOOP)];
         if (faceBound.Reverse) {
            for (int j = oedges.Length - 1; j >= 0; j--) mTmpCurves.Add (GetOrientedEdge (oedges[j], true));
         } else {
            foreach (var oe in oedges) mTmpCurves.Add (GetOrientedEdge (oe, false));
         }
         if (mTmpCurves.Count == 0) continue;

         var contour = new Contour3 ([.. mTmpCurves]);
         if (Data[contours[i]].Kind == FACE_OUTER_BOUND) { outerFound = true; mTmpContours.Insert (0, contour); }
         else mTmpContours.Add (contour);
      }
      return mTmpContours;
   }
   List<Curve3> mTmpCurves = [];
   List<Contour3> mTmpContours = [];

   // This starts with an ORIENTED_EDGE entity and makes a curve (optionally reversed
   // by the 'reverse' bit that is passed in). Note that the ORIENTED_EDGE itself will specify
   // if it uses an underlying EDGE in forward or reverse fashion. Further the underlying
   // EDGE may a basis CURVE in forward or reverse fashion. So there are several levels
   // of 'reversal' here. 
   Curve3 GetOrientedEdge (int idOEdge, bool reverse) {
      var oedge = OEdge[GetIndex (idOEdge, ORIENTED_EDGE)];
      reverse ^= oedge.Reverse;
      int edgeId = oedge.Edge;
      var ecurve = Edge[GetIndex (edgeId, EDGE_CURVE)];
      if (mEdges.TryGetValue (edgeId, out var curve)) {
         reverse ^= ecurve.Reverse;
         return reverse ? new RevCurve3 (curve) : curve;
      }

      Point3 start = DoPoint (ecurve.Start), end = DoPoint (ecurve.End);
      var tup = Data[ecurve.Curve];
      if (reverse) (start, end) = (end, start);
      reverse ^= ecurve.Reverse;

      if (tup.Kind == SURFACE_CURVE)
         tup = Data[SurfCurve[tup.Index].Curve3D];

      switch (tup.Kind) {
         case LINE: 
            curve = new Line3 (edgeId, start, end); 
            break;
         case CIRCLE: 
            Circle circle = Circle[tup.Index];
            curve = MakeArc (edgeId, circle, start, end, reverse);
            break;
         case ELLIPSE:
            Ellipse ell = Ellipse[tup.Index];
            var cs = MakeCoordSys (ell.CoordSys, reverse);
            Matrix3 xfmFlat = Matrix3.From (cs);
            Point3 ps = start * xfmFlat, pe = end * xfmFlat;
            Point2 ps2 = new (ps.X / ell.RMajor, ps.Y / ell.RMinor), pe2 = new (pe.X / ell.RMajor, pe.Y / ell.RMinor);
            double sang = Point2.Zero.AngleTo (ps2), eang = Point2.Zero.AngleTo (pe2);
            curve = new Ellipse3 (edgeId, cs, ell.RMajor, ell.RMinor, sang, eang);
            break;
         case B_SPLINE_CURVE_WITH_KNOTS:
            BSplineCurve spline = SplineCurve[tup.Index];
            if (spline.Degree == 1) curve = new Line3 (edgeId, start, end);
            else {
               mTmpPts.Clear (); mTmpDouble.Clear ();
               foreach (var n in spline.Pts) mTmpPts.Add (Point3[GetIndex (n, CARTESIAN_POINT)]);
               var knots = GetKnots (spline.Multiplicities, spline.Knots);
               curve = CacheAndReturn (new NurbsCurve3 (edgeId, [.. mTmpPts], knots, []), reverse);
            }
            break;
         case QUASI_UNIFORM_CURVE:
            curve = DoQuasiCurve (edgeId, ecurve.Curve, reverse);
            if (curve is Line3 line) return line;
            curve = CacheAndReturn ((NurbsCurve3)curve, reverse);
            break;
         case COMPOUND:
            curve = CacheAndReturn (DoNURBCurve (edgeId, ecurve.Curve), reverse);
            break;
         default: throw new STEPException (23, tup.Kind);
      }
      return curve;

      // Helper ............................................
      Curve3 CacheAndReturn (NurbsCurve3 nurb, bool reverse) {
         // We have to check if the start and end match the endpoints of the nurb.
         // Sometimes, this does not happen because of inaccuracies in the incoming data
         Point3[]? pts = null;
         Point3 s = reverse ? end : start, e = reverse ? start : end;

         // First, evaluate the nurb at the start and end and check it with the stated
         // endpoints of the curve
         double t0 = nurb.Knot[0], t1 = nurb.Knot[^1], tEps = (t1 - t0) / 100;
         if (!nurb.Start.EQ (s, mFudge)) {
            // If the start does not match, evaluate a new start value for the domain
            double t = nurb.GetT (s);
            // Sometimes, the computed value lies just OUTSIDE the actual knot vector of
            // the NURB. In this case, we can adjust the start point only by actually adjusting
            // the first control point
            if (t < t0 + tEps) { pts = [.. nurb.Ctrl]; pts[0] = s; t = t0; }
            t0 = t;
         }
         if (!nurb.End.EQ (e, mFudge)) {
            // Likewise, if the end does not match, evaluate a new end, and if that goes outside
            // the domain of the nurb, adjust the control points vector
            double t = nurb.GetT (e);
            if (t > t1 - tEps) { pts ??= [.. nurb.Ctrl]; pts[^1] = e; t = t1; }
            t1 = t;
         }
         // If the t0..t1 does not match the knot vector, adjust the domain
         bool changed = false;
         if (t0 != nurb.Knot[0] && t1 != nurb.Knot[^1]) { nurb.SetDomain (new (t0, t1)); changed = true; }
         // If the control points have been modified, adjust the control mesh
         if (pts != null) { nurb.SetCtrlPts ([.. pts]); changed = true; }
         if (changed) { // REMOVETHIS
            Check (nurb.Start.EQ (s, mFudge), 33);
            Check (nurb.End.EQ (e, mFudge), 33);
         }
         mEdges.Add (edgeId, nurb);
         return reverse ? new RevCurve3 (nurb) : nurb;
      }
   }
   List<Point3> mTmpPts = [];
   List<double> mTmpDouble = [];
   Dictionary<int, Curve3> mEdges = [];

   CoordSystem MakeCoordSys (int nCS, bool flipped = false, double scale = 1) {
      var (kind, index) = Data[nCS];
      Check (kind == AXIS2_PLACEMENT_3D, 11);
      var cs = Axis3D[index];
      Vector3 zAxis = BVector (cs.ZAxis), xAxis;
      xAxis = (cs.XAxis == -1) ? Geo.GetXYFromZ (zAxis).x : BVector (cs.XAxis);
      Vector3 yAxis = flipped ? xAxis * zAxis : zAxis * xAxis;
      return new (BPoint (cs.Origin) * scale, xAxis, yAxis); // REMOVETHIS
   }

   Point3 DoPoint (int nVertex) {
      int nCartesian = Int[GetIndex (nVertex, VERTEX_POINT)];
      return Point3[GetIndex (nCartesian, CARTESIAN_POINT)];
   }

   Point3 BPoint (int n) => Point3[Data[n].Index];

   Vector3 BVector (int n) => Vector3[Data[n].Index];

   // Helpers ------------------------------------------------------------------
   // Gets the index given an object id, after verifying that the expected kind 
   // of object is stored at that id
   int GetIndex (int id, EKind kind) {
      var tup = Data[id];
      if (tup.Kind != kind) throw new STEPException (15, kind, tup.Kind, id);
      return tup.Index;
   }

   int GetIndex (int id, EKind k1, EKind k2) {
      var tup = Data[id];
      if (tup.Kind != k1 && tup.Kind != k2) throw new STEPException (18, k1, k2, tup.Kind);
      return tup.Index;
   }

   ReadOnlySpan<byte> GetCompoundBytes (int id) {
      var tup = Data[id]; if (tup.Kind != COMPOUND) return [];
      int end = mRaw.AsSpan (tup.Index).IndexOf (';'); if (end < 0) return [];
      return mRaw.AsSpan (tup.Index, end);
   }

   string GetCompoundString (int id) => Encoding.ASCII.GetString (GetCompoundBytes (id));

   Arc3 MakeArc (int pairId, Circle circle, Point3 start, Point3 end, bool reverse) {
      CoordSystem cs = MakeCoordSys (circle.CoordSys, reverse);

      // Try to compose a local coordinate system for this Arc3
      // 1. The center is just cs.Org (the original center of the underlying circle)
      // 2. The x-axis is the direction of the start point from the origin (we divide
      //    by Radius to normalize this, avoiding a square-root calculation)
      // 3. If the Arc was winding CCW about the original ZAxis, then we can keep
      //    that as our final Zaxis as well, otherwise we flip it
      Vector3 xaxis = (start - cs.Org).Normalized ();

      // Now, compose a new coordinate system in which this arc is canonically
      // defined
      double angSpan;
      var csFinal = new CoordSystem (cs.Org, xaxis, cs.VecZ * xaxis);
      if (start.EQ (end)) angSpan = Lib.TwoPI;
      else {
         Vector3 endV = (end - cs.Org).Normalized ();
         angSpan = Lib.Acos (csFinal.VecX.CosineToAlreadyNormalized (endV));
         if (endV.Opposing (csFinal.VecY)) angSpan = Lib.TwoPI - angSpan;
      }
      var a3 = new Arc3 (pairId, csFinal, circle.Radius, angSpan);
      if (!a3.Start.EQ (start, mFudge) || !a3.End.EQ (end, mFudge)) {
         double threeQ = 0.75.Along (a3.Domain.Min, a3.Domain.Max);
         a3 = new Arc3 (a3.PairId, start, a3.Midpoint, a3.GetPoint (threeQ), end);
         Check (a3.Start.EQ (start), 19);
         Check (a3.End.EQ (end), 19);
      }
      return a3;
   }

   bool Seek (ReadOnlySpan<byte> line, ReadOnlySpan<byte> word) {
      int pos = line.IndexOf (word); if (pos < 0) return false;
      int start = (int)Unsafe.ByteOffset (ref mRaw[0], ref MemoryMarshal.GetReference (line));
      mR.Pos = start + pos + word.Length;
      return true; 
   }

   bool FindInCompound (int id, ReadOnlySpan<byte> word) => Seek (GetCompoundBytes (id), word);


   // Called to simplify NURBS surfaces
   void Simplify () {
      for (int i = 0; i < mModel.Ents.Count; i++) {
         if (mModel.Ents[i] is E3NurbsSurface nurb)
            if (nurb.TrySimplify (out var ent))
               mModel.Ents[i] = ent;
      }
   }
}
#endregion
