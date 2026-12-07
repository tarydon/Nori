// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Poly.cs
// ║║║║╬║╔╣║ Implements the Poly class (polyline), and the Seg class (segment)
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using static System.Math;
namespace Nori;
using static Geo;
using static Lib;

#region class Poly ---------------------------------------------------------------------------------
/// <summary>Represents a polyline (composed of lines, and arcs)</summary>
[AuPrimitive]
public partial class Poly {
   // Constructor --------------------------------------------------------------
   [Used] Poly () { }
   internal Poly (ImmutableArray<Point2> pts, ImmutableArray<ArcInfo> extra, EFlags flags)
      => (mPts, Extra, mFlags) = (pts, extra, flags);

   /// <summary>Make a single-arc Poly</summary>
   public static Poly Arc (Point2 center, double radius, double startAngle, double endAngle, bool ccw) {
      Point2 a = center.Polar (radius, startAngle), b = center.Polar (radius, endAngle);
      return new Poly ([a, b], [new ArcInfo (center, ccw ? EFlags.CCW : EFlags.CW)], EFlags.HasArcs);
   }

   /// <summary>Make a single-arc Poly</summary>
   public static Poly Arc (Point2 start, double startTangentAngle, Point2 end) {
      Point2 tangentPt = start.Polar (100, startTangentAngle); // An arbitrary tangent point
      int arcDir = end.Side (start, tangentPt); // CW (-1), CCW (+1), Line (0)

      // The center of the arc is the intersection of the below two lines:
      // Line 1: Line perpendicular to the tangent (i.e the normal)
      Point2 normalEndPt = start.Polar (100, startTangentAngle + HalfPI);
      // Line 2: Perpendicular bisector of the chord connecting start and end point
      Point2 mid = start.Midpoint (end);
      Point2 bisectorEndPt = mid.Polar (100, start.AngleTo (end) + HalfPI);
      var cen = LineXLine (start, normalEndPt, mid, bisectorEndPt);

      var (sa, ea) = (cen.AngleTo (start), cen.AngleTo (end));
      if (arcDir < 0) while (ea > sa) ea -= TwoPI;
      else while (ea < sa) ea += TwoPI;

      // If the end point lies along the tangent, return a line from start to end.
      if (arcDir == 0 || cen.IsNil) return Line (start, end);
      return Arc (cen, cen.DistTo (start), sa, ea, arcDir > 0);
   }

   /// <summary>Creates an arc given a start, through and end point</summary>
   public static Poly Arc (Point2 start, Point2 thru, Point2 end) {
      Point2 cen = Get3PCircle (start, thru, end); 
      if (cen.IsNil) return Line (start, end);
      double a = cen.AngleTo (start), b = cen.AngleTo (thru), c = cen.AngleTo (end);
      if (b <= a) b += TwoPI; if (c <= a) c += TwoPI;
      EFlags flags = c <= b ? EFlags.CW : EFlags.CCW;
      return new Poly ([start, end], [new ArcInfo (cen, flags)], EFlags.HasArcs);
   }

   /// <summary>Make a full-circle Poly</summary>
   public static Poly Circle (Point2 pt, double radius) {
      Point2 a = pt + new Vector2 (radius, 0);
      return new Poly ([a], [new ArcInfo (pt, EFlags.CCW | EFlags.Circle)], EFlags.Closed | EFlags.HasArcs | EFlags.Circle);
   }

   /// <summary>Gets all the intersections of this Poly with the given line</summary>
   public List<Point2> GetIntersections (Point2 a, Point2 b) {
      List<Point2> result = [];
      Span<Point2> buffer = stackalloc Point2[2];
      foreach (var seg in Segs) {
         var ints = seg.Intersect (a, b, buffer, true);
         foreach (var pt in ints) {
            if (result.Count > 0 && result[^1].EQ (pt)) continue;
            result.Add (pt);
         }
      }
      if (result.Count > 1 && result[0].EQ (result[^1])) result.RemoveLast ();
      return result;
   }

   /// <summary>Make a single-line Poly</summary>
   public static Poly Line (Point2 pt, Point2 pt2)
      => new ([pt, pt2], [], 0);
   /// <summary>Make a single-line Poly</summary>
   public static Poly Line (double x1, double y1, double x2, double y2)
      => Line (new (x1, y1), new (x2, y2));

   /// <summary>Make a multi-segment PolyLine</summary>
   public static Poly Lines (IEnumerable<Point2> points, bool closed)
      => new ([.. points], [], closed ? EFlags.Closed : 0);

   /// <summary>Make a multi-segment Polyline</summary>
   public static Poly Lines (ImmutableArray<Point2> points, bool closed)
      => new Poly (points, [], closed ? EFlags.Closed : 0);

