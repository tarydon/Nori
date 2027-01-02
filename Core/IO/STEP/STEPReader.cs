// ────── ╔╗
// ╔═╦╦═╦╦╬╣ STEPReader.cs
// ║║║║╬║╔╣║ Implements the public interface, as well as the Parse/Read routines
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using Nori.STEP;
namespace Nori;
using static Nori.STEP.EKind;

#region class STEPReader ---------------------------------------------------------------------------
/// <summary>STEPReader loads a Model3 from a STEP file</summary>
/// This handles various flavors of STEP files, and can build models that correspond
/// to single parts, or to full-blown assmblies. 
/// - Simple parts are represented by a set of surfaces (E3Surface) and 
///   optional free-space curves (E3Curve). This surface model can then be
///   converted to a sheet-metal model by a SheetMetalizer. 
/// - An Assembly model typically consists of a set of blocks that are inserted into 
///   the main model using E3Insert objects. 
public partial class STEPReader {
   // Constructors -------------------------------------------------------------
   /// <summary>Initializes the STEPReader with a given file</summary>
   public STEPReader (string file) {
      mR = new (mRaw = File.ReadAllBytes (mFile = file));
      if (sDict.Count == 0) 
         for (var ed = _FIRST + 1; ed < _LAST; ed++) 
            sDict.Add (ed.ToString (), ed);
      OnlyTheseFaces.AddRange (NSettings.GetInts ("STEPFaceFilter")); // Do all this only on developer builds
      TypeFilter = NSettings.GetS ("STEPTypeFilter"); if (TypeFilter == "") TypeFilter = null;
   }

   // Properties ---------------------------------------------------------------
   /// <summary>If this is set, free-space curves are imported as well (on by default)</summary>
   public bool ImportSpaceCurves = true;

   /// <summary>If some values are added into this list, only those faces are imported</summary>
   /// These are the indices of the ADVANCED_FACE or FACE_SURFACE entities corresponding
   /// to the faces. If this list is empty, all faces are imported
   public readonly List<int> OnlyTheseFaces = [];

   /// <summary>If set, then only entities of this type (like "E3Cone") are imported</summary>
   public string? TypeFilter;

   // Methods ------------------------------------------------------------------
   /// <summary>Loads and returns the Model3</summary>
   public Model3 Load () {
      Parse ();
      Build ();
      Simplify ();
      return mModel;
   }

   // Read routines ------------------------------------------------------------
   // This parses a PLANE_ANGLE_UNIT (either a SI_UNIT of "Radian", or a 
   // CONVERSION_BASED_UNIT of "Degree"). For more details, see ParseLengthUnit below
   string? RAngleUnit (int id) {
      var span = GetCompoundBytes (id);
      if (!Seek (span, "PLANE_ANGLE_UNIT"u8)) return null;
      if (Seek (span, "CONVERSION_BASED_UNIT"u8)) {
         // The conversion based unit of 'DEGREE' is most common, so we check that first
         mR.Match ('(');
         return RString ().ToUpperInvariant ();
      }
      if (Seek (span, "SI_UNIT"u8)) {
         // The SI_UNIT of 'RADIAN' is much less common
         mR.Match ('('); return REnum () + REnum ();
      }
      return GetCompoundString (id); ;
   }

   // Reads a 'bool' of the form .T. or .F. (after skipping past a leading comma)
   bool RBool () {
      mR.TryMatch (','); 
      mR.Match ('.').Read (out byte b).Match ('.');
      return b == 'T';
   }

   // Reads a compound entity
   void RCompound (int id) {
      Data[id] = (COMPOUND, mR.Pos);
   }

