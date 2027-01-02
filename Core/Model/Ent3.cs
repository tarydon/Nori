// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Ent3.cs
// ║║║║╬║╔╣║ Defines some of the Ent3 hierarchy of classes (the abstract base classes)
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori;

#region class Ent3 ---------------------------------------------------------------------------------
/// <summary>The base class for all Ent3</summary>
/// The hierarchy below shows the different classes derived from Ent3. When we import a STEP file,
/// all the surfaces from the BREP become objects of types derived from E3Surface (that is the level
/// at which we maintain connectivity information). When we do a sheet-metalization of that model, 
/// we create entities derived from E3Thick (then we have a developable sheet-metal model). 
/// 
/// All E3Surface are parametric surfaces, and the documentation of each surface defines the 
/// parametrization. Each point on the surface can be converted to a corresponding point in UV
/// space (parameter space) by the GetUV method. (Caveat: for some points like the poles of a sphere,
/// this is not a well defined function!). From a given UV value in parameter space, we can compute
/// the corresponding point on the surface (using the GetPoint method) and the corresponding normal
/// at that point (using the GetNormal method). 
/// 
/// The "parametrization" is useful in many places. For example, given a particular point on the
/// surface (which we might get from Lux.Pick for example), we can get the UV and then get the normal
/// to compute the normal at that point. Also, the parametrized UV curves of the surface form a set
/// of 2D polylines, and can be used as a starting point to tessellate the surface. 
/// 
/// A subset of the E3Surface types are derived from E3CSSurface. These are some common primitives
/// like sphere, torus, cone etc. They are often canonically defined to be at the origin, oriented
/// along the principal X, Y, Z axes, and then 'lofted up' into their final positions using a 
/// transformation CS (Coordinate System). This definition simplifies the GetPoint, GetUV type methods
/// for these surfaces much simpler, since we can work with a canonical definition and finally just
/// transform to/from the final positioning and orientation of the surface. 
///
/// E3Mesh                - Wrapper around a Mesh
/// E3Thick               - Base for all sheet-metal models (entities with thickness)
///   E3Sheet             - Thick planar surface (equivalent of Flux E3Plane)
///   E3Flex              - Represents a deforming area of the sheet (bend line)
/// E3Curve               - Curves in space
/// E3Contour             - Contour in space - not bound to any surface
/// E3Surface             - Basis for BRep model (parametric surface with trimming curves, connectivity)
///   E3CSSurface         - Surfaces defined in a canonical world space and lofted up using a CS
///     E3Cylinder        - Cylindrical surface (canonical definition with base center at origin, axis along +Z)
///     E3Cone            - Conical surface (canonical definition with base center at origin, axis along +Z)
///     E3Plane           - Plane defined by a set of Poly lofted into space
///     E3Sphere          - Spherical surface (canonical definition with center at origin)
///     E3SpunSurface     - Surface defined by spinning a generatrix curve about an axis
///     E3SweptSurface    - Surface defined by sweeping a generatrix curve along a line
///     E3Torus           - Toroidal surface (canonical definition with center at origin, aligned to XY plane)
///   E3NurbSurface       - Rational spline surface of arbitrary order / degree
///   E3RuledSurface      - Surface defined by drawing ruling lines between two equi-parametric curves
/// E3Insert              - A reference to an E3Block with a specified transformation matrix
[EPropClass]
public abstract partial class Ent3 {
   // Constructors -------------------------------------------------------------
   /// <summary>Protected constructor - each Ent3 has an Id</summary>
   protected Ent3 (int id) => Id = id;
   protected Ent3 () { }

   // Properties ---------------------------------------------------------------
   /// <summary>Returns the Bound of the Ent3 (overridden in descendents)</summary>
   public abstract Bound3 Bound { get; }

   /// <summary>Color of tihs marker</summary>
   public Color4 Color { get => mColor; set { mColor = value; Notify (EProp.Attributes); } }
   Color4 mColor = Color4.Nil;