   /// <summary>Create a polygon of given size at a given center, sides and rotation angle.</summary>
   public static Poly Polygon (Point2 cen, double radius, int sides, double angle = 0)
      => Lines (Enumerable.Range (0, sides).Select (i => cen.Polar (radius, angle + HalfPI + TwoPI * i / sides)), true);

   /// <summary>This constructor makes a Pline from a Pline mini-language encoded string</summary>
   /// When we do ToString on a Pline, we get an encoding of that Pline in a mini-language.
   /// This converts that encoding back into a Pline. Note that this is, in general, not a
   /// good round-tripping mechanism since the encoded string is restricted to an accuracy
   /// of Lib.Epsilon. Here are the tags that are supported.
   ///
   /// Tag           | Meaning
   /// --------------|-----------
   /// Mx,y          | Move to x,y (must be used as the first tag)
   /// Lx,y          | Line to x,y
   /// Hx            | Horizontal line to x
   /// Vy            | Vertical line to y
   /// Qx,y,t        | Arc to x,y with t quarter-turns. t=1 is 90 degree left turn, t=-0.5 is 45 degree right turn etc.
   /// Z             | Close the pline (can be used only at the end)
   public static Poly Parse (string s) => new PolyBuilder ().Build (s);

   /// <summary>Makes a full-rectangle Poly</summary>
   public static Poly Rectangle (Bound2 bound) {
      var (m, w, h) = (bound.Midpoint, bound.Width / 2, bound.Height / 2);
      var pb = new PolyBuilder ();
      pb.Line (m.X - w, m.Y - h).Line (m.X + w, m.Y - h).Line (m.X + w, m.Y + h).Line (m.X - w, m.Y + h);
      return pb.Close ().Build ();
   }
   /// <summary>Makes a full-rectangle Poly</summary>
   public static Poly Rectangle (double x0, double y0, double x1, double y1) {
      var pb = new PolyBuilder ();
      Sort (ref x0, ref x1); Sort (ref y0, ref y1);
      pb.Line (x0, y0).Line (x1, y0).Line (x1, y1).Line (x0, y1);
      return pb.Close ().Build ();
   }

   /// <summary>Converts a string to a path-description (similar to the format used by Flux)</summary>
   public override string ToString () {
      UTFWriter w = new (); Write (w);
      return Encoding.UTF8.GetString (w.Trimmed ());
   }

   void Write (UTFWriter w) {
      Point2 a = A;
      bool first = true;
      foreach (var seg in Segs) {
         bool overlap = seg.IsOverlap;
         if (first) {
            if (IsCircle) {
               w.Write ('C').WriteR6 (seg.Center.X).Write (',').WriteR6 (seg.Center.Y).Write (',').WriteR6 (seg.Radius);
               return;
            }
            w.Write (overlap ? 'm' : 'M').WriteR6 (a.X).Write (',').WriteR6 (a.Y);
            first = false;
         }
         Point2 b = seg.B;
         if (seg.IsArc) {
            double t = seg.AngSpan / (PI / 2);
            w.Write ('Q').WriteR6 (b.X).Write (',').WriteR6 (b.Y).Write (',').Write (t.R6 ());
         } else {
            if (!(seg.IsLast && IsClosed)) {
               if (a.X.EQ (b.X)) w.Write (overlap ? 'v' : 'V').Write (b.Y.R6 ());
               else if (a.Y.EQ (b.Y)) w.Write (overlap ? 'h' : 'H').Write (b.X.R6 ());
               else w.Write (overlap ? 'l' : 'L').Write (b.X.R6 ()).Write(',').Write (b.Y.R6 ());
            }
         }
         a = b;
      }
      if (IsClosed) w.Write ('Z');
   }

   // Properties ---------------------------------------------------------------
   /// <summary>Start point of the Poly</summary>
   public Point2 A => mPts[0];
   /// <summary>End point of the Poly (same as start point for a closed Poly)</summary>
   public Point2 B => mPts[IsClosed ? 0 : ^1];

   /// <summary>The count of _segments_ in this Poly</summary>
   public int Count => mPts.Length - (IsClosed ? 0 : 1);
   /// <summary>Does this Poly have any arcs?</summary>
   public bool HasArcs => (mFlags & EFlags.HasArcs) != 0;
   /// <summary>Does this poly have any overlaps?</summary>
   public bool HasOverlaps => (mFlags & EFlags.HasOverlaps) != 0;
   /// <summary>Is this a 'closed' Poly?</summary>
   public bool IsClosed => (mFlags & EFlags.Closed) != 0;
   /// <summary>Is this a full circle</summary>
   public bool IsCircle => (mFlags & EFlags.Circle) != 0;
   /// <summary>Is this a single line Poly?</summary>
   public bool IsLine => Count == 1 && !HasArcs;
   /// <summary>Is this an 'open' Poly?</summary>
   public bool IsOpen => (mFlags & EFlags.Closed) == 0;