   // This parses a REPRESENTATION_CONTEXT of this form:
   // 
   // #2799=(GEOMETRIC_REPRESENTATION_CONTEXT(3)GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT((
   // #2798))GLOBAL_UNIT_ASSIGNED_CONTEXT((#2792,#2796,#2797))REPRESENTATION_CONTEXT(
   // 'ID1','3'));
   // 
   // From this, we want to extract a few important bits of information. 
   // - The Scale of the model, relative to mm (for example, if this model is an inch model,
   //   this will be set to 25.4)
   // - The AngScale of the model, relative to radians (for example, if the angular units for
   //   this are degrees, this would be set to PI/180)
   // - The Fudge tolerance for checking whether curve connect, for planarity etc
   // The first two are obtained from the GLOBAL_UNIT_ASSIGNED_CONTEXT, and the final one from
   // the GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT
   (double Scale, double AngScale, double Fudge) RContext (int nContext) {
      // Fetch the GLOBAL_UNIT_ASSIGNED_CONTEXT, this contains the units for linear measure,
      // plane angle measure and solid angle measure
      Check (FindInCompound (nContext, "GLOBAL_UNIT_ASSIGNED_CONTEXT"u8), 5);
      mR.Match ('('); int[] ids = RRefs ();
      string? lengthUnit = null, angleUnit = null, lengthUnit2 = null;
      foreach (var id in ids) {
         lengthUnit ??= RLengthUnit (id);
         angleUnit ??= RAngleUnit (id);
      }
      Check (lengthUnit != null, 6);
      Check (lengthUnit is "MILLIMETRE" or "METRE" or "INCH" or "CENTIMETRE", 7);
      Check (angleUnit != null, 8);
      Check (angleUnit is "DEGREE" or "RADIAN", 9);
      double scale = lengthUnit switch { "METRE" => 1000, "INCH" => 25.4, "CENTIMETRE" => 10, _ => 1 };
      double angScale = angleUnit switch { "DEGREE" => Lib.PI / 180, _ => 1 };

      // Fetch the GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT, from this we can get the fudge factor
      // to use for the import
      double fudge = 0.001;
      Check (FindInCompound (nContext, "GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT"u8), 27);
      mR.Match ('('); ids = RRefs ();
      foreach (var id in ids) {
         var tup = Data[id];
         if (tup.Kind == UNCERTAINTY_MEASURE_WITH_UNIT) {
            var uc = Uncertainty[tup.Index];
            lengthUnit2 = RLengthUnit (uc.Unit) ?? "";     // TO-DO : remove this entirely?
            fudge = scale * uc.Factor;
            break;
         }
      }
      lengthUnit2 ??= lengthUnit;
      Check (lengthUnit == lengthUnit2, 28);
      return (scale, angScale, fudge);
   }

   // Reads a double, skipping past a possible prefix comma
   double RDouble () { mR.TryMatch (','); mR.Read (out double f); return f; }

   // Reads a list of doubles of the form "(1.2,2.5,3.5,4.8)" prefixed by a
   // possible comma
   double[] RDoubles () {
      mTmpF.Clear ();
      mR.TryMatch (','); mR.Match ('(');
      for (; ; ) {
         if (mR.TryMatch (')')) break;
         mTmpF.Add (RDouble ());
      }
      return [.. mTmpF];
   }
   List<double> mTmpF = [];

