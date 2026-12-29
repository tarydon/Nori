// ────── ╔╗
// ╔═╦╦═╦╦╬╣ NURBSCurve.cs
// ║║║║╬║╔╣║ <<TODO>>
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using System.Threading;

namespace Nori;

#region class NurbsCurve ---------------------------------------------------------------------------
/// <summary>Implements a 3 dimensional spline</summary>
/// This is a generalized spline - any order, rational or irrational
/// Trimmed version of a spline are created by trimming the Domain.
public class NurbsCurve3 : Curve3 {
   /// <summary>Construct a 3D spline given the control points, knot vector and the weights</summary>
   public NurbsCurve3 (int pairId, ImmutableArray<Point3> ctrl, ImmutableArray<double> knot, ImmutableArray<double> weight)
      : this (pairId, ctrl, knot, weight, new (knot[0], knot[^1])) { }

   public NurbsCurve3 (int pairId, ImmutableArray<Point3> ctrl, ImmutableArray<double> knot, ImmutableArray<double> weight, Bound1D domain) : base (pairId) {
      mImp = new SplineImp (ctrl.Length, knot);
      mCtrl = ctrl; Weight = weight;
      Rational = !(weight.IsEmpty || weight.All (a => a.EQ (1)));
      mDomain = domain;
      if (!Rational) Weight = [];
   }

   // Constructor used to create trimmed version of this spline.
   private NurbsCurve3 (NurbsCurve3 original, Bound1D domain) : base (original.PairId) {
      (mImp, mCtrl, Weight, Rational) = (original.mImp, original.Ctrl, original.Weight, original.Rational);
      mDomain = domain;
   }
   NurbsCurve3 () => mImp = null!;
   readonly SplineImp mImp;

   // Properties ---------------------------------------------------------------
   /// <summary>The set of control points for this Spline</summary>
   public ImmutableArray<Point3> Ctrl => mCtrl;
   ImmutableArray<Point3> mCtrl;

   /// <summary>The domain of the NurbsCurve is just from the first to last knot</summary>
   public override Bound1D Domain => mDomain;
   Bound1D mDomain;

   /// <summary>Endpoint of the NurbsCurve</summary>
   public override Point3 End => mDomain.Max == mImp.Knot[^1] ? Ctrl[^1] : GetPoint (mDomain.Max);

   /// <summary>Check if the NurbsCurve is on the XY plane</summary>
   public override bool IsOnXYPlane => Ctrl.All (a => a.Z.EQ (0));
   /// <summary>Check if the NurbsCurve is on the XZ plane</summary>
   public override bool IsOnXZPlane => Ctrl.All (a => a.Y.IsZero (Lib.Delta));

   /// <summary>Is this a rational spline (not all weights are set to 1)</summary>
   public readonly bool Rational;

   /// <summary>Start point of the NurbsCurve</summary>
   public override Point3 Start => mDomain.Min == mImp.Knot[0] ? Ctrl[0] : GetPoint (mDomain.Min);

   /// <summary>Returns the knot vector of the NurbsCurve</summary>
   public ImmutableArray<double> Knot => mImp.Knot;

   /// <summary>Weights attached to the control points</summary>
   /// If this array is empty, then this is a non-rational spline (all weights are 1)
   public readonly ImmutableArray<double> Weight;

   // Methods ------------------------------------------------------------------
   /// <summary>This discretizes the spline into a set of points (piecewise-linear approximation)</summary>
   /// The discetization is adaptive - it ensures that at no point does the error between
   /// the PWL approximation and the original spline curve exceed the given error threshold
   /// 'error'
   public override void Discretize (List<Point3> pts, ETess eTess) {
      // Set up for adaptive evaluation. We create a rough linear approximation by evaluating
      // the spline at each of the unique knot values, and we push these values of t (along with
      // their evaluated points) into a stack of Nodes
      double error = Lib.TessChord[(int)eTess];
      var (knots, errSq, eval) = (mImp.Knot, error * error, new Stack<Node> ());

      (double tmin, double tmax) = mDomain;
      eval.Push (new Node { A = tmax, Pt = GetPoint (tmax), Level = 0 });
      double done = -1;
      foreach (var knot in knots.Reverse ().SkipWhile (a => a >= tmax).TakeWhile (a => a > tmin)) {
         if (knot == done) continue;
         eval.Push (new Node { A = knot, Pt = GetPoint (knot), Level = 0 });
         done = knot;
      }
      eval.Push (new Node { A = tmin, Pt = GetPoint (tmin), Level = 0 });

      // Now the recursive evaluation part - at each iteration of this loop, we pop off two
      // nodes from this stack to see if that linear span needs to be further subdivided.
      const int maxLevel = 5;
      while (eval.Count > 1) {
         Node e1 = eval.Pop (), e2 = eval.Peek ();

         // We want to see if the span between e1 and e2 needs to be further subdivided
         if (e1.Level < maxLevel) {
            double a = e1.A, b = e2.A, amid = (a + b) / 2;
            Point3 pmid = GetPoint (amid);
            // We evaluate points at 0.25, 0.5 and 0.75 of the knot values between e1 and e2.
            // If any of these evaluate points deviates from the straight line connecting e1 and e2
            // by more than the error threshold, then we need to further subdivide this segment into
            // two.
            bool subdivide = pmid.DistToLineSq (e1.Pt, e2.Pt) > errSq
               || GetPoint (0.25.Along (a, b)).DistToLineSq (e1.Pt, e2.Pt) > errSq
               || GetPoint (0.75.Along (a, b)).DistToLineSq (e1.Pt, e2.Pt) > errSq;
            if (subdivide) {
               // If we want to subdivide, we break down the span e1..e2 into two spans:
               // e1..emid and emid..e2 and push these on to the stack (note that we push emid first
               // since this is a 'stack'). Note that we are bumping up the level in these newly
               // pushed spans to avoid recursing too deep
               eval.Push (new Node { A = amid, Pt = pmid, Level = e1.Level + 1 });
               eval.Push (new Node { A = a, Pt = e1.Pt, Level = e1.Level + 1 });
               continue;
            }
         }

         // If we get to this point, we decided not to subdivide the segment e1..e2 so we
         // can just output the point p1
         pts.Add (e1.Pt);
      }
      // Finally, add the last point (endpoint) that still remains on the stack
      pts.Add (eval.Pop ().Pt);
      if (pts.Count == 2) { pts.Insert (1, pts[0].Midpoint (pts[1])); } // REMOVETHIS
   }