   /// <summary>Returns the flags for this entity</summary>
   public E3Flags Flags => mFlags;

   /// <summary>ID of the surface (often used to map to an entity number in STEP / IGES etc)</summary>
   public readonly int Id;

   /// <summary>Is the normal flipped (back-side of surface is to be used)</summary>
   public bool IsNormalFlipped { get => Get (E3Flags.FlipNormal); set => Set (E3Flags.FlipNormal, value); }
   /// <summary>Is the Genetrix lying in the XY or XZ plane</summary>
   public bool IsGeneratrixFlat => Get (E3Flags.GeneratrixFlat);

   /// <summary>Is this entity colliding with something else?</summary>
   public bool IsColliding {
      get => Get (E3Flags.Colliding);
      set { if (Set (E3Flags.Colliding, value)) Notify (EProp.Colliding); }
   }

   /// <summary>Is this entity selected?</summary>
   public bool IsSelected {
      get => Get (E3Flags.Selected);
      set { if (Set (E3Flags.Selected, value)) Notify (EProp.Selected); }
   }

   /// <summary>Should this entity be rendered using a translucent (glass) shader</summary>
   public bool IsTranslucent { 
      get => Get (E3Flags.Translucent);
      set { if (Set (E3Flags.Translucent, value)) Notify (EProp.Geometry); }
   }

   /// <summary>Quality used for surface / flat meshes</summary>
   public static ETess MeshQuality = ETess.Medium;

   /// <summary>Don't draw stencil lines around this model's wireframes</summary>
   public bool NoStencil { 
      get => Get (E3Flags.NoStencil);
      set { if (Set (E3Flags.NoStencil, value)) Notify (EProp.Geometry); }
   }

   // Operators ----------------------------------------------------------------
   /// <summary>Returns a transformed copy of the Ent3, given the transformation matrix</summary>
   public static Ent3 operator * (Ent3 ent, Matrix3 xfm) {
      var newEnt = ent.Xformed (xfm);
      newEnt.mFlags = ent.mFlags;
      return newEnt;
   }

   // Protected ----------------------------------------------------------------
   // Bitflags for this entity
   protected E3Flags mFlags;
   // Returns true if the specified bit is set
   protected bool Get (E3Flags bit) => (mFlags & bit) != 0;
   // Sets/resets one bit from the flags, returns true if state changed
   protected bool Set (E3Flags bits, bool value) {
      var old = mFlags;
      if (value) mFlags |= bits; else mFlags &= ~bits;
      return mFlags != old;
   }

   /// <summary>Derived classes override this to do the actual transformation</summary>
   protected abstract Ent3 Xformed (Matrix3 xfm);

   /// <summary>Derived classes override this to return a bound under transformation</summary>
   public abstract Bound3 GetBound (Matrix3 xfm);

   // Implementation -----------------------------------------------------------
   public override string ToString () => $"{GetType ().Name} #{Id}";
}
#endregion

#region enum E3Flags -------------------------------------------------------------------------------
/// <summary>Bitflags for Ent3</summary>
[Flags]
public enum E3Flags : uint {
   Selected = 1 << 0, Translucent = 1 << 1, FlipNormal = 1 << 2, GeneratrixFlat = 1 << 3,
   ULinear = 1 << 4, VLinear = 1 << 5, NoStencil = 1 << 6, Colliding = 1 << 7, 
   ContourWindingChecked = 1 << 8, Overlap = 1 << 9, IsMinorTorus = 1 << 10,
   FastTess = 1 << 11,     // Tessellation computed by a fast-tessellator
   UCyclic = 1 << 12,      // U parameter is cyclic, with period 2*PI
   VCyclic = 1 << 13,      // V parameter is cyclic, with period 2*PI
}
#endregion

#region class E3Curve ------------------------------------------------------------------------------
/// <summary>An Entity that represents a free-space curve</summary>
public sealed class E3Curve : Ent3 {
   // Constructors -------------------------------------------------------------
   E3Curve () => Curve = null!;
   public E3Curve (int id, Curve3 curve) : base (id) => Curve = curve;

