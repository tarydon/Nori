// ────── ╔╗
// ╔═╦╦═╦╦╬╣ STEPType.cs
// ║║║║╬║╔╣║ Defines enumerations and types used by STEPReader (in namespace Nori.STEP)
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori.STEP;

// These are the various kinds of STEP entities that we know about
enum EKind {
   _NIL, _FIRST,

   DIRECTION, VECTOR, CARTESIAN_POINT, LINE, VERTEX_POINT, AXIS2_PLACEMENT_3D, PLANE, ORIENTED_EDGE, 
   EDGE_LOOP, FACE_OUTER_BOUND, ADVANCED_FACE, CLOSED_SHELL, MANIFOLD_SOLID_BREP, EDGE_CURVE, 
   CYLINDRICAL_SURFACE, CIRCLE, FACE_BOUND, B_SPLINE_SURFACE_WITH_KNOTS, B_SPLINE_CURVE_WITH_KNOTS,
   TOROIDAL_SURFACE, SURFACE_OF_LINEAR_EXTRUSION, ELLIPSE, OVER_RIDING_STYLED_ITEM, CONICAL_SURFACE, 
   ITEM_DEFINED_TRANSFORMATION, NEXT_ASSEMBLY_USAGE_OCCURRENCE, SPHERICAL_SURFACE, OPEN_SHELL, 
   SHELL_BASED_SURFACE_MODEL, MANIFOLD_SURFACE_SHAPE_REPRESENTATION, MAPPED_ITEM, REPRESENTATION_MAP,
   SURFACE_CURVE, FACE_SURFACE, POLYLINE, PCURVE, AXIS2_PLACEMENT_2D, VERTEX_LOOP, ORIENTED_CLOSED_SHELL, 
   BREP_WITH_VOIDS, AXIS1_PLACEMENT, SURFACE_OF_REVOLUTION, INTERSECTION_CURVE, OFFSET_SURFACE, 
   DEGENERATE_TOROIDAL_SURFACE, PRODUCT, PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE, 
   CONTEXT_DEPENDENT_SHAPE_REPRESENTATION, QUASI_UNIFORM_SURFACE, ADVANCED_BREP_SHAPE_REPRESENTATION, 
   PRODUCT_DEFINITION, PRODUCT_DEFINITION_SHAPE, SHAPE_DEFINITION_REPRESENTATION, PRODUCT_DEFINITION_FORMATION, 
   COLOUR_RGB, SHAPE_REPRESENTATION, PRESENTATION_STYLE_ASSIGNMENT, STYLED_ITEM, FILL_AREA_STYLE_COLOUR, 
   FILL_AREA_STYLE, SURFACE_STYLE_FILL_AREA, SURFACE_SIDE_STYLE, SURFACE_STYLE_USAGE, QUASI_UNIFORM_CURVE,
   SHAPE_REPRESENTATION_RELATIONSHIP, DEFINITIONAL_REPRESENTATION, PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS, 
   SHAPE_ASPECT, PROPERTY_DEFINITION, GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION, 
   GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION, UNCERTAINTY_MEASURE_WITH_UNIT, GEOMETRIC_SET,
   TRIMMED_CURVE, COMPOSITE_CURVE, COMPOSITE_CURVE_SEGMENT,

