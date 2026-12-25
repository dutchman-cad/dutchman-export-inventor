using System;

namespace Dutchman.Export
{
    public static class SurfaceCompatibility
    {
        // Distance is the total thickness, including symmetric mode, as in surface.thicken.
        public static JObj Thicken(string id, string name, bool suppressed, double distanceMm,
            int direction, int operation, bool chain, bool blending, JArr sources)
        {
            if (operation != 20485) throw new InvalidOperationException("ThickenFeature: only new-body surface thicken is mapped here; Operation=" + operation);
            if (direction != 20993 && direction != 20994 && direction != 20995)
                throw new InvalidOperationException("ThickenFeature: unsupported Direction=" + direction);
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and positive");
            if (chain || blending) throw new InvalidOperationException("ThickenFeature: AutomaticFaceChain or AutomaticBlending changes the selected surface");
            // Separate face copies cannot preserve adjacency for multi-face inputs.
            if (sources == null || sources.Count != 1)
                throw new InvalidOperationException("ThickenFeature: exactly one source face required; multi-face sewing is not mapped");
            JObj source = sources[0] as JObj;
            if (source == null || String.IsNullOrEmpty(source.Get("body") as string) || !(source.Get("point") is JArr))
                throw new InvalidOperationException("ThickenFeature: named source body and face point required");
            string surface = id + "_thicken_surface";
            JObj copy = new JObj().Add("body", source.Get("body")).Add("point", source.Get("point")).Add("body_name", surface);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thicken")
                .Add("suppressed", suppressed).Add("surface_bodies", new JArr(surface))
                .Add("source_faces", new JArr(copy)).Add("remove_source_faces", true).Add("thickness_mm", direction == 20994 ? -distanceMm : distanceMm)
                .Add("symmetric", direction == 20995).Add("operation", "new");
        }

        /// <summary>
        /// An offset of one face as a surface of its own (Operation 20484). The distance is along the face's outward
        /// normal; for a flat face the finished surface decides its sign, for others Direction does (20993 outward).
        /// </summary>
        public static JObj Offset(string id, string name, bool suppressed, double distance, int direction, bool chain,
            bool blending, FaceRecord source, FaceRecord finished)
        {
            if (!(distance >= 0) || Double.IsInfinity(distance))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and not negative");
            if (direction != 20993 && direction != 20994)
                throw new InvalidOperationException("ThickenFeature: a surface on both sides (Direction=" + direction + ") has no exact mapping");
            if (chain || blending) throw new InvalidOperationException("ThickenFeature: AutomaticFaceChain or AutomaticBlending changes the selected surface");
            double signed = direction == 20993 ? distance : -distance;
            if (source.Kind == "plane")
            {
                double[] n = source.Direction;
                double apart = finished == null || finished.Kind != "plane" || Math.Abs(Math.Abs(Geo.Dot(finished.Direction, n)) - 1) > 1e-8 ? Double.NaN
                    : Geo.Dot(new[] { finished.Point[0] - source.Point[0], finished.Point[1] - source.Point[1], finished.Point[2] - source.Point[2] }, n);
                if (!(Math.Abs(Math.Abs(apart) - distance) <= 1e-5))
                    throw new InvalidOperationException("ThickenFeature: the finished surface is not the selected face moved by Distance");
                signed = apart;
            }
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_offset").Add("suppressed", suppressed)
                .Add("body", source.Body).Add("faces", new JArr(Units.Point3Mm(source.On[0], source.On[1], source.On[2])))
                .Add("distance_mm", Units.CmToMm(signed));
        }

        /// <summary>
        /// A whole surface body made thick, half to each side. To one side only, the side is that of the surface's
        /// normal, and which way that points in the rebuilt surface isn't known here.
        /// </summary>
        public static JObj ThickenBody(string id, string name, bool suppressed, string body, int selectedFaces, int bodyFaces,
            double distanceMm, int direction, string operation, bool chain, bool blending)
        {
            if (selectedFaces != bodyFaces)
                throw new InvalidOperationException("ThickenFeature: " + selectedFaces + " of the " + bodyFaces + " faces of surface " + body + " are selected; only a whole surface has an exact mapping");
            if (direction != 20995)
                throw new InvalidOperationException("ThickenFeature: a surface body thickened to one side (Direction=" + direction + "): which side that is in the rebuilt surface is not established");
            if (blending) throw new InvalidOperationException("ThickenFeature: AutomaticBlending changes the thickened surface");
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and positive");
            // Every face is selected already, so AutomaticFaceChain adds none.
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thicken").Add("suppressed", suppressed)
                .Add("surface_bodies", new JArr(body)).Add("thickness_mm", distanceMm).Add("symmetric", true).Add("operation", operation);
        }

        public static string Refusal(string type)
        {
            return type + ": no verified exact surface replay; boundary loops, continuity, sewing tolerance, solid regions, and trim/extend tools must be preserved; refused by name";
        }
    }
}