   // Properties ---------------------------------------------------------------
   /// <summary>The underlying Curve3</summary>
   public readonly Curve3 Curve;

   /// <summary>The Bound of the curve</summary>
   public override Bound3 Bound => Bound3.Cached (ref mBound, ComputeBound);
   Bound3 mBound = new ();

   // Implementation -----------------------------------------------------------
   // Computes the bound of the curve
   Bound3 ComputeBound () {
      List<Point3> pts = [];
      Curve.Discretize (pts, ETess.Coarse);
      return new (pts);
   }

   // Computes the bound under transformation
   public override Bound3 GetBound (Matrix3 xfm) {
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try { Curve.Discretize (pts, ETess.Coarse); return new (pts, xfm); } 
      finally { ListPool<Point3>.Return (pts); }
   }

   // Transform the E3Curve by the given transform
   protected override E3Curve Xformed (Matrix3 xfm) => new (Id, Curve * xfm);
}
#endregion

#region class E3Mesh -------------------------------------------------------------------------------
/// <summary>An entity which is a wrapper around a mesh</summary>
public sealed class E3Mesh : Ent3 {
   // Constructors -------------------------------------------------------------
   public E3Mesh (int id, Mesh3 mesh) : base (id) => Mesh = mesh;
   E3Mesh () => Mesh = null!;

   // Properties ---------------------------------------------------------------
   public readonly Mesh3 Mesh;

   public override Bound3 Bound => Mesh.Bound;

   // Implementation -----------------------------------------------------------
   protected override E3Mesh Xformed (Matrix3 xfm) => new (Id, Mesh * xfm);

   // Returns the bound under a transformation 
   public override Bound3 GetBound (Matrix3 xfm) {
      Bound3 bound = new ();
      foreach (var node in Mesh.Vertex) bound += node.Pos * xfm;
      return bound; 
   }
}
#endregion

/// <summary>An entity that represents a free-space composite curve path</summary>
#region class E3Contour : Ent3 ---------------------------------------------------------------------
public sealed class E3Contour : Ent3 {
   // Constructors -------------------------------------------------------------
   E3Contour () => Contour = null!;
   public E3Contour (int id, Contour3 contour) : base (id) => Contour = contour;

   // Properties ---------------------------------------------------------------
   /// <summary>The underlying contour we're displaying</summary>
   public readonly Contour3 Contour;

   /// <summary>The underlying curves of the contour</summary>
   public ImmutableArray<Curve3> Curves => Contour.Curves;

   /// <summary>The Bound of the Contour3</summary>
   public override Bound3 Bound => Bound3.Cached (ref _bound, () => GetBound (Matrix3.Identity));
   Bound3 _bound = new ();

   // Implementation -----------------------------------------------------------
   // Returns a transformed versoin of this E3Contour
   protected override E3Contour Xformed (Matrix3 xfm) => new (Id, Contour * xfm);

   // Returns the bound under the given transformation 
   public override Bound3 GetBound (Matrix3 xfm) {
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try { 
         Contour.Discretize (pts, ETess.Coarse);
         return new Bound3 (pts);
      } finally {
         ListPool<Point3>.Return (pts);
      }
   }
}
#endregion

#region class E3Marker -----------------------------------------------------------------------------
/// <summary>Represents a 'marker' drawn in a 3D model</summary>
/// The marker is drawn with the position and alignment defined by the given CS.
/// For now, the marker is drawn as just 2 lines - a longer one along the local X axis
/// and a shorter one along the local Y axis (like a coordinate system marker). Later, we will
/// add other marker types
public sealed class E3Marker : Ent3 {
   // Constructor --------------------------------------------------------------
   /// <summary>Construct a marker given a coordinate system and a size</summary>
   public E3Marker (CoordSystem cs, EKind kind, double size) 
      => (mCS, mKind, Size) = (cs, kind, size);

