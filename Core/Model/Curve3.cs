// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Curve3.cs
// ║║║║╬║╔╣║ Implements Curve3 and various types of derived curve
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using System.Threading;
namespace Nori;

#region class Curve3 -------------------------------------------------------------------------------
/// <summary>Base class for various types of Curve3</summary>
/// A Curve3 represents a parametric curve in 3D space. Most Curve3 are found embedded
/// in Contour3 objects, which form the boundaries of BREP surfaces. An important property
/// of a Curve3 is the PairId, through which it gets connected to a corresponding Curve3 
/// on the 'other side' of an edge of a model. In a closed manifold object, there will be
/// exactly two Curve3 with a particular PairId. 
public abstract class Curve3 {
   // Constructors -------------------------------------------------------------
   protected Curve3 (int pairId) => PairId = pairId;
   protected Curve3 () { }

   // Properties ---------------------------------------------------------------
   /// <summary>Returns the domain of the Curve</summary>
   public abstract Bound1D Domain { get; }

   /// <summary>Get the end point of the curve</summary>
   public abstract Point3 End { get; }

   /// <summary>Is this curve lying on the XY plane?</summary>
   public abstract bool IsOnXYPlane { get; }
   /// <summary>Is this curve lying on the XZ plane?</summary>
   public abstract bool IsOnXZPlane { get; }

   /// <summary>Get the start point of the curve</summary>
   public abstract Point3 Start { get; }

   /// <summary>Returns the point at the middle of the domain</summary>
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public Point3 Midpoint => GetPoint (Domain.Mid);

   /// <summary>If non-zero, this is the pair-ID of this edge</summary>
   /// In each fully connected manifold model, there are exactly two edges with
   /// the same pair-ID. These are the two co-edges on two adjacent faces that are
   /// touching each other. If these two edges are E1 and E2, then 
   /// E1.Start==E2.End, and E1.End==E2.Start, and they run against each other. 
   public readonly int PairId;

   /// <summary>Is this Curve tagged 'overlap'</summary>
   /// These are typically the curves connecting planes & cylinders tangentially in sheet-metal
   /// models, and these curves are tagged as IsOverlap so they don't contribute a stencil line
   /// in the drawing unfolding
   public bool IsOverlap { 
      get => (mFlags & E3Flags.Overlap) != 0;
      set { if (value) mFlags |= E3Flags.Overlap; else mFlags &= ~E3Flags.Overlap; }
   }
   E3Flags mFlags;

   // Methods ------------------------------------------------------------------
   /// <summary>Returns a PiecewiseLinear approximation of this curve</summary>
   /// 1. The curve is approximated with the given error threshold
   /// 2. In addition, the maxAngStep value is used to provide a maximum turn angle
   ///    that cannot be exceeded (this really works only for a smooth curve like an
   ///    arc or NURB with at least 2nd order continuity)
   /// Derived classes MUST implement this
   public abstract void Discretize (List<Point3> pts, ETess tolerance);

   /// <summary>Returns a new curve flipped in direction</summary>
   public abstract Curve3 Flipped ();

   /// <summary>Evaluates the point at a given parameter value t</summary>
   /// Derived classes MUST implement this 
   public abstract Point3 GetPoint (double t);

   /// <summary>Evaluates the tangent at a given parameter value t</summary>
   /// Derived classes CAN implement this for optimizing, otherwise this default
   /// implementation approximates the tangent using two evaluations 
   public virtual Vector3 GetTangent (double t) {
      var d = Domain;
      double dt = d.Length / 50;
      double t0 = d.Clamp (t - dt), t1 = d.Clamp (t + dt);
      return (GetPoint (t1) - GetPoint (t0)).Normalized ();
   }

   /// <summary>Returns the point at a given parameter value T along the curve</summary>
   /// Derived clases MUST implement this
   public abstract double GetT (Point3 pt);