   /// <summary>The set of nodes of this Poly</summary>
   public ImmutableArray<Point2> Pts => mPts;
   readonly ImmutableArray<Point2> mPts;

   /// <summary>Enumerates the segments in the Poly</summary>
   public IEnumerable<Seg> Segs {
      get {
         for (int i = 0, n = Count; i < n; i++)
            yield return this[i];
      }
   }

   /// <summary>Returns the Nth segment from the Pline</summary>
   /// The poly is considered as a looped collection, so a value outside the range
   /// of segs in the poly is automatically wrapped around (thus, this[Count] is
   /// the same as this[0] for a closed poly, and this[-1] returns the last
   /// segment).
   public Seg this[int i] => new (this, i);

   // Methods ------------------------------------------------------------------
   public Poly Clean ()
      => TryCleanup (out var tmp) ? tmp : this;

   /// <summary>Checks if a point is contained within a Poly</summary>
   /// This is not fully deterministic. It uses a simple ray-tracing towards the right,
   /// and if the ray passes through any of the nodes in the poly, it will return -1. 
   /// In other words, be prepared for this to return 'I don't know'. It also return this
   /// if the point lies ON any of the segments
   /// Returns 0: not contained, 1: contained, -1: ambiguous / on 
   public int Contains (Point2 pt) {
      int inters = 0; 
      const double e = Epsilon;
      Point2 ptRight = new (pt.X + 10, pt.Y);
      Span<Point2> buffer = stackalloc Point2[2];
      foreach (var seg in Segs) {
         var b = seg.Bound;
         // Quickly skip segments that are definitely to the left, above, or below
         if (b.X.Max < pt.X - e || b.Y.Max < pt.Y - e || b.Y.Min > pt.Y + e) continue;
         if (pt.Y.EQ (seg.A.Y)) return -1;
         var pints = seg.Intersect (pt, ptRight, buffer, true);
         foreach (var pint in pints) {
            if (pint.X.EQ (pt.X)) return -1;
            if (pint.X > pt.X) inters++;
         }
      }
      // Finally, if we have an odd number of intersections the point is inside
      return inters & 1;
   }

   /// <summary>Returns a 'closed' version of this Poly</summary>
   /// If the start and end points are touching (within 1e-6), the end point is 'merged' with
   /// the start point. Otherwise, a line segment is drawn from the end point to the start point
   /// closing the Poly (regardless of their gap)
   public Poly Close (double threshold = 1e-6) {
      if (IsClosed || mPts.Length < 2) return this;
      var flags = mFlags | EFlags.Closed;
      if (mPts[0].EQ (mPts[^1], threshold)) {
         if (HasArcs && mPts.Length <= 3) {
            var seg0 = this[0];
            switch (mPts.Length) {
               case 2:
                  if (seg0.Length < threshold * 2) return this;
                  return Circle (seg0.Center, seg0.Radius);
               case 3:
                  var seg1 = this[1];
                  if (seg1.Center.EQ (seg0.Center) && seg1.Radius.EQ (seg0.Radius))
                     return Circle (seg0.Center, seg0.Radius);
                  break;
            }
         }
         if (mPts[0].EQ (mPts[^1])) {
            ImmutableArray<Point2> pts = [.. mPts.Take (mPts.Length - 1)];
            if (!HasArcs) return new (pts, [], flags);
            ImmutableArray<ArcInfo> extra = [.. Extra.Take (pts.Length)];
            return new (pts, extra, flags);
         }
         Point2 pt = GetTipIntersection (this, this, threshold);
         if (!pt.IsNil) {
            ImmutableArray<Point2> pts = [.. mPts.Skip (1).Take (mPts.Length - 2), pt];
            if (!HasArcs) return new (pts, [], flags);
            ImmutableArray<ArcInfo> extra = [.. Extra.Skip (1).Take (pts.Length)];
            return new (pts, extra, flags);
         }
      }
      return new (mPts, Extra, flags);
   }