   // Reads a standard entity of the given type
   void REntity (int id, EKind kind) {
      if (kind > _IGNORE) return;
      if (mR.TryMatch ('$')) mR.Match (',');
      else if (mR.TryMatch ('\'')) {
         mLabel0 = mR.Pos; mR.SkipTo ('\''); mLabel1 = mR.Pos;
         mR.Match (',');
      }
      int slot;
      switch (kind) {
         case ADVANCED_FACE or FACE_SURFACE: slot = Add (Face, new Face (RRefs (), RRef (), RBool ())); break;
         case ADVANCED_BREP_SHAPE_REPRESENTATION or SHAPE_REPRESENTATION or MANIFOLD_SURFACE_SHAPE_REPRESENTATION
            or DEFINITIONAL_REPRESENTATION or GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION
            or GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION:
            slot = Add (ShapeRepr, new (id, kind, RRefs (), RRef ())); 
            break;
         case AXIS2_PLACEMENT_3D: slot = Add (Axis3D, new (RRef (), RRef (), RRef ())); break;
         case BREP_WITH_VOIDS: slot = Add (BRepVoids, new (RRef (), RRefs ())); break;
         case B_SPLINE_CURVE_WITH_KNOTS:
            slot = Add (SplineCurve, new (RInt (), RRefs (), REnum (), RBool (), RBool (),
               RInts (), RDoubles (), REnum ()));
            break;
         case B_SPLINE_SURFACE_WITH_KNOTS:
            slot = Add (SplineSurface, new BSplineSurface (RInt (), RInt (), RRefsList (), REnum (),
               RBool (), RBool (), RBool (), RInts (), RInts (), RDoubles (), RDoubles (), REnum ()));
            break;
         case CARTESIAN_POINT: slot = Add (Point3, RPoint3 ()); break;
         case CIRCLE: slot = Add (Circle, new (RRef (), RDouble ())); break;
         case CLOSED_SHELL or OPEN_SHELL: slot = Add (Ints, new IntSet (id, kind, RRefs ())); break;
         case COLOUR_RGB: slot = Add (ColorRGB, new (RDouble (), RDouble (), RDouble ())); break;
         case COMPOSITE_CURVE or EDGE_LOOP or FILL_AREA_STYLE or PRESENTATION_STYLE_ASSIGNMENT 
            or SHELL_BASED_SURFACE_MODEL or SURFACE_SIDE_STYLE or POLYLINE or GEOMETRIC_SET:
            slot = Add (Ints2, RRefs ()); 
            break;
         case COMPOSITE_CURVE_SEGMENT:
            REnum (); bool dir = RBool (); slot = Add (OEdge, new OEdge (RRef (), dir));
            break;
         case CONICAL_SURFACE: slot = Add (Cone, new (RRef (), RDouble (), RDouble ())); break;
         case CONTEXT_DEPENDENT_SHAPE_REPRESENTATION: slot = Add (CtxDepShapeRepr, new (RRef (), RRef ())); break;
         case CYLINDRICAL_SURFACE: slot = Add (Cylinder, new (RRef (), RDouble ())); break;
         case DEGENERATE_TOROIDAL_SURFACE: slot = Add (Torus, new (RRef (), RDouble (), RDouble (), RBool ())); break;
         case DIRECTION: slot = Add (Vector3, RVector3 ()); break;
         case ELLIPSE: slot = Add (Ellipse, new (RRef (), RDouble (), RDouble ())); break;
         case EDGE_CURVE: slot = Add (Edge, new Edge (RRef (), RRef (), RRef (), RBool ())); break;
         case FACE_BOUND: slot = Add (FaceBound, new (RRef (), RBool (), false)); break;
         case FACE_OUTER_BOUND: slot = Add (FaceBound, new (RRef (), RBool (), true)); break;
         case FILL_AREA_STYLE_COLOUR or PLANE or SURFACE_STYLE_FILL_AREA or VERTEX_POINT or VERTEX_LOOP:
            slot = Add (Int, RRef ());
            break;
         case ITEM_DEFINED_TRANSFORMATION or SHAPE_REPRESENTATION_RELATIONSHIP:
            RString (); int a = RRef (), b = RRef ();
            slot = Add (TwoRef, new (a, b));
            if (kind == SHAPE_REPRESENTATION_RELATIONSHIP) AddShapeRepRel (a, b);
            break;
         case LINE: slot = Add (Line, new (RRef (), RRef ())); break;
         case MANIFOLD_SOLID_BREP: slot = Add (Manifold, RRef ()); break;
         case MAPPED_ITEM: slot = Add (MappedItem, new (RRef (), RRef ())); break;
         case NEXT_ASSEMBLY_USAGE_OCCURRENCE:
            RString (); RString (); slot = Add (NAUO, new (id, RRef (), RRef ()));
            break;
         case OFFSET_SURFACE: slot = Add (OffsetSurf, new (RRef (), RDouble ())); break;
         case ORIENTED_CLOSED_SHELL:
            mR.Match ('*').Match (',');
            slot = Add (OShell, new (RRef (), RBool ()));
            break;
         case ORIENTED_EDGE:
            mR.Match ('*').Match (',').Match ('*').Match (',');
            slot = Add (OEdge, new (RRef (), RBool ()));
            break;
         case OVER_RIDING_STYLED_ITEM: slot = Add (StyleOverride, new (RRefs (), RRef (), RRef ())); break;
         case PRODUCT: slot = Add (Product, new (id, GetLabel (), RString (), RString (), RRefs ())); break;
         case PRODUCT_DEFINITION_FORMATION or PRODUCT_DEFINITION or PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE
            or PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS or SHAPE_ASPECT or PROPERTY_DEFINITION
            or PRODUCT_DEFINITION_SHAPE:
            RString (); slot = Add (Int, RRef ());
            break;
         case QUASI_UNIFORM_CURVE: slot = Add (QuasiCurve, new (RInt (), RRefs ())); break;
         case QUASI_UNIFORM_SURFACE: slot = Add (QuasiSurface, new (RInt (), RInt (), RRefsList ())); break;
         case SPHERICAL_SURFACE: slot = Add (Sphere, new (RRef (), RDouble ())); break;
         case SHAPE_DEFINITION_REPRESENTATION: slot = Add (ShapeDefnRepr, new (RRef (), RRef ())); break;
         case STYLED_ITEM: slot = Add (StyledItem, new (RRefs (), RRef ())); break;
         case SURFACE_CURVE or INTERSECTION_CURVE:
            slot = Add (SurfCurve, new SurfCurve (RRef (), RRefs (), REnum ()));
            break;
         case SURFACE_OF_LINEAR_EXTRUSION or REPRESENTATION_MAP or PCURVE or AXIS2_PLACEMENT_2D
            or AXIS1_PLACEMENT or SURFACE_OF_REVOLUTION:
            slot = Add (TwoRef, new (RRef (), RRef ())); 
            break;
         case SURFACE_STYLE_USAGE: slot = Add (SurfStyleUsage, new (REnum (), RRef ())); break;
         case TOROIDAL_SURFACE: slot = Add (Torus, new (RRef (), RDouble (), RDouble (), false)); break;
         case TRIMMED_CURVE:
            slot = Add (TrimmedCurve, new TrimmedCurve (RRef (), RTCNode (), RTCNode (), RBool ()));
            break;
         case UNCERTAINTY_MEASURE_WITH_UNIT:
            mR.SkipSpace (); mR.Match ("LENGTH_MEASURE"u8);
            slot = Add (Uncertainty, new Uncertainty (RDoubles ()[0], RRef ()));
            break;
         case VECTOR: slot = Add (Vector, new (RRef (), RDouble ())); break;
         default: throw new BadCaseException ($"Unhandled entity: #{id} = {kind}");
      }
      Data[id] = (kind, slot);

      // Helpers ...........................................
      string GetLabel () => Encoding.UTF8.GetString (mRaw, mLabel0, mLabel1 - mLabel0 - 1);
   }
   int mLabel0, mLabel1;