   /// <summary>Trim the curve at the given parameters and return a new curve.</summary>
   /// <param name="t1">Starting point for the trim</param>
   /// <param name="t2">Ending point for the trim</param>
   /// <param name="reverseDir">For cyclical curves (circle, ellipse) indicates if the direction
   /// sense must be reversed. Ignore for non-cyclical curves.</param>
   /// <returns>A new trimmed curve.</returns>
   public abstract Curve3 Trimmed (double t1, double t2, bool reverseDir);

   /// <summary>Returns a copy of this curve transformed by the given transform</summary>
   public static Curve3 operator * (Curve3 curve, Matrix3 xfm) {
      var c2 = curve.Xformed (xfm); c2.mFlags = curve.mFlags;
      return c2;
   }

   // Implementation -----------------------------------------------------------
   public override string ToString () => $"{GetType ().Name}{(IsOverlap ? "*" : "")} ID={PairId}, {Start} to {End}";

   // Override this in each derived Curve3
   protected abstract Curve3 Xformed (Matrix3 xfm);
}
#endregion

#region class Arc3 ---------------------------------------------------------------------------------
/// <summary>Arc3 represents a section of a circular arc in space</summary>
/// The Arc3 is defined on the XY plane - always clockwise, with the center at the
/// origin and winding counter-clockwise about the Z axis. Then, it is lofted into space
/// using the specified coord-system CS.
public class Arc3 : Curve3 {
   // Constructors -------------------------------------------------------------
   /// <summary>Construct an Arc3</summary>
   /// The Arc3 always starts at the point (Radius,0,0) in the canonical space, before
   /// being transformed into the final CS. 
   public Arc3 (int pairId, CoordSystem cs, double radius, double angSpan) : base (pairId)
      => (CS, Radius, AngSpan) = (cs, radius, angSpan);
   Arc3 () { }

   /// <summary>Creates an arc passing through 3 points</summary>
   /// The input to this routine actually takes 4 points - the start point, mid-point, 
   /// the 3-quarter point and the end point of the arc. This might seem strange, but 
   /// consider that a lot of the time, we are constructing full-circle arcs. In these cases,
   /// the start and end points are the same and the start-mid-end trio of points actually
   /// degenerates to a collinear case. We cannot therefore construct the arc then. Thus
   /// we pass a three-quarter point (a point at about 0.75 lie) on the arc and that can
   /// serve as a backup in case the end-point is too close to the start point.
   public Arc3 (int pairId, Point3 start, Point3 mid, Point3 threeQ, Point3 end) : base (pairId) {
      Point3 cen; Vector3 vecx, vecy;
      if (start.DistTo (end) > start.DistTo (threeQ) - Lib.Delta) {
         cen = Geo.Get3PCircle (start, mid, end);
         vecx = start - cen; vecy = mid - cen;
      } else {
         cen = Geo.Get3PCircle (start, mid, threeQ);
         if (start.DistTo (threeQ) > start.DistTo (mid))
            (vecx, vecy) = (start - cen, mid - cen);
         else {
            Point3 quarter = threeQ + (cen - threeQ) * 2;
            (vecx, vecy) = (start - cen, quarter - cen);
         }
      }
      if (cen.IsNil) throw new ArgumentException ("Cannot make an Arc through collinear points");
      var cs = new CoordSystem (cen, vecx, vecy);
      Matrix3 from = Matrix3.From (in cs);

      Point2 pend = (Point2)(end * from);
      double span = Point2.Zero.AngleTo (pend);
      if (span.IsZero (Lib.Delta)) span = Lib.TwoPI;
      else if (span < 0) span += Lib.TwoPI;
      CS = cs; Radius = cen.DistTo (start); AngSpan = span;
   }

   // Properties ---------------------------------------------------------------
   /// <summary>Angular span of the arc (in radians)</summary>
   /// The arc always starts at the point (Radius, 0, 0) in its local
   /// coordinate system, so just the angular span is enough to specify the extent
   [Radian]
   public readonly double AngSpan;