   /// <summary>Discretizes the pline with a given error threshold into the given set of points</summary>
   /// <param name="pts">The output is added to this list of points (existing points here are not disturbed)</param>
   /// <param name="threshold">Maximum lateral deviation between the chord approximation and the arc</param>
   /// <param name="angleLimit">Maximum turn angle between successive chord segments in an arc</param>
   /// The number of segments each arc is discretized into depends on both the threshold (linear deviation
   /// between the chord and the original arc) and the angleLimit (turn angle between successive chords
   /// approximating the arc) - the tighter of those two constraints will eventually determine the number
   /// of segments each arc gets divided into.
   [Obsolete ("Use Poly.Discretize (pts, eTess) (REMOVE 2027.01.31)")]
   public void Discretize (List<Point2> pts, double threshold, double angleLimit) {
      if (!HasArcs) pts.AddRange (mPts);
      else {
         pts.Add (A);
         foreach (var seg in Segs) seg.Discretize (pts, threshold, angleLimit);
         if (IsClosed) pts.RemoveLast ();
      }
   }

   /// <summary>Discetizes the pline with a given error threshold, outputs into the given list of points</summary>
   /// <param name="pts">The output is added to this list of points (existing points here are not disturbed)</param>
   /// <param name="eTess">Discretization tolerance</param>
   /// The tolerance is an index used to pick up two values:
   /// - Lib.TessChord[eTess] is the maximum lateral deviation between the chord approximation and the arc,
   ///   this is a linear measurement in mm.
   /// - Lib.TessAngle[eTess] is the maximum turn angle between successive chord segments in an arc. 
   /// The number of segments each arc is discretized into depends on both the chord and angle limits. The
   /// tighter of those two constraints will determine the number of segments each arc gets divided into
   public void Discretize (List<Point2> pts, ETess eTess) {
      if (!HasArcs) pts.AddRange (mPts);
      else {
         pts.Add (A);
         double chord = TessChord[(int)eTess], angle = TessAngle[(int)eTess];
         foreach (var seg in Segs) seg.Discretize (pts, chord, angle);
         if (IsClosed) pts.RemoveLast (); 
      }
   }

   /// <summary>Discretizes the given Poly into another Poly</summary>
   public Poly DiscretizeP (ETess eTess) {
      if (!HasArcs) return this;
      List<Point2> pts = [];
      Discretize (pts, eTess);
      return Lines (pts, IsClosed);
   }

   /// <summary>Discretizes the Poly with 'tangents'</summary>
   /// This breaks up the Poly so that each curved segment is discretized with the given 
   /// discretization threshold. At each point, this also returns a local Slope (tangent angle),
   /// and a flag whether this point represents a 'sharp' corner. 
   /// Consider the figure in the image file://N:/Doc/Img/DiscretizeTangent.png,
   /// where we discretize a Poly with 3 segments - the dots indicate the points returned by 
   /// this routine and the blue lines are perpendiculars (NOTE that this routine returns tangents,
   /// which we have rotated by 90 degrees in this figure to make them perpendiculars for clarity). 
   /// The node a is the only 'sharp' node in this, and that point is returned twice, one with the
   /// slope at the end of the previous segment, and again with the slope at the beginning of the
   /// previous segment. The point b is returned only once since the previous and next slopes are
   /// both the same.
   public IEnumerable<(Point2 Pt, double Slope, bool Sharp)> DiscretizeTangent (ETess tess) {
      double chord = TessChord[(int)tess], angle = TessAngle[(int)tess];
      double lastSlope = this[Count - 1].GetSlopeAt (1);
      for (int i = 0, max = Count; i < max; i++) {
         var seg = this[i];
         if (i == 0) {
            double slope = seg.GetSlopeAt (0);
            yield return (seg.A, slope, !lastSlope.EQ (slope, 0.0001));
            lastSlope = slope;
         }
         if (seg.IsArc2 (out var cen, out var flags)) {
            var (sa, ea) = seg.GetStartAndEndAngles (cen, flags);
            var (rad, slope) = (cen.DistTo (seg.A), seg.GetSlopeAt (0));
            int cSteps = GetArcSteps (rad, Abs (ea - sa), chord, angle);
            double angStep = (ea - sa) / cSteps;
            for (int j = 0; j <= cSteps; j++) {
               Point2 pt = cen.Polar (rad, sa);
               if (j > 0 || !lastSlope.EQ (slope, 0.0001))
                  yield return (pt, slope, j == 0);
               if (j == cSteps) lastSlope = slope;
               sa += angStep; slope += angStep;
            }
         } else {
            var slope = seg.Slope;
            if (!lastSlope.EQ (slope, 0.0001)) yield return (seg.A, slope, Cos (lastSlope - slope) < 0.866);
            yield return (seg.B, lastSlope = slope, false);
         }
      }
   }