   /// <summary>Returns a reversed version of this NURBSCurve</summary>
   /// To reverse, we reverse the Ctrl and Weight vector and the knots are adjusted to 
   /// flip about the center of the original knot vector
   public override NurbsCurve3 Flipped () {
      double uSum = Knot[0] + Knot[^1];
      ImmutableArray<double> knots = [.. Knot.Reverse ().Select (a => uSum - a)];
      return new (PairId, [.. Ctrl.Reverse ()], knots, [.. Weight.Reverse ()], new (uSum - mDomain.Max, uSum - mDomain.Min));
   }

   /// <summary>Evaluates the spline at a given knot value t</summary>
   public override Point3 GetPoint (double t) {
      t = mDomain.Clamp (t);
      while (mFactor.Value!.Length < mImp.Order)
         mFactor.Value = new double[mFactor.Value.Length * 2];

      double[] factor = mFactor.Value;
      int span = mImp.ComputeBasis (t, factor), p = mImp.Degree;
      double x = 0, y = 0, z = 0;
      if (Rational) {
         double wsum = 0;
         for (int j = 0; j <= p; j++) {
            int n = span - p + j;
            double weight = factor[j] * Weight[n];
            Point3 ctrl = Ctrl[n];
            x += ctrl.X * weight; y += ctrl.Y * weight; z += ctrl.Z * weight;
            wsum += weight;
         }
         return new (x / wsum, y / wsum, z / wsum);
      } else {
         for (int j = 0; j <= p; j++) {
            double weight = factor[j];
            Point3 ctrl = Ctrl[span - p + j];
            x += ctrl.X * weight; y += ctrl.Y * weight; z += ctrl.Z * weight;
         }
         return new (x, y, z);
      }
   }
   // This buffer is used to store the results of the SplineImp.ComputeBasis call.
   // To avoid allocating a buffer on each Evaluate call, we make this static. 
   // To then make it thread safe, we mark it as ThreadLocal (we grow this as the 
   // order of the Spline we're evalauting increases, and never shrink this buffer)
   static readonly ThreadLocal<double[]> mFactor = new (() => new double[8]);

   /// <summary>Return the T value corresponding to the given pt</summary>
   public override double GetT (Point3 pt) => (_unlofter ??= new CurveUnlofter (this)).GetT (pt);
   CurveUnlofter? _unlofter;

   /// <summary>Used to adjust the domain of a NurbsCurve (trimming)</summary>
   public void SetDomain (Bound1D domain) => mDomain = domain;

   /// <summary>Sets an updated list of control points</summary>
   public void SetCtrlPts (ImmutableArray<Point3> pts) => mCtrl = pts;

   // Nested types -------------------------------------------------------------
   // Node is an internal struct used during discretization of a spline
   struct Node {
      public Point3 Pt;
      public double A;
      public int Level;
   }

   /// <summary>
   /// Returns a trimmed version of this NurbsCurve3
   /// </summary>
   /// The trim parameters must be within the original domain of the NURBS curve, and
   /// t2 must be > t1. If a reversed curve is required, follow this with a Flipped() call
   public override NurbsCurve3 Trimmed (double t1, double t2) {
      var d = Domain;
      t1 = d.Clamp (t1); t2 = d.Clamp (t2); Lib.Check (t2 > t1);
      return new NurbsCurve3 (this, new (t1, t2));
   }

   // Implementation -----------------------------------------------------------
   // Transforms the NurbsCurve3 by the given transform
   protected override NurbsCurve3 Xformed (Matrix3 xfm)
      => new (PairId, [.. Ctrl.Select (a => a * xfm)], mImp.Knot, Weight, mDomain);
}
#endregion