   /// <summary>The coordinate system in which the Arc3 is defined</summary>
   /// In this CS, the arc lies in the XY plane, and winds CCW about the Z
   /// axis. The start point of the arc is along the X axis and the angular span
   /// is in radians. So, with an angular span of +PI/2, the arc will finish
   /// at (0, Radius, 0), or exactly on the Y axis
   public readonly CoordSystem CS;

   /// <summary>Returns the center point of the arc</summary>
   public Point3 Center => CS.Org;

   /// <summary>The domain of an arc is always in radians</summary>
   public override Bound1D Domain => new (0, AngSpan);

   /// <summary>Get the endpoint of the Arc</summary>
   public override Point3 End => GetPoint (AngSpan);

   /// <summary>Radius of the arc</summary>
   public readonly double Radius;

   /// <summary>Check if the arc is on the XY plane</summary>
   public override bool IsOnXYPlane => CS.Org.Z.IsZero (Lib.Delta) && Math.Abs (CS.VecZ.Z).EQ (1, Lib.Delta);
   /// <summary>Check if the arc is on the XZ plane</summary>
   public override bool IsOnXZPlane => CS.Org.Y.IsZero (Lib.Delta) && Math.Abs (CS.VecZ.Y).EQ (1, Lib.Delta);

   /// <summary>Start point of the Arc3 (is always at (Radius,0,0) in the local coordinate system)</summary>
   public override Point3 Start => CS.Org + CS.VecX * Radius;

   // Methods ------------------------------------------------------------------
   /// <summary>Converts Arc3 to a piecewise-linear approximation</summary>
   /// <param name="pts">Points are added to this list</param>
   /// <param name="tolerance">Linear tolerance - the chords formed by the PWL approximation
   /// don't deviate from the original arc by more than this</param>
   /// <param name="maxAngStep">Angular tolerance - successive chords in the PWL approximation
   /// don't have a turn angle more than this between them</param>
   public override void Discretize (List<Point3> pts, ETess eTess) {
      int n = Lib.GetArcSteps (Radius, AngSpan, eTess);
      if (AngSpan.EQ (Lib.TwoPI) && n.IsOdd ()) n++;
      for (int i = 0; i <= n; i++) pts.Add (GetPoint ((double)i / n * AngSpan));
   }

   /// <summary>Returns a copy of the arc running in the other direction</summary>
   public override Arc3 Flipped () {
      Vector3 xAxis = (End - Center).Normalized (), yAxis = -CS.VecZ * xAxis;
      return new (PairId, new (CS.Org, xAxis, yAxis), Radius, AngSpan);
   }

   /// <summary>Returns the point at a given lie</summary>
   public override Point3 GetPoint (double t) {
      var (sin, cos) = Math.SinCos (t);
      return CS.Org + CS.VecX * (Radius * cos) + CS.VecY * (Radius * sin);
   }

   /// <summary>Returns the tangent a the given value of t</summary>
   public override Vector3 GetTangent (double t) {
      var (sin, cos) = Math.SinCos (t);
      return CS.VecX * -sin + CS.VecY * cos;
   }

   /// <summary>Computes the T value corresponding to the given point</summary>
   public override double GetT (Point3 pt) {
      pt *= (_from ??= Matrix3.From (CS));
      double ang = Math.Atan2 (pt.Y, pt.X);
      if (ang < 0) ang += Lib.TwoPI;
      return ang;
   }
   Matrix3? _from;

