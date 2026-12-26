using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// The edges an edge flange or a contour flange is attached to, counted from 1, with each edge's width extent.
    ///
    /// Up to 2024 (contour flanges: 2025) the definition has one collection, Edges, and gives the width per edge.
    /// Later references have edge sets instead, each with its own edges and one width extent. Pages are at
    /// https://help.autodesk.com/cloudhelp/[year]/ENU/Inventor-API/files/[page].htm
    /// Callers pass the library's own types, so the stand-ins in the tests take the same paths.
    /// </summary>
    public sealed class AttachmentEdges
    {
        // An edge's place: its set, and its number in that set's collection.
        private sealed class Place { public object Set; public object Edges; public int Index; }

        private readonly Type _type;
        private readonly object _definition;
        private readonly object _edges;       // the old single collection, or null
        private readonly Type _setType;       // FlangeEdgeSet, which older libraries don't have
        private readonly List<Place> _places; // the edges of all sets in order, or null

        public int Count { get; private set; }

        private AttachmentEdges(Type type, object definition, object edges)
        {
            _type = type; _definition = definition; _edges = edges;
            Count = CountOf(edges);
        }

        private AttachmentEdges(Type setType, List<Place> places)
        {
            _setType = setType; _places = places;
            Count = places.Count;
        }

        /// <summary>The edges of the old Edges collection, which the caller has read.</summary>
        public static AttachmentEdges OfCollection(Type type, object definition, object edges)
        {
            return new AttachmentEdges(type, definition, edges);
        }

        /// <summary>
        /// The edges of every edge set, in the order of the sets. That is all of the flange's edges: 2026,
        /// FlangeFeatures_CreateDefinition and ContourFlangeFeatures_CreateDefinition say the given edges are the first
        /// set, and others are added to it. The pages don't say that sets count from 1, as all of Inventor's collections
        /// do. If they count from 0, asking for the last one fails, and no edge is lost without a word.
        /// </summary>
        public static AttachmentEdges OfSets(Type type, object definition, string countName, string itemName)
        {
            Type setType = InteropMember.TypeOf(type, itemName);
            List<Place> places = new List<Place>();
            int sets = Convert.ToInt32(InteropMember.Read(type, definition, countName));
            for (int s = 1; s <= sets; s++)
            {
                object set = InteropMember.Read(type, definition, itemName, s);
                object edges = InteropMember.Read(setType, set, "Edges"); // 2025 and 2026: FlangeEdgeSet_Edges
                if (edges == null) throw new InvalidOperationException("the edges of edge set " + s + " are null");
                int count = CountOf(edges);
                for (int i = 1; i <= count; i++) places.Add(new Place { Set = set, Edges = edges, Index = i });
            }
            return new AttachmentEdges(setType, places);
        }

        // ---- Edge flange: FlangeDefinition ----

        /// <summary>Whether the library has only the edge sets. 2025 and 2026: FlangeDefinition_EdgeSetCount, FlangeDefinition_EdgeSetItem.</summary>
        public static bool FlangeHasOnlySets(Type type)
        {
            return !InteropMember.Has(type, "Edges") && InteropMember.Has(type, "EdgeSetCount") && InteropMember.Has(type, "EdgeSetItem");
        }

        public static AttachmentEdges OfFlangeSets(Type type, object definition)
        {
            return OfSets(type, definition, "EdgeSetCount", "EdgeSetItem");
        }

        // ---- Contour flange: ContourFlangeDefinition ----

        /// <summary>
        /// A contour flange's edges, or null when Inventor gives none for the old Edges.
        /// 2024: ContourFlangeDefinition_Edges. 2026: ContourFlangeDefinition_ContourFlangeEdgeSetCount,
        /// ContourFlangeDefinition_ContourFlangeEdgeSetItem.
        /// </summary>
        public static AttachmentEdges OfContour(Type type, object definition)
        {
            if (InteropMember.Has(type, "Edges"))
            {
                object edges = InteropMember.Read(type, definition, "Edges");
                return edges == null ? null : OfCollection(type, definition, edges);
            }
            RequireContourSets(type);
            // The page doesn't say whether the old Edges would list these too, so they aren't passed off as its edges.
            int bend = BendEdgeCount(type, definition);
            if (bend != 0)
                throw new InvalidOperationException("the flange has " + bend
                    + " BendEdges, and the reference doesn't say how they relate to the former Edges");
            return OfSets(type, definition, "ContourFlangeEdgeSetCount", "ContourFlangeEdgeSetItem");
        }

        /// <summary>
        /// How many things attach a contour flange to a body; 0 means it stands alone. A new library's edge sets count
        /// even when their edges can't be read, and so do the edges a flange measured from its sketch bends from.
        /// </summary>
        public static int ContourAttachments(Type type, object definition)
        {
            if (InteropMember.Has(type, "Edges"))
            {
                object edges = InteropMember.Read(type, definition, "Edges");
                return edges == null ? 0 : CountOf(edges);
            }
            RequireContourSets(type);
            return Convert.ToInt32(InteropMember.Read(type, definition, "ContourFlangeEdgeSetCount")) + BendEdgeCount(type, definition);
        }

        /// <summary>
        /// The width extent of the whole contour flange, or its type. 2024: ContourFlangeDefinition_DefaultWidthExtent and
        /// ContourFlangeDefinition_DefaultWidthExtentType. 2026: ContourFlangeDefinition_WidthExtent and
        /// ContourFlangeDefinition_WidthExtentType, which apply only "when the WidthExtentsFromSketchPlane is True".
        /// Nothing says what they hold otherwise, so then they are not used.
        /// </summary>
        public static object ContourWidth(Type type, object definition, string oldName, string newName)
        {
            if (InteropMember.Has(type, oldName)) return InteropMember.Read(type, definition, oldName);
            if (!InteropMember.Has(type, newName)) throw InteropMember.Missing(type, oldName + " or " + newName);
            if (!FromSketchPlane(type, definition))
                throw new InvalidOperationException(newName + " applies only when WidthExtentsFromSketchPlane is True, and it is False");
            return InteropMember.Read(type, definition, newName);
        }

        private static void RequireContourSets(Type type)
        {
            if (!InteropMember.Has(type, "ContourFlangeEdgeSetCount") || !InteropMember.Has(type, "ContourFlangeEdgeSetItem"))
                throw InteropMember.Missing(type, "Edges or ContourFlangeEdgeSetItem");
        }

        // 2026: ContourFlangeDefinition_WidthExtentsFromSketchPlane.
        private static bool FromSketchPlane(Type type, object definition)
        {
            return Convert.ToBoolean(InteropMember.Read(type, definition, "WidthExtentsFromSketchPlane"));
        }

        // 2026: ContourFlangeDefinition_BendEdges, "applicable when the WidthExtentsFromSketchPlane property is True".
        private static int BendEdgeCount(Type type, object definition)
        {
            if (!FromSketchPlane(type, definition)) return 0;
            object edges = InteropMember.Read(type, definition, "BendEdges");
            return edges == null ? 0 : CountOf(edges);
        }

        // ---- One edge ----

        public object Edge(int index)
        {
            return _places == null ? Item(_edges, index) : Item(_places[index - 1].Edges, _places[index - 1].Index);
        }

        /// <summary>
        /// The PartFeatureExtentEnum value of an edge's width. 2024: FlangeDefinition_GetWidthExtentType and
        /// ContourFlangeDefinition_GetWidthExtentType. 2025 and 2026: FlangeEdgeSet_WidthExtentType, for the edge's set.
        /// edge is Edge(index), which the caller has already.
        /// </summary>
        public object WidthType(int index, object edge)
        {
            if (_places != null) return InteropMember.Read(_setType, _places[index - 1].Set, "WidthExtentType");
            return InteropMember.Read(_type, _definition, "GetWidthExtentType", edge, false);
        }

        /// <summary>
        /// An edge's width extent. 2024: ContourFlangeDefinition_GetWidthExtent. 2025 and 2026: FlangeEdgeSet_WidthExtent,
        /// for the edge's set.
        /// </summary>
        public object WidthExtent(int index, object edge)
        {
            if (_places != null) return InteropMember.Read(_setType, _places[index - 1].Set, "WidthExtent");
            return InteropMember.Read(_type, _definition, "GetWidthExtent", edge);
        }

        /// <summary>
        /// Whether an edge's width overrides the whole flange's. 2024: the output argument of GetWidthExtentType. An edge
        /// set has no such thing: 2026, FlangeEdgeSet lists none.
        /// </summary>
        public bool HasOverride(int index, object edge)
        {
            if (_places != null)
                throw new InvalidOperationException("each FlangeEdgeSet has a width extent of its own, and none is marked as an override");
            object[] arguments = { edge, false };
            InteropMember.Read(_type, _definition, "GetWidthExtentType", arguments);
            return (bool)arguments[1];
        }

        private static int CountOf(object collection) { return Convert.ToInt32(EdgeCompatibility.Property(collection, "Count")); }

        private static object Item(object collection, int index) { return FilletCompatibility.Item(collection, index); }
    }
}