   // Returns an enumeration of the form ".UNSPECIFIED."
   string REnum () {
      mR.TryMatch (',');
      if (mR.TryMatch ('$')) return "";
      mR.Match ('.');
      int start = mR.Pos - 1;
      mR.SkipTo ('.');
      int end = mR.Pos;
      string s =  Encoding.ASCII.GetString (mRaw.AsSpan (start + 1, end - start - 2));
      return s;
   }

   // Reads an integer (prefixed by an optional comma)
   int RInt () { mR.TryMatch (','); mR.Read (out int n); return n; }

   // Reads a set of integers 
   int[] RInts () {
      mTmpN.Clear ();
      mR.TryMatch (','); mR.Match ('(');
      for (; ; ) {
         if (mR.TryMatch (')')) break;
         mTmpN.Add (RInt ());
      }
      return [.. mTmpN];
   }

   // Parses a LENGTH_UNIT and returns a text like "MILLIMETER" or "INCH". 
   // This is one form of LENGTH_UNIT:
   // 
   // #12=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.));
   // 
   // and this is the other form:
   // 
   // #15=(CONVERSION_BASED_UNIT('INCH',#16)LENGTH_UNIT()NAMED_UNIT(*));
   // #16=LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE(2.54E1),#17);
   // #17=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.));
   // 
   // For the second form, we are not actually doing a detailed parsing, we are just
   // using the label of the CONVERSION_BASED_UNIT which seems typically set to "INCH"
   // This is not robust, and needs to be improved
   string? RLengthUnit (int id) {
      var span = GetCompoundBytes (id);
      if (!Seek (span, "LENGTH_UNIT"u8)) return null;
      if (Seek (span, "SI_UNIT"u8)) {
         mR.Match ('('); return REnum () + REnum ();
      }
      if (Seek (span, "CONVERSION_BASED_UNIT"u8)) {   // TO-DO: 
         // The conversion-based unit of 'INCH' is much less common
         mR.Match ('(');
         string s = RString ().ToUpperInvariant ();
         if (s.Length > 5 && s.EndsWith (" INCH")) return "INCH";
         return s;
      }
      return null;
   }