   public override Curve3 Trimmed (double t1, double t2, bool reverseDir) {
      t1 = Lib.NormalizeAngle (t1); t2 = Lib.NormalizeAngle (t2);
      if (t1 < 0) t1 += Lib.TwoPI; if (t2 < 0) t2 += Lib.TwoPI;
      Vector3 zaxis = CS.VecZ, xaxis = CS.VecX;
      xaxis = xaxis.Rotated (zaxis, t1);
      if (reverseDir) {
         if (t1 < t2)
            return new Arc3 (PairId, new CoordSystem (CS.Org, xaxis, -zaxis * xaxis), Radius, Lib.TwoPI - (t2 - t1));
         else
            return new Arc3 (PairId, new CoordSystem (CS.Org, xaxis, -zaxis * xaxis), Radius, t1 - t2);
      } else {
         // Allign X axis with the first point.
         if (t1 < t2)
            return new Arc3 (PairId, new CoordSystem (CS.Org, xaxis, zaxis * xaxis), Radius, t2 - t1); // Update angle span.
         else
            return new Arc3 (PairId, new CoordSystem (CS.Org, xaxis, zaxis * xaxis), Radius, Lib.TwoPI - (t1 - t2));
      }
   }

   public bool TryCombine (Arc3 a2, [NotNullWhen (true)] out Curve3? cout) {
      cout = null;
      if (!Radius.EQ (a2.Radius) || !Center.EQ (a2.Center)) return false;
      if (!CS.VecZ.EQ (a2.CS.VecZ) || AngSpan * a2.AngSpan < 0) return false;
      cout = new Arc3 (Math.Min (PairId, a2.PairId), CS, Radius, AngSpan + a2.AngSpan);
      return true;
   }

   // Implementation -----------------------------------------------------------
   public override string ToString ()
      => $"{base.ToString ()} R={Radius.Round (2)} Span={AngSpan.R2D ().Round (1)}\u00b0";

   // Transform the Arc3 by the given CS
   protected override Arc3 Xformed (Matrix3 xfm) => new Arc3 (PairId, CS * xfm, Radius * xfm, AngSpan);
}
#endregion

#region class Ellipse3 -----------------------------------------------------------------------------
/// <summary>Ellipse3 implements a curve (canonical is on XY plane, projected into a space CS)</summary>
public sealed class Ellipse3 : Curve3 {
   // Constructors -------------------------------------------------------------
   /// <summary>Constructs an Ellipse3 given X & Y radii, start and end angles</summary>
   /// The ellipse is defined in the XY plane first and then lofted up into the final position
   /// using the given CS. The Ellipse always goes CCW from ang0 to ang1. To allow wrapping around
   /// the X axis (say 1.5Pi to 2.5Pi - negative Y to positive Y) ang1 can be greater than Lib.TwoPi.
   public Ellipse3 (int pairId, CoordSystem cs, double xRadius, double yRadius, double ang0, double ang1) : base (pairId) {
      CS = cs; XRadius = xRadius; YRadius = yRadius;
      while (ang0 < 0) ang0 += Lib.TwoPI;
      while (ang1 < ang0) ang1 += Lib.TwoPI;
      mDomain = new (ang0, ang1);
   }
   Ellipse3 () { }

   // Properties ---------------------------------------------------------------
   /// <summary>CoordSystem in which this Ellipse is defined</summary>
   public readonly CoordSystem CS;

   /// <summary>The domain of an Ellipse3 is in radians</summary>
   [Radian]
   public override Bound1D Domain => mDomain;   // CLEANUP: Replace Bound1D with 'Domain' type
   readonly Bound1D mDomain;

   /// <summary>End is the curve evaluated at the max limit of the domain</summary>
   public override Point3 End => GetPoint (mDomain.Max);

   /// <summary>Checks if the Ellipse3 is on the XY plane</summary>
   public override bool IsOnXYPlane => CS.Org.Z.IsZero () && Math.Abs (CS.VecZ.Z).EQ (1);
   /// <summary>Checks if the Ellipse3 is on the XZ plane</summary>
   public override bool IsOnXZPlane => CS.Org.Y.IsZero (Lib.Delta) && Math.Abs (CS.VecZ.Y).EQ (1, Lib.Delta);

   /// <summary>Start is the curve evaluated at the min limit of the domain</summary>
   public override Point3 Start => GetPoint (mDomain.Min);

   /// <summary>Radius of the ellipse along the X direction</summary>
   public readonly double XRadius;
   /// <summary>Radius of the ellipse along the Y direction</summary>
   public readonly double YRadius;

