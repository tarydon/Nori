// ────── ╔╗
// ╔═╦╦═╦╦╬╣ STEPAssembly.cs
// ║║║║╬║╔╣║ Contains the STEP routines related with assembly processing
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using Nori.STEP;
using static Nori.STEP.EKind;
namespace Nori;

#region class STEPReader ---------------------------------------------------------------------------
// Continuation of STEPReader - assembly processing routines are here
public partial class STEPReader {
   // If we did not find a simple (trivial) part, then we come here and try to build an
   // assembly.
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
            Block3? block = GetBlock (node.Name, node.ShapeRep);
            Check (block != null, 32);
            node.Block = block!;
         } else {
            node.Block = GetBlock (node.Name, node.ShapeRep) ??
               MakeBlock (node.Name, CoordSystem.World);
         }
      }

      // Now, create the inserts of each of the children into the parent nodes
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
      return mModel.Ents.Count > 0;
   }

   // This creates Node records, one for each 'product' defined in the file. Each node 
   // can contain some geometry, or sub-nodes (this is based on the underlying SHAPE_REPRESENTATION
   // of that node). We build these Node records by tracing through the 
   // SHAPE_DEFINITION_RREPRESENTATION (SDR) records in the STEP file. 
   void LoadNodes () {
      foreach (var sd in ShapeDefnRepr) {
         // For each of the SDR (SHAPE_DEFINITION_REPRESENTATION) we fetch the corresponding Product record
         int item1 = sd.Item1;
         if (Data[item1].Kind != PRODUCT_DEFINITION_SHAPE) continue;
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

   Block3? GetBlock (string name, int n) {
      var tup1 = Data[n];
      switch (tup1.Kind) {
         case ADVANCED_BREP_SHAPE_REPRESENTATION or MANIFOLD_SURFACE_SHAPE_REPRESENTATION or GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION:
            return LoadShapeRep (name, n);
         case SHAPE_REPRESENTATION:
            var block = LoadShapeRep (name, n, true);
            if (block.Ents.Count > 0) return block;
            break;
         default: throw new BadCaseException (tup1.Kind);
      }
      if (ShapeReprRel.TryGetValue (n, out var list)) {
         Block3? block = null;
         foreach (var n2 in list) {
            Block3? blk = GetBlock (name, n2);
            if (blk != null) {
               if (block == null) block = blk;
               else blk.Ents.ForEach (block.Add);
            }
         }
         return block;
      }
      return null;
   }

   Block3 LoadShapeRep (string name, int idShapeRep, bool ignoreUnknown = false) {
      CoordSystem cs = CoordSystem.World;
      var tup = Data[idShapeRep];
      Check (tup.Kind is ADVANCED_BREP_SHAPE_REPRESENTATION or MANIFOLD_SURFACE_SHAPE_REPRESENTATION 
         or SHAPE_REPRESENTATION or GEOMETRICALLY_BOUNDED_SURFACE_SHAPE_REPRESENTATION, 34);
      ref readonly ShapeRepr sRep = ref ShapeRepr.AsSpan ()[tup.Index];
      (mScale, mAngScale, mFudge) = RContext (sRep.Context);
      mFudge = Math.Max (mFudge * 1.01, 0.01);

      foreach (var n in sRep.Items) {
         var (kind, index) = Data[n];
         switch (kind) {
            case AXIS2_PLACEMENT_3D: cs = MakeCoordSys (n); break;
            case MANIFOLD_SOLID_BREP: BShell (Manifold[index]); break;
            case BREP_WITH_VOIDS:
               var voids = BRepVoids[index];
               BShell (voids.Outer);
               foreach (var k in voids.Inner) BShell (k);
               break;
            case GEOMETRIC_SET:
               foreach (var item in Ints2[index]) BContour (item);
               break;
            case SHELL_BASED_SURFACE_MODEL:
               foreach (var nShell in Ints2[index]) BShell (nShell);
               break;
            default: 
               if (!ignoreUnknown) throw new BadCaseException (kind);
               break;
         }
      }
      // At this point multiple calls to BShell etc have filled up the mEnts list with some
      // surfaces (or curves). Gather them into a block, and return them
      return MakeBlock (name, cs);
   }

   Block3 MakeBlock (string name, CoordSystem cs) {
      Block3 block = new (name, cs, mEnts); mEnts.Clear ();
      mBlockScale[block] = mScale;
      return block;
   }
   Dictionary<Block3, double> mBlockScale = [];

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
#endregion