   /// <summary>Returns the area of a Poly</summary>
   /// Results are meaningful only for closed Poly
   public double GetArea (ETess tess = ETess.Fine) {
      if (IsCircle) {
         double radius = Extra[0].Center.DistTo (Pts[0]);
         return PI * radius * radius;
      }
      if (HasArcs) {
         List<Point2> pts = ListPool<Point2>.Borrow ();
         try { Discretize (pts, tess); return GetArea (pts.AsSpan ()); }
         finally { ListPool<Point2>.Return (pts); }
      } else {
         return GetArea (Pts.AsSpan ());
      }

      // Helper ............................................
      static double GetArea (ReadOnlySpan<Point2> pts) {
         double area = 0; 
         Point2 a = pts[^1];
         foreach (var b in pts) { area += (b.X * a.Y - a.X * b.Y); a = b; }
         return Abs (area / 2);
      }
   }

   /// <summary>Returns the index of the closest node</summary>
   public int GetClosestNode (Point2 pt) => mPts.MinIndexBy (a => a.DistToSq (pt));

   /// <summary>Composes a 'Logo code' description of this Poly, starting with the longest seg</summary>
   /// This is a description of this Poly, as a series of 'moves' and 'turns'. The point
   /// is that this description is independent of the position and orientation of the
   /// shape, and so can be used as an input for the ShapeRecognizer.
   ///
   /// We call it 'Logo' code since it is similar to the move and turn based description
   /// used in the Logo programming language to control the 'turtle':
   /// https://en.wikipedia.org/wiki/Turtle_graphics.
   /// For example, a description of a 10x5 rectangle could be like:
   /// "F10 L F5 L F10 L F5 L ."
   ///
   /// We start with the longest straight line segment, and use the following codes to
   /// represent each linear or curved segment, and each of the 'turns' at the corners.
   /// All numerical values in the code are rounded using the 'decimals' setting.
   /// - For a linear segment, append "F{length}"
   /// - For a curved segment, we use the codes G for CCW arcs, and D for CW arcs. These
   ///   letters come from the french terms 'Gauche (left)' or 'Droite (right)' indicating
   ///   the arc turns we are making. For a 90 degree left or right turn, we output simply
   ///   "G{radius}" or "D{radius}" respectively. Otherwise, we output "G{radius},{angle}"
   ///   or "D{radius},{angle}", where angle is the turn angle in degrees.
   /// - At each 'corner' between two segments, we have a left or right turn and we use
   ///   the letters L and R to indicate these. If we have a 90 degree turn, we simply output
   ///   "L" or "R". Otherwise, we output "L{angle}" or "R{angle}" where angle is turn angle
   ///   at the corner, in degrees. If the corner is a tangential corner, then we don't output
   ///   either L or R.
   public (int Seg, string Desc) GetLogoCode (int decimals) {
      if (IsCircle || IsOpen) return (0, "");
      var segs = Segs.ToList ();
      int longest = segs.MaxIndexBy (a => a.IsArc ? 0 : a.Length);
      if (segs[longest].IsArc) return (0, "");

      var sb = new StringBuilder ();
      for (int i = 0; i < segs.Count; i++) {
         Seg seg = segs[(i + longest) % segs.Count];
         // For a line segment, append "F{length}"
         if (seg.IsLine) sb.Append ($"F{seg.Length.Round (decimals)} ");
         else {
            // Output 'G' for CCW, and 'D' for CW arcs. The radius is always included,
            // but the angle is included only if it is not 90 degrees
            double ang = seg.AngSpan.R2D ().Round (decimals), rad = seg.Radius.Round (decimals);
            sb.Append (ang >= 0 ? 'G' : 'D').Append (rad);
            ang = Abs (ang);
            if (!ang.EQ (90)) sb.Append ($",{ang}");
            sb.Append (' ');
         }

         // Now compute the turn angle at the corner, if this is not a tangential corner.
         // For a 90 degree turn, we don't output the angle.
         double turn = GetTurnAngle (i + 1);
         if (!turn.IsZero ()) {
            sb.Append (turn >= 0 ? 'L' : 'R');
            turn = Abs (turn);
            if (!turn.EQ (HalfPI)) sb.Append (turn.R2D ().Round (decimals));
            sb.Append (' ');
         }
      }
      sb.Append ('.');
      return (longest, sb.ToString ());
   }

   /// <summary>Gets the closest distance of this Poly to the given point</summary>
   /// This also returns the closest segment and the closest node on that segment
   /// to the given point. Note that this means that we first pick the closest segment,
   /// and then pick if the closest node is the start or end of that segment. So
   /// Node will either be Seg, or Seg+1 always.
   public (double Dist, int Seg) GetDistance (Point2 pt) {
      var (minDist, nSeg) = (1e99, 0);
      for (int i = Count - 1; i >= 0; i--) {
         Seg seg = this[i];
         double dist = seg.GetDist (pt, minDist);
         if (dist < minDist) (minDist, nSeg) = (dist, i);
      }
      return (minDist, nSeg);
   }

