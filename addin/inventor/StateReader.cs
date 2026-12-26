using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Dutchman.Export.Inv
{
    /// <summary>A document the state check reads.</summary>
    internal sealed class StateDocument
    {
        internal string Name;
        internal object Document;
        internal bool IsAssembly;
    }

    // Reads a design for the developer-only state check. Late-bound and independent of the interop types, so the
    // reads can be tested without Inventor and a member an older release lacks becomes a reason, not a crash.
    internal sealed class StateReader
    {
        // The accuracy the exporter itself asks for (Extractor.ReadBodies). Asking Inventor for a sharper value changes
        // what later reads return, so both states use this one and the export never asks for a sharper one between them.
        internal const double VolumeTolerance = 0.000001;

        private const BindingFlags Get = BindingFlags.GetProperty | BindingFlags.InvokeMethod;
        private readonly string _release;
        private readonly object _massAccuracy;
        private readonly int? _beyondEndOfPart;
        private DesignState _state;

        /// <summary>massAccuracy: MassPropertiesAccuracyEnum.k_VeryHigh. beyondEndOfPart: HealthStatusEnum.kBeyondStopNodeHealth,
        /// or null when the release has no such value.</summary>
        internal StateReader(string release, object massAccuracy, int? beyondEndOfPart)
        {
            _release = release;
            _massAccuracy = massAccuracy;
            _beyondEndOfPart = beyondEndOfPart;
        }

        /// <summary>The state before the export. Reading mass properties can set a document's Dirty flag; a flag this
        /// reading set is cleared again, with a note, so the export's own effect on it still shows.</summary>
        internal DesignState Before(IList<StateDocument> documents, IList<string> notes)
        {
            bool?[] opened = new bool?[documents.Count];
            for (int i = 0; i < opened.Length; i++)
            {
                try { opened[i] = (bool)Read(documents[i].Document, "Dirty"); }
                catch (Exception) { } // the read below records the reason
            }
            _state = new DesignState();
            ReadAll(documents);
            for (int i = 0; i < opened.Length; i++)
            {
                StateDocument d = documents[i];
                if (opened[i] != false) continue;
                try
                {
                    if (!(bool)Read(d.Document, "Dirty")) continue;
                    Write(d.Document, "Dirty", false);
                    notes.Add(d.Name + ": reading the state set Document.Dirty; it was cleared again before the export");
                }
                catch (Exception ex) { notes.Add(d.Name + ": Document.Dirty could not be cleared before the export: " + Cause(ex).Message); }
            }
            foreach (StateDocument d in documents) ReadDirty(d);
            return _state;
        }

        /// <summary>The state after the export. The Dirty flags come first, because the other reads can set them.</summary>
        internal DesignState After(IList<StateDocument> documents)
        {
            _state = new DesignState();
            foreach (StateDocument d in documents) ReadDirty(d);
            ReadAll(documents);
            return _state;
        }

        private void ReadDirty(StateDocument d)
        {
            Item(d.Name + ": Dirty flag", StateRule.Flag, null, delegate { return (bool)Read(d.Document, "Dirty"); });
        }

        private void ReadAll(IList<StateDocument> documents)
        {
            string[] names = new string[documents.Count];
            for (int i = 0; i < names.Length; i++) names[i] = documents[i].Name;
            Array.Sort(names, StringComparer.Ordinal);
            _state.Add("documents", names);
            foreach (StateDocument d in documents)
            {
                object definition;
                try { definition = Required(d.Document, "ComponentDefinition"); }
                catch (Exception ex) { Missing(d.Name + ": component definition", ex); continue; }
                ReadFeatures(d.Name, definition);
                ReadEndOfPart(d.Name, definition);
                if (d.IsAssembly)
                {
                    ReadOccurrences(d.Name, definition, "Occurrences", "");
                    ReadMass(d.Name + ": assembly", definition, true);
                }
                else ReadBodies(d.Name, definition);
            }
        }

        private void ReadFeatures(string document, object definition)
        {
            List<object> features = Items(document + ": features", definition, "Features");
            if (features == null) return;
            _state.Add(document + ": feature count", features.Count);
            Item(document + ": feature order", StateRule.Exact, null, delegate { return Names(features); });
            for (int i = 0; i < features.Count; i++)
            {
                object feature = features[i];
                Item(document + ": feature " + Label(feature, i) + ": suppressed", StateRule.Exact, null,
                    delegate { return (bool)Read(feature, "Suppressed"); });
            }
        }

        // Inventor 2016 cannot dispatch GetEndOfPartPosition. What stands after the marker reports it as its health, on
        // every release, so the position is given by what stands after it.
        private void ReadEndOfPart(string document, object definition)
        {
            foreach (string collection in new[] { "Features", "Sketches", "Sketches3D", "WorkPlanes", "WorkAxes", "WorkPoints" })
            {
                string source = collection;
                Item(document + ": end-of-part position: " + source + " after it", StateRule.Exact, null, delegate {
                    if (!_beyondEndOfPart.HasValue)
                        throw new MemberMissingException("HealthStatusEnum.kBeyondStopNodeHealth is not available on " + _release, null);
                    List<string> after = new List<string>();
                    foreach (object o in Items(Required(definition, source)))
                        if (Convert.ToInt32(Read(o, "HealthStatus"), CultureInfo.InvariantCulture) == _beyondEndOfPart)
                            after.Add((string)Read(o, "Name"));
                    return after.ToArray();
                });
            }
        }

        private void ReadBodies(string document, object definition)
        {
            List<object> bodies = Items(document + ": bodies", definition, "SurfaceBodies");
            if (bodies == null) return;
            _state.Add(document + ": body count", bodies.Count);
            bool[] solid = new bool[bodies.Count];
            int solids = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                object body = bodies[i];
                int at = i;
                string item = document + ": body " + (i + 1) + ": ";
                Item(item + "name", StateRule.Exact, null, delegate { return Read(body, "Name"); });
                Item(item + "solid", StateRule.Exact, null, delegate { return solid[at] = (bool)Read(body, "IsSolid"); });
                if (solid[i])
                {
                    solids++;
                    Item(item + "volume", StateRule.Relative, "cm^3", delegate { return Number(Read(body, "Volume", VolumeTolerance)); });
                }
                List<object> faces = Items(item + "faces", body, "Faces");
                if (faces != null)
                {
                    _state.Add(item + "face count", faces.Count);
                    Item(item + "area", StateRule.Relative, "cm^2", delegate {
                        double area = 0;
                        foreach (object face in faces) area += Number(Read(Required(face, "Evaluator"), "Area"));
                        return area;
                    });
                }
                Item(item + "edge count", StateRule.Exact, null, delegate {
                    return Convert.ToInt32(Read(Required(body, "Edges"), "Count"), CultureInfo.InvariantCulture); });
                Item(item + "bounding box minimum", StateRule.Position, "cm", delegate { return Point(Read(Required(body, "RangeBox"), "MinPoint")); });
                Item(item + "bounding box maximum", StateRule.Position, "cm", delegate { return Point(Read(Required(body, "RangeBox"), "MaxPoint")); });
            }
            if (solids == 0) return; // an empty or surface part has no mass
            ReadMass(document + ": part", definition, false);
            // The part's center is the body's own when the part has one solid body.
            if (solids == 1) return;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (!solid[i]) continue;
                object body = bodies[i];
                string item = document + ": body " + (i + 1) + ": center of mass";
                try { _state.Add(item, Point(Required(Mass(body), "CenterOfMass")), StateRule.Position, "cm"); }
                catch (Exception ex)
                {
                    _state.AddMissing(item, ex.Message + "; the part's own center of mass is compared instead", IsMissingMember(ex));
                }
            }
        }

        private void ReadMass(string item, object definition, bool totals)
        {
            object mass;
            try { mass = Mass(definition); }
            catch (Exception ex) { Missing(item + ": mass properties", ex); return; }
            Item(item + ": center of mass", StateRule.Position, "cm", delegate { return Point(Read(mass, "CenterOfMass")); });
            if (!totals) return; // a part's volume and area are compared body by body
            Item(item + ": volume", StateRule.Relative, "cm^3", delegate { return Number(Read(mass, "Volume")); });
            Item(item + ": area", StateRule.Relative, "cm^2", delegate { return Number(Read(mass, "Area")); });
        }

        private object Mass(object owner)
        {
            object mass = Required(owner, "MassProperties");
            Write(mass, "Accuracy", _massAccuracy);
            return mass;
        }

        private void ReadOccurrences(string document, object owner, string collection, string path)
        {
            string where = path.Length == 0 ? "" : " in " + path;
            List<object> occurrences = Items(document + ": occurrences" + where, owner, collection);
            if (occurrences == null) return;
            if (path.Length == 0 || occurrences.Count > 0)
                Item(document + ": occurrence order" + where, StateRule.Exact, null, delegate { return Names(occurrences); });
            for (int i = 0; i < occurrences.Count; i++)
            {
                object occurrence = occurrences[i];
                string name = (path.Length == 0 ? "" : path + "/") + Label(occurrence, i);
                bool suppressed = false;
                Item(document + ": occurrence " + name + ": suppressed", StateRule.Exact, null,
                    delegate { return suppressed = (bool)Read(occurrence, "Suppressed"); });
                if (suppressed) continue; // a suppressed reference can be unresolved
                // Rows of rotation and translation: a rotation number has no unit, and the same tolerance fits it.
                Item(document + ": occurrence " + name + ": placement", StateRule.Position, "cm", delegate {
                    object matrix = Required(occurrence, "Transformation");
                    double[] rows = new double[12];
                    for (int r = 0; r < 3; r++)
                        for (int c = 0; c < 4; c++) rows[r * 4 + c] = Number(Read(matrix, "Cell", r + 1, c + 1));
                    return rows;
                });
                ReadOccurrences(document, occurrence, "SubOccurrences", name);
            }
        }

        // ---- reads ----

        private void Item(string item, StateRule rule, string unit, Func<object> read)
        {
            object value;
            try { value = read(); }
            catch (Exception ex) { Missing(item, ex); return; }
            _state.Add(item, value, rule, unit);
        }

        private void Missing(string item, Exception ex)
        {
            _state.AddMissing(item, ex.Message, IsMissingMember(ex));
        }

        private List<object> Items(string item, object owner, string collection)
        {
            try { return Items(Required(owner, collection)); }
            catch (Exception ex) { Missing(item, ex); return null; }
        }

        private List<object> Items(object collection)
        {
            int count = Convert.ToInt32(Read(collection, "Count"), CultureInfo.InvariantCulture);
            List<object> items = new List<object>();
            for (int i = 1; i <= count; i++) items.Add(Read(collection, "Item", i));
            return items;
        }

        private string[] Names(List<object> items)
        {
            string[] names = new string[items.Count];
            for (int i = 0; i < names.Length; i++) names[i] = (string)Read(items[i], "Name");
            return names;
        }

        private string Label(object named, int index)
        {
            try { return (string)Read(named, "Name"); }
            catch (Exception) { return "number " + (index + 1); } // the order item records why
        }

        private double[] Point(object point)
        {
            return new[] { Number(Read(point, "X")), Number(Read(point, "Y")), Number(Read(point, "Z")) };
        }

        private static double Number(object value) { return Convert.ToDouble(value, CultureInfo.InvariantCulture); }

        private object Required(object source, string member)
        {
            object value = Read(source, member);
            if (value == null) throw new InvalidOperationException(member + " returned nothing");
            return value;
        }

        private object Read(object source, string member, params object[] args)
        {
            if (source == null) throw new InvalidOperationException("cannot read " + member + " from nothing");
            try { return source.GetType().InvokeMember(member, args.Length == 0 ? BindingFlags.GetProperty : Get, null, source, args, CultureInfo.InvariantCulture); }
            catch (Exception ex) { throw Failure(member, ex); }
        }

        private void Write(object source, string member, object value)
        {
            try { source.GetType().InvokeMember(member, BindingFlags.SetProperty, null, source, new[] { value }, CultureInfo.InvariantCulture); }
            catch (Exception ex) { throw Failure(member, ex); }
        }

        private sealed class MemberMissingException : Exception
        {
            internal MemberMissingException(string message, Exception cause) : base(message, cause) { }
        }

        private Exception Failure(string member, Exception ex)
        {
            Exception cause = Cause(ex);
            if (cause is MissingMemberException || cause is NotImplementedException || IsUnknownToCom(cause))
                return new MemberMissingException(member + " is not available on " + _release + ": " + cause.Message, cause);
            return new InvalidOperationException(member + " could not be read on " + _release + ": " + cause.Message, cause);
        }

        private static bool IsUnknownToCom(Exception ex)
        {
            COMException com = ex as COMException;
            return com != null && (com.ErrorCode == unchecked((int)0x80020006) // DISP_E_UNKNOWNNAME
                || com.ErrorCode == unchecked((int)0x80020003));               // DISP_E_MEMBERNOTFOUND
        }

        private static bool IsMissingMember(Exception ex) { return ex is MemberMissingException; }

        private static Exception Cause(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return ex;
        }
    }
}