   // Properties ---------------------------------------------------------------
   /// <summary>The CS in which the marker is drawn (this can be modified and the marker is redrawn)</summary>
   public CoordSystem CS { get => mCS; set { mCS = value; Notify (EProp.Geometry); } }
   CoordSystem mCS;

   /// <summary>What style of marker is this?</summary>
   public EKind Kind => mKind;
   readonly EKind mKind;

   /// <summary>The marker size</summary>
   public double Size { get => mSize; set { mSize = value; Notify (EProp.Geometry); } }
   double mSize;

   // Types --------------------------------------------------------------------
   /// <summary>Enumerates the various types of markers that can be drawn</summary>
   public enum EKind { CS = 0 };

   // Overrides ----------------------------------------------------------------
   // Returns the bound of this E3Marker (just includes the starting point)
   public override Bound3 Bound => new ([mCS.Org]);
   // Transforms the E3Marker
   protected override E3Marker Xformed (Matrix3 xfm) => new (mCS * xfm, mKind, mSize * xfm.ScaleFactor);
   // Returns the bound after transformation 
   public override Bound3 GetBound (Matrix3 xfm) => new ([mCS.Org * xfm]);
}
#endregion

#region class E3Surface ----------------------------------------------------------------------------
/// <summary>E3Surface is the base class for parametric surfaces with no thickness</summary>
/// The surfaces are parametric - the 3D points can be unlofted into a UV parameter space 
/// (using the GetUV method), and given a UV value, we can compute the corresponding 3D position
/// (using the GetPoint method) and the corresponding normal (using the GetNormal method). 
/// The surface is bounded by a set of trimming curves - each one is a Contour3 made up of
/// multiple Curve3 entities (like Line3, Arc3, NurbsCurve3 etc). 
/// 
/// Each Curve3 has a PairId which may match a PairId of some other edge on some other surface,
/// thus generating connectivity information between surfaces. This connectivity information 
/// can be used to fetch the neighbors of a surface (using Model.GetNeighbors). 
public abstract class E3Surface : Ent3 {
   // Constructors -------------------------------------------------------------
   /// <summary>Create an E3Surface given the ID and set of trimming curves</summary>
   protected E3Surface (int id, ImmutableArray<Contour3> trims) : base (id) => Contours = trims;
   protected E3Surface () { }

   // Properties ---------------------------------------------------------------
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public double Area => mArea.Cached (ComputeArea);
   double mArea = double.NaN;

   /// <summary>The Bound of the surface in 3D</summary>
   /// This is computed by the ComputeBound override, and cached here
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public override Bound3 Bound => Bound3.Cached (ref mBound, ComputeBound);
   Bound3 mBound = new ();

   /// <summary>Set of contours of the surface</summary>
   public readonly ImmutableArray<Contour3> Contours;

   /// <summary>The Domain of the surface in UV parameter space</summary>
   /// This is computed by the ComputeDomain override, and cached here
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public Bound2 Domain => Bound2.Cached (ref mDomain, ComputeDomain);
   Bound2 mDomain = new ();

   /// <summary>Returns a normal vector at the midpoint of the bound (typical normal)</summary>
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public Vector3 MidNormal => GetNormal (Domain.Midpoint);

   /// <summary>Is the surface linear in the U parameter direction?</summary>
   public bool IsULinear => Get (E3Flags.ULinear);
   /// <summary>Is the surface cyclic in the U parameter (with period 2*PI)</summary>
   public bool IsUCyclic => Get (E3Flags.UCyclic);
   /// <summary>Is the surface linear in the V parameter dimension</summary>
   public bool IsVLinear => Get (E3Flags.VLinear);
   /// <summary>Is the surface cyclic in the V parameter (with period 2*PI)</summary>
   public bool IsVCyclic => Get (E3Flags.VCyclic);

   /// <summary>Was the tessellation computed by a 'fast-tess' optimized algorithm?</summary>
   public bool IsFastTess { get => Get (E3Flags.FastTess); set => Set (E3Flags.FastTess, value); }