   /// <summary>Computes the bounding rectangle of the Poly (not cached)</summary>
   public Bound2 GetBound () => new (Segs.Select (a => a.Bound));

   /// <summary>Computes the bounding rectangle of the Poly, under a given transform</summary>
   public Bound2 GetBound (Matrix2 xfm) => new (Segs.Select (a => a.GetBound (xfm)));

   /// <summary>Computes the length of the Poly</summary>
   public double GetPerimeter () => Segs.Sum (a => a.Length);

   /// <summary>This returns the 'turn angle' at a particular node</summary>
   /// This is how much the pline 'turns' at this node. The angle returned is from -PI .. +PI, and
   /// +ve values mean a left turn. If 0 is returned, then this is a tangential corner
   public double GetTurnAngle (int nNode) {
      int cSegs = Count;
      double outAngle = this[nNode.Wrap (cSegs)].GetSlopeAt (0);
      double inAngle = this[(nNode - 1).Wrap (cSegs)].GetSlopeAt (1);
      return NormalizeAngle (outAngle - inAngle);
   }

   public EWinding GetWinding () {
      if (IsOpen) return EWinding.Indeterminate;
      if (IsCircle) return this[0].IsCCW ? EWinding.CCW : EWinding.CW;
      // Compute the segment at the bottom
      int nMinSeg = 0, cSegs = Count; double yMin = double.MaxValue;
      foreach (var seg in Segs) {
         double yBot;
         if (seg.IsArc) {
            if (seg.Center.Y - seg.Radius > yMin) continue;
            yBot = seg.Bound.Y.Min;
         } else 
            yBot = Min (seg.A.Y, seg.B.Y);
         if (yBot < yMin) (nMinSeg, yMin) = (seg.N, yBot); 
      }

      var sg = this[nMinSeg];
      // If the lowest segment is an arc that passes through this bottom point (does not start
      // or end there), then its winding is the Poly's winding
      if (sg.IsArc && sg.A.Y > yMin + Lib.Delta && sg.B.Y > yMin + Lib.Delta) return sg.IsCCW ? EWinding.CCW : EWinding.CW;
      // If the lowest segment is a horizontal line, then we can figure out based on the direction
      // of travel
      if (sg.IsLine && sg.A.Y.EQ (sg.B.Y)) return sg.B.X > sg.A.X ? EWinding.CCW : EWinding.CW;

      // Otherwise, we are going to have to do a slope-based computation
      Seg sgPrev;
      if (Abs (sg.A.Y - yMin) < Abs (sg.B.Y - yMin)) { 
         sgPrev = this[(nMinSeg + cSegs - 1) % cSegs];
      } else {
         sgPrev = sg; sg = this[(nMinSeg + 1) % cSegs];
      }
      if (sgPrev.IsLine && sg.IsLine) {
         // Both are lines: take x0,y0 as the delta from bottom-point to the left point, 
         // and x1,y1 as the delta from bottom-point to the right point. We can just compare the
         // inverse-slopes: x0/y0 :: x1/y1. 
         // Since y0 or y1 could both be zero, we cross-multiply, and
         // check these instead: x0*y1 :: x1*y0
         // (This whole computation is to avoid trignometric functions for this case)
         Vector2 v0 = sgPrev.A - sg.A, v1 = sg.B - sg.A;
         return v0.X * v1.Y < v1.X * v0.Y ? EWinding.CCW : EWinding.CW;
      }
      // Final fallback: use actual slope values
      double slope0 = NormalizeAngle (sgPrev.GetSlopeAt (0.999) + PI), slope1 = sg.GetSlopeAt (0.001);
      if (slope0 < -HalfPI) slope0 += TwoPI;
      if (slope1 < -HalfPI) slope1 += TwoPI;
      if (slope0.EQ (slope1)) return EWinding.Indeterminate;
      return slope0 > slope1 ? EWinding.CCW : EWinding.CW;
   }

   /// <summary>Checks for a rectangular Poly</summary>
   public bool IsRectangle () {
      if (!(Count == 4 && IsClosed) || HasArcs) return false;
      for (int i = 0; i < 4; i++) if (!GetTurnAngle (i).EQ (HalfPI)) return false;
      return true;
   }