   // Reads an array of integers of the form "(#1,#2,#3)"
   int[] RRefs () {
      mTmpN.Clear ();
      if (mR.TryMatch ('$')) return [];
      mR.TryMatch (','); mR.Match ('(');
      for (; ; ) {
         if (mR.TryMatch (')')) break;
         mTmpN.Add (RRef ());
      }
      return [.. mTmpN];
   }
   readonly List<int> mTmpN = [];

   // Reads a two-dimensional array of doubles
   double[][] RDoublesList () {
      mDoublesList.Clear ();
      mR.TryMatch (','); mR.Match ('(');
      for (; ; ) {
         if (mR.TryMatch (')')) break;
         mDoublesList.Add (RDoubles ());
      }
      return [.. mDoublesList];
   }
   readonly List<double[]> mDoublesList = [];

   // Reads a two-dimensionsl array of references
   int[][] RRefsList () {
      mRefsList.Clear ();
      mR.TryMatch (','); mR.Match ('(');
      for (; ; ) {
         if (mR.TryMatch (')')) break;
         mRefsList.Add (RRefs ());
      }
      return [.. mRefsList];
   }
   readonly List<int[]> mRefsList = [];

   // Reads in a Point3 in the form "(12,13.5,18.2)"
   Point3 RPoint3 () {
      double x, y, z = 0;
      mR.Match ('(').Read (out x).Match (',').Read (out y);
      if (mR.TryMatch (',')) mR.Read (out z);
      mR.Match (')');
      return new (x, y, z);
   }

   // Reads a 'reference' (an integer prefixed with a hash), after skipping past
   // an optional leading comma
   int RRef () {
      mR.TryMatch (',');
      if (mR.TryMatch ('$')) return -1;
      mR.Match ('#').Read (out int n);
      return n;
   }

   // Read a string delimited by single quotes (possible optional comma before)
   string RString () {
      mR.TryMatch (',');
      if (mR.TryMatch ('$')) return "";
      mR.Match ('\''); int start = mR.Pos;
      mR.SkipTo ('\''); int end = mR.Pos - 1;
      string s = Encoding.ASCII.GetString (mRaw.AsSpan (start, end - start));
      return s;
   }

   // Reads a trimmed-curve endpoint - this is expressed either as a cartesian point
   // (that lies on the curve), or as a parameter value for the curve
   TCNode RTCNode () {
      int id = -1; double t = double.NaN;
      mR.TryMatch (','); mR.Match ('(');
      if (mR.TryMatch ('#')) id = RInt ();
      else {
         mR.SkipSpace ().Match ("PARAMETER_VALUE"u8).Match ('(');
         mR.Read (out t).Match (')'); 
      }
      mR.Match (')');
      return new TCNode (id, t);
   }

   // Reads an EType enumeration from the file (this is accelerated by using
   // a SymTable)
   EKind RType () {
      var span = mR.TakeUntil ('(');
      EKind type = sDict.GetValueOrDefault (span);
      if (type == _NIL && span[^1] == ' ') 
         type = sDict.GetValueOrDefault (span[..^1]);
      if (type == _NIL) { 
         string s = $"Unknown: {Encoding.ASCII.GetString (span)}, line {mR.LineNo} of {mFile}";
         throw new Exception (s);
      }
      return type;
   }

