using System;
using System.Collections.Generic;
using System.Reflection;

namespace Dutchman.Export
{
    // Kept independent of Inventor so the actual dispatch and recovery paths can be tested.
    public static class EdgeCompatibility
    {
        public static object Property(object source, string name)
        {
            if (source == null) throw new InvalidOperationException("cannot read " + name + " from a null object");
            return source.GetType().InvokeMember(name, BindingFlags.GetProperty, null, source, null);
        }

        public static T Attempt<T>(string step, Func<T> read, IList<string> failures)
        {
            try { return ModelBuilder.RequiredEdgeValue("Edge", step, read); }
            catch (Exception ex) { failures.Add(step + ": " + ex.Message); return default(T); }
        }

        public static object SelectedEdges(object feature, object definition, IList<string> failures)
        {
            // Inventor 2016 exposes the original selection on the feature, not
            // on ChamferDefinition. Read while the history marker is before it.
            object edges = Attempt("Feature.ChamferedEdges", delegate {
                return Property(feature, "ChamferedEdges"); }, failures);
            if (edges != null) return edges;
            throw new InvalidOperationException("Chamfer_read: " + string.Join("; ", failures));
        }

        public static bool ChamferReferenceFlip(object reference, object first, object other,
            Func<object, object> key, Func<object, double> normalZ)
        {
            object referenceKey = key(reference);
            if (!Equals(key(first), referenceKey))
            {
                if (!Equals(key(other), referenceKey))
                    throw new InvalidOperationException("Chamfer_reference_face: Face is not adjacent to every selected edge");
                object swap = first; first = other; other = swap;
            }
            return ModelBuilder.ChamferReferenceFlip(normalZ(first), normalZ(other));
        }

        // Names from Inventor 2016 ChamferDefinitionTypeEnum, mapped to the
        // existing exporter vocabulary without depending on the interop assembly.
        public static string ChamferDefinitionKind(string name)
        {
            switch (name)
            {
                case "kDistance": return "kEqualDistanceChamfer";
                case "kDistanceAndAngle": return "kDistanceAndAngleChamfer";
                case "kTwoDistances": return "kTwoDistancesChamfer";
                default: return name;
            }
        }

        public static string ChamferKind(object feature, object definition, Func<object, string> enumName,
            IList<string> failures)
        {
            string kind = Attempt("Definition.ChamferType (new API)", delegate {
                return enumName(Property(definition, "ChamferType")); }, failures);
            if (kind != null) return kind;
            foreach (string member in new[] { "DefinitionType", "ChamferType" })
            {
                string property = member;
                kind = Attempt("ChamferFeature." + property + " (feature fallback)", delegate {
                    return enumName(Property(feature, property)); }, failures);
                if (kind != null) return kind;
            }
            // TypeDescriptor queries COM type information as well as managed subtype names.
            string runtimeType = Attempt("Definition runtime type name", delegate {
                return System.ComponentModel.TypeDescriptor.GetClassName(definition); }, failures);
            if (runtimeType != null)
            {
                if (runtimeType.EndsWith("DistanceAndAngleChamferDefinition") || runtimeType.EndsWith("DistanceAndAngleChamferDef")) return "kDistanceAndAngleChamfer";
                if (runtimeType.EndsWith("TwoDistancesChamferDefinition") || runtimeType.EndsWith("TwoDistancesChamferDef")) return "kTwoDistancesChamfer";
                if (runtimeType.EndsWith("DistanceChamferDefinition") || runtimeType.EndsWith("DistanceChamferDef")) return "kEqualDistanceChamfer";
            }
            // Test the most specific signatures first; never infer equal distance from a partial pair.
            object angle = Attempt("Definition.Angle (distance-angle probe)", delegate { return Property(definition, "Angle"); }, failures);
            if (angle != null) return "kDistanceAndAngleChamfer";
            object d1 = Attempt("Definition.Distance1 (two-distance probe)", delegate { return Property(definition, "Distance1"); }, failures);
            object d2 = Attempt("Definition.Distance2 (two-distance probe)", delegate { return Property(definition, "Distance2"); }, failures);
            if (d1 != null || d2 != null)
            {
                if (d1 != null && d2 != null) return "kTwoDistancesChamfer";
                throw new InvalidOperationException("Chamfer_read: incomplete Distance1/Distance2 signature; " + string.Join("; ", failures));
            }
            object distance = Attempt("Definition.Distance (equal-distance probe)", delegate { return Property(definition, "Distance"); }, failures);
            if (distance != null) return "kEqualDistanceChamfer";
            throw new InvalidOperationException("Chamfer_read: " + string.Join("; ", failures));
        }

        // Older Inventor releases expose pattern/mirror inputs on the feature itself.
        // Fall back per member: a partially populated Definition must not hide old inputs.
        public static object FeatureInput(object feature, string member)
        {
            var failures = new List<string>();
            object value = Attempt("Definition." + member, delegate {
                return Property(Property(feature, "Definition"), member); }, failures);
            if (value != null) return value;
            value = Attempt("Feature." + member, delegate { return Property(feature, member); }, failures);
            if (value != null) return value;
            throw new InvalidOperationException("Feature_input " + member + ": " + string.Join("; ", failures));
        }

        // Inventor's CornerRoundDefinition indexes sets directly (1-based), not via a collection.
        // Keep every set's radius paired with its own input edges; never emit a partial feature.
        public static List<KeyValuePair<double, List<double[]>>> CornerRoundGroups(int count,
            Func<int, KeyValuePair<double, List<double[]>>> readSet)
        {
            if (count < 1) throw new InvalidOperationException("CornerRound: empty EdgeSetCount");
            var groups = new List<KeyValuePair<double, List<double[]>>>();
            for (int i = 1; i <= count; i++)
            {
                var group = readSet(i);
                if (!(group.Key > 0) || Double.IsInfinity(group.Key) ||
                    group.Value == null || group.Value.Count == 0)
                    throw new InvalidOperationException("CornerRound EdgeSetItem[" + i +
                        "]: requires finite positive radius and selected input edges");
                groups.Add(group);
            }
            return groups;
        }

        public static T WithRollback<T>(Action rollback, Action restore, Func<T> read)
        {
            // Restore even when moving the marker fails after partially changing the document.
            try { rollback(); return read(); }
            finally { restore(); }
        }
    }
}
