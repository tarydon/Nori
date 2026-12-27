using Nori.STEP;
using static Nori.STEP.EKind;
namespace Nori;

public partial class STEPReader {
   // This creates Node records, one for each 'product' defined in the file. Each node 
   // can contain some geometry, or sub-nodes (this is based on the underlying SHAPE_REPRESENTATION
   // of that node). We build these Node records by tracing through the 
   // SHAPE_DEFINITION_RREPRESENTATION (SDR) records in the STEP file. 
   void LoadNodes () {
      foreach (var sd in ShapeDefnRepr) {
         // For each of the SDR (SHAPE_DEFINITION_REPRESENTATION) we fetch the corresponding Product record
         int item1 = sd.Item1;
         if (Data[item1].Kind != PRODUCT_DEFINITION_SHAPE) {
            continue;
            // REMOVETHIS below stuff?
            if (Data[item1].Kind == PROPERTY_DEFINITION) { item1 = Int[Data[item1].Index]; }
            if (Data[item1].Kind == SHAPE_ASPECT) item1 = Int[Data[item1].Index];
         }
         int idProdDefnShape = item1;
         int idProdDefn = Int[GetIndex (idProdDefnShape, PRODUCT_DEFINITION_SHAPE)];
         int idProdDefnFormation = Int[GetIndex (idProdDefn, PRODUCT_DEFINITION, PRODUCT_DEFINITION_WITH_ASSOCIATED_DOCUMENTS)];
         int idProduct = Int[GetIndex (idProdDefnFormation, PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE, PRODUCT_DEFINITION_FORMATION)];
         ref readonly Product prod = ref Product.AsSpan ()[GetIndex (idProduct, PRODUCT)];

         int idShape = sd.Item2;
         var tup = Data[idShape];
         switch (tup.Kind) {
            case SHAPE_REPRESENTATION or ADVANCED_BREP_SHAPE_REPRESENTATION or MANIFOLD_SURFACE_SHAPE_REPRESENTATION:
               ref readonly ShapeRepr shapeRepr = ref ShapeRepr.AsSpan ()[tup.Index];
               Nodes.Add (idShape, new Node (prod.Name, tup.Kind, idProdDefn, idShape, shapeRepr.Items));
               break;
            default: throw new BadCaseException (tup.Kind);
         }
      }
   }

   // This creates links by starting from CDSR (CONTEXT_DEPENDENT_SHAPE_REPRESENTATION) records
   // down to NAUO (NEXT_ASSEMBLY_USAGE_OCCURRENCE)
   bool LoadLinksFromCDSR () {
      int a = NAUO.Count, b = CtxDepShapeRepr.Count;
      if (a == 0 || a != b) return false;
      foreach (var cdsr in CtxDepShapeRepr) {
         // First, fetch the transform linking the two items
         var span = GetCompoundBytes (cdsr.Item1);
         Check (Seek (span, "REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION"u8), 25);
         mR.Match ('('); int itemXfm = RRef ();
         TwoRef xfmRefs = TwoRef[GetIndex (itemXfm, ITEM_DEFINED_TRANSFORMATION)];
         int idChildXfm = xfmRefs.Item1, idParentXfm = xfmRefs.Item2;

         // Then, figure out the parent and the child
         Check (Seek (span, "REPRESENTATION_RELATIONSHIP"u8), 26);
         mR.Match ('('); RString (); RString ();
         int idChild = RRef (), idParent = RRef ();

         // It's possible the parent and child we have assumed are revsersed, so follow
         // down into the NAUO to figure out
         int idN = Int[GetIndex (cdsr.Item2, PRODUCT_DEFINITION_SHAPE)];
         NAUO nauo = NAUO[GetIndex (idN, NEXT_ASSEMBLY_USAGE_OCCURRENCE)];
         Node n0 = Nodes[idChild], n1 = Nodes[idParent];
         if (n0.Definition == nauo.Parent && n1.Definition == nauo.Child) {
            // If the sense is reversed, swap our meanings of parent/child and
            // also the corresponding transforms
            (idChild, idChildXfm, idParent, idParentXfm) = (idParent, idParentXfm, idChild, idChildXfm);
            // TODO: check this case
         } else {
            Check (n0.Definition == nauo.Child && n1.Definition == nauo.Parent, 31);
         }

         // We have now enough information to create the link
         Links.Add (new Link (cdsr.Item1, idParent, idChild, idParentXfm, idChildXfm));
      }
      return true;
   }