   // Methods ------------------------------------------------------------------
   /// <summary>Discretize the arc with a given</summary>
   public override void Discretize (List<Point3> pts, ETess eTess) {
      double angSpan = mDomain.Length;
      int n = Lib.GetArcSteps ((XRadius + YRadius) / 2, angSpan, eTess);
      if (angSpan.EQ (Lib.TwoPI) && n.IsOdd ()) n++;
      for (int i = 0; i <= n; i++) pts.Add (GetPoint (((double)i / n).Along (mDomain)));
   }

   /// <summary>Returns a copy of the Ellipse3 running in the opposite direction</summary>
   public override Ellipse3 Flipped () {
      var newCS = new CoordSystem (CS.Org, CS.VecX, -CS.VecY);
      return new (PairId, newCS, XRadius, YRadius, Lib.TwoPI - mDomain.Max, Lib.TwoPI - mDomain.Min);
   }

   /// <summary>Returns the point at a given parameter value t (which is directly in domains)</summary>
   public override Point3 GetPoint (double t) {
      var (sin, cos) = Math.SinCos (t);
      return CS.Org + CS.VecX * (XRadius * cos) + CS.VecY * (YRadius * sin);
   }

   /// <summary>Returns the t value of a given point</summary>
   public override double GetT (Point3 pt) {
      pt *= (_from ??= Matrix3.From (CS));
      double ang = Math.Atan2 (pt.Y, pt.X);
      if (ang < 0) ang += Lib.TwoPI;
      return ang;
   }
   Matrix3? _from;

   public override Curve3 Trimmed (double t1, double t2, bool reverseDir) {
      t1 = Lib.NormalizeAngle (t1); t2 = Lib.NormalizeAngle (t2);
      if (t1 < 0) t1 += Lib.TwoPI; if (t2 < 0) t2 += Lib.TwoPI;
      if (reverseDir) return new Ellipse3 (PairId, CS, XRadius, YRadius, t2, t1 < t2 ? t1 + Lib.TwoPI : t1).Flipped ();
      else return new Ellipse3 (PairId, CS, XRadius, YRadius, t1, t2 < t1 ? t2 + Lib.TwoPI : t2);
   }

   /// <summary>Returns the Ellipse transformed by a given transform</summary>
   protected override Ellipse3 Xformed (Matrix3 xfm)
      => new (PairId, CS * xfm, XRadius * xfm, YRadius * xfm, mDomain.Min, mDomain.Max);
}
#endregion

#region class Line3 --------------------------------------------------------------------------------
/// <summary>Line3 implements a linear edge between two points</summary>
public sealed class Line3 : Curve3 {
   // Constructors -------------------------------------------------------------
   public Line3 (int pairId, Point3 start, Point3 end) : base (pairId) => (mStart, mEnd) = (start, end);
   Line3 () { }

   // Properties ---------------------------------------------------------------
   /// <summary>Domain of a Line is 0..1</summary>
   public override Bound1D Domain => new (0, 1);

   /// <summary>End point of the line</summary>
   public override Point3 End => mEnd;
   readonly Point3 mEnd;

   /// <summary>Checks if the Line is on the XY plane</summary>
   public override bool IsOnXYPlane => mStart.Z.IsZero () && mEnd.Z.IsZero ();
   /// <summary>Checks if the line is on the XZ plane</summary>
   public override bool IsOnXZPlane => mStart.Y.IsZero (Lib.Delta) && mEnd.Y.IsZero (Lib.Delta);

   /// <summary>Length of the line</summary>
   public double Length => Start.DistTo (End);

   /// <summary>Start point of the line</summary>
   public override Point3 Start => mStart;
   readonly Point3 mStart;

   // Methods ------------------------------------------------------------------
   /// <summary>Discretize just adds the start point of the Line3</summary>
   /// The convention is that the end point is never included (it is added as part of the next curve)
   public override void Discretize (List<Point3> pts, ETess _) {
      pts.Add (mStart); pts.Add (mEnd);
   }