   /// <summary>The tessellation of the surface is computed on demand by BuildMesh (which can be overridden)</summary>
   [DebuggerBrowsable (DebuggerBrowsableState.Never)]
   public Mesh3 Mesh {
      get => _mesh ??= BuildMesh (MeshQuality);
      set {
         _mesh = value;
         if (_mesh.Triangle.Length > 0) {
            var n1 = _mesh.Vertex[_mesh.Triangle[0]];
            Point2 uv = GetUV ((Point3)n1.Pos);
            Vector3 vec1 = GetNormal (uv.X, uv.Y);
            Vector3 vec2 = (Vector3)n1.Vec;
            if (vec1.Opposing (vec2) ^ (this is not E3Plane)) mFlags |= E3Flags.FlipNormal;
            if (this is E3Plane) mFlags ^= E3Flags.FlipNormal;
         }
      }
   }
   Mesh3? _mesh;

   // Overrides ----------------------------------------------------------------
   /// <summary>BuildMesh is called to compute a tessellated mesh for this surface</summary>
   /// We have a default implementation here that uses the SurfaceMesher to compute
   /// a mesh. This unlofts the contours to create a set of UV contours. These are flat,
   /// and can be tessellated by the 2D tessellator. Then, 3D triangles are created from
   /// these 2D triangles (by lofting them using GetPoint). These 3D triangles are then
   /// adaptively subdivided until they are 'flat enough' to meet our tolerance requirements.
   /// This is expensive, and for a lot of surfaces like Plane, Cylinder, Cone etc, we will
   /// have overrides that simplify this process considerably.
   /// 
   /// Also note that this method cannot reliably handle cylical surfaces like spheres,
   /// cylinders, torus etc where the 3D surface often does not have any 'edges' in one or
   /// both of the parameter directions. The UV parametrization in such cases needs to introduce
   /// a 'seam' and all that logic is not yet handled by SurfaceMesher. 
   protected virtual Mesh3 BuildMesh (ETess eTess) 
      => new SurfaceMesher (this).Build (eTess);

   /// <summary>Override this to compute the domain of the surface</summary>
   protected abstract Bound2 ComputeDomain ();

   /// <summary>Override this to compute the area of the surface</summary>
   /// The default implemetnation computes and mesh, and then computes the area.
   protected virtual double ComputeArea () => Mesh.GetArea ();

   /// <summary>Flip the normals of this surface</summary>
   public bool FlipNormal () => IsNormalFlipped = !IsNormalFlipped;

   /// <summary>Computes the 3D point given a particular UV parameter values</summary>
   public abstract Point3 GetPoint (double u, double v);

   /// <summary>Computes the 3D point, given a particular UV parameter value</summary>
   public Point3 GetPoint (Point2 puv) => GetPoint (puv.X, puv.Y);

   /// <summary>Computes the normal given a particular UV parameter value</summary>
   public virtual Vector3 GetNormal (double u, double v) {
      var d = Domain;
      double du = d.X.Length / 40, dv = d.Y.Length / 40;
      double u0 = d.X.Clamp (u - du), u1 = d.X.Clamp (u + du);
      double v0 = d.Y.Clamp (v - dv), v1 = d.Y.Clamp (v + dv);
      var vecx = GetPoint (u1, v) - GetPoint (u0, v);
      var vecy = GetPoint (u, v1) - GetPoint (u, v0);
      var vecz = (vecx * vecy).Normalized ();
      return IsNormalFlipped ? -vecz : vecz;
   }

   /// <summary>Computes the normal given a particular UV parameter value</summary>
   public Vector3 GetNormal (Point2 puv) => GetNormal (puv.X, puv.Y);

   /// <summary>Compute the UV parameter value corresponding to a point lying on the surface</summary>
   public abstract Point2 GetUV (Point3 pt3d);

   // Implementation -----------------------------------------------------------
   // If a mesh exists, we use that to return the bound. Otherwise, we compute a bound
   // by evaluating the contours
   Bound3 ComputeBound () {
      if (_mesh != null) return _mesh.Bound;
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try { Contours[0].Discretize (pts, ETess.Coarse); return new (pts); } 
      finally { ListPool<Point3>.Return (pts); }
   }

