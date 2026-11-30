using System.Text;
using Nori.STEP;
using static Nori.STEP.EKind;
namespace Nori;

public partial class STEPReader {
   public bool BuildAssembly () {
      // First, we create all the Nodes (assembly / part) and the Links (insert of a part
      // into an assembly)
      foreach (var sd in ShapeDefn) {
         switch (sd.Kind) {
            case SHAPE_DEFINITION_REPRESENTATION: LoadNode (sd.Target, sd.Shape); break;
            case CONTEXT_DEPENDENT_SHAPE_REPRESENTATION: LoadLink (sd.Target); break;
            default: throw new BadCaseException (sd.Kind);
         }
      }

      // After this, we have a set of Nodes, and a set of Links connecting these nodes together.
      // We'll do some book-keeping here to add each child to Children list maintained by the parent,
      // and also we'll set up the IsRoot bit for root nodes (no parent) and the IsLeaf bit for
      // leaf nodes (no children). Note that the Children list of a parent node maintains not just
      // the child pointer, but also the transform used to insert the child into the parent
      foreach (var link in Links) {
         Node parent = Nodes[link.Parent], child = Nodes[link.Child];
         parent.IsLeaf = false; child.IsRoot = false;
         parent.Children.Add (link); 
      }

      // Next, we load the actual geometry for each of the leaf nodes, and for the 
      // others, we just create a place-holder Block that we will later populate with Inserts
      foreach (var node in Nodes.Values) {
         if (node.IsLeaf) {
            int nBRep = GetBRep (node.ShapeRep); Check (nBRep > 0, 29);
            node.Block = DoAdvancedBRep (node.Name, nBRep);
         } else 
            node.Block = new (node.Name, CoordSystem.World, []);
      }

      // Let's handle the common case where the STEP file is a simple part, not an
      // assembly
      if (BuildSimplePart ()) return true;

      // Then, create the inserts of each of the children into the parent node
      foreach (var node in Nodes.Values) {
         mModel.Add (node.Block);
         if (node.IsLeaf) continue;
         Block3 block = node.Block!;
         foreach (var link in node.Children) {
            Node child = Nodes[link.Child];
            CoordSystem childCS = MakeCoordSys (link.ChildXfm), parentCS = MakeCoordSys (link.ParentXfm);
            var xfm = Matrix3.From (childCS) * Matrix3.To (parentCS);
            block.Add (new E3Insert (link.Id, child.Block, xfm));
         }
      }
      // Finally, add one insert into the Part for each of the root nodes we have
      foreach (var kvp in Nodes) {
         Node node = kvp.Value;
         if (node.IsRoot) 
            mModel.Ents.Add (new E3Insert (kvp.Key, node.Block, Matrix3.Identity));
      }
      return mModel.Ents.Count > 0;
   }

   // Handles the case where the STEP file is just a simple part.
   // Case 1: Just one leaf node, no links
   // Case 2: Assembly -> Part (only one link)
   bool BuildSimplePart () {
      if (Links.Count > 1 || Nodes.Count > 2) return false;
      var nodes = Nodes.Values.Where (a => a.IsLeaf).ToList ();
      if (nodes.Count != 1) return false;
      foreach (var ent in nodes[0].Block.Ents)
         mModel.Ents.Add (ent);
      return true; 
   }

   int GetBRep (int n) {
      switch (Data[n].Kind) {
         case ADVANCED_BREP_SHAPE_REPRESENTATION: return n;
      }
      if (ShapeReprRel.TryGetValue (n, out var list)) {
         foreach (var n2 in list) {
            int n3 = GetBRep (n2); if (n3 != 0) return n3;
         }
      }
      return 0; 
   }

   public bool IsSimplePart () {
      return Nodes.Count == 1 && Links.Count == 0;
   }

   public void PrintAssembly () {
      foreach (var node in Nodes.Values.Where (a => a.IsRoot))
         Dump (node, 0);

      void Dump (Node node, int level) {
         Lib.Trace (new string (' ', level * 2) + node);
         foreach (var link in node.Children) {
            Lib.Trace (new string (' ', level * 2 + 1) + $"LINK Xfms: {link.ParentXfm}x{link.ChildXfm}");
            var child = Nodes[link.Child];
            Dump (child, level + 1);
         }
      }
   }

   void LoadLink (int idXfm) {
      // First, get the child and parent transforms used in defining this insert
      var span = GetCompoundBytes (idXfm);
      Check (Seek (span, "REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION"u8), 26); 
      mR.Match ('('); int itemXfm = RRef ();
      TwoRef xfmRefs = TwoRef[GetIndex (itemXfm, ITEM_DEFINED_TRANSFORMATION)];

      Check (Seek (span, "REPRESENTATION_RELATIONSHIP"u8), 26);
      mR.Match ('('); RString (); RString ();
      int idChild = RRef (), idParent = RRef ();
      Links.Add (new Link (idXfm, idParent, idChild, xfmRefs.Item2, xfmRefs.Item1));
   }