   // Reads in a Vector3 in the form "(12,13.5,18.2)";
   Vector3 RVector3 () => (Vector3)RPoint3 ();

   // Helpers ------------------------------------------------------------------
   // Adds an item to a list and returns the index at which it was added
   int Add<T> (List<T> list, T item) {
      int n = list.Count; list.Add (item); return n; 
   }

   // Adds a shape-representation relationship between A and B
   void AddShapeRepRel (int a, int b) {
      if (!ShapeReprRel.TryGetValue (a, out var list)) ShapeReprRel.Add (a, list = []);
      list.Add (b);
   }

   // Check a condition and throws an exception if it is false
   void Check (bool condition, int error) {
      if (!condition) throw new STEPException (error);
   }

   // Root routine to parse all the entities in the file
   void Parse () {
      ReadOnlySpan<byte> seq = "DATA;"u8;
      if (!mR.Find (seq)) throw new Exception ("DATA section not found");
      int idMax = 0;
      for (; ; ) {
         mR.SkipToNextLine ();
         if (mR.TryMatch ('#')) {
            mR.Read (out int id);
            if (mR.SkipSpace ().TryMatch ('=')) {
               idMax = Math.Max (idMax, id);
               mR.SkipSpace ();
               while (Data.Length <= id) Array.Resize (ref Data, Data.Length * 2);
               if (mR.Peek () == '(') { RCompound (id); } else { REntity (id, RType ()); }
            }
         } else {
            if (mR.TryMatch ("ENDSEC;"u8)) break;
         }
      }
      foreach (var key in ShapeReprRel.Keys.ToList ()) {
         if (Data[key].Kind is ADVANCED_BREP_SHAPE_REPRESENTATION) {
            foreach (var val in ShapeReprRel[key]) {
               AddShapeRepRel (val, key);
            }
         }
      }
   }

   // Data stores --------------------------------------------------------------
   (EKind Kind, int Index)[] Data = new (EKind, int)[128];

   List<Axis3D> Axis3D = [];
   List<BRepVoids> BRepVoids = [];
   List<Circle> Circle = [];
   List<Ellipse> Ellipse = [];
   List<ColorRGB> ColorRGB = [];
   List<Cone> Cone = [];
   List<Cylinder> Cylinder = [];
   List<Edge> Edge = [];
   List<Face> Face = [];
   List<FaceBound> FaceBound = [];
   List<int> Int = [];
   List<IntSet> Ints = [];
   List<int[]> Ints2 = [];
   List<Line> Line = [];
   List<int> Manifold = [];
   List<TwoRef> TwoRef = [];
   List<NAUO> NAUO = [];
   List<BSplineCurve> SplineCurve = [];
   List<BSplineSurface> SplineSurface = [];
   List<OEdge> OEdge = [];
   List<OShell> OShell = [];
   List<OffsetSurf> OffsetSurf = [];
   List<Point3> Point3 = [];
   List<Product> Product = [];
   List<QuasiCurve> QuasiCurve = [];
   List<QuasiSurface> QuasiSurface = [];
   List<TwoRef> CtxDepShapeRepr = [];
   List<TwoRef> MappedItem = [];
   List<ShapeRepr> ShapeRepr = [];
   List<TwoRef> ShapeDefnRepr = [];
   List<Sphere> Sphere = [];
   List<StyledItem> StyledItem = [];
   List<StyleOverride> StyleOverride = [];
   List<SurfCurve> SurfCurve = [];
   List<SurfStyleUsage> SurfStyleUsage = [];
   List<Torus> Torus = [];
   List<TrimmedCurve> TrimmedCurve = [];
   List<Uncertainty> Uncertainty = [];
   List<Vector> Vector = [];
   List<Vector3> Vector3 = [];
   Dictionary<int, List<int>> ShapeReprRel = [];

   // Private data -------------------------------------------------------------
   // This converts keywords like LINE, CIRCLE, PRODUCT etc to EType enumerations
   string mFile;
   byte[] mRaw;
   UTFReader mR;
   Model3 mModel = new ();
   static SymTable<EKind> sDict = new ();
}
#endregion