   // Returns the bound under transform
   public override Bound3 GetBound (Matrix3 xfm) {
      if (_mesh != null) return _mesh.GetBound (xfm);
      List<Point3> pts = ListPool<Point3>.Borrow ();
      try { Contours[0].Discretize (pts, ETess.Coarse); return new (pts, xfm); } 
      finally { ListPool<Point3>.Return (pts); }
   }

   protected void CopyMeshFrom (E3Surface src, Matrix3 xfm) {
      if (src._mesh != null) _mesh = src._mesh * xfm;
   }
}
#endregion

public class E3OffsetSurface : Ent3 {
   E3OffsetSurface () => Basis = null!;
   public E3OffsetSurface (int id, E3Surface surface, double offset) : base (id)
      => (Basis, Offset) = (surface, offset);

   public override Bound3 Bound => Mesh.Bound;

   public override Bound3 GetBound (Matrix3 xfm) => Mesh.GetBound (xfm);

   protected override Ent3 Xformed (Matrix3 xfm) => throw new NotImplementedException ();

   /// <summary>Gets the mesh of this OffsetSurface (computed by offsetting the mesh of the underlying surface)</summary>
   public Mesh3 Mesh {
      get {
         if (_mesh == null) {
            var m0 = Basis.Mesh;
            List<Mesh3.Node> nodes = [];
            foreach (var node in m0.Vertex) {
               Point3 pt = (Point3)node.Pos + ((Vector3)node.Vec * Offset);
               nodes.Add (new ((Point3f)pt, node.Vec));
            }
            _mesh = new Mesh3 ([.. nodes], m0.Triangle, m0.Wire);
         }
         return _mesh;
      }
   }
   Mesh3? _mesh;

   public readonly E3Surface Basis;
   public readonly double Offset;
}

#region class E3CSSurface --------------------------------------------------------------------------
/// <summary>E3CSSurface are defined in canonical space and lofted up into a CS</summary>
public abstract class E3CSSurface : E3Surface {
   // Constructors -------------------------------------------------------------
   protected E3CSSurface (int id, ImmutableArray<Contour3> trims, CoordSystem cs) : base (id, trims) => mCS = cs;
   protected E3CSSurface () { }

   // Properties ---------------------------------------------------------------
   /// <summary>The coordinate system into which the surface has to be lofted up</summary>
   public CoordSystem CS => mCS;
   readonly CoordSystem mCS;

   /// <summary>Matrix to go from the entity's private CS to the world Coordinate System</summary>
   public Matrix3 FromXfm => _fromXfm ??= Matrix3.From (mCS);
   Matrix3? _fromXfm;

   // The matrix to go from the world coordinate system to the entity's private CS
   public Matrix3 ToXfm => _toXfm ??= Matrix3.To (mCS);
   Matrix3? _toXfm;

   // Methods ------------------------------------------------------------------
   // Several surfaces use the U value as a rotation about Z axis - this function
   // computes that U axis value, and also optionally rotates the input point by -U
   // to bring it into the XZ plane
   protected static double GetUAxis (ref Point3 pt, bool rotate = true) {
      double u = Math.Atan2 (pt.Y, pt.X); 
      if (rotate) pt = pt.Rotated (EAxis.Z, -u);
      return u;
   }

   // Overrides ----------------------------------------------------------------
   /// <summary>GetPoint computes the point in canonical space and lofts it up using the ToXfm</summary>
   /// The underlying GetPointCanonical is overridden by derived classes, and the 
   /// reasoning is that it would be much simpler to implement some surfaces like cones,
   /// spheres, torii etc in a canonical space (world coordinate system) rather than in 
   /// an arbitary position / orientation
   public sealed override Point3 GetPoint (double u, double v) 
      => GetPointCanonical (u, v) * ToXfm;