   _IGNORE,
   DIMENSIONAL_EXPONENTS, DESIGN_CONTEXT, MECHANICAL_CONTEXT, 
   APPLICATION_CONTEXT, APPLICATION_PROTOCOL_DEFINITION, PRODUCT_CATEGORY, PRODUCT_RELATED_PRODUCT_CATEGORY,
   PRODUCT_CATEGORY_RELATIONSHIP, PRODUCT_DEFINITION_CONTEXT, PRODUCT_CONTEXT, SECURITY_CLASSIFICATION_LEVEL, 
   SECURITY_CLASSIFICATION, CC_DESIGN_SECURITY_CLASSIFICATION, APPROVAL_STATUS, APPROVAL, CC_DESIGN_APPROVAL, 
   CALENDAR_DATE, COORDINATED_UNIVERSAL_TIME_OFFSET, LOCAL_TIME, DATE_AND_TIME, APPROVAL_DATE_TIME, 
   DATE_TIME_ROLE, CC_DESIGN_DATE_AND_TIME_ASSIGNMENT, PERSON, ORGANIZATION, PERSON_AND_ORGANIZATION, 
   APPROVAL_ROLE, APPROVAL_PERSON_ORGANIZATION, PERSON_AND_ORGANIZATION_ROLE, DERIVED_UNIT_ELEMENT,
   CC_DESIGN_PERSON_AND_ORGANIZATION_ASSIGNMENT, DERIVED_UNIT, MEASURE_REPRESENTATION_ITEM, 
   DRAUGHTING_PRE_DEFINED_TEXT_FONT, TEXT_LITERAL, TEXT_STYLE_FOR_DEFINED_FONT, REPRESENTATION,
   TEXT_STYLE_WITH_BOX_CHARACTERISTICS, PROPERTY_DEFINITION_REPRESENTATION, DRAUGHTING_PRE_DEFINED_CURVE_FONT, 
   CURVE_STYLE, PRESENTATION_LAYER_ASSIGNMENT, MECHANICAL_DESIGN_GEOMETRIC_PRESENTATION_REPRESENTATION,
   PERSONAL_ADDRESS, DRAUGHTING_MODEL, VALUE_REPRESENTATION_ITEM, DOCUMENT_TYPE, DOCUMENT, COMPOUND,
   APPLIED_DATE_AND_TIME_ASSIGNMENT, GENERAL_PROPERTY, PRE_DEFINED_POINT_MARKER_SYMBOL, POINT_STYLE, 
   GENERAL_PROPERTY_ASSOCIATION, DESCRIPTIVE_REPRESENTATION_ITEM, ANNOTATION_OCCURRENCE_ASSOCIATIVITY, 
   SYMBOL_COLOUR, PRE_DEFINED_MARKER, SYMBOL_STYLE, PRE_DEFINED_TERMINATOR_SYMBOL, SYMBOL_TARGET, DEFINED_SYMBOL,
   LEADER_DIRECTED_CALLOUT, SHAPE_ASPECT_ASSOCIATIVITY, PRODUCT_TYPE, APPLIED_PERSON_AND_ORGANIZATION_ASSIGNMENT,
   APPLIED_APPROVAL_ASSIGNMENT, APPLIED_SECURITY_CLASSIFICATION_ASSIGNMENT, GROUP, APPLIED_GROUP_ASSIGNMENT,
   MASS_MEASURE_WITH_UNIT, SURFACE_STYLE_RENDERING_WITH_PROPERTIES, SURFACE_STYLE_TRANSPARENT,
   
   _LATER,
   PLANE_ANGLE_MEASURE_WITH_UNIT, LENGTH_MEASURE_WITH_UNIT, DRAUGHTING_PRE_DEFINED_COLOUR, 
   GEOMETRIC_CURVE_SET, INVISIBILITY, 

   _LAST
}

// Various structs we maintain in the STEPReader
readonly struct Axis3D (int origin, int zaxis, int xaxis) {
   public readonly int Origin = origin, ZAxis = zaxis, XAxis = xaxis;
}

readonly struct BRepVoids (int outer, int[] inner) {
   public readonly int Outer = outer;
   public readonly int[] Inner = inner;
}

readonly struct BSplineCurve (int degree, int[] pts, string curveform, bool closed, bool intersect, int[] multiplicities, double[] knots, string knottype) {
   public readonly int Degree = degree;
   public readonly int[] Pts = pts;
   public readonly string CurveForm = curveform;
   public readonly bool Closed = closed, Intersect = intersect;
   public readonly int[] Multiplicities = multiplicities;
   public readonly double[] Knots = knots;
   public readonly string KnotType = knottype;
}

readonly struct BSplineSurface (int udegree, int vdegree, int[][] pts, string surfform, bool uclosed, bool vclosed, bool intersect, int[] umultiplicities, int[] vmultiplicities, double[] uknots, double[] vknots, string knottype) {
   public readonly int UDegree = udegree, VDegree = vdegree;
   public readonly int[][] Pts = pts;
   public readonly string SurfForm = surfform;
   public readonly bool UClosed = uclosed, VClosed = vclosed, Inersect = intersect;
   public readonly int[] UMultiplicities = umultiplicities, VMultiplicities = vmultiplicities;
   public readonly double[] UKnots = uknots, VKnots = vknots;
   public readonly string KnotType = knottype;
}

readonly struct Circle (int coordSys, double radius) {
   public readonly int CoordSys = coordSys;
   public readonly double Radius = radius;
}

readonly struct ColorRGB (double r, double g, double b) {
   public readonly double R = r, G = g, B = b;
}

readonly struct Cone (int coordSys, double radius, double halfAngle) {
   public readonly int CoordSys = coordSys;
   public readonly double Radius = radius, HalfAngle = halfAngle;
}

readonly struct Cylinder (int coordSys, double radius) {
   public readonly int CoordSys = coordSys;
   public readonly double Radius = radius;
}

readonly struct Edge (int start, int end, int curve, bool dir) {
   public readonly int Start = start, End = end, Curve = curve;
   public readonly bool Reverse = !dir;   // If set, Edge goes in opposite direction to underlying curve
}

readonly struct Ellipse (int coordSys, double major, double minor) {
   public readonly int CoordSys = coordSys;
   public readonly double RMajor = major, RMinor = minor;
}

readonly struct Face (int[] contours, int face, bool dir) {
   public readonly int[] Contours = contours;
   public readonly int Surface = face;
   public readonly bool Reverse = !dir;   // If set, face normal is opposite to underlying surface normal
}