   // We come in here when we see a SHAPE_DEFINITION_REPRESENTATION like this, and
   void LoadNode (int idItem, int idShape) {
      if (Data[idItem].Kind == PROPERTY_DEFINITION) { idItem = Int[Data[idItem].Index]; return; }
      if (Data[idItem].Kind == SHAPE_ASPECT) idItem = Int[Data[idItem].Index];
      int idProdDef = Int[GetIndex (idItem, PRODUCT_DEFINITION_SHAPE)];
      int idProdDefFormation = Int[GetIndex (idProdDef, PRODUCT_DEFINITION, PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS)];
      int idProduct = Int[GetIndex (idProdDefFormation, PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE, PRODUCT_DEFINITION_FORMATION)];
      ref readonly Product prod = ref Product.AsSpan ()[GetIndex (idProduct, PRODUCT)];

      var tup = Data[idShape];
      ref readonly ShapeRepr shapeRep = ref ShapeRepr.AsSpan ()[Data[idShape].Index];
      switch (tup.Kind) {
         case SHAPE_REPRESENTATION or ADVANCED_BREP_SHAPE_REPRESENTATION:
            Nodes.Add (idShape, new (prod.Name, tup.Kind, idProdDef, idShape, shapeRep.Items));
            break;
         default: throw new BadCaseException (tup.Kind);
      }
   }

   /*
   void LoadPartShape (int idPart, int idShape) {
      if (Data[idPart].Kind == PROPERTY_DEFINITION) { idPart = Int[Data[idPart].Index]; return; }
      if (Data[idPart].Kind == SHAPE_ASPECT) idPart = Int[Data[idPart].Index];
      int idProdDef = Int[GetIndex (idPart, PRODUCT_DEFINITION_SHAPE)];
      int idProdDefFormation = Int[GetIndex (idProdDef, PRODUCT_DEFINITION, PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS)];
      int idProduct = Int[GetIndex (idProdDefFormation, PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE, PRODUCT_DEFINITION_FORMATION)];
      ref readonly Product prod = ref Product.AsSpan ()[GetIndex (idProduct, PRODUCT)];

      var tup = Data[idShape];
      ref readonly ShapeRepr shape = ref ShapeRepr.AsSpan ()[Data[idShape].Index];
      switch (tup.Kind) {
         case ADVANCED_BREP_SHAPE_REPRESENTATION or MANIFOLD_SURFACE_SHAPE_REPRESENTATION
         or GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION or GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION:
            int xfmZero = -1;
            foreach (var n in shape.Items) if (Data[n].Kind == AXIS2_PLACEMENT_3D) xfmZero = n;
            var ps = new Node (prod.Name, idProdDef, idShape, xfmZero, []); 
            Nodes.Add (idShape, ps);
            break;
         case SHAPE_REPRESENTATION:
            if (shape.Items.Length == 1 && Data[shape.Items[0]].Kind == MANIFOLD_SOLID_BREP) {
               var ps2 = new Node (prod.Name, idProdDef, idShape, -1, shape.Items); 
               Nodes.Add (idShape, ps2);
            } else {
               var ash = new Node (prod.Name, idProdDef, idShape, -1, shape.Items); 
               Nodes.Add (idShape, ash);
            }
            break;
         default:
            throw new BadCaseException (tup.Kind);
      }
   }
   */

   class Node (string name, EKind kind, int defn, int shapeRep, int[] items) {
      public readonly string Name = name;
      public readonly EKind Kind = kind;
      public readonly int ShapeRep = shapeRep;
      public readonly int Definition = defn;
      public Block3 Block = Block3.Empty;
      public readonly int[] Items = items;
      public readonly List<Link> Children = [];
      public bool IsRoot = true, IsLeaf = true;

      public override string ToString () {
         string type = IsLeaf ? "PART" : "ASSEMBLY";
         string s = $"{type} '{Name}' ShapeRep={ShapeRep} Defn={Definition} Items={Items.ToCSV ()}";
         return s;
      }
   }
   Dictionary<int, Node> Nodes = [];  // Indexes PartShapes by definition

   readonly struct Link (int id, int idParent, int idChild, int idParentXfm, int idChildXfm) {
      public readonly int Id = id, Parent = idParent, Child = idChild;
      public readonly int ParentXfm = idParentXfm, ChildXfm = idChildXfm;
      public override string ToString () => $"PLACEMENT, {Parent}->{Child}, {ParentXfm}->{ChildXfm}";
   }
   List<Link> Links = [];
}