   public override Line3 Flipped () => new (PairId, mEnd, mStart);

   /// <summary>Gets the point at a given lie</summary>
   public override Point3 GetPoint (double lie) => lie.Along (mStart, mEnd);

   /// <summary>The tangent anywhere along a line is independent of the paramter value t</summary>
   public override Vector3 GetTangent (double t) => (mEnd - mStart).Normalized ();

   /// <summary>Returns the T value of a given point</summary>
   public override double GetT (Point3 pt) => pt.GetLieOn (mStart, mEnd);

   public override Curve3 Trimmed (double t1, double t2, bool _) =>
      new Line3 (PairId, GetPoint (t1), GetPoint (t2));

   public bool TryCombine (Line3 a2, [NotNullWhen (true)] out Curve3? aout) {
      aout = null;
      if (!a2.End.DistToLine (Start, End).IsZero ()) return false;
      if (a2.End.GetLieOn (Start, End) < 1) return false;
      aout = new Line3 (Math.Min (PairId, a2.PairId), Start, a2.End);
      return true; 
   }

   // Implementation -----------------------------------------------------------
   public override string ToString () => $"{base.ToString ()}, Len={Start.DistTo (End).Round (2)}";

   // Transformed copy of this line
   protected override Line3 Xformed (Matrix3 xfm) => new (PairId, mStart * xfm, mEnd * xfm);
}
#endregion

#region class Polyline3 ----------------------------------------------------------------------------
/// <summary>Represents a PWL segment</summary>
public class Polyline3 : Curve3 {
   // Constructors -------------------------------------------------------------
   /// <summary>Create the Polyline3, given a set of pts</summary>
   public Polyline3 (int pairId, ImmutableArray<Point3> pts) : base (pairId) => Pts = pts;
   Polyline3 () { }

   // Properties ---------------------------------------------------------------
   /// <summary>The domain of the Polyline3 is 0 .. Pts.Length-1</summary>
   public override Bound1D Domain => new (0, Pts.Length - 1);

   /// <summary>The end of the Polyline3</summary>
   public override Point3 End => Pts[^1];

   /// <summary>Checks if the Polyline3 is on the XY plane</summary>
   public override bool IsOnXYPlane => Pts.All (a => a.Z.EQ (0));
   /// <summary>Checks if the Polyline3 is on the XZ plane</summary>
   public override bool IsOnXZPlane => Pts.All (a => a.Y.IsZero (Lib.Delta));

   /// <summary>The set of points making up the Polyline3</summary>
   public readonly ImmutableArray<Point3> Pts;

   /// <summary>The start of the Polyline3</summary>
   public override Point3 Start => Pts[0];

   // Methods ------------------------------------------------------------------
   /// <summary>Discretize the Polyline3 just returns the set of points</summary>
   public override void Discretize (List<Point3> pts, ETess _)
      => pts.AddRange (Pts);

   public override Polyline3 Flipped () => new Polyline3 (PairId, [.. Pts.Reverse ()]);

   /// <summary>Gets the point at a given lie</summary>
   public override Point3 GetPoint (double lie) {
      if (lie < Lib.Epsilon) return Start;
      else if (lie >= Pts.Length - 1 - Lib.Epsilon) return End;
      int n = (int)lie;
      return (lie - n).Along (Pts[n], Pts[n + 1]);
   }

   /// <summary>Gets the T value for the given point</summary>
   public override double GetT (Point3 pt) {
      int iBest = 0;
      double minDist = double.MaxValue;
      for (int i = 0; i < Pts.Length - 1; i++) {
         double d = pt.DistToLineSeg (Pts[i], Pts[i + 1]);
         if (d < minDist) (minDist, iBest) = (d, i);
      }
      return pt.GetLieOn (Pts[iBest], Pts[iBest + 1]) + iBest;
   }