   /// <summary>Returns a copy of this Poly where each segment is X and Y monotone</summary>
   /// Linear segments are always Y monotone. However, an arc segment may pass through one or more
   /// 'quadrant' points where it reverses direction in X or Y. This routine breaks up such arcs 
   /// into monotone segments, so no arc crosses a quadrant (it may start or end at one). This 
   /// simplifies use of the Poly in situations where a monotone list of segments is expected (like
   /// any scanline algorithm)
   public Poly Monotoned () {
      if (!HasArcs) return this;
      List<double> lies = [];
      PolyBuilder pb = new ();
      foreach (var seg in Segs) {
         if (!seg.IsArc2 (out var cen, out var flags)) pb.Line (seg.A);
         else {
            double rad = cen.DistTo (seg.A);
            for (var dir = EDir.E; dir <= EDir.S; dir++) {
               Point2 pt = cen.CardinalMoved (rad, dir);
               double lie = seg.GetLie (pt);
               if (lie is > Delta and < 1 - Delta) lies.Add (lie);
            }
            if (lies.Count == 0) pb.Arc (seg.A, seg.Center, seg.Flags);
            else {
               lies.Sort (); lies.Insert (0, 0);
               foreach (var lie in lies) pb.Arc (seg.GetPointAt (lie), seg.Center, seg.Flags & ~EFlags.Circle);
            }
         }
      }
      if (IsClosed) pb.Close ();
      return pb.Build ();
   }

   public bool TryCleanup ([NotNullWhen (true)] out Poly? result, double threshold = 1e-6) {
      if (IsCircle || mPts.Length < 2) { result = null; return false; }
      if (TryCleanupZeroSegs (out result, threshold) && result.Count == 0) return true; // Empty poly!
      if ((result ?? this).TryMergeConsecutiveSegs (out Poly? result2, threshold))
         result = result2;
      return result != null;
   }

   /// <summary>Attempts to cleanup given poly of any zero-length segs</summary>
   bool TryCleanupZeroSegs ([NotNullWhen (true)] out Poly? result, double threshold = 1e-6) {
      // Quick check
      bool gotZero = false;
      for (int i = 0, limit = mPts.Length - 1; i < limit; i++)
         if (mPts[i].EQ (mPts[i + 1], threshold)) { gotZero = true; break; }
      if (!gotZero) { result = null; return false; } // No zero-length segs found

      HashSet<int> skipIdxs = []; // Using mark 'n sweep to cleanup zero-length segs
      for (int i = 0, limit = mPts.Length - 1; i < limit; i++) {
         if (mPts[i].EQ (mPts[i + 1], threshold))
            skipIdxs.Add (i);
      }

      // Cleanup zero-length segs
      List<ArcInfo> extra = [];
      if (HasArcs) { // Cleanup the zero-length seg's extras
         foreach (var idx in Enumerable.Range (0, Extra.Length)) {
            if (skipIdxs.Contains (idx)) continue;
            extra.Add (Extra[idx]);
         }
      }
      var flags = extra.Count == 0 ? mFlags & ~EFlags.HasArcs : mFlags;
      if (extra.Any (e => (e.Flags & EFlags.Arc) != 0))
         flags |= EFlags.HasArcs;
      // Remove dup points
      var pts = mPts.Select ((pt, idx) => (pt, idx)).Where (a => !skipIdxs.Contains (a.idx)).Select (a => a.pt);
      result = new ([.. pts], [.. extra], flags);
      return true;
   }

   /// <summary>Attempts to cleanup given poly of collinear/concentric line/arc segments appearing sequentially</summary>
   /// TODO: REWRITE more cleanly
   bool TryMergeConsecutiveSegs ([NotNullWhen (true)] out Poly? result, double threshold = 1e-6) {
      if (Count < 2 || !NeedMerge (this, threshold)) { result = null; return false; }
      (Seg prev, int baseSegIdx) = (this[0], 0);
      (List<Point2> pts, List<ArcInfo> extras) = ([], []);
      bool mergedSegs = false;
      for (int i = 1; ; i++) {
         Seg curr = this[i];
         bool canMerge = CanMerge (prev, curr, threshold);
         mergedSegs |= canMerge;
         if (canMerge && !curr.IsLast)
            continue; // Continue gathering mergeable segs, as long as mergeability condition is satisfied.

         pts.Add (prev.A);
         if (HasArcs && baseSegIdx < Extra.Length)
            extras.Add (Extra[baseSegIdx]);

         if (curr.IsLast) {
            if (!canMerge) pts.Add (curr.A);
            if (!IsClosed) pts.Add (curr.B);
            if (HasArcs && i < Extra.Length) extras.Add (Extra[i]);
            break;
         }
         (prev, baseSegIdx) = (curr, i);
      }

      if (IsClosed && pts.Count == 1)
         result = Circle (extras[0].Center, extras[0].Center.DistTo (pts[0]));
      else
         result = mergedSegs ? new Poly ([.. pts], [.. extras], mFlags) : null;
      // Consider merging last and first segs
      var poly = result ?? this;
      if (poly is { IsClosed: true, Count: > 1 }) {
         var (last, first) = (poly[^1], poly[0]);
         _ = CanMerge (last, first, threshold) && poly.Roll (1).TryMergeConsecutiveSegs (out result, threshold);
      }
      return result != null;

      static bool CanMerge (Seg a, Seg b, double threshold) {
         if (a.IsArc != b.IsArc) return false; // Both must be either arcs or lines
         if (a.IsArc) {
            if (!a.Center.EQ (b.Center, threshold) || !a.Radius.EQ (b.Radius, threshold)) return false; // Concentric check
         } else {
            if (a.B.DistToLine (a.A, b.B) > threshold) return false; // Collinearity check
         }
         return true;
      }

      static bool NeedMerge (Poly p, double threshold) {
         Seg prev = p[0];
         for (int i = 1; i < p.Count; i++) {
            Seg curr = p[i];
            if (CanMerge (prev, curr, threshold)) return true;
            prev = curr;
         }
         return p.IsClosed && CanMerge (p[^1], p[0], threshold);
      }
   }