readonly struct FaceBound (int edgeloop, bool dir, bool outer) {
   public readonly int EdgeLoop = edgeloop;  // Pointer to an EDGE_LOOP (list of oriented-edges)
   public readonly bool Reverse = !dir;      // If set, face-bound traverses the edge-loop in reverse
   public readonly bool Outer = outer;
}

readonly struct IntSet (int id, EKind kind, int[] data) {
   public override string ToString () => $"#{Id} | {Kind} | {Items.ToCSV ()}";
   public readonly int Id = id;
   public readonly EKind Kind = kind;
   public readonly int[] Items = data;
}

readonly struct Line (int rOrigin, int rVector) {
   public readonly int ROrigin = rOrigin, RVector = rVector;
}

readonly struct NAUO (int id, int parent, int child) {
   public readonly int Id = id, Parent = parent, Child = child;
}

readonly struct OEdge (int nEdge, bool dir) {
   public readonly int Edge = nEdge;
   public readonly bool Reverse = !dir; 
}

readonly struct OShell (int nShell, bool dir) {
   public readonly int Shell = nShell;
   public readonly bool Dir = dir;
}

readonly struct OffsetSurf (int nSurf, double dist) {
   public readonly int Basis = nSurf;
   public readonly double Offset = dist;
}

readonly struct Product {
   public Product (int id, string label, string name, string desc, int[] frames) {
      Id = id; Label = label; Description = desc; Name = name.Replace ("\n", ""); Frame = frames;
      if (Name.IsBlank ()) Name = Description;
      if (Name.IsBlank ()) Name = Label;
   }
   public override string ToString () => $"#{Id} '{Name}'";
   public readonly int Id;
   public readonly string Label;
   public readonly string Description;
   public readonly string Name;
   public readonly int[] Frame;
}

readonly struct QuasiCurve (int degree, int[] pts) {
   public readonly int Degree = degree;
   public readonly int[] Pts = pts;
}

readonly struct QuasiSurface (int udeg, int vdeg, int[][]pts) {
   public readonly int UDegree = udeg;
   public readonly int VDegree = vdeg;
   public readonly int[][] Pts = pts;
}

readonly struct ShapeRepr (int id, EKind kind, int[] items, int context) {
   public override string ToString () => $"#{Id} | {Kind} | Ctx={Context} | {Items.ToCSV ()}";
   public readonly int Id = id, Context = context;
   public readonly EKind Kind = kind;
   public readonly int[] Items = items;
}

readonly struct ShapeDefn (int id, EKind kind, int target, int shape) {
   public readonly int Id = id, Target = target, Shape = shape;
   public readonly EKind Kind = kind;
   public override string ToString () => $"{Kind}(#{Id}) Target=#{Target} Shape=#{Shape}";
}

readonly struct Sphere (int coordSys, double radius) {
   public readonly int CoordSys = coordSys;
   public readonly double Radius = radius;
}

readonly struct StyledItem (int[] styles, int target) {
   public readonly int[] Styles = styles;
   public readonly int Target = target;
}

readonly struct StyleOverride (int[] styles, int target, int oldStyle) {
   public readonly int[] Styles = styles;
   public readonly int Target = target, OldStyle = oldStyle;
}

readonly struct SurfCurve (int curve3D, int[] pcurves, string preferred) {
   public readonly int Curve3D = curve3D;
   public readonly int[] PCurves = pcurves;
   public readonly string Preferred = preferred;
}

readonly struct SurfStyleUsage (string side, int style) {
   public readonly string Side = side;
   public readonly int Style = style;
}

readonly struct Torus (int coordsys, double major, double minor, bool apple) {
   public readonly int CoordSys = coordsys;
   public readonly double RMajor = major, RMinor = minor;
   public readonly bool Apple = apple;
}

readonly struct TrimmedCurve (int curve, TCNode start, TCNode end, bool dir) {
   public readonly int Curve = curve;
   public readonly TCNode Start = start;
   public readonly TCNode End = end;
   public readonly bool Reverse = !dir;
}

readonly struct TCNode (int cartesian, double parameter) {
   public readonly int Cartesian = cartesian;
   public readonly double Parameter = parameter;
}

readonly struct Vector (int r, double len) {
   public readonly int RDir = r;
   public readonly double Length = len;
}

readonly struct Uncertainty (double factor, int unit) {
   public readonly double Factor = factor;
   public readonly int Unit = unit;
}

readonly struct TwoRef (int item1, int item2) {
   public readonly int Item1 = item1, Item2 = item2;
}

class STEPException : Exception {
   public STEPException (int n) : base (sMessages.GetValueOrDefault (n, "Unknown Error")) { }
   public STEPException (int n, params object[] args) : base (string.Format (sMessages.GetValueOrDefault (n, "Unknown error"), args)) { }

   static STEPException () {
      sMessages = new ();
      foreach (var line in Lib.ReadLines ("nori:Core/STEPError.txt")) {
         var w = line.Split ('|'); if (w.Length != 2) continue;
         int n = w[0].ToInt (); sMessages.Add (n, w[1].Trim ());
      }
   }
   static Dictionary<int, string> sMessages;
}