   public override Curve3 Trimmed (double t1, double t2, bool _) {
      var d = Domain;
      (t1, t2) = (t1.Clamp (d.Min, d.Max), t2.Clamp (d.Min, d.Max));
      bool reversed = false;
      if (t1 > t2) {
         reversed = true;
         (t1, t2) = (t2, t1); // Swap
      }
      (int n1, int n2) = ((int)t1, (int)t2);
      (double f1, double f2) = (t1 - n1, t2 - n2);
      Polyline3 trimmed = (f1.IsZero (), f2.IsZero ()) switch {
         (true, true) => new Polyline3 (PairId, Pts[n1..(n2 + 1)]),
         (true, false) => new Polyline3 (PairId, [.. Pts[n1..(n2 + 1)], f2.Along (Pts[n2], Pts[n2 + 1])]),
         (false, true) => new Polyline3 (PairId, [f1.Along (Pts[n1], Pts[n1 + 1]),.. Pts[(n1 + 1)..n2]]),
         _ => new Polyline3 (PairId, [f1.Along (Pts[n1], Pts[n1 + 1]),.. Pts[(n1 + 1)..(n2 + 1)], f2.Along (Pts[n2], Pts[n2 + 1])])
      };
      if (reversed) return trimmed.Flipped ();
      else return trimmed;
   }

   // Implementation -----------------------------------------------------------
   // Transform the Polyline3 by the given xfm
   protected override Polyline3 Xformed (Matrix3 xfm)
      => new (PairId, [.. Pts.Select (a => a * xfm)]);
}
#endregion

#region class RevCurve3 ----------------------------------------------------------------------------
/// <summary>A Curve3 that is just the 'reverse' of another existing Curve3</summary>
public class RevCurve3 : Curve3 {
   RevCurve3 () => mBasis = null!;
   public RevCurve3 (Curve3 basis) : base (basis.PairId) => mBasis = basis;

   public override Bound1D Domain => mBasis.Domain;
   public override Point3 End => mBasis.Start;
   public override bool IsOnXYPlane => mBasis.IsOnXYPlane;
   public override bool IsOnXZPlane => mBasis.IsOnXZPlane;
   public override Point3 Start => mBasis.End;

   public override void Discretize (List<Point3> pts, ETess tolerance) {
      List<Point3> tmp = []; mBasis.Discretize (tmp, tolerance); tmp.Reverse ();
      pts.AddRange (tmp);
   }

   public override Curve3 Flipped () => mBasis;
   public override Point3 GetPoint (double t) => mBasis.GetPoint (Domain.Max - (t - Domain.Min));
   public override double GetT (Point3 pt) => throw new NotImplementedException ();
   public override Curve3 Trimmed (double t1, double t2, bool reverseDir) => throw new NotImplementedException ();
   protected override RevCurve3 Xformed (Matrix3 xfm) => new (mBasis * xfm);

   public override string ToString () => $"RevCurve3({mBasis.GetType ().Name}){(IsOverlap ? "*" : "")} ID={PairId}, {Start} to {End}";

   public Curve3 Basis => mBasis;
   readonly Curve3 mBasis;
}
#endregion

#region class Contour3 -----------------------------------------------------------------------------
/// <summary>Contour3 is a collection of Curve3 connected end-to-end</summary>
/// Typically surfaces are bounded by a set of Contour3
public class Contour3 {
   // Constructors -------------------------------------------------------------
   public Contour3 (ImmutableArray<Curve3> edges) {
      mCurves = edges;
      Curve3 c0 = mCurves[0];
      for (int i = 1; i < mCurves.Length; i++) {
         Curve3 c1 = mCurves[i];
         Lib.Check (c0.End.EQ (c1.Start, MAGIC_ContourGap), "Disjoint contour");
         c0 = c1;
      }
   }
   Contour3 () { }
   const double MAGIC_ContourGap = 0.1;

   /// <summary>Create a Contour3 by transforming a Poly into space</summary>
   public Contour3 (Poly poly, Matrix3 xfm) => mCurves = [.. poly.Segs.Select (a => a * xfm)];