   public bool BuildAssembly () {
      LoadNodes ();
      LoadLinksFromCDSR (); 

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
            Block3? block = GetBlock3 (node.Name, node.ShapeRep);
            Check (block != null, 32);
            node.Block = block!;
         } else {
            node.Block = GetBlock3 (node.Name, node.ShapeRep) ??
               MakeBlock (node.Name, CoordSystem.World);
         }
      }

      // Now, create the inserts of each of the children into the paren nodes
      // Then, create the inserts of each of the children into the parent node
      foreach (var node in Nodes.Values) {
         // Add this block into the model's list of blocks first, and if this
         // is a leaf, then it cannot have any children (whose inserts we would need
         // to add into this block).
         Block3 parentBlock = node.Block;
         mModel.Add (parentBlock);
         if (node.IsLeaf) continue;

         double parentScale = mBlockScale[parentBlock];
         foreach (var link in node.Children) {
            Node child = Nodes[link.Child];
            Block3 childBlock = child.Block;
            double childScale = mBlockScale[childBlock];

            // Compute the composite transform
            CoordSystem childCS = MakeCoordSys (link.ChildXfm, false, childScale),
                       parentCS = MakeCoordSys (link.ParentXfm, false, parentScale);
            var xfm = Matrix3.From (childCS) * Matrix3.To (parentCS);
            parentBlock.Add (new E3Insert (link.Id, child.Block, xfm));
         }
      }
      // Finally, add one insert into the Part for each of the root nodes we have
      foreach (var kvp in Nodes) {
         Node node = kvp.Value;
         if (node.IsRoot) 
            mModel.Ents.Add (new E3Insert (kvp.Key, node.Block, Matrix3.Identity));
      }

      mModel.CleanupBlocks ();
      mModel.SortBlocks ();
      if (ColorBlocksRandom) 
         foreach (var block in mModel.Blocks)
            block.Color = Color4.RandomLight;
      return mModel.Ents.Count > 0; 
   }
   public bool ColorBlocksRandom;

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

   Block3? GetBlock3 (string name, int n) {
      var tup1 = Data[n];
      switch (tup1.Kind) {
         case ADVANCED_BREP_SHAPE_REPRESENTATION: 
            return DoAdvancedBRep (name, n);
         case MANIFOLD_SURFACE_SHAPE_REPRESENTATION: 
            return DoManifoldShape (name, n);
         case GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION:
            return MakeBlock (name, CoordSystem.World);
         case SHAPE_REPRESENTATION:
            ref readonly ShapeRepr sr = ref ShapeRepr.AsSpan ()[tup1.Index];
            CoordSystem cs = CoordSystem.World; int brep = 0; 
            foreach (var a in sr.Items) {
               var tup2 = Data[a];
               switch (tup2.Kind) {
                  case AXIS2_PLACEMENT_3D: cs = MakeCoordSys (a); break;
                  case MANIFOLD_SOLID_BREP: brep = a; break;
               }
            }
            if (brep > 0) {
               DoShell (Manifold[Data[brep].Index], sr.Context);
               return MakeBlock (name, cs);
            }
            if (sr.Items.Length == 1)
               if (Data[sr.Items[0]].Kind is TRIMMED_CURVE or COMPOSITE_CURVE or CARTESIAN_POINT)
                  return Block3.Empty;
            (mScale, mAngScale, mFudge) = ParseContext (sr.Context);
            break;
         default: throw new BadCaseException (tup1.Kind);
      }
      if (ShapeReprRel.TryGetValue (n, out var list)) {
         Block3? block = null;
         foreach (var n2 in list) {
            Block3? blk = GetBlock3 (name, n2);
            if (blk != null) {
               if (block == null) block = blk;
               else blk.Ents.ForEach (block.Add);
            }
         }
         return block;
      }
      return null;
   }

   Block3 MakeBlock (string name, CoordSystem cs) {
      Block3 block = new (name, cs, mEnts); mEnts.Clear ();
      mBlockScale[block] = mScale;
      return block;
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
         if (IsLeaf) s += $" Ents={Block.Ents.Count}";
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