   /// <summary>GetNormal computes the normal in canonical space and lofts it up</summary>
   public sealed override Vector3 GetNormal (double u, double v) {
      Vector3 vec = GetNormalCanonical (u, v) * ToXfm;
      return IsNormalFlipped ? -vec : vec;
   }

   /// <summary>GetUV unlofts the point into canonical space, and then uses GetUVCanonical</summary>
   public override Point2 GetUV (Point3 pt) 
      => GetUVCanonical (pt * FromXfm);

   /// <summary>GetPointCanonical computes the point in canonical space, given UV coordinates</summary>
   protected abstract Point3 GetPointCanonical (double u, double v);
   /// <summary>GetNormalCanonical computes a normal in canonical space, given UV coordinates</summary>
   protected abstract Vector3 GetNormalCanonical (double u, double v);
   /// <summary>Computes UV coordinates, given a point in canonical space</summary>
   protected abstract Point2 GetUVCanonical (Point3 ptCanon);
}
#endregion

#region class E3Insert -----------------------------------------------------------------------------
/// <summary>A reference to a Block3 with a specified transformation</summary>
public class E3Insert : Ent3 {
   E3Insert () { mBlock = null!; mXfm = Matrix3.Identity; }
   public E3Insert (int id, Block3 block, Matrix3 xfm) : base (id) { mBlock = block; mXfm = xfm; }

   public override Bound3 Bound => Bound3.Cached (ref mBound, () => GetBound (Matrix3.Identity));
   Bound3 mBound = new ();

   public override Bound3 GetBound (Matrix3 xfm) {
      Bound3 bound = new ();
      Matrix3 final = mXfm * xfm;
      foreach (var ent in mBlock.Ents) bound += ent.GetBound (final);
      return bound;
   }

   public enum ESimplify { No, Remove, Update };

   public ESimplify Simplify () {
      switch (mBlock.Ents.Count) {
         case 0: return ESimplify.Remove;
         case 1:
            // This insert points to a block that contains only one entity, which 
            // is also an insert. We can remove one level of indirection here
            if (mBlock.Ents[0] is E3Insert ei) {
               if (!mXfm.IsIdentity && !ei.Xfm.IsIdentity)
                  throw new NoriCodeException ("TO-CHECK");
               mBlock = ei.Block; mXfm *= ei.Xfm;
               return ESimplify.Update;
            }
            return ESimplify.No;
         default: return ESimplify.No;
      }
   }

   protected override E3Insert Xformed (Matrix3 xfm) {
      if (!mXfm.IsIdentity && !xfm.IsIdentity)
         throw new NoriCodeException ("TO-CHECK");
      return new (Id, mBlock, mXfm * xfm);
   }

   public Block3 Block => mBlock;
   Block3 mBlock;

   public Matrix3 Xfm => mXfm;
   Matrix3 mXfm;
}
#endregion

#region class E3Block ------------------------------------------------------------------------------
public class Block3 {
   Block3 () { mEnts = []; Name = ""; }
   public Block3 (string name, CoordSystem origin, IEnumerable<Ent3> ents) { 
      Name = name; Origin = origin; mEnts = [.. ents]; 
   }

   public readonly CoordSystem Origin;

   public Color4 Color = Color4.Nil;

   public IReadOnlyList<Ent3> Ents => mEnts;
   readonly List<Ent3> mEnts;

   public readonly string Name;

   public void Add (Ent3 ent) => mEnts.Add (ent);
   internal void RemoveAt (int n) => mEnts.RemoveAt (n);

   /// <summary>The VNode for this Block2 (if one has been created)</summary>
   public object? VNode { get => _vnode; set => _vnode = value; }
   object? _vnode;

   public readonly static Block3 Empty = new ("EMPTY", CoordSystem.World, []);

   public override string ToString () => $"BLOCK '{Name}', {mEnts.Count} ents";

   static Block3? ByName (IReadOnlyList<object> stack, string name) {
      for (int i = stack.Count - 1; i >= 0; i--)
         if (stack[i] is Model3 model) return model.GetBlock (name);
      return null;
   }

}
#endregion