   // Properties ---------------------------------------------------------------
   /// <summary>The list of Curve3  in this Contour3</summary>
   public ImmutableArray<Curve3> Curves => mCurves;
   readonly ImmutableArray<Curve3> mCurves;

   // Methods ------------------------------------------------------------------
   /// <summary>Discretize this Contour3 into a piecewise-linear approximation</summary>
   public void Discretize (List<Point3> pts, ETess eTess) {
      for (int i = 0; i < mCurves.Length; i++) {
         mCurves[i].Discretize (pts, eTess);
         // The endpoint of curve N is also the start point of curve N + 1
         if (i < mCurves.Length - 1) pts.RemoveLast ();
      }
   }

   /// <summary>Project the Contour3 into a</summary>
   public Poly Flatten (Matrix3 xfm, bool ignoreZ = false) {
      var pb = new PolyBuild ();
      pb.Begin (Xfm (mCurves[0].Start));
      foreach (var edge in mCurves) {
         switch (edge) {
            case Line3 line:
               pb.Line (Xfm (line.End));
               if (line.IsOverlap) pb.TagLastOverlap ();
               break;
            case Arc3 arc:
               var (center, end) = (Xfm (arc.Center), Xfm (arc.End));
               bool ccw = (arc.CS.VecZ * xfm).Z > 0;
               // An arc that is a full 360 degrees - split and output as two separate
               // arcs
               if (arc.AngSpan.EQ (Lib.TwoPI)) 
                  pb.Arc (center + (center - end), center, ccw);
               pb.Arc (end, center, ccw);
               break;
            case Polyline3 poly:
               foreach (var pt in poly.Pts.Skip (1)) pb.Line (Xfm (pt));
               break;
            case RevCurve3 rev:
               if (rev.Basis is not Line3 line1) goto default;
               pb.Line (Xfm (rev.End));
               if (rev.IsOverlap) pb.TagLastOverlap ();
               break;
            default:
               var pts = ListPool<Point3>.Borrow ();
               try {
                  edge.Discretize (pts, Ent3.MeshQuality);
                  foreach (var pt in pts.Skip (1)) pb.Line (Xfm (pt));
               } finally {
                  ListPool<Point3>.Return (pts);
               }
               break;
         }
      }
      var apoly = pb.End (true);
      return apoly;

      // Helpers ...........................................
      Point2 Xfm (Point3 pt) {
         pt *= xfm;
         if (!ignoreZ) Lib.Check (pt.Z.IsZero (MAGIC_ContourFlatness), "Non-planar contour");
         return new (pt.X, pt.Y);
      }
   }

   public bool TrySimplify ([NotNullWhen (true)] out Contour3? simplified) {
      List<Curve3>? output = null;
      IList<Curve3> input = Curves;
      for (int i = input.Count - 1; i >= 0; i--) {
         int i0 = (i - 1).Wrap (input.Count); if (i == i0) continue;
         Curve3 c0 = input[i0], c1 = input[i];
         if (c0.GetType () != c1.GetType ()) continue;

         Curve3? cout = null;
         if (c0 is Arc3 arc0) arc0.TryCombine ((Arc3)c1, out cout);
         else if (c0 is Line3 line0) line0.TryCombine ((Line3)c1, out cout);
         if (cout == null) continue;

         if (output == null) { output = [.. input]; input = output; }
         input[i0] = cout; input.RemoveAt (i);
      }
      if (output != null) { simplified = new Contour3 ([.. output]); return true; }
      simplified = null; return false;
   }

   // Operators ------------------------------------------------------------------------------------
   /// <summary>Transform the Contour3 by the given transform</summary>
   public static Contour3 operator * (Contour3 con, Matrix3 xfm)
      => new ([.. con.Curves.Select (a => a * xfm)]);

   const double MAGIC_ContourFlatness = 0.1;
}
#endregion