   // Implementation -----------------------------------------------------------
   static Poly Read (UTFReader ur) => new PolyBuilder ().Build (ur, true);

   // Operators ----------------------------------------------------------------
   /// <summary>Create a new Poly by applying the transformation matrix</summary>
   public static Poly operator * (Poly p, Matrix2 xfm) {
      if (p.IsCircle) {
         var cen = p.Extra[0].Center;
         double radius = cen.DistTo (p.A) * xfm.ScaleFactor;
         return Circle (cen * xfm, radius);
      } else {
         var pts = p.Pts.Select (a => a * xfm).ToImmutableArray ();
         ImmutableArray<ArcInfo> extra = [];
         if (p.HasArcs) extra = [.. p.Extra.Select (a => a * xfm)];
         return new Poly (pts, extra, p.mFlags);
      }
   }

   /// <summary>Create a new Poly by applying a 3D transformation matrix</summary>
   /// Each point is transformed by the given 3D transformation matrix. The Z coordinates
   /// of the results are ignored and the values are 'flattened' to the XY plane. If the matrix
   /// does not project the points to a plane parallel to XY, the results are unpredictable
   /// for arcs, since the continue to remain arcs of circles (not ellipses as might be required
   /// by an oblique projection)
   public static Poly operator * (Poly p, Matrix3 xfm) {
      if (p.IsCircle) {
         var cen = p.Extra[0].Center;
         double radius = cen.DistTo (p.A) * xfm.ScaleFactor;
         return Circle ((Point2)(cen * xfm), radius);
      } else {
         var pts = p.Pts.Select (a => (Point2)(a * xfm)).ToImmutableArray ();
         ImmutableArray<ArcInfo> extra = [];
         if (p.HasArcs) extra = [.. p.Extra.Select (a => a * xfm)];
         return new Poly (pts, extra, p.mFlags);
      }
   }

   // Nested types -------------------------------------------------------------
   [Flags]
   public enum EFlags : ushort {
      Closed = 1, HasArcs = 2, HasOverlaps = 64,
      CW = 4, CCW = 8, Circle = 16, Overlap = 32, Arc = CW | CCW
   }
   readonly EFlags mFlags;

   public enum EWinding {
      Unknown,        // We haven't computed the winding
      CW,             // Clockwise
      CCW,            // Counter-clockwise
      Indeterminate   // Cannot say - open poly, self-intersecting poly etc
   }

   /// <summary>Addition information stored for curved segments (center point, winding)</summary>
   internal readonly struct ArcInfo (Point2 center, EFlags flags) {
      public readonly Point2 Center = center;
      public readonly EFlags Flags = flags;

      public static readonly ArcInfo Nil = new (Point2.Nil, 0);

      public bool CanMerge => (Flags & (EFlags.Arc | EFlags.Overlap)) == 0;

      public static ArcInfo operator * (ArcInfo e, Matrix2 xfm) {
         if ((e.Flags & EFlags.Arc) == 0) return e;
         return new (e.Center * xfm, xfm.IsMirror ? e.Flags ^ EFlags.Arc : e.Flags);
      }

      public static ArcInfo operator * (ArcInfo e, Matrix3 xfm) {
         if ((e.Flags & EFlags.Arc) == 0) return e;
         return new ((Point2)(e.Center * xfm), xfm.HasMirroring ? e.Flags ^ EFlags.Arc : e.Flags);
      }

      public override string ToString () {
         if ((Flags & EFlags.Overlap) != 0) return "Overlap";
         if ((Flags & EFlags.CCW) != 0) return $"CCW {Center.R6 ()}";
         if ((Flags & EFlags.CW) != 0) return $"CCW {Center.R6 ()}";
         return "0";
      }
   }
   /// <summary>This array is populated only if the Poly has any arcs</summary>
   internal readonly ImmutableArray<ArcInfo> Extra;
}
#endregion
