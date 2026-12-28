// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Enum.cs
// ║║║║╬║╔╣║ Implements various Enum types used by the Lux renderer
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
namespace Nori;

#region Enums --------------------------------------------------------------------------------------
/// <summary>These represent the 3 cardinal axes, used for indicating a rotation for example</summary>
public enum EAxis { X, Y, Z }

/// <summary>The 4 cardinal directions</summary>
public enum EDir { E, N, W, S }

/// <summary>Types of joints used in a mechanism</summary>
public enum EJoint { None, Translate, Rotate }

/// <summary>Different linetypes (supported by the Pix renderer, PDF writer etc)</summary>
public enum ELineType { Continuous, Dot, Dash, DashDot, DashDotDot, Center, Border, Hidden, Dash2, Phantom }

/// <summary>Tessellation tolerances</summary>
public enum ETess { 
   Unknown,
   /// <summary>Linear tolerance (chord): 1mm, Angular tolerance: 60°</summary>
   VeryCoarse,
   /// <summary>Linear tolerance (chord): 0.2mm, Angular tolerance: 60°</summary>
   Coarse,
   /// <summary>Linear tolerance (chord): 0.1mm, Angular tolerance: 45°</summary>
   Medium,
   /// <summary>Linear tolerance (chord): 0.05mm, Angular tolerance: 37.5°</summary>
   Fine,
   /// <summary>Linear tolerance (chord): 0.01mm, Angular tolerance: 30°</summary>
   VeryFine
}

/// <summary>Various 'well-known' properties</summary>
public enum EProp {
   /// <summary>The transform of an entity (and its subtree) has changed</summary>
   Xfm = 1,
   /// <summary>An entity's geometry has changed (needs new geomery-gather)</summary>
   Geometry,
   /// <summary>An entity's attributes have changed (like color, typeface etc)</summary>
   Attributes,
   /// <summary>An entity's visibility has changed</summary>
   Visibility,
   /// <summary>The selection state is changed</summary>
   Selected,
   /// <summary>The joint value of a mechanism</summary>
   JValue,
   /// <summary>This entity is 'colliding'</summary>
   Colliding,

   Grid, FillInterior, CurrentLayer, CurrentStyle, CurrentDimStyle,
}

/// <summary>Result enumeration (returned by several algorithms)</summary>
public enum EResult {
   OK = 0, 
   NoBendLines = 1,              // No bend lines found
   BadBendline = 2,              // Invalid bend line found
   NoOuterContour = 3,           // Single outer contour required
   IllFormedDrawing = 4,         // Ill-formed drawing
   IntersectingBendlines = 5,    // Bendlines intersecting
   NotSheetMetalModel = 6,       // This is not a sheet-metal model
   CantFindBaseplane = 7,        // SheetMetalizer cannot find a suitable baseplane
   InvalidThickness = 8,         // Invalid sheet metal thickness (should be between 0.1 & 25.4 mm)
   CantSheetMetalize = 9,        // SheetMetalizer is not able to convert this model
   LibMismatch = 10,             // Library mismatch (for example between Nori<->Spatial or Nori<->Hoops)
   UnsupportedFileVersion = 11,  // Unsupported file version (for example, a PSM file that is too old)
   UnknownError = 12,            // An unknown error
   MissingAsmComponent = 13,     // A component referenced by an assembly is missing
   ACISImportError = 14,         // ACIS import failed
   UnsupportedCurve = 15,        // Unsupported curve type (during 3D import)
   UnsupportedSurface = 16,      // Unsupported surface type (during 3D import)
}

/// <summary>The possible values for text-alignment within a box</summary>
public enum ETextAlign {
   TopLeft = 1, TopCenter = 2, TopRight = 3,
   MidLeft = 4, MidCenter = 5, MidRight = 6,
   BotLeft = 7, BotCenter = 8, BotRight = 9,
   BaseLeft = 10, BaseCenter = 11, BaseRight = 12
}

/// <summary>Various render-targets for Lux.Panel</summary>
public enum ETarget { Screen, Image, Pick }

public enum EError {
   /// <summary>A null value is not allowed</summary>
   NoNulls = 1,
   /// <summary>Invalid key for this object</summary>
   BadKey = 2,
   /// <summary>This entity is in use (has references) and cannot be removed</summary>
   InUse = 3,
   /// <summary>The key is duplicated (similarly named object exists already)</summary>
   DuplicateKey = 4,
   /// <summary>The supplied item was not found in the list</summary>
   NotInList = 5,
   /// <summary>Cannot delete 'current' item from a Ledger</summary>
   DeleteCurrent = 6,
   /// <summary>This ledger is not indexed by name</summary>
   NotIndexed = 7,
   /// <summary>Unable to build a Mesh3 for a 3D entity</summary>
   CantMakeMesh = 8,
   /// <summary>An unsupported operation (like scaling an E3Flat)</summary>
   UnsupportedOperation = 9,
   DisjointContour = 10,
}
#endregion
